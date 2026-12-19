using Newtonsoft.Json;

namespace vmsOpenAcars.Models.Mobile
{
    /// <summary>
    /// Los sobres del contrato v1 (`Docs/PROXY-MOVIL.md` §3 y §4). El DTO de `data` vive aparte en
    /// `MobileTelemetrySnapshot`/`MobileStatusSnapshot`/`MobileFlightSnapshot`; aquí solo va lo que
    /// rodea al dato: versión, secuencia, hora UTC, sesión y errores.
    /// </summary>
    public sealed class MobileStatusEnvelope
    {
        [JsonProperty("v")]
        public int V { get; set; } = 1;

        [JsonProperty("utc")]
        public string Utc { get; set; }

        [JsonProperty("session_id")]
        public string SessionId { get; set; }

        [JsonProperty("data")]
        public MobileStatusSnapshot Data { get; set; }
    }

    public sealed class MobileTelemetryEnvelope
    {
        [JsonProperty("v")]
        public int V { get; set; } = 1;

        [JsonProperty("seq")]
        public long Seq { get; set; }

        [JsonProperty("utc")]
        public string Utc { get; set; }

        /// <summary>
        /// Se omite si no hay instantánea (simulador desconectado sin muestra todavía): el contrato
        /// dice que `data` puede faltar y que el `status` lo explica. No se rellenan ceros.
        /// </summary>
        [JsonProperty("data", NullValueHandling = NullValueHandling.Ignore)]
        public MobileTelemetrySnapshot Data { get; set; }
    }

    public sealed class MobileFlightEnvelope
    {
        [JsonProperty("v")]
        public int V { get; set; } = 1;

        [JsonProperty("utc")]
        public string Utc { get; set; }

        [JsonProperty("data")]
        public MobileFlightSnapshot Data { get; set; }
    }

    /// <summary>`GET /api/v1/health`: sin datos del vuelo, solo estado mínimo y esquema.</summary>
    public sealed class MobileHealthEnvelope
    {
        [JsonProperty("v")]
        public int V { get; set; } = 1;

        [JsonProperty("schema")]
        public int Schema { get; set; } = 1;

        [JsonProperty("status")]
        public string Status { get; set; } = "ok";

        [JsonProperty("utc")]
        public string Utc { get; set; }
    }

    public sealed class MobilePairRequest
    {
        [JsonProperty("pairing_token")]
        public string PairingToken { get; set; }

        [JsonProperty("device_name")]
        public string DeviceName { get; set; }
    }

    public sealed class MobilePairResponse
    {
        [JsonProperty("device_token")]
        public string DeviceToken { get; set; }

        [JsonProperty("device_id")]
        public string DeviceId { get; set; }

        [JsonProperty("server")]
        public MobileServerInfo Server { get; set; }
    }

    public sealed class MobileServerInfo
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("version")]
        public string Version { get; set; }

        [JsonProperty("schema")]
        public int Schema { get; set; } = 1;

        [JsonProperty("session_id")]
        public string SessionId { get; set; }
    }

    public sealed class MobileErrorResponse
    {
        [JsonProperty("error")]
        public MobileError Error { get; set; }
    }

    public sealed class MobileError
    {
        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("message")]
        public string Message { get; set; }
    }

    /// <summary>
    /// Un evento del WebSocket. Todos llevan `v`, `type`, `seq`, `utc` y `data`; `data` es el
    /// mismo DTO que devuelve el endpoint REST correspondiente en `telemetry`/`status`/`flight`.
    /// </summary>
    public sealed class MobileStreamEvent
    {
        [JsonProperty("v")]
        public int V { get; set; } = 1;

        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("seq")]
        public long Seq { get; set; }

        [JsonProperty("utc")]
        public string Utc { get; set; }

        [JsonProperty("data")]
        public object Data { get; set; }
    }

    /// <summary>
    /// `hello`: además del sobre común lleva `session_id` y `latest_seq` en el nivel superior (lo
    /// que pide §4.5) y los repite en `data` para que el móvil lea todos los eventos igual.
    /// </summary>
    public sealed class MobileHelloEvent
    {
        [JsonProperty("v")]
        public int V { get; set; } = 1;

        [JsonProperty("type")]
        public string Type { get; set; } = "hello";

        [JsonProperty("seq")]
        public long Seq { get; set; }

        [JsonProperty("utc")]
        public string Utc { get; set; }

        [JsonProperty("session_id")]
        public string SessionId { get; set; }

        [JsonProperty("latest_seq")]
        public long LatestSeq { get; set; }

        [JsonProperty("data")]
        public MobileHelloData Data { get; set; }
    }

    public sealed class MobileHelloData
    {
        [JsonProperty("session_id")]
        public string SessionId { get; set; }

        [JsonProperty("latest_seq")]
        public long LatestSeq { get; set; }
    }

    public sealed class MobilePhaseData
    {
        [JsonProperty("phase")]
        public string Phase { get; set; }
    }

    public sealed class MobileErrorData
    {
        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("message")]
        public string Message { get; set; }
    }

    /// <summary>
    /// Contenido del QR: URL actual, puerto, `pairing_token` de un solo uso y huella SHA-256 del
    /// certificado. Se serializa como JSON UTF-8 en el QR para que el móvil lo parsee sin heurísticas.
    /// </summary>
    public sealed class MobilePairingOffer
    {
        [JsonProperty("v")]
        public int V { get; set; } = 1;

        [JsonProperty("url")]
        public string Url { get; set; }

        [JsonProperty("port")]
        public int Port { get; set; }

        [JsonProperty("pairing_token")]
        public string PairingToken { get; set; }

        [JsonProperty("fingerprint_sha256")]
        public string FingerprintSha256 { get; set; }

        [JsonProperty("expires_utc")]
        public string ExpiresUtc { get; set; }
    }
}
