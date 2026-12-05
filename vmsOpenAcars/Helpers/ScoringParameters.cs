using System;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// **El punto único por el que el scoring pregunta sus números al servidor.**
    ///
    /// Existe para que ningún evaluador tenga que saber si hay documento o no: cada método recibe el
    /// **valor de compilación** como respaldo y devuelve el del servidor cuando lo hay. Así la regla de
    /// «sin copia silenciosa» se cumple en un solo sitio: si `Active` está puesto y el criterio llegó, se
    /// aplica el del servidor; si no, el de siempre, y la diferencia se anota al cargar el documento.
    ///
    /// Hasta la 1.0.15 los criterios vivían en constantes de `ScoringService` y en dos helpers
    /// (`LandingRateBands`, `GForceBands`). Con esto, un cambio de política en el panel se aplica sin
    /// recompilar y sin que el cliente tenga su propia copia de la tabla.
    ///
    /// `Active` se pone al arrancar y antes de prefilar (`AcarsParametersService`). En vuelo **no** se
    /// cambia: una nota no puede evaluarse con dos políticas distintas.
    /// </summary>
    internal static class ScoringParameters
    {
        /// <summary>El documento vigente, o `null` si no se pudo obtener o se rechazó.</summary>
        internal static AcarsParameters Active;

        /// <summary>Motivo de la última decisión, para el registro. `null` si todo fue normal.</summary>
        internal static string Note;

        internal static bool HasDocument => Active != null && Active.IsUsable;

        internal static void Set(AcarsParameters parameters, string note)
        {
            Active = parameters;
            Note = note;
        }

        internal static void Clear()
        {
            Active = null;
            Note = null;
        }

        private static AcarsCriterion Criterion(string id)
        {
            if (!HasDocument) return null;
            AcarsCriterion criterion;
            return Active.Criteria.TryGetValue(id, out criterion) ? criterion : null;
        }

        /// <summary>
        /// Puntos de un criterio **de bandas** para una magnitud. Si no hay documento o el criterio no está,
        /// devuelve `fallback` —el valor de compilación—.
        /// </summary>
        internal static int Band(string id, double magnitude, int fallback)
        {
            AcarsCriterion criterion = Criterion(id);
            if (criterion == null || !criterion.IsBandBased) return fallback;

            string label;
            return (int)Math.Round(criterion.DeductionFor(magnitude, out label));
        }

        /// <summary>El rótulo del servidor para esa magnitud; el de compilación si no hay documento.</summary>
        internal static string Label(string id, double magnitude, string fallback)
        {
            AcarsCriterion criterion = Criterion(id);
            if (criterion == null || !criterion.IsBandBased) return fallback;

            string label;
            criterion.DeductionFor(magnitude, out label);
            return string.IsNullOrEmpty(label) ? fallback : label;
        }

        /// <summary>`pitch`: cuatro tramos, no una escalera.</summary>
        internal static int Pitch(double pitchDeg, int fallback)
        {
            double value = AcarsParamsPolicy.PitchDeduction(Criterion("pitch"), pitchDeg);
            return double.IsNaN(value) ? fallback : (int)Math.Round(value);
        }

        /// <summary>`centreline`: tres tramos con nombre.</summary>
        internal static int Centreline(double crossTrackFt, int fallback)
        {
            double value = AcarsParamsPolicy.CentrelineDeduction(Criterion("centreline"), crossTrackFt);
            return double.IsNaN(value) ? fallback : (int)Math.Round(value);
        }

        /// <summary>`tdz`: proporcional a la pista.</summary>
        internal static int TouchdownZone(double distanceFt, double runwayFt, int fallback)
        {
            double value = AcarsParamsPolicy.TouchdownZoneDeduction(Criterion("tdz"), distanceFt, runwayFt);
            return double.IsNaN(value) ? fallback : (int)Math.Round(value);
        }

        /// <summary>`localizer`: con tope.</summary>
        internal static int Localizer(int excursions, int fallback)
        {
            double value = AcarsParamsPolicy.LocalizerDeduction(Criterion("localizer"), excursions);
            return double.IsNaN(value) ? fallback : (int)Math.Round(value);
        }

        // ─── localizer: los tres umbrales que no son puntos ───────────────────────────────────────

        /// <summary>`localizer.grados_umbral`: desviacion de rumbo que cuenta como apartamiento.</summary>
        internal static double LocalizerThresholdDeg(double fallback)
        {
            AcarsCriterion c = Criterion("localizer");
            return c?.ParamDouble("grados_umbral") ?? fallback;
        }

        /// <summary>`localizer.cap`: numero maximo de apartamientos que descuentan.</summary>
        internal static int LocalizerCap(int fallback)
        {
            AcarsCriterion c = Criterion("localizer");
            double? value = c?.ParamDouble("cap");
            return value.HasValue ? (int)Math.Round(value.Value) : fallback;
        }

        /// <summary>`localizer.ils_tolerancia_mhz`: margen para dar el NAV1 por sintonizado en el ILS.</summary>
        internal static double IlsToleranceMhz(double fallback)
        {
            AcarsCriterion c = Criterion("localizer");
            return c?.ParamDouble("ils_tolerancia_mhz") ?? fallback;
        }

        /// <summary>`minimums.tolerancia_ft`: banda de la DA antes de marcar la bajada.</summary>
        internal static double MinimumsToleranceFt(double fallback)
        {
            AcarsCriterion c = Criterion("minimums");
            return c?.ParamDouble("tolerancia_ft") ?? fallback;
        }
        /// <summary>`minimums`, `std_pressure` e `ivao`: una resta fija si se incumple.</summary>
        internal static int Minimums(bool belowMinimums, int fallback)
        {
            double value = AcarsParamsPolicy.MinimumsDeduction(Criterion("minimums"), belowMinimums);
            return double.IsNaN(value) ? fallback : (int)Math.Round(value);
        }

        internal static int Flat(string id, bool violated, int fallback)
        {
            double value = AcarsParamsPolicy.FlatDeduction(Criterion(id), violated);
            return double.IsNaN(value) ? fallback : (int)Math.Round(value);
        }

        internal static int ProcedureSpeed(int violations, int fallback)
        {
            double value = AcarsParamsPolicy.ProcedureSpeedDeduction(Criterion("procedure_speed"), violations);
            return double.IsNaN(value) ? fallback : (int)Math.Round(value);
        }

        internal static int EngineStab(bool anyNotStable, int fallback)
        {
            double value = AcarsParamsPolicy.EngineStabDeduction(Criterion("engine_stab"), anyNotStable);
            return double.IsNaN(value) ? fallback : (int)Math.Round(value);
        }

        /// <summary>Los siete umbrales de la aproximación estabilizada, del servidor o de compilación.</summary>
        internal static AcarsParamsPolicy.Stabilized Stabilized()
            => AcarsParamsPolicy.StabilizedFrom(Criterion("stabilized"));

        internal static double N2MinPct(double fallback)
        {
            AcarsCriterion criterion = Criterion("engine_stab");
            double value = AcarsParamsPolicy.EngineStabN2MinPct(criterion);
            return criterion?.Params == null ? fallback : value;
        }

        /// <summary>`null` si el criterio no trae `oil_min_c`: no se evalúa.</summary>
        internal static double? OilMinC()
            => AcarsParamsPolicy.EngineStabOilMinC(Criterion("engine_stab"));

        /// <summary>Bonus de rodaje con un motor: puntos del servidor si se alcanza el umbral.</summary>
        internal static int SingleEngineTaxi(double percentOfTime, int fallback)
        {
            if (!HasDocument) return fallback;
            double value = AcarsParamsPolicy.SingleEngineTaxiBonus(Active, percentOfTime);
            return double.IsNaN(value) ? fallback : (int)Math.Round(value);
        }
    }
}
