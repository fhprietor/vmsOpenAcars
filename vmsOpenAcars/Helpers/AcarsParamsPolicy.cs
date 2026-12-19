using System;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// **Los diez criterios que llegan con `params`**, evaluados desde el documento del servidor.
    ///
    /// Los siete de bandas los resuelve `AcarsCriterion.DeductionFor`; estos no caben en una escalera
    /// (`pitch` es no monótono, `centreline` tiene tramos con nombre, `stabilized` son siete umbrales
    /// sueltos) y hasta ahora vivían como constantes en `ScoringService` y `ApproachValidator`.
    ///
    /// **Todos son puros**: reciben el criterio y el dato del vuelo, y devuelven puntos o un valor. Así se
    /// pueden probar contra el documento real sin arrancar la aplicación, y el mismo código sirve para el
    /// valor de compilación y para el que llega del servidor.
    /// </summary>
    internal static class AcarsParamsPolicy
    {
        /// <summary>Criterio del documento, o `null` si no hay parámetros del servidor.</summary>
        private static AcarsCriterion C(AcarsParameters parameters, string id)
        {
            AcarsCriterion criterion;
            return parameters != null && parameters.Criteria.TryGetValue(id, out criterion) ? criterion : null;
        }

        // ── pitch ────────────────────────────────────────────────────────────────────────────────
        /// <summary>
        /// Cuatro tramos, y **no** una escalera: penaliza cabecear poco y demasiado. Regla acordada con el
        /// servidor el 05/12/2026: `< low_max_deg` → low · `< smooth_min_deg` → mid ·
        /// `<= smooth_max_deg` → 0 · resto → high.
        /// </summary>
        internal static double PitchDeduction(AcarsCriterion c, double pitchDeg)
        {
            if (c?.Params == null) return double.NaN;

            double lowMax = c.ParamDouble("low_max_deg") ?? -2;
            double smoothMin = c.ParamDouble("smooth_min_deg") ?? 1;
            double smoothMax = c.ParamDouble("smooth_max_deg") ?? 7;

            if (pitchDeg < lowMax) return c.ParamDouble("low_deduction") ?? 10;
            if (pitchDeg < smoothMin) return c.ParamDouble("mid_deduction") ?? 5;
            if (pitchDeg <= smoothMax) return 0;
            return c.ParamDouble("high_deduction") ?? 5;
        }

        // ── centreline ────────────────────────────────────────────────────────────────────────────
        /// <summary>
        /// Tres tramos con nombre. `bajo`/`medio`/`alto` describen la desviación y los `puntos_*` la
        /// penalización; `alta_ft` es la cota del tramo alto (más allá, los mismos puntos que alto).
        /// </summary>
        internal static double CentrelineDeduction(AcarsCriterion c, double crossTrackFt)
        {
            if (c?.Params == null) return double.NaN;

            double low = c.ParamDouble("bajo_ft") ?? 10;
            double mid = c.ParamDouble("medio_ft") ?? 30;

            if (crossTrackFt <= low) return c.ParamDouble("puntos_bajo") ?? 0;
            if (crossTrackFt <= mid) return c.ParamDouble("puntos_medio") ?? 3;
            return c.ParamDouble("puntos_alto") ?? 7;
        }

        // ── tdz ───────────────────────────────────────────────────────────────────────────────────
        /// <summary>
        /// Zona de toque, proporcional a la pista. Devuelve los puntos: 0 si cae en la zona ideal, la
        /// mitad si cae en la mitad de pista, el máximo si se pasa.
        /// </summary>
        internal static double TouchdownZoneDeduction(AcarsCriterion c, double distanceFromThresholdFt, double runwayLengthFt)
        {
            if (c?.Params == null) return double.NaN;

            double minFt = c.ParamDouble("min_ft") ?? 1500;
            double pct = c.ParamDouble("pct_de_pista") ?? 15;
            double ceiling = c.ParamDouble("techo_ft") ?? 3000;
            double halfPct = c.ParamDouble("pct_mitad_pista") ?? 50;

            // Sin longitud de pista el cliente usa 1.500 / 2.500: aquí el documento manda.
            bool hasRunway = runwayLengthFt > 0;
            double idealZone = Math.Min(ceiling, Math.Max(minFt, hasRunway ? runwayLengthFt * pct / 100.0 : minFt));
            if (distanceFromThresholdFt <= idealZone) return 0;

            double midZone = hasRunway ? runwayLengthFt * halfPct / 100.0 : minFt + 1000;
            midZone = Math.Min(ceiling, midZone);
            return distanceFromThresholdFt <= midZone ? c.Max / 2 : c.Max;
        }

        // ── localizer ────────────────────────────────────────────────────────────────────────────
        /// <summary>Puntos por desviación por encima del umbral, con tope. Devuelve 1 por excursión válida.</summary>
        internal static double LocalizerDeduction(AcarsCriterion c, int excursions)
        {
            if (c?.Params == null) return double.NaN;
            double cap = c.ParamDouble("cap") ?? 2;
            return Math.Min(cap, Math.Max(0, excursions));
        }

        // ── minimums ─────────────────────────────────────────────────────────────────────────────
        internal static double MinimumsDeduction(AcarsCriterion c, bool belowMinimums)
        {
            if (c?.Params == null) return double.NaN;
            return belowMinimums ? (c.ParamDouble("resta") ?? 5) : 0;
        }

        internal static double MinimumsToleranceFt(AcarsCriterion c) => c?.ParamDouble("tolerancia_ft") ?? 15;

        // ── procedure_speed ──────────────────────────────────────────────────────────────────────
        internal static double ProcedureSpeedDeduction(AcarsCriterion c, int violations)
        {
            if (c?.Params == null) return double.NaN;
            double per = c.ParamDouble("puntos_por_violacion") ?? 3;
            double cap = c.ParamDouble("cap") ?? 10;
            return Math.Min(cap, Math.Max(0, violations) * per);
        }

        // ── engine_stab ──────────────────────────────────────────────────────────────────────────
        /// <summary>
        /// Motor no establecido al entrar en pista. La compuerta efectiva es **N2**, porque la temperatura
        /// de aceite no llega en varios aviones (el 777F del PMDG publica `OIL s/d`): sin dato de aceite,
        /// el campo no se evalúa y decide el N2.
        /// </summary>
        internal static double EngineStabDeduction(AcarsCriterion c, bool anyEngineNotStable)
        {
            if (c?.Params == null) return double.NaN;
            return anyEngineNotStable ? (c.ParamDouble("resta") ?? 5) : 0;
        }

        internal static double EngineStabN2MinPct(AcarsCriterion c) => c?.ParamDouble("n2_min_pct") ?? 58;

        /// <summary>`null` si el avión no publica temperatura de aceite: no se evalúa.</summary>
        internal static double? EngineStabOilMinC(AcarsCriterion c) => c?.ParamDouble("oil_min_c");

        // ── los de una sola cifra ────────────────────────────────────────────────────────────────
        /// <summary>`std_pressure` e `ivao`: una resta fija si se incumple.</summary>
        internal static double FlatDeduction(AcarsCriterion c, bool violated)
        {
            if (c?.Params == null) return double.NaN;
            return violated ? (c.ParamDouble("resta") ?? 5) : 0;
        }

        // ── stabilized ───────────────────────────────────────────────────────────────────────────
        /// <summary>
        /// Los siete umbrales de la aproximación estabilizada. No hay evaluación conjunta aquí: son
        /// parámetros que `ApproachValidator` consulta uno a uno, porque la decisión depende de datos que
        /// solo él tiene (Vref del plan, peso, configuración).
        /// </summary>
        internal sealed class Stabilized
        {
            internal double GateAglJetFt = 1000;
            internal double GateAglLightFt = 500;
            internal double SpeedBelowVrefKt = 5;
            internal double SpeedAboveVrefKt = 15;
            internal double SinkMaxFpm = 1000;
            internal double SinkMinFpm = 100;
            internal double BankMaxDeg = 7;
            internal bool GearRequired = true;
            internal double FlapsMinPct = 50;
            internal double PitchMinDeg = -2;
            internal double PitchMaxDeg = 8;

            // Modo circular (phpVMS, revisión 2026-12-19.1). Son cinco campos nuevos y aditivos:
            // si el servidor aún no los publica, rigen estos valores de compilación. El ángulo de
            // detección y el de banqueo son **distintos** a propósito, y ninguno es el `BankMaxDeg`
            // de la recta (7°).
            internal double GateAglCirclingFt = CirclingApproachGate.DefaultGateAglFt;
            internal double CirclingAxisDeg = CirclingApproachGate.DefaultAxisDeg;
            internal double CirclingBankMaxDeg = CirclingApproachGate.DefaultBankMaxDeg;
            internal double CirclingDetectAglFt = CirclingApproachGate.DefaultDetectAglFt;
            internal double CirclingDetectDwellS = CirclingApproachGate.DefaultDwellSec;
        }

        internal static Stabilized StabilizedFrom(AcarsCriterion c)
        {
            var s = new Stabilized();
            if (c?.Params == null) return s;

            s.GateAglJetFt = c.ParamDouble("gate_agl_jet_ft") ?? s.GateAglJetFt;
            s.GateAglLightFt = c.ParamDouble("gate_agl_light_ft") ?? s.GateAglLightFt;
            s.SpeedBelowVrefKt = c.ParamDouble("speed_below_vref_kt") ?? s.SpeedBelowVrefKt;
            s.SpeedAboveVrefKt = c.ParamDouble("speed_above_vref_kt") ?? s.SpeedAboveVrefKt;
            s.SinkMaxFpm = c.ParamDouble("sink_max_fpm") ?? s.SinkMaxFpm;
            s.SinkMinFpm = c.ParamDouble("sink_min_fpm") ?? s.SinkMinFpm;
            s.BankMaxDeg = c.ParamDouble("bank_max_deg") ?? s.BankMaxDeg;
            s.GearRequired = c.ParamBool("gear_required") ?? s.GearRequired;
            s.FlapsMinPct = c.ParamDouble("flaps_min_pct") ?? s.FlapsMinPct;
            s.PitchMinDeg = c.ParamDouble("pitch_min_deg") ?? s.PitchMinDeg;
            s.PitchMaxDeg = c.ParamDouble("pitch_max_deg") ?? s.PitchMaxDeg;

            s.GateAglCirclingFt = c.ParamDouble("gate_agl_circling_ft") ?? s.GateAglCirclingFt;
            s.CirclingAxisDeg = c.ParamDouble("circling_axis_deg") ?? s.CirclingAxisDeg;
            s.CirclingBankMaxDeg = c.ParamDouble("circling_bank_max_deg") ?? s.CirclingBankMaxDeg;
            s.CirclingDetectAglFt = c.ParamDouble("circling_detect_agl_ft") ?? s.CirclingDetectAglFt;
            s.CirclingDetectDwellS = c.ParamDouble("circling_detect_dwell_s") ?? s.CirclingDetectDwellS;

            // El servidor valida los rangos al guardar, pero el cliente no obedece a ciegas: un
            // valor absurdo (0 o negativo en una compuerta, un ángulo fuera de 0–90) degrada al de
            // compilación en vez de dejar el criterio sin sentido. Un 0 en la compuerta la haría
            // inalcanzable; un ángulo de 0 marcaría como circular cualquier alineación.
            if (s.GateAglCirclingFt <= 0) s.GateAglCirclingFt = CirclingApproachGate.DefaultGateAglFt;
            if (s.CirclingAxisDeg <= 0 || s.CirclingAxisDeg > 90) s.CirclingAxisDeg = CirclingApproachGate.DefaultAxisDeg;
            if (s.CirclingBankMaxDeg < 0 || s.CirclingBankMaxDeg > 90) s.CirclingBankMaxDeg = CirclingApproachGate.DefaultBankMaxDeg;
            if (s.CirclingDetectAglFt <= 0) s.CirclingDetectAglFt = CirclingApproachGate.DefaultDetectAglFt;
            if (s.CirclingDetectDwellS <= 0) s.CirclingDetectDwellS = CirclingApproachGate.DefaultDwellSec;
            return s;
        }

        // ── bonus ────────────────────────────────────────────────────────────────────────────────
        /// <summary>Bonus de rodaje con un motor, si se alcanza el umbral de porcentaje del tiempo.</summary>
        internal static double SingleEngineTaxiBonus(AcarsParameters parameters, double percentOfTime)
        {
            if (parameters == null) return double.NaN;
            if (!parameters.SingleEngineThresholdPct.HasValue) return double.NaN;
            return percentOfTime >= parameters.SingleEngineThresholdPct.Value
                ? parameters.SingleEngineBonusPoints
                : 0;
        }
    }
}
