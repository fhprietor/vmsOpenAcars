using Newtonsoft.Json;

namespace vmsOpenAcars.Models.Mobile
{
    /// <summary>
    /// `data` de `GET /api/v1/flight` (y de los eventos `flight`). Es el **resumen** del plan: los
    /// waypoints quedan para `/plan` en la fase 2. No incluye `LocalPdfPath`, `PdfUrl` ni ninguna
    /// ruta local, por la misma razón que el resto del contrato: el móvil no ve el disco del PC.
    /// </summary>
    public sealed class MobileFlightSnapshot
    {
        [JsonProperty("active")]
        public bool Active { get; set; }

        [JsonProperty("pirep_id")]
        public string PirepId { get; set; }

        [JsonProperty("flight_number")]
        public string FlightNumber { get; set; }

        [JsonProperty("pilot")]
        public MobilePilot Pilot { get; set; }

        [JsonProperty("aircraft")]
        public MobileAircraft Aircraft { get; set; }

        [JsonProperty("plan")]
        public MobilePlanSummary Plan { get; set; }
    }

    public sealed class MobilePilot
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }
    }

    public sealed class MobileAircraft
    {
        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("registration")]
        public string Registration { get; set; }

        [JsonProperty("icao")]
        public string Icao { get; set; }

        [JsonProperty("model")]
        public string Model { get; set; }
    }

    public sealed class MobilePlanSummary
    {
        [JsonProperty("origin")]
        public string Origin { get; set; }

        [JsonProperty("destination")]
        public string Destination { get; set; }

        [JsonProperty("alternate")]
        public string Alternate { get; set; }

        [JsonProperty("route")]
        public string Route { get; set; }

        [JsonProperty("cruise_altitude_ft")]
        public int CruiseAltitudeFt { get; set; }

        [JsonProperty("distance_nm")]
        public double DistanceNm { get; set; }

        [JsonProperty("origin_runway")]
        public string OriginRunway { get; set; }

        [JsonProperty("destination_runway")]
        public string DestinationRunway { get; set; }

        [JsonProperty("sid")]
        public string Sid { get; set; }

        [JsonProperty("star")]
        public string Star { get; set; }

        [JsonProperty("vref_kt")]
        public int? VrefKt { get; set; }
    }
}
