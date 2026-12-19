using System;
using vmsOpenAcars.Models.Mobile;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// Lo que el transporte HTTP/WebSocket necesita del servicio: resolver peticiones REST,
    /// autorizar el upgrade del stream y recibir/entregar eventos. El transporte no conoce
    /// `FlightManager` ni FSUIPC; eso vive del otro lado del puerto.
    /// </summary>
    internal interface IMobileProxyEndpoint
    {
        /// <summary>Resuelve una petición REST (no un upgrade de WebSocket).</summary>
        MobileHttpResponse HandleHttp(MobileHttpRequest request);

        /// <summary>
        /// Autoriza el upgrade a WebSocket. Devuelve `null` si la petición es válida y el
        /// servidor puede responder 101; si no, la respuesta de error (401/403/…).
        /// </summary>
        MobileHttpResponse AuthorizeWebSocket(MobileHttpRequest request);

        MobileHelloEvent CreateHello();
        MobileStreamEvent CreatePing();
        MobileStreamEvent CreatePong();

        /// <summary>Se invoca desde el hilo de eventos; debe encolar y volver rápido.</summary>
        IDisposable Subscribe(Action<MobileStreamEvent> handler);
    }
}
