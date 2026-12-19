using System;
using vmsOpenAcars.Core.Flight;
using vmsOpenAcars.Models.Mobile;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// Fuente real del proxy: lee `FlightManager` y `FsuipcService` sin tocar WinForms. La
    /// telemetría solo se entrega cuando FSUIPC está conectado; la última instantánea que guarda el
    /// servicio se conserva como «última conocida» y el `status` dice que el simulador se fue.
    /// </summary>
    internal sealed class FlightMobileSnapshotSource : IMobileProxySnapshotSource
    {
        private readonly FlightManager _flightManager;
        private readonly FsuipcService _fsuipc;

        internal FlightMobileSnapshotSource(FlightManager flightManager, FsuipcService fsuipc)
        {
            _flightManager = flightManager;
            _fsuipc = fsuipc;
        }

        public MobileTelemetrySnapshot GetTelemetry()
        {
            if (_flightManager == null) return null;
            if (_fsuipc != null && !_fsuipc.IsConnected) return null;
            return MobileTelemetryAdapter.From(_flightManager);
        }

        public MobileStatusSnapshot GetStatus(DateTime? lastTelemetryUtc)
            => MobileStatusAdapter.From(_flightManager, _fsuipc, lastTelemetryUtc);

        public MobileFlightSnapshot GetFlight()
            => MobileFlightAdapter.From(_flightManager, _fsuipc);
    }
}
