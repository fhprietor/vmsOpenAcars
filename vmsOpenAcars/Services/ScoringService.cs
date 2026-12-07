using System;
using System.Collections.Generic;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models;

namespace vmsOpenAcars.Services
{
    /// <summary>
    /// A single score deduction applied during calculation.
    /// </summary>
    public class ScoringDeduction
    {
        /// <summary>Short name of the evaluated criterion (e.g. "Landing Rate").</summary>
        public string Criterion { get; set; }

        /// <summary>Human-readable explanation of why points were deducted.</summary>
        public string Reason { get; set; }

        /// <summary>Number of points deducted (positive integer).</summary>
        public int PointsDeducted { get; set; }
    }

    /// <summary>
    /// Result returned by <see cref="ScoringService.Calculate"/>.
    /// </summary>
    public class ScoringResult
    {
        /// <summary>Final score from 0 to 100.</summary>
        public int TotalScore { get; set; }

        /// <summary>
        /// Qualitative rating of the landing based solely on vertical speed.
        /// Values: "Butter", "Smooth", "Normal", "Hard", "Very Hard", "Slam".
        /// </summary>
        public string LandingRating { get; set; }

        /// <summary>List of all deductions applied. Empty if the flight was perfect.</summary>
        public List<ScoringDeduction> Deductions { get; set; } = new List<ScoringDeduction>();

        /// <summary>Bonus points awarded for single-engine taxi (0 or 5).</summary>
        public int SingleEngineTaxiBonus { get; set; }

        /// <summary>
        /// Non-null when a single-engine taxi was detected but the bonus was withheld.
        /// Contains the human-readable reason (e.g. "warm-up insuficiente").
        /// Null when the bonus was awarded or when no single-engine taxi occurred.
        /// </summary>
        public string SingleEngineTaxiDeniedReason { get; set; }
    }

    /// <summary>
    /// Calculates a 0–100 flight performance score based on landing quality,
    /// in-flight violations, and procedure compliance.
    ///
    /// <para>
    /// The score starts at 100 and deductions are applied per criterion. The raw
    /// deductions sum to more than 100, so the final score is floored at 0
    /// (Math.Max(0, 100 − totalDeduction)) and, if a bonus applies, capped at 100.
    /// </para>
    /// <list type="table">
    ///   <listheader><term>Criterion</term><description>Max deduction</description></listheader>
    ///   <item><term>Landing Rate</term><description>40 pts</description></item>
    ///   <item><term>G-Force at touchdown</term><description>15 pts</description></item>
    ///   <item><term>Bank angle at touchdown</term><description>10 pts</description></item>
    ///   <item><term>Pitch angle at touchdown</term><description>10 pts</description></item>
    ///   <item><term>Overspeed events</term><description>15 pts</description></item>
    ///   <item><term>Lights compliance</term><description>10 pts</description></item>
    ///   <item><term>Stabilized approach (1000 ft gate)</term><description>15 pts</description></item>
    ///   <item><term>QNH compliance (departure + arrival)</term><description>10 pts</description></item>
    ///   <item><term>Standard pressure (1013 at TA)</term><description>5 pts</description></item>
    ///   <item><term>Touchdown zone</term><description>7 pts</description></item>
    ///   <item><term>Centreline deviation</term><description>7 pts</description></item>
    ///   <item><term>Localizer alignment</term><description>5 pts</description></item>
    ///   <item><term>Minimums compliance</term><description>5 pts</description></item>
    ///   <item><term>IVAO offline</term><description>5 pts</description></item>
    ///   <item><term>On-time departure</term><description>5 pts</description></item>
    ///   <item><term>Procedure speed</term><description>10 pts</description></item>
    ///   <item><term>Engine stabilization</term><description>5 pts</description></item>
    /// </list>
    ///
    /// <para>
    /// The computed <see cref="ScoringResult.TotalScore"/> is sent to phpVMS as
    /// the <c>score</c> field when filing the PIREP via the API.
    /// </para>
    /// </summary>
    public class ScoringService
    {
        /// <summary>
        /// Sentinel for "no landing captured". Stored in place of a real 0 fpm landing so
        /// that "unknown" is never confused with "perfect" — a null-able int would be
        /// cleaner, but this value flows into the SQLite schema and the phpVMS payload,
        /// where changing the type would force a migration.
        /// </summary>
        public const int NoLandingData = -1;

        // ─── Max deduction per criterion (raw sum = 120, final score capped at 0) ─
        private const int MaxLandingRateDeduction = 40;
        // El máximo del criterio «G-Force» (15) vive en `Helpers/GForceBands`, junto con sus bandas:
        // el rótulo del registro y esta deducción salen de la misma tabla (v0.9.74).
        private const int MaxBankDeduction = 10;
        private const int MaxPitchDeduction = 10;
        private const int MaxOverspeedDeduction = 15;
        private const int MaxLightsDeduction = 10;
        private const int MaxStabilizedApproachDeduction = 15;
        // **La deducción máxima de QNH es 5** (decisión de la aerolínea, 07/12/2026): un altímetro mal
        // puesto es **un** problema de presión, salga en la comprobación de salida, en la de llegada o
        // en las dos. Antes el respaldo de compilación llegaba a 10 —5 por comprobación—, y con el
        // documento del servidor el tope ya salía 5 porque sus bandas son `≤2 → 0` / `>2 → 5`. Esta
        // constante alinea el respaldo con esa política para que un vuelo sin documento cobre lo mismo.
        private const int MaxQnhDeduction = 5;
        private const int StdPressureDeduction = 5;  // 1013 no aplicado en la TA
        private const int OfflineFlightDeduction = 5;
        private const int LateDepartureDeduction = 5;
        // El máximo del criterio «Touchdown Zone» lo fija `TouchdownZonePolicy.PointsSeven` (7).
        // El baremo (0/3/7) no cambió: lo que cambió es de dónde salen sus dos umbrales, y viven
        // todos en el helper para poder revertir la decisión en un solo sitio.
        private const int MaxCenterlineDeduction = 7;
        private const int MaxLocalizerDeduction    = 5;
        private const int MinimumsBustDeduction    = 5;
        private const int MaxProcSpdDeduction      = 10;
        private const int ProcSpdDeductionPerEvent = 3;

        // ─── Public API ───────────────────────────────────────────────────────────

        /// <summary>
        /// Calculates the score for a completed flight.
        /// </summary>
        /// <param name="data">
        /// Performance data collected during the flight.
        /// Must have <see cref="FlightScoreData.LandingRate"/> populated at minimum.
        /// </param>
        /// <returns>
        /// A <see cref="ScoringResult"/> containing the final score (0–100),
        /// the landing rating label, and a detailed list of deductions.
        /// </returns>
        public ScoringResult Calculate(FlightScoreData data)
        {
            var result = new ScoringResult
            {
                LandingRating = ResolveLandingRating(data)
            };

            bool hasLandingData = data.LandingDataCaptured && data.LandingRate != NoLandingData;

            int totalDeduction = 0;

            // ── Landing Rate ─────────────────────────────────────────────────────
            // Omitted entirely when no touchdown was captured: scoring it as 0 fpm would
            // hand out a free pass on the heaviest criterion (−40 pts max) and label the
            // flight "Butter".
            if (hasLandingData)
            {
                int lrDeduction = CalcLandingRateDeduction(data.LandingRate);
                if (lrDeduction > 0)
                {
                    result.Deductions.Add(new ScoringDeduction
                    {
                        Criterion = "Landing Rate",
                        Reason = $"{data.LandingRate} ft/min",
                        PointsDeducted = lrDeduction
                    });
                    totalDeduction += lrDeduction;
                }
            }

            // ── G-Force ──────────────────────────────────────────────────────────
            // Skip criterion when no g-force data is available (value == 0.0).
            if (data.LandingGForce > 0.0)
            {
                int gfDeduction = CalcGForceDeduction(data.LandingGForce);
                if (gfDeduction > 0)
                {
                    result.Deductions.Add(new ScoringDeduction
                    {
                        Criterion = "G-Force",
                        Reason = $"{data.LandingGForce:F2}g at touchdown",
                        PointsDeducted = gfDeduction
                    });
                    totalDeduction += gfDeduction;
                }
            }

            // ── Bank Angle ───────────────────────────────────────────────────────
            int bankDeduction = CalcBankDeduction(data.LandingBank);
            if (bankDeduction > 0)
            {
                result.Deductions.Add(new ScoringDeduction
                {
                    Criterion = "Bank Angle",
                    Reason = $"{Math.Abs(data.LandingBank):F1}° at touchdown",
                    PointsDeducted = bankDeduction
                });
                totalDeduction += bankDeduction;
            }

            // ── Pitch Angle ──────────────────────────────────────────────────────
            int pitchDeduction = CalcPitchDeduction(data.LandingPitch);
            if (pitchDeduction > 0)
            {
                result.Deductions.Add(new ScoringDeduction
                {
                    Criterion = "Pitch Angle",
                    Reason = $"{data.LandingPitch:F1}° at touchdown",
                    PointsDeducted = pitchDeduction
                });
                totalDeduction += pitchDeduction;
            }

            // ── Overspeed ────────────────────────────────────────────────────────
            int osDeduction = CalcOverspeedDeduction(data.OverspeedPenaltyCount);
            if (data.OverspeedCount > 0 || osDeduction > 0)
            {
                int exempt = data.OverspeedCount - data.OverspeedPenaltyCount;
                string reason = exempt > 0
                    ? $"{data.OverspeedCount} event(s), {data.OverspeedPenaltyCount} penalized (ATC exempt: {exempt})"
                    : $"{data.OverspeedCount} event(s) detected";
                result.Deductions.Add(new ScoringDeduction
                {
                    Criterion = "Overspeed",
                    Reason = reason,
                    PointsDeducted = osDeduction
                });
                totalDeduction += osDeduction;
            }

            // ── Lights Compliance ────────────────────────────────────────────────
            int lightsDeduction = CalcLightsDeduction(data.LightsViolations);
            if (lightsDeduction > 0)
            {
                result.Deductions.Add(new ScoringDeduction
                {
                    Criterion = "Lights Compliance",
                    Reason = $"{data.LightsViolations} violation(s)",
                    PointsDeducted = lightsDeduction
                });
                totalDeduction += lightsDeduction;
            }

            // ── Stabilized Approach (1000 ft gate) ──────────────────────────────
            int saDeduction = Math.Min(data.StabilizedApproachDeductions, MaxStabilizedApproachDeduction);
            if (saDeduction > 0)
            {
                result.Deductions.Add(new ScoringDeduction
                {
                    Criterion = "Stabilized Approach",
                    Reason = "unstabilized at 1000 ft AGL gate",
                    PointsDeducted = saDeduction
                });
                totalDeduction += saDeduction;
            }

            // ── QNH Compliance ───────────────────────────────────────────────────
            int qnhDeduction = CalcQnhDeduction(data.QnhMaxDeltaHpa, data.QnhViolations);
            if (qnhDeduction > 0)
            {
                result.Deductions.Add(new ScoringDeduction
                {
                    Criterion = "QNH Compliance",
                    Reason = data.QnhMaxDeltaHpa > 0
                        ? $"Δ{data.QnhMaxDeltaHpa:F0} hPa ({data.QnhViolations} check(s) outside tolerance)"
                        : $"{data.QnhViolations} violation(s)",
                    PointsDeducted = qnhDeduction
                });
                totalDeduction += qnhDeduction;
            }

            // ── Standard Pressure (QNH 1013 at transition altitude) ───────────────
            // Criterio propio, independiente del QNH de salida/llegada: cruzar la
            // altitud de transición sin poner 1013 no es el mismo error que llevar el
            // QNH equivocado en el aeropuerto, y antes se contabilizaba ambos en el
            // mismo contador (con tope compartido), enmascarando la penalización real.
            if (data.StdPressureViolation)
            {
                // `std_pressure.resta` del documento; sin documento, 5.
                int stdDeduction = ScoringParameters.Flat("std_pressure", data.StdPressureViolation, StdPressureDeduction);
                result.Deductions.Add(new ScoringDeduction
                {
                    Criterion      = "Standard Pressure",
                    Reason         = "1013 hPa not set at transition altitude",
                    PointsDeducted = stdDeduction
                });
                totalDeduction += stdDeduction;
            }

            // ── Touchdown Zone ───────────────────────────────────────────────────
            // Only scored when NavMap DB data is available (distance > 0).
            //
            // Los umbrales NO son constantes: los pone la pista (Helpers/TouchdownZonePolicy). El
            // punto de mira está a 1.000 ft del umbral y la zona de toma se marca hasta los 3.000 ft
            // —o la mitad de la pista si es más corta—, así que juzgar la toma con 1.500/2.500 ft
            // para toda pista era ciego a la longitud. Los tres tramos y los 0/3/7 puntos no cambian;
            // sin dato de longitud se degrada a la regla de siempre.
            if (data.TouchdownDistanceFt > 0)
            {
                int tdDeduction = TouchdownZonePolicy.PointsFor(
                    data.TouchdownDistanceFt, data.RunwayLengthFt);
                if (tdDeduction > 0)
                {
                    string rwySuffix = !string.IsNullOrEmpty(data.RunwayName)
                        ? $" (RWY {data.RunwayName})" : "";
                    // El motivo lleva también hasta dónde llegaba su zona de 0 puntos, para que el
                    // desglose del PIREP explique la puntuación y no solo la distancia.
                    string zoneSuffix = TouchdownZonePolicy.HasRunwayLength(data.RunwayLengthFt)
                        ? $", zone 0-{(int)TouchdownZonePolicy.ZeroBandFt(data.RunwayLengthFt)} ft"
                        : ", no runway length";
                    result.Deductions.Add(new ScoringDeduction
                    {
                        Criterion      = "Touchdown Zone",
                        Reason         = $"{data.TouchdownDistanceFt:F0} ft from threshold{rwySuffix}{zoneSuffix}",
                        PointsDeducted = tdDeduction
                    });
                    totalDeduction += tdDeduction;
                }
            }

            // ── Centreline Deviation ─────────────────────────────────────────────
            if (data.CenterlineDeviationFt > 0)
            {
                int clDeduction = CalcCenterlineDeduction(data.CenterlineDeviationFt);
                if (clDeduction > 0)
                {
                    result.Deductions.Add(new ScoringDeduction
                    {
                        Criterion      = "Centreline",
                        Reason         = $"{data.CenterlineDeviationFt:F0} ft from centreline",
                        PointsDeducted = clDeduction
                    });
                    totalDeduction += clDeduction;
                }
            }

            // ── Localizer Alignment ──────────────────────────────────────────────
            // Active only when ILS data was available (LocalizerViolations > 0 or
            // ILS was detected but not tuned). Skip entirely when no ILS was loaded.
            if (!data.IlsTunedCorrectly || data.LocalizerViolations > 0)
            {
                int locDeduction = 0;
                if (!data.IlsTunedCorrectly) locDeduction += 3;
                locDeduction += Math.Min(2, data.LocalizerViolations);
                locDeduction = Math.Min(locDeduction, MaxLocalizerDeduction);
                if (locDeduction > 0)
                {
                    string reason = !data.IlsTunedCorrectly
                        ? $"ILS not tuned + {data.LocalizerViolations} alignment deviation(s)"
                        : $"{data.LocalizerViolations} alignment deviation(s) below 500 ft";
                    result.Deductions.Add(new ScoringDeduction
                    {
                        Criterion      = "Localizer Alignment",
                        Reason         = reason,
                        PointsDeducted = locDeduction
                    });
                    totalDeduction += locDeduction;
                }
            }

            // ── Minimums Compliance ──────────────────────────────────────────────
            if (data.BelowMinimums)
            {
                // La resta la decide el documento (`minimums.resta`); sin documento, la de siempre.
                int minimaDeduction = ScoringParameters.Minimums(data.BelowMinimums, MinimumsBustDeduction);
                result.Deductions.Add(new ScoringDeduction
                {
                    Criterion      = "Minimums Compliance",
                    Reason         = "descended below DA/DH without landing",
                    PointsDeducted = minimaDeduction
                });
                totalDeduction += minimaDeduction;
            }

            // ── IVAO Offline ─────────────────────────────────────────────────────
            if (data.WasOfflineFlight)
            {
                // `ivao.resta` del documento; sin documento, 5.
                int offlineDeduction = ScoringParameters.Flat("ivao", data.WasOfflineFlight, OfflineFlightDeduction);
                result.Deductions.Add(new ScoringDeduction
                {
                    Criterion = "IVAO Presence",
                    Reason    = "not connected to IVAO at TaxiOut",
                    PointsDeducted = offlineDeduction
                });
                totalDeduction += offlineDeduction;
            }

            // ── On-Time Departure ────────────────────────────────────────────────
            // **La tolerancia y los puntos los pone el documento**, no el 10/5 de compilación: sus
            // bandas son `up_to: 10 → 0` y `up_to: null → 5`, y la magnitud son los minutos de
            // desvío. Sin documento manda el bool del cliente (`DepartedLate`), que es quien decide
            // el aviso del registro.
            int onTimeDeduction = ScoringParameters.Band(
                "on_time",
                data.DepartureDelayMinutes,
                data.DepartedLate ? LateDepartureDeduction : 0);
            if (onTimeDeduction > 0)
            {
                result.Deductions.Add(new ScoringDeduction
                {
                    Criterion      = "On-Time Departure",
                    Reason         = data.DepartureDelayMinutes > 0
                        ? $"departed {data.DepartureDelayMinutes:F0} min from schedule"
                        : "departed more than 10 min from schedule",
                    PointsDeducted = onTimeDeduction
                });
                totalDeduction += onTimeDeduction;
            }

            // ── Procedure Speed Restrictions ─────────────────────────────────────
            if (data.ProcedureSpdViolations > 0)
            {
                int fallback = Math.Min(data.ProcedureSpdViolations * ProcSpdDeductionPerEvent, MaxProcSpdDeduction);
                int procSpdDed = ScoringParameters.ProcedureSpeed(data.ProcedureSpdViolations, fallback);
                result.Deductions.Add(new ScoringDeduction
                {
                    Criterion      = "Procedure Speed",
                    Reason         = $"{data.ProcedureSpdViolations} speed restriction violation(s)",
                    PointsDeducted = procSpdDed
                });
                totalDeduction += procSpdDed;
            }

            // ── Engine Stabilization ─────────────────────────────────────────────
            if (data.EngineStabilizationViolation)
            {
                int engStabDed = ScoringParameters.EngineStab(true, 5);   // engine_stab.resta del servidor
                result.Deductions.Add(new ScoringDeduction
                {
                    Criterion      = "Engine Stabilization",
                    Reason         = "engines not stabilized (oil/N2) at runway entry",
                    PointsDeducted = engStabDed
                });
                totalDeduction += engStabDed;
            }

            result.TotalScore = Math.Max(0, 100 - totalDeduction);

            // ── Single Engine Taxi bonus ─────────────────────────────────────────
            if (data.SingleEngineTaxi)
            {
                if (data.EngineType == Models.ScoredEngineType.Piston)
                {
                    // Piston aircraft are never eligible for the bonus.
                }
                else if (data.EngineType == Models.ScoredEngineType.Turboprop)
                {
                    // Turboprops do not require reverser cool-down; bonus always granted.
                    int bonus = ScoringParameters.SingleEngineTaxi(data.SingleEngineTaxiPercent, 5);
                    result.TotalScore = Math.Min(100, result.TotalScore + bonus);
                    result.SingleEngineTaxiBonus = bonus;
                }
                else
                {
                    // Jets: lifecycle compliance required (warm-up + cool-down + stabilization).
                    bool warmupOk      = !data.EngineWarmupViolation;
                    bool cooldownOk    = !data.EngineCooldownViolation;
                    bool stabilizedOk  = !data.EngineStabilizationViolation;
                    if (warmupOk && cooldownOk && stabilizedOk)
                    {
                        int bonus = ScoringParameters.SingleEngineTaxi(data.SingleEngineTaxiPercent, 5);
                        result.TotalScore = Math.Min(100, result.TotalScore + bonus);
                    result.SingleEngineTaxiBonus = bonus;
                    }
                    else
                    {
                        var reasons = new System.Collections.Generic.List<string>();
                        if (!warmupOk)     reasons.Add("warm-up insuficiente");
                        if (!cooldownOk)   reasons.Add("cool-down insuficiente");
                        if (!stabilizedOk) reasons.Add("motores no estabilizados");
                        result.SingleEngineTaxiDeniedReason = string.Join(" + ", reasons);
                    }
                }
            }

            return result;
        }

        // ─── Criterion evaluators ─────────────────────────────────────────────────
        //
        // **Desde el 05/12/2026 estos métodos preguntan primero al servidor.** Cada uno pasa su valor de
        // compilación como respaldo: si el documento de `/api/acars/parameters` llegó y trae ese criterio,
        // se aplica el del servidor y **el rótulo que manda el servidor**; si no, el de siempre.
        //
        // El respaldo no es una segunda tabla escondida: solo actúa cuando NO hay documento válido, y si
        // el conjunto se rechazó, `ScoringParameters.Note` lo dice en el registro. Tener las dos tablas
        // vivas a la vez es lo que produjo el bug de G-Force en v0.9.74 y el de Landing Rate en 1.0.15.

        /// <summary>
        /// Evaluates the landing vertical speed.
        /// Works with the absolute value — direction is irrelevant.
        /// </summary>
        private static int CalcLandingRateDeduction(int landingRate)
            => ScoringParameters.Band("landing_rate", landingRate, LandingRateBands.Deduction(landingRate));

        /// <summary>
        /// Evaluates G-force at touchdown.
        /// Skip by leaving <see cref="FlightScoreData.LandingGForce"/> at 0.
        ///
        /// **Las bandas NO viven aquí: viven en <see cref="GForceBands"/>, y el rótulo del registro
        /// sale de la misma tabla.** Hasta v0.9.73 este método tenía su copia (`≤1,5` / `≤1,7` /
        /// `>1,7`) y `TelemetryCoordinator` tenía otra (`<1,3` / `<1,8` / `<2,5`), así que el toque de
        /// **1,72 g** del PIREP `ez9OqzRnYxbnGLR8` se pintó «Normal» y cobró los 15 puntos de la banda
        /// máxima. Ahora no pueden divergir: una tabla, y si hay documento, la del servidor.
        /// </summary>
        private static int CalcGForceDeduction(double gForce)
            => ScoringParameters.Band("g_force", gForce, GForceBands.Deduction(gForce));

        /// <summary>
        /// Evaluates absolute bank angle at touchdown.
        /// Ideal: ≤2°. Over 5° is a significant cross-wind/technique issue.
        /// </summary>
        private static int CalcBankDeduction(double bank)
        {
            double abs = Math.Abs(bank);
            int fallback = abs <= 2.0 ? 0 : (abs <= 5.0 ? 5 : MaxBankDeduction);
            return ScoringParameters.Band("bank", abs, fallback);
        }

        /// <summary>
        /// Evaluates nose pitch at touchdown. **No es monótono**: penaliza cabecear poco y demasiado, así
        /// que el servidor lo manda con `params` y aquí se delega en `AcarsParamsPolicy.PitchDeduction`.
        /// </summary>
        private static int CalcPitchDeduction(double pitch)
        {
            int fallback;
            if (pitch >= 1.0 && pitch <= 7.0) fallback = 0;
            else if (pitch < -2.0) fallback = MaxPitchDeduction;
            else if (pitch < 1.0) fallback = 5;
            else fallback = pitch > 8.0 ? 5 : 0;

            return ScoringParameters.Pitch(pitch, fallback);
        }

        /// <summary>
        /// Evaluates overspeed events recorded during the flight.
        /// </summary>
        private static int CalcOverspeedDeduction(int count)
        {
            int fallback = count == 0 ? 0 : (count == 1 ? 7 : MaxOverspeedDeduction);
            return ScoringParameters.Band("overspeed", count, fallback);
        }

        /// <summary>
        /// Evaluates lights compliance violations. Each violation costs 5 pts,
        /// capped at <see cref="MaxLightsDeduction"/>.
        /// </summary>
        private static int CalcLightsDeduction(int violations)
        {
            // **Cero infracciones no se pregunta al servidor.** La tabla `lights` del documento v1 no
            // trae banda de cero —la primera es `up_to: 1 → 5`, al contrario que `overspeed`, que sí
            // la tiene—, y el evaluador devuelve la primera banda que contiene la magnitud: con 0 eso
            // son 5 puntos. Medido en el PIREP `EqmeaAlOvVO2zmnB` (B738, SKBG→SKCC, v1.0.18):
            // «−5 pts: Lights Compliance (0 violation(s))», el día que la política del servidor se
            // encendió para toda la flota. El criterio cuenta infracciones: a cero está cumplido, y
            // eso no es una política que quepa cambiar sin cambiar el significado del criterio.
            // Pedida a VHOLAR la banda `up_to: 0` igual que la de `overspeed`.
            if (violations <= 0) return 0;

            int fallback = Math.Min(violations * 5, MaxLightsDeduction);
            return ScoringParameters.Band("lights", violations, fallback);
        }

        /// <summary>
        /// **La magnitud de `qnh` es el Δ en hPa**, no el número de comprobaciones. Las bandas del
        /// documento son «dentro de 2 hPa → 0» y «fuera → 5», así que pasarle el contador (como hacía
        /// la 1.0.16–1.0.18) metía 1 y 2 infracciones en la banda de cero y **las perdonaba**: un
        /// QNH equivocado no costaba nada. Sin documento manda el respaldo de compilación: 5 puntos si
        /// hay alguna comprobación fallida, **con tope 5** —la política de la aerolínea desde el
        /// 07/12/2026: un altímetro mal puesto en salida y llegada sigue siendo un solo problema—.
        /// </summary>
        private static int CalcQnhDeduction(double maxDeltaHpa, int violations)
        {
            int fallback = violations == 0 ? 0 : Math.Min(violations * 5, MaxQnhDeduction);
            return ScoringParameters.Band("qnh", maxDeltaHpa, fallback);
        }

        private static int CalcCenterlineDeduction(double deviationFt)
        {
            int fallback = deviationFt <= 10 ? 0 : (deviationFt <= 30 ? 3 : MaxCenterlineDeduction);
            return ScoringParameters.Centreline(deviationFt, fallback);
        }

        // ─── Rating label ─────────────────────────────────────────────────────────

        /// <summary>Returns a human-readable landing quality label based on vertical speed.</summary>
        private static string GetLandingRating(int landingRate)
            => ScoringParameters.Label("landing_rate", landingRate, LandingRateBands.Label(landingRate));

        /// <summary>
        /// Resolves the rating label, or "Unknown" when the flight has no captured
        /// touchdown. Keeps "Unknown" from ever being reported as a real landing quality.
        /// </summary>
        private static string ResolveLandingRating(FlightScoreData data)
        {
            if (!data.LandingDataCaptured || data.LandingRate == NoLandingData)
                return "Unknown";
            return GetLandingRating(data.LandingRate);
        }
    }
}
