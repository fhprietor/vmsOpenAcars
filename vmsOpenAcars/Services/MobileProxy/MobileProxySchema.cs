namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// La versión y la base del contrato móvil, publicadas para que cualquier consumidor pueda
    /// comprobar el esquema. El resto del servicio es interno a propósito: el móvil habla por
    /// HTTP/WebSocket, no enlaza contra esta ensambladura.
    /// </summary>
    public static class MobileProxySchema
    {
        public const int Version = 1;
        public const string BasePath = "/api/v1";
    }
}
