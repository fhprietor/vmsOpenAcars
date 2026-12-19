using Newtonsoft.Json;

namespace vmsOpenAcars.Models.Mobile
{
    /// <summary>
    /// `data` de `GET /api/v1/status` (y de los eventos `status` del stream). El contrato está en
    /// `Docs/PROXY-MOVIL.md` §4.2. `connected=false` es una respuesta válida: el simulador se
    /// desconectó y el móvil debe enseñar «desactualizado» con `last_telemetry_utc`, no inventar.
    /// </summary>
    public sealed class MobileStatusSnapshot
    {
        [JsonProperty("app")]
        public string App { get; set; }

        [JsonProperty("version")]
        public string Version { get; set; }

        [JsonProperty("simulator")]
        public string Simulator { get; set; }

        [JsonProperty("connected")]
        public bool Connected { get; set; }

        [JsonProperty("flight_active")]
        public bool FlightActive { get; set; }

        [JsonProperty("pirep_id")]
        public string PirepId { get; set; }

        [JsonProperty("phase")]
        public string Phase { get; set; }

        [JsonProperty("flight_started_utc")]
        public string FlightStartedUtc { get; set; }

        [JsonProperty("last_telemetry_utc")]
        public string LastTelemetryUtc { get; set; }
    }
}
