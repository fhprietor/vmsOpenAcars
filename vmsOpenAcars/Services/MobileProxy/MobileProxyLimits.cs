namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// Límites del proxy local (§2: «limita el tamaño de los mensajes»). Son deliberadamente
    /// pequeños: el único cuerpo POST de la v1 es `/pair` y los mensajes del móvil son objetos
    /// JSON de control (`ping`). Un cliente que los exceda no puede agotar la memoria del PC.
    /// </summary>
    internal static class MobileProxyLimits
    {
        internal const int MaxRequestHeaderBytes = 16 * 1024;
        internal const int MaxRequestBodyBytes = 4 * 1024;
        internal const int MaxWebSocketMessageBytes = 4 * 1024;
        internal const int MaxConcurrentConnections = 16;
        internal const int WebSocketPingSeconds = 15;
    }
}
