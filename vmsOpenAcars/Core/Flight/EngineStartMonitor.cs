using System;
using System.Collections.Generic;

using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Core.Flight
{
    /// <summary>Result of a pre-takeoff engine idle-time check.</summary>
    public sealed class EngineReadinessResult
    {
        /// <summary>True when all engines meet the minimum idle-time requirement.</summary>
        public bool Ready { get; }
        /// <summary>Human-readable reason for failure; null when <see cref="Ready"/> is true.</summary>
        public string Reason { get; }

        private EngineReadinessResult(bool ready, string reason) { Ready = ready; Reason = reason; }

        /// <summary>Returns a passing result.</summary>
        public static EngineReadinessResult Ok() => new EngineReadinessResult(true, null);
        /// <summary>Returns a failing result with a descriptive reason.</summary>
        public static EngineReadinessResult NotReady(string reason) => new EngineReadinessResult(false, reason);
    }

    /// <summary>
    /// Estado de estabilización de **un** motor: qué se midió, qué criterio se pudo evaluar y cuál
    /// falló. Se publica para que la línea de la entrada en pista pueda decir *por qué* un motor no
    /// está estabilizado.
    ///
    /// **El caso que lo obliga es el PIREP `Lqp1y7MRjlnnEWZb`** (TFDi MD-11F, EIDW→BGSF,
    /// 01/12/2026). El log dejó `Motor: ENG1 idle 1174s [sin estabilizar]  ENG2 idle 1099s [sin
    /// estabilizar]` y el PIREP cobró −5 pts, **sin un solo número**: ni el N2, ni la presión, ni la
    /// temperatura de aceite. Una sanción así no se puede ni discutir ni verificar, y ese vuelo la
    /// cobró por un offset que no era el N2 (ver `FsuipcService`, offsets `0x2008`/`0x2108`).
    /// </summary>
    public struct EngineStabilizationState
    {
        /// <summary>El motor está en marcha (N1/RPM por encima del umbral de la categoría).</summary>
        public bool Running;
        /// <summary>El addon publicó N2 para **este** motor, así que el criterio se evalúa.</summary>
        public bool N2DataSeen;
        /// <summary>El addon publicó aceite (temperatura o presión) para **este** motor.</summary>
        public bool OilDataSeen;
        /// <summary>N2 en porcentaje, tal cual lo publica el simulador.</summary>
        public double N2Pct;
        /// <summary>Presión de aceite en PSI.</summary>
        public double OilPressPsi;
        /// <summary>Temperatura de aceite en °C.</summary>
        public double OilTempDeg;
        /// <summary>N2 en rango verde (o sin dato que lo desmienta).</summary>
        public bool N2Ok;
        /// <summary>Presión de aceite en rango verde (o sin dato).</summary>
        public bool PressureOk;
        /// <summary>Temperatura de aceite en rango verde (o sin dato).</summary>
        public bool TemperatureOk;

        /// <summary>Motor en marcha y los tres criterios en verde.</summary>
        public bool Stabilized => Running && N2Ok && PressureOk && TemperatureOk;
    }

    /// <summary>
    /// Snapshot of engine lifecycle state for UI display.
    /// Populated by <see cref="FlightManager.GetEngineLifecycleSnapshot"/>.
    /// </summary>
    public struct EngineLifecycleSnapshot
    {
        /// <summary>Engine 1 is currently running.</summary>
        public bool Eng1Running;
        /// <summary>Engine 2 is currently running.</summary>
        public bool Eng2Running;
        /// <summary>Engine 1 meets N2, oil-pressure and oil-temperature stabilisation criteria.</summary>
        public bool Eng1Stabilized;
        /// <summary>Engine 2 meets N2, oil-pressure and oil-temperature stabilisation criteria.</summary>
        public bool Eng2Stabilized;
        /// <summary>Time since engine 1 started (during active monitoring); zero if engine started before monitoring.</summary>
        public TimeSpan Eng1IdleTime;
        /// <summary>Time since engine 2 started (during active monitoring); zero if engine started before monitoring.</summary>
        public TimeSpan Eng2IdleTime;
        /// <summary>Oil temperature °C for engine 1 (raw FSUIPC offset 0x2050).</summary>
        public float OilTemp1;
        /// <summary>Oil temperature °C for engine 2 (raw FSUIPC offset 0x2150).</summary>
        public float OilTemp2;
        /// <summary>Oil pressure PSI for engine 1 (raw FSUIPC offset 0x2058).</summary>
        public float OilPress1;
        /// <summary>Oil pressure PSI for engine 2 (raw FSUIPC offset 0x2158).</summary>
        public float OilPress2;
        /// <summary>Outside air temperature °C (FSUIPC offset 0x0E8C).</summary>
        public double OatCelsius;
        /// <summary>Required idle seconds before takeoff at current OAT (120 s warm / 300 s cold).</summary>
        public int RequiredIdleSeconds;
        /// <summary>True if thrust reversers were deployed above threshold since last touchdown.</summary>
        public bool ReversersUsed;
        /// <summary>Peak reverser deployment on engine 1 since last touchdown (%).</summary>
        public double MaxEng1RevPct;
        /// <summary>Peak reverser deployment on engine 2 since last touchdown (%).</summary>
        public double MaxEng2RevPct;
        /// <summary>Seconds elapsed since touchdown; 0 if not yet landed.</summary>
        public int CooldownSecondsElapsed;
        /// <summary>Required cool-down seconds when reversers were used; 0 when not required.</summary>
        public int CooldownSecondsRequired;
        /// <summary>True when the reverser FSUIPC offset has returned non-zero data (addon support confirmed).</summary>
        public bool ReverserDataAvailable;
    }

    /// <summary>
    /// Monitors per-engine start timing and idle stabilisation.
    /// Detects late engine starts (engines started during taxi-out without enough idle
    /// warm-up before takeoff power) and evaluates N2 / oil-condition criteria.
    /// </summary>
    public sealed class EngineStartMonitor
    {
        // ── Stabilisation thresholds ─────────────────────────────────────────
        /// <summary>Minimum N2 % considered stable idle (skip check when N2 data unavailable).</summary>
        private const double N2_IDLE_MIN_PCT     = 58.0;
        /// <summary>Minimum oil pressure (PSI) for green-range indication.</summary>
        private const double OIL_PRESS_GREEN_PSI = 15.0;
        /// <summary>Minimum oil temperature (°C) for green-range indication.</summary>
        private const double OIL_TEMP_GREEN_DEG  = 40.0;

        // ── Idle-time requirements ───────────────────────────────────────────
        /// <summary>Required idle seconds before TOGA when OAT ≥ <see cref="COLD_OAT_THRESHOLD"/>.</summary>
        public const int WARM_IDLE_SECONDS     = 120;
        /// <summary>Required idle seconds before TOGA when OAT &lt; <see cref="COLD_OAT_THRESHOLD"/>.</summary>
        public const int COLD_IDLE_SECONDS     = 300;
        /// <summary>OAT (°C) below which cold-soak idle requirements apply.</summary>
        public const double COLD_OAT_THRESHOLD = 5.0;

        // ── Per-engine state ─────────────────────────────────────────────────
        private DateTime? _eng1StartedAt;
        private DateTime? _eng2StartedAt;
        private bool _eng1PrevRunning;
        private bool _eng2PrevRunning;
        // Guards against recording a false start on the first cycle after Reset().
        private bool _needsInit = true;

        // Las guardas de «hay dato» son **por motor**, no globales. Con una sola bandera para los
        // dos, un addon que publica N2 (o aceite) para un motor y no para el otro dejaba al segundo
        // sancionado para siempre: la bandera se enganchaba con el bueno y el criterio se evaluaba
        // contra el 0 del que no publica. Es media trampa del caso `Lqp1y7MRjlnnEWZb`; la otra
        // mitad era el offset (ver `FsuipcService`).
        private bool _eng1N2Seen, _eng2N2Seen;
        private bool _eng1OilSeen, _eng2OilSeen;

        // ── UI snapshot properties ───────────────────────────────────────────
        /// <summary>Estado completo del motor 1: valores medidos y veredicto por criterio.</summary>
        public EngineStabilizationState Eng1State { get; private set; }
        /// <summary>Estado completo del motor 2: valores medidos y veredicto por criterio.</summary>
        public EngineStabilizationState Eng2State { get; private set; }

        /// <summary>True when engine 1 meets N2, oil-pressure and oil-temperature criteria.</summary>
        public bool Eng1Stabilized => Eng1State.Stabilized;
        /// <summary>True when engine 2 meets N2, oil-pressure and oil-temperature criteria.</summary>
        public bool Eng2Stabilized => Eng2State.Stabilized;

        /// <summary>
        /// Elapsed time since engine 1 started during monitoring.
        /// Zero when engine was already running at monitoring start.
        /// </summary>
        public TimeSpan Eng1IdleTime =>
            _eng1StartedAt.HasValue ? DateTime.UtcNow - _eng1StartedAt.Value : TimeSpan.Zero;

        /// <summary>
        /// Elapsed time since engine 2 started during monitoring.
        /// Zero when engine was already running at monitoring start.
        /// </summary>
        public TimeSpan Eng2IdleTime =>
            _eng2StartedAt.HasValue ? DateTime.UtcNow - _eng2StartedAt.Value : TimeSpan.Zero;

        // ── Public API ───────────────────────────────────────────────────────

        /// <summary>
        /// Updates monitor state each telemetry cycle.
        /// Detects engine-start transitions and evaluates stabilisation criteria.
        /// </summary>
        /// <param name="eng1Running">Whether engine 1 is currently running.</param>
        /// <param name="eng2Running">Whether engine 2 is currently running.</param>
        /// <param name="n2_1Pct">N2 high-pressure spool % for engine 1 (0 if not available).</param>
        /// <param name="n2_2Pct">N2 high-pressure spool % for engine 2 (0 if not available).</param>
        /// <param name="oilPress1Psi">Oil pressure PSI for engine 1.</param>
        /// <param name="oilPress2Psi">Oil pressure PSI for engine 2.</param>
        /// <param name="oilTemp1Deg">Oil temperature °C for engine 1.</param>
        /// <param name="oilTemp2Deg">Oil temperature °C for engine 2.</param>
        public void Update(bool eng1Running, bool eng2Running,
                           double n2_1Pct, double n2_2Pct,
                           double oilPress1Psi, double oilPress2Psi,
                           double oilTemp1Deg, double oilTemp2Deg)
        {
            // On the first cycle after Reset(), seed _prevRunning from current state
            // to avoid recording a false start for engines that were already running.
            if (_needsInit)
            {
                _eng1PrevRunning = eng1Running;
                _eng2PrevRunning = eng2Running;
                _needsInit = false;
            }

            // Track N2 data availability, per engine (skip N2 criterion when addon doesn't write it)
            if (eng1Running && n2_1Pct > 1.0) _eng1N2Seen = true;
            if (eng2Running && n2_2Pct > 1.0) _eng2N2Seen = true;

            // Track oil data availability, per engine (skip oil criteria when addon doesn't write FSUIPC offsets)
            if (eng1Running && (oilTemp1Deg > 5.0 || oilPress1Psi > 1.0)) _eng1OilSeen = true;
            if (eng2Running && (oilTemp2Deg > 5.0 || oilPress2Psi > 1.0)) _eng2OilSeen = true;

            // Engine 1 start/stop transition
            if (eng1Running && !_eng1PrevRunning)
                _eng1StartedAt = DateTime.UtcNow;
            else if (!eng1Running)
                _eng1StartedAt = null;

            // Engine 2 start/stop transition
            if (eng2Running && !_eng2PrevRunning)
                _eng2StartedAt = DateTime.UtcNow;
            else if (!eng2Running)
                _eng2StartedAt = null;

            _eng1PrevRunning = eng1Running;
            _eng2PrevRunning = eng2Running;

            Eng1State = Evaluate(eng1Running, n2_1Pct, oilPress1Psi, oilTemp1Deg, _eng1N2Seen, _eng1OilSeen);
            Eng2State = Evaluate(eng2Running, n2_2Pct, oilPress2Psi, oilTemp2Deg, _eng2N2Seen, _eng2OilSeen);
        }

        /// <summary>
        /// Checks that every engine that started during monitoring has accumulated
        /// enough idle time before takeoff power is applied.
        /// Engines that were already running at monitoring start are not checked.
        /// </summary>
        /// <returns>
        /// <see cref="EngineReadinessResult.Ok"/> when all checks pass, or a
        /// <see cref="EngineReadinessResult.NotReady"/> describing the shortfall.
        /// </returns>
        public EngineReadinessResult CheckPreTakeoff(double oatCelsius, bool eng1Running, bool eng2Running)
        {
            int requiredSec = oatCelsius < COLD_OAT_THRESHOLD ? COLD_IDLE_SECONDS : WARM_IDLE_SECONDS;

            var r = EvalEngine(1, _eng1StartedAt, eng1Running, requiredSec, oatCelsius);
            if (r != null) return r;
            r = EvalEngine(2, _eng2StartedAt, eng2Running, requiredSec, oatCelsius);
            return r ?? EngineReadinessResult.Ok();
        }

        /// <summary>Resets all state for a new flight.</summary>
        public void Reset()
        {
            _eng1StartedAt   = _eng2StartedAt   = null;
            _eng1PrevRunning = _eng2PrevRunning = false;
            Eng1State        = default(EngineStabilizationState);
            Eng2State        = default(EngineStabilizationState);
            _eng1N2Seen = _eng2N2Seen = false;
            _eng1OilSeen = _eng2OilSeen = false;
            _needsInit   = true;
        }

        // ── Traza del criterio ───────────────────────────────────────────────
        //
        // Estas tres funciones son la mitad del arreglo: el criterio se cobraba sin publicar ni un
        // número. Son `internal` para poder fijarlas con tests (`InternalsVisibleTo`), y escriben
        // `s/d` —sin dato— cuando el addon no publica el campo, porque entonces ese criterio **no**
        // se evalúa: callarlo sería volver a lo de antes.

        /// <summary>
        /// Traza completa con las cifras que deciden: `N2 59% · OIL 62°C/45PSI`. Si un criterio falla,
        /// lleva su umbral al lado (`N2 57% &lt; 58%`), y si no hay dato, `s/d`.
        /// </summary>
        internal static string DescribeState(EngineStabilizationState s)
        {
            string n2 = !s.N2DataSeen
                ? "N2 s/d"
                : s.N2Ok ? $"N2 {s.N2Pct:F0}%"
                         : $"N2 {s.N2Pct:F0}% < {ScoringParameters.N2MinPct(N2_IDLE_MIN_PCT):F0}%";

            string oil;
            if (!s.OilDataSeen)
            {
                oil = "OIL s/d";
            }
            else
            {
                string temp  = s.TemperatureOk ? $"{s.OilTempDeg:F0}°C"
                                               : $"{s.OilTempDeg:F0}°C < {(ScoringParameters.OilMinC() ?? OIL_TEMP_GREEN_DEG):F0}°C";
                string press = s.PressureOk ? $"{s.OilPressPsi:F0}PSI"
                                            : $"{s.OilPressPsi:F0}PSI < {OIL_PRESS_GREEN_PSI:F0}PSI";
                oil = $"OIL {temp}/{press}";
            }
            return n2 + " · " + oil;
        }

        /// <summary>
        /// Motivo del fallo, o `null` si el motor no corre o está estabilizado. Es lo que va en la
        /// línea de la penalización: `(ENG2 N2 0% &lt; 58%)`.
        /// </summary>
        internal static string DescribeFailure(EngineStabilizationState s)
        {
            if (!s.Running || s.Stabilized) return null;

            var parts = new List<string>();
            if (s.N2DataSeen && !s.N2Ok)
                parts.Add($"N2 {s.N2Pct:F0}% < {ScoringParameters.N2MinPct(N2_IDLE_MIN_PCT):F0}%");
            if (s.OilDataSeen && !s.TemperatureOk)
                parts.Add($"aceite {s.OilTempDeg:F0}°C < {(ScoringParameters.OilMinC() ?? OIL_TEMP_GREEN_DEG):F0}°C");
            if (s.OilDataSeen && !s.PressureOk)
                parts.Add($"presión {s.OilPressPsi:F0}PSI < {OIL_PRESS_GREEN_PSI:F0}PSI");

            return parts.Count == 0 ? null : string.Join(" · ", parts);
        }

        /// <summary>
        /// Texto del corchete de la línea `Motor:`: `STAB ✓ N2 59% · OIL 62°C/45PSI` cuando está
        /// estable, el fallo cuando no (`N2 0% &lt; 58%`), y `—` cuando el motor no corre.
        /// </summary>
        internal static string DescribeEngine(EngineStabilizationState s)
        {
            if (!s.Running) return "—";
            string failure = DescribeFailure(s);
            return failure ?? "STAB ✓ " + DescribeState(s);
        }

        // ── Private helpers ──────────────────────────────────────────────────

        /// <summary>
        /// Veredicto de un motor. Cada criterio se **omite** cuando no hay dato para ese motor: la
        /// guarda es suya y no se contagia del otro.
        /// </summary>
        private static EngineStabilizationState Evaluate(
            bool running, double n2Pct, double oilPressPsi, double oilTempDeg,
            bool n2Seen, bool oilSeen)
        {
            return new EngineStabilizationState
            {
                Running       = running,
                N2DataSeen    = n2Seen,
                OilDataSeen   = oilSeen,
                N2Pct         = n2Pct,
                OilPressPsi   = oilPressPsi,
                OilTempDeg    = oilTempDeg,
                N2Ok          = !n2Seen  || n2Pct       >= ScoringParameters.N2MinPct(N2_IDLE_MIN_PCT),
                PressureOk    = !oilSeen || oilPressPsi  >= OIL_PRESS_GREEN_PSI,
                TemperatureOk = !oilSeen || oilTempDeg   >= (ScoringParameters.OilMinC() ?? OIL_TEMP_GREEN_DEG),
            };
        }

        private static EngineReadinessResult EvalEngine(
            int engineNum, DateTime? startedAt, bool running, int requiredSec, double oatCelsius)
        {
            if (!running || !startedAt.HasValue) return null;

            int elapsed = (int)(DateTime.UtcNow - startedAt.Value).TotalSeconds;
            if (elapsed >= requiredSec) return null;

            return EngineReadinessResult.NotReady(
                $"ENG{engineNum} {elapsed}s idle < {requiredSec}s required (OAT {oatCelsius:F0}°C)");
        }
    }
}
