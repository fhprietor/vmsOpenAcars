using System;
using vmsOpenAcars.Core.Flight;
using vmsOpenAcars.Core.Helpers;
using vmsOpenAcars.Models;
using vmsOpenAcars.Models.Mobile;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// Adaptador de `GET /api/v1/status` (§4.2). `connected` sale de FSUIPC, no de la última
    /// muestra: cuando el simulador se va, el estado lo dice aunque la instantánea anterior siga
    /// disponible con su hora para que el móvil la marque como desactualizada.
    /// </summary>
    internal static class MobileStatusAdapter
    {
        internal static MobileStatusSnapshot From(
            FlightManager flightManager, FsuipcService fsuipc, DateTime? lastTelemetryUtc)
        {
            bool connected = fsuipc != null
                ? fsuipc.IsConnected
                : flightManager != null && flightManager.IsSimulatorConnected;
            string simulator = fsuipc != null && !string.IsNullOrWhiteSpace(fsuipc.SimulatorName)
                ? fsuipc.SimulatorName
                : "Desconocido";
            return From(flightManager, connected, simulator, lastTelemetryUtc);
        }

        internal static MobileStatusSnapshot From(
            FlightManager flightManager, bool connected, string simulator, DateTime? lastTelemetryUtc)
        {
            string pirep = flightManager?.ActivePirepId;
            bool active = !string.IsNullOrEmpty(pirep);
            DateTime started = flightManager != null ? flightManager.FlightStartTime : default(DateTime);

            return new MobileStatusSnapshot
            {
                App = AppInfo.Name,
                Version = AppInfo.Version,
                Simulator = simulator,
                Connected = connected,
                FlightActive = active,
                PirepId = active ? pirep : null,
                Phase = (flightManager != null ? flightManager.CurrentPhase : FlightPhase.Idle).ToString(),
                FlightStartedUtc = active && started != default(DateTime)
                    ? MobileTime.Utc(started)
                    : null,
                LastTelemetryUtc = MobileTime.Utc(lastTelemetryUtc)
            };
        }
    }
}
