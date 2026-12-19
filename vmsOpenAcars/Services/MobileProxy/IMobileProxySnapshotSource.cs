using System;
using vmsOpenAcars.Models.Mobile;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// La única entrada de datos del proxy. En la app la implementa
    /// <see cref="FlightMobileSnapshotSource"/> leyendo `FlightManager`/`FsuipcService`; en los
    /// tests se sustituye por una fuente controlada sin simulador. Así el servidor (TLS, pairing,
    /// HTTP/WebSocket, límites) se prueba entero sin tocar FSUIPC.
    /// </summary>
    internal interface IMobileProxySnapshotSource
    {
        /// <summary>Instantánea fresca, o `null` si el simulador está desconectado o no hay muestra.</summary>
        MobileTelemetrySnapshot GetTelemetry();

        MobileStatusSnapshot GetStatus(DateTime? lastTelemetryUtc);

        MobileFlightSnapshot GetFlight();
    }
}
