// Services/SimbriefEnhancedService.cs
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using vmsOpenAcars.Models;
using vmsOpenAcars.Services.Http;
using vmsOpenAcars.Services.Interfaces;

namespace vmsOpenAcars.Services
{
    public class SimbriefEnhancedService
    {
        // Este servicio habla con SimBrief (tercero), nunca con phpVMS: no recibe
        // IApiService a propósito, para que no pueda alcanzar el cliente autenticado.
        public SimbriefEnhancedService()
        {
        }

        /// <summary>
        /// Genera URL para pre-cargar datos en SimBrief.
        ///
        /// **Es el RESPALDO**, no el camino principal: desde que phpVMS desplegó
        /// `GET /api/flights/{id}/dispatch?aircraft_id={id}`, la URL la monta el servidor y el
        /// cliente la abre tal cual (ver `SimbriefDispatchPolicy`). Esto solo se usa cuando esa
        /// llamada no da respuesta: servidor viejo (404 de ruta), 5xx, timeout o red. Aquí **sí**
        /// se manda `extrarmk` (el Item 18 del ajuste del piloto) porque un phpVMS viejo no lo
        /// inyecta; en el camino principal no se añade nada, precisamente para no duplicarlo.
        /// </summary>
        public string GenerateDispatchUrl(Flight flight, Pilot pilot, Aircraft aircraft)
            => GenerateDispatchUrl(flight, pilot, aircraft,
                   ConfigurationManager.AppSettings["simbrief_extrarmk"] ?? "");

        /// <summary>
        /// El constructor de la URL, con el `extrarmk` **inyectado** para poder fijarlo en un test
        /// sin depender del `.config` del equipo (el proyecto de tests no tiene `app.config`, así
        /// que `ConfigurationManager` ahí está vacío). Es `internal` a propósito: no es API pública,
        /// es la parte comprobable del respaldo.
        /// </summary>
        internal string GenerateDispatchUrl(Flight flight, Pilot pilot, Aircraft aircraft, string extraRmk)
        {
            // Calcular hora de salida: UTC actual + 30 minutos
            DateTime depTime = DateTime.UtcNow.AddMinutes(30);

            // Determinar el tipo de vuelo para SimBrief
            // "s" = scheduled (regular), "n" = non-scheduled (charter, ferry, etc.)
            string simbriefFlightType = flight.FlightType == "J" ? "s" : "n";

            var parameters = new Dictionary<string, string>
            {
                // Parámetros básicos (como en CrewSystem)
                ["airline"] = flight.Airline,
                ["fltnum"] = flight.FlightNumber,
                ["orig"] = flight.Departure,
                ["dest"] = flight.Arrival,
                ["type"] = GetSimbriefAircraftCode(aircraft.Type),
                ["reg"] = aircraft.Registration,

                // Datos del piloto (usan "cpt")
                ["cpt"] = pilot.Name,

                // Ruta
                ["route"] = flight.Route ?? "",

                // Pistas (valores por defecto, idealmente del plan)
                ["origrwy"] = "",
                ["destrwy"] = "",

                // Opciones de planificación
                ["civalue"] = ConfigurationManager.AppSettings["simbrief_civalue"] ?? "30",
                ["units"] = ConfigurationManager.AppSettings["simbrief_units"] ?? "lbs",
                ["pax"] = "",
                ["cargo"] = "",

                // Parámetros adicionales.
                // `maps` es `detail`, no `detailed`: `detailed` no es un valor de SimBrief y el
                // plan salía con los mapas por defecto (lo que escribe el servidor hoy es
                // exactamente `maps=detail`). Y `static_url` **no existe** en la API de SimBrief —
                // estaba de más—, así que se retira.
                ["maps"] = "detail",

                // NO se añade `fl`: SimBrief lo documenta en PIES (34000 o FL340). El cliente no
                // manda altitud de crucero aquí, así que el plan la toma del perfil; inventarla en
                // centenas de pie (330 para 33.000 ft) sería justo el error que se auditó. Si algún
                // día se añade, va en pies.
                // Hora de salida (formato HH y MM)
                ["deph"] = depTime.ToString("HH"),
                ["depm"] = depTime.ToString("mm"),
                ["extrarmk"] = extraRmk ?? "",
                ["flightrules"] = "",
                ["flighttype"] = simbriefFlightType
            };

            var queryString = BuildQueryString(parameters);
            return $"https://dispatch.simbrief.com/options/custom?{queryString}";
        }
        /// <summary>
        /// Recupera OFP desde SimBrief y lo convierte a tu modelo SimbriefPlan
        /// </summary>
        public async Task<SimbriefPlan> FetchAndParseOFP(string simbriefUsername)
        {
                try
                {
                    string url = $"https://www.simbrief.com/api/xml.fetcher.php?username={Uri.EscapeDataString(simbriefUsername)}&json=1";
                    // SimBrief es un servicio externo: usa su propio cliente para no
                    // enviar la API key de phpVMS a un tercero.
                    var response = await HttpClientProvider.Simbrief.GetAsync(url);

                    if (!response.IsSuccessStatusCode)
                        return null;

                    string content = await response.Content.ReadAsStringAsync();
                    JObject json = JObject.Parse(content);

                    // El 0 de `DestinationElevation` es ambiguo: puede ser «el OFP no lo trae» o
                    // «el aeródromo está al nivel del mar». Las banderas separan los dos casos para
                    // que el AGL de la traza pueda ser `null` cuando el dato no existe.
                    JToken destElevToken   = json["destination"]?["elevation"];
                    JToken originElevToken = json["origin"]?["elevation"];

                    var plan = new SimbriefPlan
                    {
                        // Información general del vuelo
                        FlightNumber = json["general"]?["flight_number"]?.ToString() ?? "N/A",
                        Airline = json["general"]?["icao_airline"]?.ToString() ?? "N/A",

                        // Origen y destino
                        Origin = json["origin"]?["icao_code"]?.ToString() ?? "ZZZZ",
                        OriginIata = json["origin"]?["iata_code"]?.ToString() ?? "---",
                        OriginRunway = json["origin"]?["plan_rwy"]?.ToString(),
                        Destination = json["destination"]?["icao_code"]?.ToString() ?? "ZZZZ",
                        DestinationIata = json["destination"]?["iata_code"]?.ToString() ?? "---",
                        DestinationRunway = json["destination"]?["plan_rwy"]?.ToString(),
                        DestinationElevation = destElevToken?.Value<int>() ?? 0,
                        HasDestinationElevation = destElevToken != null && destElevToken.Type != JTokenType.Null,
                        OriginElevation = originElevToken?.Value<int>() ?? 0,
                        HasOriginElevation = originElevToken != null && originElevToken.Type != JTokenType.Null,
                        Alternate = json["alternate"]?["icao_code"]?.ToString(),

                        // Ruta
                        Route = json["general"]?["route"]?.ToString() ?? "DIRECT",
                        CruiseAltitude = json["general"]?["initial_altitude"]?.Value<int>() ?? 0,
                        CostIndex = json["general"]?["costindex"]?.Value<int>() ?? 0,

                        // Distancia
                        Distance = json["general"]?["route_distance"]?.Value<double>()
                                   ?? json["general"]?["gc_distance"]?.Value<double>()
                                   ?? 0,

                        // Aeronave
                        AircraftIcao = json["aircraft"]?["icao_code"]?.ToString() ?? "B58",
                        // La familia, que en el 777F dice B77F mientras icao_code dice B77L.
                        AircraftBaseType   = json["aircraft"]?["base_type"]?.ToString(),
                        AircraftListType   = json["aircraft"]?["list_type"]?.ToString(),
                        AircraftInternalId = json["aircraft"]?["internal_id"]?.ToString(),
                        Aircraft = json["aircraft"]?["icaocode"]?.ToString() ?? "B58",
                        Registration = json["aircraft"]?["reg"]?.ToString() ?? "N-ACARS",

                        // Combustible
                        BlockFuel    = json["fuel"]?["plan_ramp"]?.Value<double>() ?? 0,
                        TripFuel     = json["fuel"]?["enroute_burn"]?.Value<double>() ?? 0,
                        DepartureFuel = json["fuel"]?["plan_ramp"]?.Value<double>() ?? 0,

                        // Pesos
                        PayLoad = json["weights"]?["payload"]?.Value<double>() ?? 0,
                        ZeroFuelWeight = json["weights"]?["est_zfw"]?.Value<double>() ?? 0,
                        PaxCount = json["weights"]?["pax_count"]?.Value<int>() ?? 0,
                        CargoWeight = json["weights"]?["cargo"]?.Value<double>()
                                   ?? json["weights"]?["freight_added"]?.Value<double>() ?? 0,

                        // Viento e ISA promedio en ruta
                        AvgWindDir = json["general"]?["avg_wind_dir"]?.Value<int>() ?? 0,
                        AvgWindSpd = json["general"]?["avg_wind_spd"]?.Value<int>() ?? 0,
                        AvgIsaDev  = ParseIsaDev(json["general"]?["avg_temp_dev"]?.ToString()),

                        // El Vref del análisis de aterrizaje (TLR) del OFP, que es el que phpVMS pidió
                        // el 11/10/2026 para poder juzgar la velocidad del umbral. Sin TLR se queda
                        // null y no se estima: ver `VrefFromOfp`.
                        VrefKt = VrefFromOfp(json),

                        // El peso al que corresponde ese Vref: se imprime junto a él en la compuerta
                        // de 1.000 ft para que la ventana de velocidad se pueda auditar.
                        PlannedLandingWeightLbs = PlannedWeightLbsFromOfp(json),

                        // Tiempos - CORREGIDO: usar times.est_time_enroute
                        EstTimeEnroute = json["times"]?["est_time_enroute"]?.Value<int>() ?? 0,

                        // Altitud
                        PlannedAltitude = json["general"]?["initial_altitude"]?.ToString() ?? "FL230",

                        // Unidades
                        Units = json["params"]?["units"]?.ToString()?.ToUpperInvariant() ?? "KG",

                        // El id del OFP que phpVMS necesita para revisar la ruta antes del
                        // despegue (ver `SimbriefPlan.SimbriefId`). Comprobado en vivo el
                        // 16/11/2026: `params.request_id` = "193836077" y `params.static_id` vacío.
                        SimbriefId = json["params"]?["request_id"]?.ToString(),

                        TimeGenerated    = json["params"]?["time_generated"]?.Value<long>() ?? 0,
                        ScheduledOutTime = json["times"]?["sched_out"]?.Value<long>() ?? 0,
                        ScheduledOffTime = json["times"]?["sched_off"]?.Value<long>() ?? 0,

                        // URL del PDF: directory + filename
                        PdfUrl = BuildPdfUrl(json),

                        // SID y STAR: campo directo de SimBrief, con fallback al primer/último
                        // token de la cadena de ruta (SimBrief incluye el nombre ahí).
                        SidName  = json["general"]?["sid"]?.ToString()?.Trim()
                                   ?? ExtractProcedureFromRoute(
                                          json["general"]?["route"]?.ToString(), isFirst: true),
                        StarName = json["general"]?["star"]?.ToString()?.Trim()
                                   ?? ExtractProcedureFromRoute(
                                          json["general"]?["route"]?.ToString(), isFirst: false),
                };
                // Navlog — waypoints con coordenadas para el mapa
                var fixes = json["navlog"]?["fix"];
                if (fixes != null)
                {
                    foreach (var fix in fixes)
                    {
                        string latStr = fix["pos_lat"]?.ToString();
                        string lonStr = (fix["pos_long"] ?? fix["pos_lon"])?.ToString();
                        if (!double.TryParse(latStr, System.Globalization.NumberStyles.Any,
                                System.Globalization.CultureInfo.InvariantCulture, out double lat)) continue;
                        if (!double.TryParse(lonStr, System.Globalization.NumberStyles.Any,
                                System.Globalization.CultureInfo.InvariantCulture, out double lon)) continue;
                        int.TryParse(fix["altitude_feet"]?.ToString(), out int alt);
                        string wType = fix["type"]?.ToString()?.ToLower() ?? "wpt";
                        string freq  = null;
                        if (wType == "vor" || wType == "ndb" || wType == "dme")
                        {
                            string rawFreq = fix["pos_freq"]?.ToString();
                            if (!string.IsNullOrWhiteSpace(rawFreq) &&
                                float.TryParse(rawFreq,
                                    System.Globalization.NumberStyles.Any,
                                    System.Globalization.CultureInfo.InvariantCulture,
                                    out float fVal) && fVal > 0f)
                                freq = rawFreq;
                        }
                        // Magnetic track to next fix — try track_mag first, then track
                        double? magTrack = null;
                        string trackStr = fix["track_mag"]?.ToString() ?? fix["track"]?.ToString();
                        if (!string.IsNullOrEmpty(trackStr) &&
                            double.TryParse(trackStr,
                                System.Globalization.NumberStyles.Any,
                                System.Globalization.CultureInfo.InvariantCulture,
                                out double parsedTrack))
                            magTrack = parsedTrack;

                        plan.Waypoints.Add(new vmsOpenAcars.Models.SimbriefWaypoint
                        {
                            Ident     = fix["ident"]?.ToString() ?? "",
                            Type      = wType,
                            Lat       = lat,
                            Lon       = lon,
                            Airway    = fix["via_airway"]?.ToString() ?? "DCT",
                            Stage     = fix["stage"]?.ToString() ?? "CRZ",
                            AltFt     = alt,
                            IsSidStar = fix["is_sid_star"]?.ToString() == "1",
                            Freq      = freq,
                            MagTrack  = magTrack,
                        });
                    }
                }

                // Rellenar frecuencias VOR/NDB/DME desde NavData si SimBrief no las proveyó
                try
                {
                    var lookup = new Dictionary<string, Task<vmsOpenAcars.Models.NavData.NavNavaid>>(
                        StringComparer.OrdinalIgnoreCase);
                    foreach (var wp in plan.Waypoints.Where(w =>
                        (w.Type == "vor" || w.Type == "ndb" || w.Type == "dme")
                        && string.IsNullOrEmpty(w.Freq)
                        && !string.IsNullOrEmpty(w.Ident)))
                    {
                        if (!lookup.ContainsKey(wp.Ident))
                            lookup[wp.Ident] = NavDataClient.GetNavaidAsync(wp.Ident, wp.Lat, wp.Lon, wp.Type);
                    }

                    if (lookup.Count > 0)
                    {
                        await Task.WhenAll(lookup.Values).ConfigureAwait(false);

                        foreach (var wp in plan.Waypoints.Where(w =>
                            (w.Type == "vor" || w.Type == "ndb" || w.Type == "dme")
                            && string.IsNullOrEmpty(w.Freq)))
                        {
                            if (!lookup.TryGetValue(wp.Ident, out Task<vmsOpenAcars.Models.NavData.NavNavaid> task)) continue;
                            var n = task.Status == System.Threading.Tasks.TaskStatus.RanToCompletion
                                ? task.Result : null;
                            if (n == null) continue;

                            if (n.FrequencyMhz.HasValue && n.FrequencyMhz > 0)
                                wp.Freq = n.FrequencyMhz.Value.ToString(
                                    "000.00", System.Globalization.CultureInfo.InvariantCulture);
                            else if (n.FrequencyKhz.HasValue && n.FrequencyKhz > 0)
                                wp.Freq = ((int)Math.Round(n.FrequencyKhz.Value)).ToString();
                        }
                    }
                }
                catch { /* Las frecuencias son opcionales; ignorar errores de la API */ }

                return plan;
            }
            catch
            {
                return null;
            }
        }

        private static string BuildPdfUrl(JObject json)
        {
            string directory = json["files"]?["directory"]?.ToString() ?? "";

            var pdfToken = json["files"]?["pdf"];
            string file = pdfToken?.Type == JTokenType.Object
                ? pdfToken["link"]?.ToString() ?? ""
                : pdfToken?.ToString() ?? "";

            if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(file))
                return null;

            return directory.TrimEnd('/') + "/" + file.TrimStart('/');
        }

        private string BuildQueryString(System.Collections.Generic.Dictionary<string, string> parameters)
        {
            string query = "";
            foreach (var param in parameters)
            {
                if (!string.IsNullOrEmpty(param.Value))
                {
                    query += $"{param.Key}={System.Web.HttpUtility.UrlEncode(param.Value)}&";
                }
            }
            return query.TrimEnd('&');
        }

        /// <summary>
        /// Parses SimBrief avg_temp_dev which can be "+17", "-3", "P17", "M03", or a raw integer string.
        /// Returns the signed integer value (positive = above ISA).
        /// </summary>
        private static int ParseIsaDev(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return 0;
            raw = raw.Trim();
            if (raw.StartsWith("P", StringComparison.OrdinalIgnoreCase))
                return int.TryParse(raw.Substring(1), out int v) ? v : 0;
            if (raw.StartsWith("M", StringComparison.OrdinalIgnoreCase))
                return int.TryParse(raw.Substring(1), out int v2) ? -v2 : 0;
            return int.TryParse(raw, out int v3) ? v3 : 0;
        }

        /// <summary>
        /// **El Vref del análisis de aterrizaje (TLR) del OFP**, o `null` si el plan no lo trae.
        ///
        /// Es un helper puro y aparte porque el mapeo del plan vive dentro de un método que **sale a
        /// la red** (`FetchAndParseOFP`), y una ruta mal escrita ahí se queda en `null` **en
        /// silencio**: el campo es opcional, así que nada falla. Aquí se puede fijar con un trozo del
        /// OFP real, que es lo que hace `SimbriefVrefTests`.
        ///
        /// Va **como texto** en el JSON (`"speeds_vref": "148"`) y es el de la pista seca; el valor
        /// corresponde al peso de planeo. Ver `SimbriefPlan.VrefKt`.
        /// </summary>
        internal static int? VrefFromOfp(JObject json)
            => ParseIntOrNull(json?["tlr"]?["landing"]?["distance_dry"]?["speeds_vref"]?.ToString());

        /// <summary>
        /// El mismo dato, pero desde el **texto** del OFP: es la forma en la que entra de verdad (la
        /// respuesta de red) y la que usa `SimbriefVrefTests`, que así prueba la ruta completa sin
        /// necesitar el `JObject`.
        ///
        /// Un OFP ilegible devuelve `null` en vez de reventar: **degradar sin datos**, que es la regla
        /// de la casa — el Vref es opcional y su ausencia no puede tumbar la carga de un plan.
        /// </summary>
        internal static int? VrefFromOfpJson(string ofpJson)
        {
            if (string.IsNullOrWhiteSpace(ofpJson)) return null;
            try { return VrefFromOfp(JObject.Parse(ofpJson)); }
            catch { return null; }
        }

        /// <summary>
        /// **El peso de aterrizaje al que corresponde el Vref, en LIBRAS**
        /// (`tlr.landing.conditions.planned_weight`).
        ///
        /// **La unidad del TLR es la del plan** (`params.units`), así que el número se convierte, no
        /// se etiqueta: medido en el OFP real del 11/10/2026, `planned_weight = 247261` junto a la
        /// tabla del propio informe (`LDW 2400 → VREF 146 · 2480 → 148 · 2560 → 151`), que está en
        /// **kg** en cientos: 247.261 lb serían 112 t y no casan con esos 240–256; 247.261 kg sí.
        /// Con el plan en libras va tal cual. Un valor que no crece no se publica: `null`.
        ///
        /// Es opcional, como el Vref: sin TLR no hay peso, la compuerta usa la ventana por tipo y
        /// nada falla.
        /// </summary>
        internal static double? PlannedWeightLbsFromOfp(JObject json)
        {
            string raw = json?["tlr"]?["landing"]?["conditions"]?["planned_weight"]?.ToString();
            if (!double.TryParse((raw ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture,
                                 out double value) || value <= 0)
                return null;

            string units = json?["params"]?["units"]?.ToString()?.Trim() ?? "";
            // **Sin `params.units` se asume KG**, que es el mismo defecto que usa el mapeo del plan
            // (`Units = ... ?? "KG"`): un plan de SimBrief siempre trae el campo, y asumir libras
            // cuando falta multiplicaría el peso por 2,2 sin que nada lo delatara.
            bool inLbs = units.Equals("LBS", StringComparison.OrdinalIgnoreCase) ||
                         units.Equals("LB",  StringComparison.OrdinalIgnoreCase);
            return inLbs ? value : Helpers.PirepMassUnits.KgToLbs(value);
        }

        /// <summary>
        /// El mismo peso, desde el **texto** del OFP: es la forma en la que entra de verdad (la
        /// respuesta de red) y la que usa `SimbriefVrefTests` para probar la ruta completa. Un OFP
        /// ilegible devuelve `null` en vez de reventar — el peso es opcional.
        /// </summary>
        internal static double? PlannedWeightLbsFromOfpJson(string ofpJson)
        {
            if (string.IsNullOrWhiteSpace(ofpJson)) return null;
            try { return PlannedWeightLbsFromOfp(JObject.Parse(ofpJson)); }
            catch { return null; }
        }

        /// <summary>
        /// Un entero del OFP **que puede faltar**, o `null` si no está o no se puede leer.
        ///
        /// Existe separado de <see cref="ParseIsaDev"/> a propósito: aquél devuelve 0 cuando no hay
        /// dato, y aquí un 0 sería un valor con significado. Es el mismo criterio del resto del
        /// proyecto: `null` es «no lo sé», y **no se rellena con un número que parezca medido**.
        /// </summary>
        private static int? ParseIntOrNull(string raw)
            => int.TryParse((raw ?? "").Trim(), out int value) ? (int?)value : null;

        private static string ExtractProcedureFromRoute(string route, bool isFirst)
        {
            if (string.IsNullOrWhiteSpace(route)) return null;
            var tokens = route.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) return null;
            string t = isFirst ? tokens[0] : tokens[tokens.Length - 1];
            if (string.Equals(t, "DCT",  StringComparison.OrdinalIgnoreCase)) return null;
            if (string.Equals(t, "SID",  StringComparison.OrdinalIgnoreCase)) return null;
            if (string.Equals(t, "STAR", StringComparison.OrdinalIgnoreCase)) return null;
            return t;
        }

        private string GetSimbriefAircraftCode(string phpvmsType)
        {
            var mapping = new System.Collections.Generic.Dictionary<string, string>
            {
                { "A320", "A320" },
                { "B738", "B738" },
                { "B737", "B737" },
                { "C172", "C172" },
                { "B58", "B58" },
                { "PA28", "P28A" }
            };

            return mapping.ContainsKey(phpvmsType) ? mapping[phpvmsType] : phpvmsType;
        }
    }
}
