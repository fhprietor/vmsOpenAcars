using Newtonsoft.Json;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// Un dispositivo emparejado tal y como se guarda en disco: **solo el hash** del
    /// `device_token`, nunca el token. El nombre es el que el móvil mandó en `/pair` y se usa para
    /// que el piloto pueda revocarlo desde Ajustes.
    /// </summary>
    internal sealed class MobilePairedDevice
    {
        [JsonProperty("device_id")]
        internal string DeviceId { get; set; }

        [JsonProperty("name")]
        internal string Name { get; set; }

        [JsonProperty("token_hash")]
        internal string TokenHash { get; set; }

        [JsonProperty("created_utc")]
        internal string CreatedUtc { get; set; }
    }
}
