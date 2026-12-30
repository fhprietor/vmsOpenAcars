namespace vmsOpenAcars.Helpers
{
    /// <summary>Nivel del aviso de AGL con las landing lights que pinta `FlightInfoPanel`.</summary>
    internal enum LandingLightsAglAlertLevel
    {
        /// <summary>Sin aviso: en tierra, en verde normal o fuera de las bandas.</summary>
        None = 0,
        /// <summary>Ámbar: recordatorio del OSD en descenso (≤ 10.500 ft sin luces) o en crucero con luces puestas.</summary>
        Caution = 1,
        /// <summary>Rojo: ya hay penalización de scoring (AGL &lt; 9.500 con las luces apagadas).</summary>
        Warning = 2
    }

    /// <summary>
    /// **El AGL del panel Flight Information avisa de las landing lights con las mismas cifras que el
    /// OSD y el scoring**, no con otras: el recordatorio de `ApproachValidator` salta en descenso a
    /// ≤ 10.500 ft AGL sin luces y la penalización se cobra por debajo de 9.500 ft. Por eso:
    ///
    /// - **Rojo** (penalización): AGL &lt; 9.500 ft y `Landing` apagada, en cualquier fase (el
    ///   scoring también cobra en cualquier fase: `CheckViolations` no mira la fase).
    /// - **Ámbar** (recordatorio): en descenso con AGL ≤ 10.500 ft y luces apagadas, justo cuando el
    ///   OSD pide encenderlas. Si el piloto las enciende, vuelve al verde normal.
    /// - **Ámbar en crucero**: en crucero por encima de 10.000 ft AGL con las luces todavía puestas,
    ///   mientras las apaga; apagadas se queda en normal.
    ///
    /// Degrada sin datos: en tierra, sin simulador, con AGL ≤ 0 o NaN no pinta nada. Las constantes
    /// las comparten `ApproachValidator` (OSD y penalización) y este aviso, para que no se separen.
    /// </summary>
    internal static class LandingLightsAglAlert
    {
        /// <summary>Umbral del recordatorio OSD en descenso: `ctx.AGL <= 10_500`.</summary>
        internal const double ReminderAglFt = 10500.0;
        /// <summary>Umbral de la penalización del scoring: `ctx.AGL < 9_500`.</summary>
        internal const double PenaltyAglFt = 9500.0;
        /// <summary>Por encima de este AGL es normal llevar las luces apagadas (crucero / `Enroute`).</summary>
        internal const double CruiseAglFt = 10000.0;

        internal static LandingLightsAglAlertLevel Evaluate(
            double aglFt, bool landingLightOn, bool onGround, bool isDescent, bool isCruise)
        {
            if (onGround) return LandingLightsAglAlertLevel.None;
            if (double.IsNaN(aglFt) || aglFt <= 0) return LandingLightsAglAlertLevel.None;

            if (landingLightOn)
            {
                // En crucero por encima de 10.000 ft ya no toca llevarlas puestas: ámbar hasta apagarlas.
                return isCruise && aglFt > CruiseAglFt
                    ? LandingLightsAglAlertLevel.Caution
                    : LandingLightsAglAlertLevel.None;
            }

            if (aglFt < PenaltyAglFt) return LandingLightsAglAlertLevel.Warning;
            if (isDescent && aglFt <= ReminderAglFt) return LandingLightsAglAlertLevel.Caution;
            return LandingLightsAglAlertLevel.None;
        }
    }
}
