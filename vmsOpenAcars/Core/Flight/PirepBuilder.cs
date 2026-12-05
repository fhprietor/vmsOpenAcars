using System;
using System.Collections.Generic;
using System.Drawing;
using vmsOpenAcars.Models;
using vmsOpenAcars.Services;
using vmsOpenAcars.UI;
using vmsOpenAcars.Helpers;
using static vmsOpenAcars.Helpers.L;

namespace vmsOpenAcars.Core.Flight
{
    internal static class PirepBuilder
    {
        private static readonly Dictionary<string, string> _critKeyMap = new Dictionary<string, string>
        {
            { "Landing Rate",        "Score_CritLandingRate"  },
            { "G-Force",             "Score_CritGForce"       },
            { "Bank Angle",          "Score_CritBankAngle"    },
            { "Pitch Angle",         "Score_CritPitchAngle"   },
            { "Overspeed",           "Score_CritOverspeed"    },
            { "Lights Compliance",   "Score_CritLights"       },
            { "Stabilized Approach", "Score_CritStabilized"   },
            { "QNH Compliance",      "Score_CritQnh"          },
            { "Standard Pressure",   "Score_CritStdPressure"  },
            { "IVAO Presence",       "Score_CritIvao"         },
            { "On-Time Departure",   "Score_CritDeparture"    },
            { "Touchdown Zone",      "Score_CritTdz"          },
            { "Centreline",          "Score_CritCentreline"   },
            { "Localizer Alignment", "Score_CritLocalizer"    },
            { "Minimums Compliance", "Score_CritMinimums"     },
            { "Procedure Speed",     "Score_CritProcSpeed"    },
            { "Engine Stabilization","Score_CritEngineStab"   }
        };

        internal static ScoringResult ComputeScore(FlightScoreData data)
            => new ScoringService().Calculate(data);

        internal static void LogScore(ScoringResult result, Action<string, Color> log)
        {
            string ratingKey = "Score_" + result.LandingRating.Replace(" ", "");
            log?.Invoke(string.Format(_("Score_Result"), result.TotalScore, _(ratingKey)), Theme.Success);            foreach (var ded in result.Deductions)
            {
                string critLabel = _critKeyMap.TryGetValue(ded.Criterion, out string ck) ? _(ck) : ded.Criterion;
                log?.Invoke(string.Format(_("Score_Deduction"), ded.PointsDeducted, critLabel, ded.Reason), Theme.Warning);
            }
            if (result.SingleEngineTaxiBonus > 0)
                log?.Invoke(_("Log_BonusSingleEngine", result.SingleEngineTaxiBonus), Theme.Success);
            else if (result.SingleEngineTaxiDeniedReason != null)
                log?.Invoke($"⚠️ Single engine taxi sin bonificación — {result.SingleEngineTaxiDeniedReason}", Theme.Warning);
        }

        internal static object BuildPayload(PirepPayloadArgs a)
        {
            // Dictionary (not an anonymous object) so diversion-airport can be left
            // truly ABSENT from the JSON when there's no diversion — phpVMS only
            // processes a diversion when the pirep includes that key, so an explicit
            // null would be the wrong signal.
            //
            // `notes` es texto libre y es **el único camino que tenemos hoy** para que la meteo del
            // aterrizaje quede en el PIREP: `Departure Runway`/`Arrival Runway`/`Taxi Route` son
            // campos personalizados que phpVMS creó en `pirep_fields`, y uno nuevo exige que lo cree
            // él — mandar una clave que no existe no da error, se ignora en silencio. La línea se
            // compone en `AcarsReporter` desde el snapshot del touchdown y aquí solo se concatena.
            string notes = $"vmsOpenAcars Report - Total: {a.TotalFlightTimeMinutes} min, " +
                           $"Flight: {a.ActualFlightTimeMinutes} min, Dist: {a.TotalDistanceNm:F1} NM";

            // **La revision de los parametros va al PIREP** (`CONTRATO-PARAMETROS-ACARS` §7): es lo que
            // permite explicar una nota días después sin abrir el hilo de la aerolínea.
            if (ScoringParameters.HasDocument)
                notes += $" | Parámetros {ScoringParameters.Active.Revision}";
            if (!string.IsNullOrEmpty(a.LandingWeatherLine))
                notes += " | " + a.LandingWeatherLine;
            if (!string.IsNullOrEmpty(a.AirspaceViolationDetail))
                notes += " | AIRSPACE VIOLATION: " + a.AirspaceViolationDetail;

            var payload = new Dictionary<string, object>
            {
                ["submitted_at"] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"),
                ["block_on_time"] = (a.BlockOnTime != default(DateTime) ? a.BlockOnTime : DateTime.UtcNow).ToString("yyyy-MM-dd HH:mm:ss"),
                ["arr_airport_id"] = a.ArrivalAirport,
                ["distance"] = Math.Round(a.TotalDistanceNm, 2),
                ["planned_distance"] = Math.Round(a.PlannedDistanceNm, 2),
                ["flight_time"] = a.ActualFlightTimeMinutes,
                ["planned_flight_time"] = a.PlannedFlightTimeMinutes,
                // Masa en LIBRAS: phpVMS guarda el combustible en libras (`internal_units.fuel = 'lbs'`)
                // y no convierte un número suelto, así que los kg que calcula el cliente (el
                // simulador se lee en libras por el offset 0x126C y aquí se trabaja en kg) hay que
                // pasarlos a lbs o el consumo queda registrado 2,20462 veces por debajo — ver
                // Helpers/PirepMassUnits.cs. La conversión va AQUÍ, en el payload, y no en el log:
                // el log sigue en kg, que es lo que entiende el piloto.
                ["block_fuel"] = PirepMassUnits.PayloadLbs(a.BlockFuel),
                ["fuel_used"] = PirepMassUnits.PayloadLbs(a.FuelUsed),
                // phpVMS needs a number; the internal NoLandingData sentinel (-1) must
                // never reach the server, so an uncaptured touchdown is reported as 0.
                ["landing_rate"] = a.LandingRateFpm.HasValue &&
                                   a.LandingRateFpm.Value != ScoringService.NoLandingData
                                       ? a.LandingRateFpm.Value
                                       : 0,
                ["score"] = a.Score,
                ["notes"] = notes,
            };
            if (!string.IsNullOrEmpty(a.DiversionAirport))
                payload["diversion-airport"] = a.DiversionAirport;
            // La marca de revisión, si el vuelo invadió una zona acotada. La pone el SERVIDOR:
            // `state` no se toca (phpVMS, 27/10/2026) y sin el campo el vuelo se auto-aprueba. Va
            // fuera del inicializador para que un vuelo limpio no lleve ni `"fields": null`.
            var fields = PirepFields.ReviewMark(a.AirspaceViolations, a.AirspaceViolationDetail);

            // El acuse del aviso de ruta del prefile: NO es una marca de revisión, es la constancia
            // de que el piloto fue advertido antes de despegar y aun así voló. Viaja en el mismo
            // `fields`, así que se fusiona con la marca (o la crea si no hay invasión).
            var ack = PirepFields.RouteAckMark(a.RouteAcknowledged);
            if (ack != null)
            {
                if (fields == null) fields = new Dictionary<string, string>();
                foreach (var pair in ack) fields[pair.Key] = pair.Value;
            }

            if (fields != null) payload["fields"] = fields;

            return payload;
        }
    }

    internal sealed class PirepPayloadArgs
    {
        internal int      TotalFlightTimeMinutes;
        internal int      ActualFlightTimeMinutes;
        internal int      PlannedFlightTimeMinutes;
        internal double   TotalDistanceNm;
        internal double   PlannedDistanceNm;
        /// <summary>Combustible de rampa en KILOGRAMOS, como lo calcula el cliente; el paso a libras lo hace <see cref="PirepBuilder.BuildPayload"/>.</summary>
        internal double   BlockFuel;
        /// <summary>Combustible consumido en KILOGRAMOS, como lo calcula el cliente; el paso a libras lo hace <see cref="PirepBuilder.BuildPayload"/>.</summary>
        internal double   FuelUsed;
        internal int?     LandingRateFpm;
        internal int      Score;
        internal DateTime BlockOnTime;
        internal string   ArrivalAirport;
        internal string   DiversionAirport;
        /// <summary>Línea compacta de la meteo del aterrizaje (`LandingWeatherLine.Build`), o null.</summary>
        internal string   LandingWeatherLine;

        /// <summary>Invasiones de zonas acotadas en el vuelo: con una, el PIREP se filea en revisión.</summary>
        internal int      AirspaceViolations;

        /// <summary>La última invasión, como `RESTRICTED SKP35`, para el `notes` del PIREP.</summary>
        internal string   AirspaceViolationDetail;

        /// <summary>
        /// El piloto **fue advertido** de que la ruta cruzaba una zona restringida o prohibida y
        /// decidió volar: se manda como `fields.route_ack = 1`. False = ni aviso ni acuse, y el
        /// campo no aparece.
        /// </summary>
        internal bool     RouteAcknowledged;
    }
}
