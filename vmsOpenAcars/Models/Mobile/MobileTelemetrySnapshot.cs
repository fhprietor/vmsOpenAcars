using Newtonsoft.Json;

namespace vmsOpenAcars.Models.Mobile
{
    /// <summary>
    /// **La instantánea de telemetría que consume la app móvil** (contrato v1, `Docs/PROXY-MOVIL.md`
    /// §4.3). Es un DTO independiente de `RawTelemetryData` y de FSUIPC a propósito: el móvil no debe
    /// conocer los offsets ni los tipos del simulador, y el contrato tiene que poder cambiar de
    /// versión sin arrastrar el modelo interno.
    ///
    /// Los nombres del cable son los del contrato (`snake_case`) y van en `JsonProperty`; las
    /// propiedades conservan el estilo del resto del cliente. Los campos que el contrato declara
    /// anulables (`heading_mag_deg`, `flaps_index`, `altitude_agl_ft`) usan `null` para «no lo sé»:
    /// **un `null` no es un cero**, y por eso no se convierten al adaptar.
    /// </summary>
    public sealed class MobileTelemetrySnapshot
    {
        [JsonProperty("lat")]
        public double Latitude { get; set; }

        [JsonProperty("lon")]
        public double Longitude { get; set; }

        [JsonProperty("altitude_msl_ft")]
        public double AltitudeMslFt { get; set; }

        [JsonProperty("altitude_agl_ft")]
        public double? AltitudeAglFt { get; set; }

        /// <summary>
        /// Radioaltímetro tal y como lo publica el simulador (`RawTelemetryData.RadarAltitudeFeet`).
        /// La altura de ruedas del PIREP (`radio_alt_ft`, con el cero del addon restado) es otra
        /// magnitud: el cero vive en `TelemetryCoordinator` y aquí no se inventa.
        /// </summary>
        [JsonProperty("radio_altitude_ft")]
        public double RadioAltitudeFt { get; set; }

        [JsonProperty("vertical_speed_fpm")]
        public double VerticalSpeedFpm { get; set; }

        [JsonProperty("ground_speed_kt")]
        public double GroundSpeedKt { get; set; }

        [JsonProperty("ias_kt")]
        public double IasKt { get; set; }

        /// <summary>Rumbo **verdadero**, que es lo que hoy publica el cliente (`HeadingDeg`).</summary>
        [JsonProperty("heading_true_deg")]
        public double HeadingTrueDeg { get; set; }

        /// <summary>
        /// `null` hasta que la fuente dé rumbo magnético sin ambigüedad. **No se rellena con el
        /// verdadero**: mezclar referencia y llamarlo magnético sería el peor tipo de dato.
        /// </summary>
        [JsonProperty("heading_mag_deg")]
        public double? HeadingMagDeg { get; set; }

        [JsonProperty("pitch_deg")]
        public double PitchDeg { get; set; }

        [JsonProperty("bank_deg")]
        public double BankDeg { get; set; }

        [JsonProperty("g_force")]
        public double GForce { get; set; }

        [JsonProperty("on_ground")]
        public bool OnGround { get; set; }

        /// <summary>Nombre de la fase tal y como la enumera el cliente (`Approach`, `Landing`, …).</summary>
        [JsonProperty("phase")]
        public string Phase { get; set; }

        [JsonProperty("flaps_pct")]
        public double FlapsPct { get; set; }

        [JsonProperty("flaps_index")]
        public int? FlapsIndex { get; set; }

        [JsonProperty("flaps_label")]
        public string FlapsLabel { get; set; }

        [JsonProperty("gear_down")]
        public bool GearDown { get; set; }

        [JsonProperty("spoilers_deployed")]
        public bool SpoilersDeployed { get; set; }

        [JsonProperty("fuel_lbs")]
        public double FuelLbs { get; set; }

        [JsonProperty("qnh_hpa")]
        public double QnhHpa { get; set; }

        [JsonProperty("std_pressure_applied")]
        public bool StdPressureApplied { get; set; }

        [JsonProperty("autopilot_engaged")]
        public bool AutopilotEngaged { get; set; }

        [JsonProperty("transponder")]
        public int Transponder { get; set; }
    }
}
