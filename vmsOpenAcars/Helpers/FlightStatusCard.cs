using System;
using System.Collections.Generic;
using System.Globalization;
using vmsOpenAcars.Models;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// Reglas puras de la tarjeta superior **OFP / FLIGHT STATUS**: cómo se compone cada línea, cómo se
    /// comporta la cuenta atrás de salida y cómo se calcula la desviación ISA.
    ///
    /// Vive aquí y no en el control porque la regla del proyecto es un helper puro por regla, con
    /// test. El control (`Controls.FlightStatusPanel`) solo dibuja lo que estas funciones devuelven.
    /// </summary>
    internal static class FlightStatusCard
    {
        // Atmósfera estándar: 15 °C al nivel del mar y 1,981 °C menos por cada 1000 ft, congelada en la
        // tropopausa. Son los mismos números que ya usa `MainForm.GetMachString` para la velocidad del
        // sonido, no una tabla nueva.
        internal const double IsaSeaLevelC = 15.0;
        internal const double IsaLapsePerFtC = 0.001981;
        internal const double IsaTropopauseFt = 36089.0;

        /// <summary>Umbrales de color de la cuenta atrás, los mismos que tenía la 1.1.4.</summary>
        internal const int CautionSeconds = 300;
        internal const int WarningSeconds = 600;

        internal enum CountdownSeverity
        {
            /// <summary>Dentro de ±5 min del ETD.</summary>
            Normal,

            /// <summary>Entre 5 y 10 min de diferencia.</summary>
            Caution,

            /// <summary>Más de 10 min de adelanto o de retraso.</summary>
            Warning,
        }

        /// <summary>El identificador de vuelo: `VHR9247`. `----` si no hay plan.</summary>
        internal static string FlightLabel(SimbriefPlan plan)
        {
            if (plan == null) return "----";
            string label = ((plan.Airline ?? string.Empty) + (plan.FlightNumber ?? string.Empty)).Trim();
            return label.Length > 0 ? label : "----";
        }

        /// <summary>Tipo, matrícula y cost index: `A20N  ·  HK-5002  ·  CI 20`. Omite lo que falte.</summary>
        internal static string IdentityTail(SimbriefPlan plan)
        {
            if (plan == null) return string.Empty;

            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(plan.AircraftIcao)) parts.Add(plan.AircraftIcao.Trim());
            if (!string.IsNullOrWhiteSpace(plan.Registration)) parts.Add(plan.Registration.Trim());
            if (plan.CostIndex > 0) parts.Add("CI " + plan.CostIndex.ToString(CultureInfo.InvariantCulture));

            return string.Join("  \u00b7  ", parts.ToArray());
        }

        /// <summary>`SKBO 09 → SKRG 27`, con la pista de salida y llegada si el OFP la trae.</summary>
        internal static string OriginDest(SimbriefPlan plan)
        {
            if (plan == null) return "---- \u2192 ----";

            string origin = string.IsNullOrWhiteSpace(plan.Origin) ? "----" : plan.Origin.Trim();
            string dest = string.IsNullOrWhiteSpace(plan.Destination) ? "----" : plan.Destination.Trim();

            if (!string.IsNullOrWhiteSpace(plan.OriginRunway)) origin += " " + plan.OriginRunway.Trim();
            if (!string.IsNullOrWhiteSpace(plan.DestinationRunway)) dest += " " + plan.DestinationRunway.Trim();

            return origin + " \u2192 " + dest;
        }

        /// <summary>`SID ARSK2B   STAR MQU3A   ALTN SKAR`. Omite lo que falte.</summary>
        internal static string Procedures(SimbriefPlan plan)
        {
            if (plan == null) return string.Empty;

            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(plan.SidName)) parts.Add("SID " + plan.SidName.Trim());
            if (!string.IsNullOrWhiteSpace(plan.StarName)) parts.Add("STAR " + plan.StarName.Trim());
            if (!string.IsNullOrWhiteSpace(plan.Alternate)) parts.Add("ALTN " + plan.Alternate.Trim());

            return string.Join("   ", parts.ToArray());
        }

        /// <summary>La unidad del plan en corto: `lb` o `kg` (el default del cliente es kg).</summary>
        internal static string UnitLabel(string units)
        {
            if (!string.IsNullOrEmpty(units))
            {
                string u = units.Trim().ToUpperInvariant();
                if (u == "LBS" || u == "LB") return "lb";
            }
            return "kg";
        }

        /// <summary>ZFW en toneladas métricas. Acepta el peso en la unidad del plan (kg o lb).</summary>
        internal static double? ZfwTonnes(double zeroFuelWeight, string units)
        {
            if (zeroFuelWeight <= 0) return null;
            string u = (units ?? string.Empty).Trim().ToUpperInvariant();
            double kg = (u == "LBS" || u == "LB") ? PirepMassUnits.LbsToKg(zeroFuelWeight) : zeroFuelWeight;
            return kg / 1000.0;
        }

        /// <summary>
        /// La línea del OFP operativo: `BLOCK 6800 kg   TRIP 5100 kg   ZFW 61.0 t   Vref 138 kt   AVG WIND 270/045`.
        /// Solo se añade cada campo cuando el plan lo trae.
        /// </summary>
        internal static string OfpLine(SimbriefPlan plan)
        {
            if (plan == null) return string.Empty;

            string unit = UnitLabel(plan.Units);
            var parts = new List<string>();

            if (plan.BlockFuel > 0)
                parts.Add("BLOCK " + Math.Round(plan.BlockFuel).ToString("0", CultureInfo.InvariantCulture) + " " + unit);
            if (plan.TripFuel > 0)
                parts.Add("TRIP " + Math.Round(plan.TripFuel).ToString("0", CultureInfo.InvariantCulture) + " " + unit);

            double? zfw = ZfwTonnes(plan.ZeroFuelWeight, plan.Units);
            if (zfw.HasValue)
                parts.Add("ZFW " + zfw.Value.ToString("0.0", CultureInfo.InvariantCulture) + " t");

            if (plan.VrefKt.HasValue && plan.VrefKt.Value > 0)
                parts.Add("Vref " + plan.VrefKt.Value.ToString("0", CultureInfo.InvariantCulture) + " kt");

            if (plan.AvgWindSpd > 0)
                parts.Add("AVG WIND " + plan.AvgWindDir.ToString("000", CultureInfo.InvariantCulture) + "/" +
                                             plan.AvgWindSpd.ToString("000", CultureInfo.InvariantCulture));

            return string.Join("   ", parts.ToArray());
        }

        /// <summary>Temperatura ISA estándar (°C) para una altitud, con la tropopausa congelada.</summary>
        internal static double IsaTempC(double altitudeFt)
        {
            double clipped = altitudeFt;
            if (double.IsNaN(clipped) || clipped < 0) clipped = 0;
            if (clipped > IsaTropopauseFt) clipped = IsaTropopauseFt;
            return IsaSeaLevelC - IsaLapsePerFtC * clipped;
        }

        /// <summary>Desviación ISA: OAT menos la temperatura estándar a esa altitud. Positivo = más cálido.</summary>
        internal static double IsaDeviation(double oatC, double altitudeFt)
            => oatC - IsaTempC(altitudeFt);

        /// <summary>`+3`, `-5`, `0` (redondeado al grado entero).</summary>
        internal static string FormatIsaDev(double deviationC)
        {
            double rounded = Math.Round(deviationC, MidpointRounding.AwayFromZero);
            if (rounded > 0) return "+" + rounded.ToString("0", CultureInfo.InvariantCulture);
            return rounded.ToString("0", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// El texto de la cuenta atrás de salida: `MM:SS`, `H:MM` a partir de una hora y `+MM:SS` si ya
        /// se pasó el ETD. Es **exactamente** el formato que tenía el rótulo de la 1.1.4.
        /// </summary>
        internal static string FormatCountdown(long secondsRemaining)
        {
            if (secondsRemaining >= 0)
            {
                return secondsRemaining >= 3600
                    ? (secondsRemaining / 3600).ToString(CultureInfo.InvariantCulture) + ":" +
                      ((secondsRemaining % 3600) / 60).ToString("00", CultureInfo.InvariantCulture)
                    : (secondsRemaining / 60).ToString("00", CultureInfo.InvariantCulture) + ":" +
                      (secondsRemaining % 60).ToString("00", CultureInfo.InvariantCulture);
            }

            long delay = -secondsRemaining;
            return "+" + (delay / 60).ToString("00", CultureInfo.InvariantCulture) + ":" +
                         (delay % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>Semáforo de la cuenta atrás: ±5 min normal, ±10 min ámbar, más allá rojo.</summary>
        internal static CountdownSeverity CountdownSeverityFor(long secondsRemaining)
        {
            long abs = Math.Abs(secondsRemaining);
            if (abs > WarningSeconds) return CountdownSeverity.Warning;
            if (abs > CautionSeconds) return CountdownSeverity.Caution;
            return CountdownSeverity.Normal;
        }
    }
}
