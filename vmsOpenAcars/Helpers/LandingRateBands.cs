using System;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// **La tabla del criterio Landing Rate, y su rotulo, en un solo sitio** (05/12/2026).
    ///
    /// Hasta la 1.0.14 habia **dos copias**: `ScoringService.CalcLandingRateDeduction` cobraba por
    /// `<=150/<=250/<=350/<=450/<=650` y `GetLandingRating` rotulaba con los mismos cortes. Es la
    /// divergencia que este repo ya cerro para G-Force (`Helpers/GForceBands`, v0.9.74).
    ///
    /// **Politica nueva de VHOLAR (05/12/2026)**: de 0 a -300 fpm **no se deduce nada**. Un aterrizaje
    /// firme no es un error —es la tecnica correcta en pista corta o con pendiente, como SKFL o SKSM— y
    /// penalizarlo empuja a flotar y a perseguir el "butter". La aerolinea ya consideraba "duro" a
    /// partir de |300| fpm.
    ///
    /// **Y las tasas positivas puntuan 0**: una tasa >= 0 no es una tasa de descenso, es un artefacto
    /// de pendiente o de medicion. Hasta la 1.0.14 la tabla usaba `Math.Abs`, asi que un +150 fpm en
    /// SKFL se cobraba igual que un -150.
    /// </summary>
    internal static class LandingRateBands
    {
        /// <summary>
        /// Evalua la tasa de descenso. **0 a -300 no deduce nada**; las positivas tampoco, porque no
        /// describen un descenso. El techo sigue siendo 40.
        /// </summary>
        internal static int Deduction(int landingRateFpm)
        {
            int magnitude = Magnitude(landingRateFpm);

            if (magnitude <= 300) return 0;      // normal / firme: la banda que ya no se penaliza
            if (magnitude <= 400) return 5;
            if (magnitude <= 500) return 15;
            if (magnitude <= 650) return 25;
            return 40;                            // > 650 ft/min (sin cambios)
        }

        /// <summary>
        /// El rotulo del registro. **Seis bandas para cinco cortes de puntos**: la del "butter" sigue en
        /// 150 fpm, que es donde la aerolinea pone "suave", aunque no marque diferencia en los puntos.
        /// </summary>
        internal static string Label(int landingRateFpm)
        {
            int magnitude = Magnitude(landingRateFpm);

            if (magnitude <= 150) return "Butter";
            if (magnitude <= 300) return "Smooth";
            if (magnitude <= 400) return "Normal";
            if (magnitude <= 500) return "Hard";
            if (magnitude <= 650) return "Very Hard";
            return "Slam";
        }

        /// <summary>
        /// Cuanto vale la tasa a efectos de la tabla: la magnitud si es de descenso, **0 si es positiva**
        /// (artefacto de pendiente o de medicion).
        /// </summary>
        internal static int Magnitude(int landingRateFpm)
        {
            if (landingRateFpm >= 0) return 0;
            return -landingRateFpm;
        }
    }
}