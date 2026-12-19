using vmsOpenAcars.Core.Flight;
using vmsOpenAcars.Models;
using vmsOpenAcars.Models.Mobile;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// **El adaptador entre el cliente de escritorio y el contrato móvil v1.** Lee
    /// `RawTelemetryData` y el estado procesado de `FlightManager`, y devuelve un
    /// `MobileTelemetrySnapshot` sin exponer ningún tipo de FSUIPC.
    ///
    /// Dos decisiones que importan para que el móvil no mienta:
    /// - La altitud AGL sale de `FlightManager.TraceAglFt`, que devuelve `null` cuando el plan no
    ///   trae elevación (licitación o vuelo retomado) y sigue la referencia de llegada en go-around.
    ///   No se usa `CurrentAGL`, que fuerza 0 en tierra y fabricaría un dato.
    /// - El rumbo magnético queda `null` a propósito (ver `MobileTelemetrySnapshot`).
    ///
    /// Los estados que el cliente ya debouncea (`AreSpoilersDeployed`, `AutopilotEngaged`) se
    /// publican tal y como los ve la app, no como el bit suelto del simulador: es la misma verdad
    /// que usan el log y la puntuación. El resto de la instantánea es crudo y copiado una sola vez.
    /// </summary>
    internal static class MobileTelemetryAdapter
    {
        /// <summary>
        /// Adapta una muestra cruda y el estado de vuelo que la acompaña. Devuelve `null` si no hay
        /// muestra: con el simulador desconectado no se inventan ceros.
        /// </summary>
        internal static MobileTelemetrySnapshot From(
            RawTelemetryData raw,
            FlightPhase phase,
            double? altitudeAglFt,
            bool spoilersDeployed,
            bool autopilotEngaged)
        {
            if (raw == null) return null;

            return new MobileTelemetrySnapshot
            {
                Latitude = raw.Latitude,
                Longitude = raw.Longitude,
                AltitudeMslFt = raw.AltitudeFeet,
                AltitudeAglFt = altitudeAglFt,
                RadioAltitudeFt = raw.RadarAltitudeFeet,
                VerticalSpeedFpm = raw.VerticalSpeedFpm,
                GroundSpeedKt = raw.GroundSpeedKt,
                IasKt = raw.IndicatedAirspeedKt,
                HeadingTrueDeg = raw.HeadingDeg,
                HeadingMagDeg = null,
                PitchDeg = raw.PitchDeg,
                BankDeg = raw.BankDeg,
                GForce = raw.GForce,
                OnGround = raw.IsOnGround,
                Phase = phase.ToString(),
                FlapsPct = raw.FlapsPercent,
                FlapsIndex = raw.FlapsIndex,
                FlapsLabel = raw.FlapsLabel,
                GearDown = raw.GearDown,
                SpoilersDeployed = spoilersDeployed,
                FuelLbs = raw.FuelLbs,
                QnhHpa = raw.AircraftQnhMb,
                StdPressureApplied = raw.StdPressureApplied,
                AutopilotEngaged = autopilotEngaged,
                Transponder = raw.Transponder
            };
        }

        /// <summary>
        /// Lee la última muestra y el estado vivo de `FlightManager`. Sin vuelo/sin simulador
        /// (`LastRawData == null` o `HasSimulatorData == false`) devuelve `null`: el endpoint REST
        /// omite `data` y el `status` dice `connected=false`.
        /// </summary>
        internal static MobileTelemetrySnapshot From(FlightManager flightManager)
        {
            if (flightManager == null) return null;

            RawTelemetryData raw = flightManager.LastRawData;
            if (raw == null || !flightManager.HasSimulatorData) return null;

            return From(
                raw,
                flightManager.CurrentPhase,
                flightManager.TraceAglFt,
                flightManager.AreSpoilersDeployed,
                flightManager.AutopilotEngaged);
        }
    }
}
