using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models.NavData;
using vmsOpenAcars.Services.Http;

namespace vmsOpenAcars.Services
{
    internal sealed class NavAirportCache
    {
        public List<NavRunway>    Runways    { get; set; } = new List<NavRunway>();
        public List<NavTaxiway>   Taxiways   { get; set; } = new List<NavTaxiway>();
        /// <summary>Empalmes curados entre nodos (29/09/2026). Una caché vieja los trae vacíos y el
        /// grafo simplemente no puentea: degrada, no bloquea.</summary>
        public List<NavTaxiwayJoin> Joins    { get; set; } = new List<NavTaxiwayJoin>();
        /// <summary>Versión del dataset de calles con la que se trajeron los empalmes (ver `Version`).</summary>
        public string               JoinsVersion { get; set; }
        /// <summary>Estadísticas de la red de calles del aeropuerto (`components`, huecos, medianas).</summary>
        public NavTaxiNetworkStats  JoinsStats   { get; set; }
        public List<NavParking>   Parkings   { get; set; } = new List<NavParking>();
        public List<NavHoldShort> HoldShorts { get; set; } = new List<NavHoldShort>();
        public List<NavApproach>  Approaches { get; set; } = new List<NavApproach>();
        public NavAirportInfo     Info       { get; set; }
    }

    internal sealed class NavApiTestResult
    {
        public bool              Reachable { get; set; }
        public bool              KeyValid  { get; set; }
        public NavStatusResponse NavStatus { get; set; }
    }

    internal static class NavDataClient
    {

        private static readonly ConcurrentDictionary<string, Task<NavAirportCache>> _cache
            = new ConcurrentDictionary<string, Task<NavAirportCache>>(StringComparer.OrdinalIgnoreCase);

        private static readonly ConcurrentDictionary<string, Task<NavNavaid>> _navaidCache
            = new ConcurrentDictionary<string, Task<NavNavaid>>(StringComparer.OrdinalIgnoreCase);

        private static readonly ConcurrentDictionary<string, Task<List<NavProcedure>>> _sidCache
            = new ConcurrentDictionary<string, Task<List<NavProcedure>>>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, Task<List<NavProcedure>>> _starCache
            = new ConcurrentDictionary<string, Task<List<NavProcedure>>>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, Task<List<NavAirportWaypoint>>> _airportWaypointCache
            = new ConcurrentDictionary<string, Task<List<NavAirportWaypoint>>>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, Task<List<NavIls>>> _ilsCache
            = new ConcurrentDictionary<string, Task<List<NavIls>>>(StringComparer.OrdinalIgnoreCase);

        // Airspace session cache — keyed by tile bucket "lat:lon:radius"
        private static readonly ConcurrentDictionary<string, List<NavAirspace>> _airspaceMemCache
            = new ConcurrentDictionary<string, List<NavAirspace>>(StringComparer.Ordinal);

        // Weather cache — keyed by ICAO, stores result + fetch timestamp.
        // El TTL de 5 min es la red de seguridad; la caducidad principal es la hora de observación
        // del METAR (`WeatherCacheFreshness`), porque un METAR horario deja de ser el vigente a las
        // :00 aunque se haya descargado 20 s antes.
        private static readonly ConcurrentDictionary<string, (NavWeather Data, DateTime FetchedAt)> _weatherCache
            = new ConcurrentDictionary<string, (NavWeather, DateTime)>(StringComparer.OrdinalIgnoreCase);
        private static readonly TimeSpan _weatherTtl = TimeSpan.FromMinutes(5);

        public static bool   IsReachable     { get; private set; }
        public static bool   IsKeyValid      { get; private set; }
        public static string AiracCycle      { get; private set; }
        public static string AiracValidUntil { get; private set; }

        public static bool IsAiracExpired =>
            !string.IsNullOrEmpty(AiracValidUntil)
            && DateTime.TryParse(AiracValidUntil,
                   System.Globalization.CultureInfo.InvariantCulture,
                   System.Globalization.DateTimeStyles.None, out var d)
            && d.Date < DateTime.UtcNow.Date;

        static NavDataClient()
        {
            NavDataCache.Initialize();
        }

        // ── Cache management ──────────────────────────────────────────────────────

        /// <summary>
        /// Limpia las cachés en memoria de aeropuertos y procedimientos.
        /// Llamar junto con NavDataCache.PurgeAirportData() para forzar re-descarga completa.
        /// No toca _airspaceMemCache ni _weatherCache.
        /// </summary>
        public static void ClearMemoryCache()
        {
            _cache.Clear();
            _navaidCache.Clear();
            _sidCache.Clear();
            _starCache.Clear();
            _airportWaypointCache.Clear();
            _ilsCache.Clear();
        }

        // ── Prefetch ──────────────────────────────────────────────────────────────

        public static void PrefetchAirport(string icao)
        {
            if (string.IsNullOrWhiteSpace(icao)) return;
            _cache.GetOrAdd(icao.ToUpperInvariant(), k => LoadAirportAsync(k));
        }

        // ── Sync accessors (safe from Task.Run threads via GetResult) ─────────────

        public static List<NavRunway>    GetRunways(string icao)    => GetCache(icao)?.Runways    ?? new List<NavRunway>();

        /// <summary>
        /// Pistas **solo si la descarga ya está hecha**, sin disparar red ni bloquear: el mismo
        /// patrón que <see cref="TryGetAirportInfo"/>. Lo usa el seguimiento del eje de pista para
        /// la detección circular, que corre en cada ciclo de telemetría (20 Hz) y no puede esperar
        /// a una descarga. `null` = aún no hay dato; una lista vacía es una descarga válida sin
        /// pistas.
        /// </summary>
        public static List<NavRunway> TryGetRunways(string icao)
        {
            if (string.IsNullOrWhiteSpace(icao)) return null;
            if (!_cache.TryGetValue(icao.ToUpperInvariant(), out var task)) return null;
            if (task == null || task.Status != TaskStatus.RanToCompletion) return null;
            try { return task.Result?.Runways; }
            catch { return null; }
        }
        public static List<NavTaxiway>   GetTaxiways(string icao)   => GetCache(icao)?.Taxiways   ?? new List<NavTaxiway>();
        public static List<NavTaxiwayJoin> GetTaxiwayJoins(string icao) => GetCache(icao)?.Joins ?? new List<NavTaxiwayJoin>();

        /// <summary>Versión del dataset de calles del aeropuerto, o <c>null</c> si aún no se ha traído.</summary>
        public static string GetTaxiwayJoinsVersion(string icao) => GetCache(icao)?.JoinsVersion;

        /// <summary>
        /// Estadísticas de la red: **`Components &gt; 1` significa que hay trozos de red sin unir** y que
        /// el grafo puede no llegar al destino pedido (KMIA: 2, y el segundo son los muñones del eje de
        /// pista). Devuelve <c>null</c> si no hay dato: el llamante decide, no se inventa nada.
        /// </summary>
        public static NavTaxiNetworkStats GetTaxiNetworkStats(string icao) => GetCache(icao)?.JoinsStats;
        public static List<NavParking>   GetParkings(string icao)   => GetCache(icao)?.Parkings   ?? new List<NavParking>();
        public static List<NavHoldShort> GetHoldShorts(string icao) => GetCache(icao)?.HoldShorts ?? new List<NavHoldShort>();
        public static List<NavApproach>  GetApproaches(string icao) => GetCache(icao)?.Approaches ?? new List<NavApproach>();
        public static NavAirportInfo     GetAirportInfo(string icao) => GetCache(icao)?.Info;

        /// <summary>
        /// Ficha del aeropuerto **solo si la descarga ya está hecha**, sin disparar red ni bloquear.
        ///
        /// La usa `FlightManager.ValidateSimulatorPosition`, que corre en **cada actualización de
        /// telemetría (20 Hz)**: `GetAirportInfo`/`GetCache` esperan con `GetAwaiter().GetResult()` a
        /// la tarea de carga, así que llamarlos desde ahí bloquearía el hilo de telemetría mientras
        /// NavData no conteste. Aquí se mira el diccionario sin crear la tarea y se devuelve null si
        /// no está o si terminó mal; el respaldo de phpVMS sigue decidiendo mientras tanto.
        ///
        /// El caso que motivó esto (SVTM, piloto id 17, 15/12/2026): phpVMS publica
        /// `lat = 7.25, lon = -61.43333` —5.35 NM del avión y 5.69 NM de NavData, la longitud es una
        /// errata—, y NavData publica `7.248888969421387, -61.52888870239258` (0.42 NM). Como la
        /// validación corre a 20 Hz, la alternativa a esta lectura no bloqueante sería avisar de
        /// 5.4 NM en cada línea del registro.
        /// </summary>
        public static NavAirportInfo TryGetAirportInfo(string icao)
        {
            if (string.IsNullOrWhiteSpace(icao)) return null;
            if (!_cache.TryGetValue(icao.ToUpperInvariant(), out var task)) return null;
            if (task == null || task.Status != TaskStatus.RanToCompletion) return null;
            try { return task.Result?.Info; }
            catch { return null; }
        }

        // ── Rutas de rodaje: enviar la propuesta ──────────────────────────────────

        /// <summary>
        /// Manda a NavData una observación de ruta de rodaje con su objeto `planned` —la ruta que el
        /// cliente **propuso**, con la geometría completa—. El cuerpo lo arma la función pura
        /// <see cref="Helpers.TaxiRouteObservation.Build"/>, que es la que tiene test: aquí solo se
        /// transporta.
        ///
        /// Va con la autenticación que ya usa todo el servicio —`X-API-Key` y `X-Origin-Domain`, que
        /// `NavDataRequest` pone **en cada petición** porque la clave puede llegar después del arranque
        /// (sobre cifrado de phpVMS)—, y **nunca lanza**: el llamante decide qué hacer con el `false`.Quien invoca esto lo hace en segundo plano: un
        /// fallo al enviar una observación no puede tumbar un vuelo que está rodando.
        ///
        /// No se llama desde ningún test. Cada POST crea una observación real en su base de
        /// conocimiento y el proyecto tiene prohibido enviar observaciones sintéticas para cruzar el
        /// umbral de la agregación; el endpoint solo se ejercita en vuelo real.
        /// </summary>
        public static async Task<bool> PostTaxiRouteObservationAsync(string jsonBody)
        {
            if (string.IsNullOrWhiteSpace(jsonBody)) return false;

            // Red de seguridad: el tope del cuerpo son 256 KB y prefiero no gastar la petición en
            // algo que el servidor va a rechazar. Con 500 puntos el caso normal ronda los 20 KB.
            if (Encoding.UTF8.GetByteCount(jsonBody) > TaxiRouteObservation.MaxBodyBytes)
                return false;

            try
            {
                string url = AppConfig.NavDataApiUrlEffective.TrimEnd('/') + "/taxi-routes/observations";
                using (var req = new HttpRequestMessage(HttpMethod.Post, url))
                {
                    req.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
                    using (var resp = await NavDataRequest.SendAsync(req).ConfigureAwait(false))
                        return resp.IsSuccessStatusCode;
                }
            }
            catch { return false; }
        }

        // ── Navaids ───────────────────────────────────────────────────────────────

        /// <summary>
        /// Obtiene datos de un navaid (VOR/NDB/DME) por ident y posición aproximada.
        /// Los resultados se cachean por ident (insensible a mayúsculas).
        /// </summary>
        /// <summary>
        /// type: "vor", "dme" → endpoint /vor/{ident}/  |  "ndb" → /ndb/{ident}/
        /// </summary>
        public static Task<NavNavaid> GetNavaidAsync(string ident, double lat, double lon, string type = "vor")
        {
            if (string.IsNullOrWhiteSpace(ident)) return Task.FromResult<NavNavaid>(null);
            string key = $"{(type ?? "vor").ToLower()}:{ident.ToUpperInvariant()}";
            return _navaidCache.GetOrAdd(key, _ => FetchNavaidAsync(ident, lat, lon, type ?? "vor"));
        }

        private static async Task<NavNavaid> FetchNavaidAsync(
            string ident, double lat, double lon, string type)
        {
            string cacheKey = $"{(type ?? "vor").ToLower()}:{ident.ToUpperInvariant()}";

            string cached = NavDataCache.TryGetNavaid(cacheKey);
            if (cached != null)
            {
                var hit = JsonConvert.DeserializeObject<NavNavaid>(cached);
                if (hit != null) return hit;
            }

            string baseUrl  = AppConfig.NavDataApiUrlEffective.TrimEnd('/');
            string endpoint = type == "ndb" ? "ndb" : "vor";   // dme usa /vor/
            string url      = $"{baseUrl}/{endpoint}/{Uri.EscapeDataString(ident)}/";

            try
            {
                using (var resp = await NavDataRequest.GetAsync(url).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) return null;
                    string json  = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var    obj   = JObject.Parse(json);
                    // Respuesta: {"vors":[...]} o {"ndbs":[...]}
                    string listKey = endpoint == "ndb" ? "ndbs" : "vors";
                    var    items   = obj[listKey]?.ToObject<List<NavNavaid>>();
                    var    result  = items?.Count > 0 ? FindNearestNavaid(items, lat, lon) : null;
                    if (result != null)
                        NavDataCache.StoreNavaid(cacheKey, JsonConvert.SerializeObject(result));
                    return result;
                }
            }
            catch { return null; }
        }

        private static NavNavaid FindNearestNavaid(List<NavNavaid> list, double lat, double lon)
        {
            if (list.Count == 1) return list[0];
            NavNavaid best     = list[0];
            double    bestDist = double.MaxValue;
            foreach (var n in list)
            {
                double d = (n.Lat - lat) * (n.Lat - lat) + (n.Lon - lon) * (n.Lon - lon);
                if (d < bestDist) { bestDist = d; best = n; }
            }
            return best;
        }

        // ── Procedures (SID / STAR) ───────────────────────────────────────────────

        public static List<NavProcedure> GetSids(string icao)
        {
            if (string.IsNullOrWhiteSpace(icao)) return null;
            var task = _sidCache.GetOrAdd(icao.ToUpperInvariant(), k => FetchProceduresAsync(k, "sids"));
            try   { return task.GetAwaiter().GetResult(); }
            catch { return null; }
        }

        public static List<NavProcedure> GetStars(string icao)
        {
            if (string.IsNullOrWhiteSpace(icao)) return null;
            var task = _starCache.GetOrAdd(icao.ToUpperInvariant(), k => FetchProceduresAsync(k, "stars"));
            try   { return task.GetAwaiter().GetResult(); }
            catch { return null; }
        }

        private static async Task<List<NavProcedure>> FetchProceduresAsync(string icao, string type)
        {
            string cached = NavDataCache.TryGet(type, icao);
            if (cached != null)
            {
                var hit = JsonConvert.DeserializeObject<List<NavProcedure>>(cached);
                if (hit != null) return hit;
            }

            string url = $"{AppConfig.NavDataApiUrlEffective.TrimEnd('/')}/airport/{icao}/{type}/";
            try
            {
                using (var resp = await NavDataRequest.GetAsync(url).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) return null;
                    string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var    obj  = JObject.Parse(json);
                    var    list = obj[type]?.ToObject<List<NavProcedure>>();
                    if (list != null)
                        NavDataCache.Store(type, icao, JsonConvert.SerializeObject(list));
                    return list;
                }
            }
            catch { return null; }
        }

        // ── Airport Waypoints (ambient) ───────────────────────────────────────────

        public static List<NavAirportWaypoint> GetAirportWaypoints(string icao, int radiusNm = 40)
        {
            if (string.IsNullOrWhiteSpace(icao)) return null;
            var task = _airportWaypointCache.GetOrAdd(
                icao.ToUpperInvariant(),
                k => FetchWaypointsAsync(k, radiusNm));
            try   { return task.GetAwaiter().GetResult(); }
            catch { return null; }
        }

        private static async Task<List<NavAirportWaypoint>> FetchWaypointsAsync(
            string icao, int radiusNm)
        {
            string cached = NavDataCache.TryGet("waypoints", icao);
            if (cached != null)
            {
                var hit = JsonConvert.DeserializeObject<List<NavAirportWaypoint>>(cached);
                if (hit != null) return hit;
            }

            string url = $"{AppConfig.NavDataApiUrlEffective.TrimEnd('/')}/airport/{icao}/waypoints/?radius_nm={radiusNm}";
            var result = await FetchAsync<NavAirportWaypointsResponse>(url).ConfigureAwait(false);
            var list   = result?.Waypoints;
            if (list != null)
                NavDataCache.Store("waypoints", icao, JsonConvert.SerializeObject(list));
            return list;
        }

        // ── ILS ───────────────────────────────────────────────────────────────────

        public static List<NavIls> GetIls(string icao)
        {
            if (string.IsNullOrWhiteSpace(icao)) return null;
            var task = _ilsCache.GetOrAdd(icao.ToUpperInvariant(), k => FetchIlsAsync(k));
            try   { return task.GetAwaiter().GetResult(); }
            catch { return null; }
        }

        private static async Task<List<NavIls>> FetchIlsAsync(string icao)
        {
            string cached = NavDataCache.TryGet("ils", icao);
            if (cached != null)
            {
                var hit = JsonConvert.DeserializeObject<List<NavIls>>(cached);
                if (hit != null) return hit;
            }

            string url = $"{AppConfig.NavDataApiUrlEffective.TrimEnd('/')}/airport/{icao}/ils/";
            try
            {
                using (var resp = await NavDataRequest.GetAsync(url).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) return null;
                    string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var    obj  = JObject.Parse(json);
                    var    list = obj["ils"]?.ToObject<List<NavIls>>();
                    if (list != null)
                        NavDataCache.Store("ils", icao, JsonConvert.SerializeObject(list));
                    return list;
                }
            }
            catch { return null; }
        }

        // ── Weather ───────────────────────────────────────────────────────────────

        /// <summary>
        /// Obtiene datos meteorológicos desde /weather/{icao}/.
        ///
        /// **La entrada se descarta por dos relojes** (v0.9.68): el TTL de 5 minutos —red de
        /// seguridad— y la **hora de observación** del propio `raw_metar`. El 10/11/2026 a las
        /// 03:36 UTC el servicio ya publicaba `METAR SKRG 100300Z …` y el cliente seguía sirviendo el
        /// de las 0200Z: la caché solo caducaba por reloj y **nadie la invalidaba**, así que el
        /// refresco manual volvía a entrar, encontraba la entrada fresca y no salía a la red. La
        /// regla vive en <see cref="WeatherCacheFreshness"/> (pura, con test).
        ///
        /// **`forceRefresh` es el refresco explícito** —el botón/REFRESH del piloto y el temporizador
        /// de `MetarService`, que pasan por `MetarService.FetchNowAsync`/su timer—: se salta la caché
        /// y pide red aunque la entrada sea válida. Los consumidores que no son un refresco
        /// (`WeatherService`, `MainViewModel` al cargar el plan) lo dejan en `false` y siguen
        /// beneficiándose del TTL.
        ///
        /// En caso de fallo (red, o un payload que no se pueda leer) devuelve el último valor
        /// exitoso o null: degradar es preferible a dejar la pantalla sin METAR.
        /// </summary>
        public static async Task<NavWeather> GetWeatherAsync(string icao, bool forceRefresh = false)
        {
            if (string.IsNullOrWhiteSpace(icao)) return null;
            string key = icao.ToUpperInvariant();

            if (_weatherCache.TryGetValue(key, out var cached)
                && WeatherCacheFreshness.CanUseCached(
                       forceRefresh, cached.Data?.RawMetar, cached.FetchedAt, DateTime.UtcNow, _weatherTtl))
                return cached.Data;

            string url = $"{AppConfig.NavDataApiUrlEffective.TrimEnd('/')}/weather/{key}/";
            try
            {
                using (var resp = await NavDataRequest.GetAsync(url).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode)
                        return _weatherCache.TryGetValue(key, out var stale1) ? stale1.Data : null;
                    string json    = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var    weather = JsonConvert.DeserializeObject<NavWeather>(json);
                    if (weather != null) _weatherCache[key] = (weather, DateTime.UtcNow);
                    return weather;
                }
            }
            catch
            {
                return _weatherCache.TryGetValue(key, out var stale2) ? stale2.Data : null;
            }
        }

        // ── Nearest approach airport ─────────────────────────────────────────────────

        /// <summary>
        /// Resuelve el aeropuerto/pista que mejor matchea una posición+heading dados,
        /// vía /nearest/approach-airport/. Desambigua pistas paralelas por cross-track
        /// (score dominado por la desviación lateral al eje extendido de cada pista, no
        /// solo heading/distancia). Sin caché — la posición cambia en cada llamada.
        /// Devuelve null si no hay match dentro de radius_nm/heading_tol (404) o si el
        /// servicio falla.
        /// </summary>
        public static async Task<NavApproachAirportResponse> GetNearestApproachAirportAsync(
            double lat, double lon, double heading, double radiusNm = 20, double headingTolDeg = 15)
        {
            var ci  = System.Globalization.CultureInfo.InvariantCulture;
            // `heading_reference=true` (NavData, 29/09/2026): el servidor convierte nuestro rumbo
            // —el simulador lo da VERDADERO, verificado en los logs de SKCG (3° contra verdadero
            // 2,31 y magnético 10,8)— con el `mag_var` de cada aeropuerto candidato antes de
            // compararlo con sus rumbos, que son magnéticos. Medido en SKCG: la diferencia baja de
            // 7,8° a 0,7° y el score de 0,235 a 0,164. Sin el parámetro el servidor asume magnético,
            // así que esto es lo que quita el sesgo del `score` que arrastrábamos.
            string url = $"{AppConfig.NavDataApiUrlEffective.TrimEnd('/')}/nearest/approach-airport/" +
                         $"?lat={lat.ToString("F6", ci)}" +
                         $"&lon={lon.ToString("F6", ci)}" +
                         $"&heading={heading.ToString("F1", ci)}" +
                         $"&heading_reference=true" +
                         $"&radius_nm={radiusNm.ToString("F0", ci)}" +
                         $"&heading_tol={headingTolDeg.ToString("F0", ci)}";
            return await FetchAsync<NavApproachAirportResponse>(url).ConfigureAwait(false);
        }

        // ── Connectivity + key validation ─────────────────────────────────────────

        /// <summary>
        /// Tests both service reachability and API key validity.
        /// La clave sale de <see cref="AppConfig.NavDataApiKeyEffective"/> (el sobre de phpVMS): sin
        /// sobre no hay clave y la prueba autenticada falla, que es lo que hay que ver. Cuando
        /// <paramref name="apiKeyOverride"/> es null el resultado actualiza IsReachable/IsKeyValid flags.
        /// La base sale de <see cref="AppConfig.NavDataApiUrlEffective"/> —la `url` del sobre y, si no
        /// viene, el respaldo `navdata_api_url` del `.config`—: el parámetro `urlOverride` se retiró en
        /// v0.9.26 con el campo de Settings que lo alimentaba.
        /// </summary>
        public static async Task<NavApiTestResult> TestApiAsync(
            string apiKeyOverride = null)
        {
            bool updateFlags = (apiKeyOverride == null);
            string key     = apiKeyOverride ?? AppConfig.NavDataApiKeyEffective;
            string baseUrl = AppConfig.NavDataApiUrlEffective.TrimEnd('/');
            string domain  = AppConfig.NavDataApiDomain;

            try
            {
                // Step 1: /status/ is public — just verifies the service is reachable
                NavStatusResponse navStatus = null;
                using (var req = new HttpRequestMessage(HttpMethod.Get, baseUrl + "/status/"))
                {
                    req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    using (var resp = await HttpClientProvider.NavData.SendAsync(req).ConfigureAwait(false))
                    {
                        if (!resp.IsSuccessStatusCode)
                            return new NavApiTestResult { Reachable = false };
                        string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        navStatus = JsonConvert.DeserializeObject<NavStatusResponse>(json);
                    }
                }

                // Step 2: authenticated endpoint — 401/403 means the key is rejected
                using (var req = new HttpRequestMessage(HttpMethod.Get, baseUrl + "/airport/LEMD/runways/"))
                {
                    req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    if (!string.IsNullOrEmpty(key))    req.Headers.Add("X-API-Key", key);
                    if (!string.IsNullOrEmpty(domain)) req.Headers.Add("X-Origin-Domain", domain);
                    using (var resp = await HttpClientProvider.NavData.SendAsync(req).ConfigureAwait(false))
                    {
                        bool keyValid = resp.StatusCode != HttpStatusCode.Unauthorized
                                     && resp.StatusCode != HttpStatusCode.Forbidden;
                        if (updateFlags)
                        {
                            IsReachable = true;
                            IsKeyValid  = keyValid;
                            if (navStatus != null && !string.IsNullOrEmpty(navStatus.AiracCycle))
                            {
                                AiracCycle      = navStatus.AiracCycle;
                                AiracValidUntil = navStatus.AiracValidUntil;
                                NavDataCache.SyncAirac(AiracCycle, AiracValidUntil);
                            }
                        }
                        return new NavApiTestResult { Reachable = true, KeyValid = keyValid, NavStatus = navStatus };
                    }
                }
            }
            catch { return new NavApiTestResult { Reachable = false }; }
        }

        // ── Internal ──────────────────────────────────────────────────────────────

        private static NavAirportCache GetCache(string icao)
        {
            if (string.IsNullOrWhiteSpace(icao)) return null;
            var task = _cache.GetOrAdd(icao.ToUpperInvariant(), k => LoadAirportAsync(k));
            try   { return task.GetAwaiter().GetResult(); }
            catch { return null; }
        }

        private static async Task<NavAirportCache> LoadAirportAsync(string icao)
        {
            // ── SQLite cache ──────────────────────────────────────────────────────
            string cached = NavDataCache.TryGet("block", icao);
            if (cached != null)
            {
                var hit = JsonConvert.DeserializeObject<NavAirportCache>(cached);
                if (hit?.Runways != null)
                {
                    // Info.Freqs == null means the entry was cached before the API
                    // enrichment (airportdb: city, iata, freqs).  Bust and re-fetch.
                    if (hit.Info?.Freqs != null)
                    {
                        if (hit.Runways.Count > 0 || hit.Taxiways?.Count > 0) IsReachable = true;
                        return hit;
                    }
                    NavDataCache.Bust("block", icao);
                }
            }

            // ── API ───────────────────────────────────────────────────────────────
            string baseUrl = AppConfig.NavDataApiUrlEffective.TrimEnd('/');

            var tRunways    = FetchAsync<NavRunwaysResponse>   ($"{baseUrl}/airport/{icao}/runways/");
            var tTaxiways   = FetchAsync<NavTaxiwaysResponse>  ($"{baseUrl}/airport/{icao}/taxiways/");
            var tJoins      = FetchAsync<NavTaxiwayJoinsResponse>($"{baseUrl}/airport/{icao}/taxiway-joins/");
            var tParkings   = FetchAsync<NavParkingsResponse>  ($"{baseUrl}/airport/{icao}/parkings/");
            var tHoldShorts = FetchAsync<NavHoldShortResponse> ($"{baseUrl}/airport/{icao}/holdshort/");
            var tApproaches = FetchAsync<NavApproachesResponse>($"{baseUrl}/airport/{icao}/approaches/");
            var tInfo       = FetchAsync<NavAirportInfo>       ($"{baseUrl}/airport/{icao}/");

            await Task.WhenAll(tRunways, tTaxiways, tJoins, tParkings, tHoldShorts, tApproaches, tInfo)
                      .ConfigureAwait(false);

            var cache = new NavAirportCache
            {
                Runways    = tRunways.Result?.Runways       ?? new List<NavRunway>(),
                Taxiways   = tTaxiways.Result?.Taxiways     ?? new List<NavTaxiway>(),
                Joins      = tJoins.Result?.Joins           ?? new List<NavTaxiwayJoin>(),
                JoinsVersion = tJoins.Result?.Version,
                JoinsStats   = tJoins.Result?.Stats,
                Parkings   = tParkings.Result?.Parkings     ?? new List<NavParking>(),
                HoldShorts = tHoldShorts.Result?.Holdshort  ?? new List<NavHoldShort>(),
                Approaches = tApproaches.Result?.Approaches ?? new List<NavApproach>(),
                Info       = tInfo.Result,
            };

            if (cache.Runways.Count > 0 || cache.Taxiways.Count > 0)
            {
                IsReachable = true;
                NavDataCache.Store("block", icao, JsonConvert.SerializeObject(cache));
            }

            return cache;
        }

        private static async Task<T> FetchAsync<T>(string url) where T : class
        {
            try
            {
                using (var resp = await NavDataRequest.GetAsync(url).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) return null;
                    string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    return JsonConvert.DeserializeObject<T>(json);
                }
            }
            catch { return null; }
        }

        // ── Airspaces ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Radio que declara el servidor en la última respuesta buena. Era 200 nm hasta el aviso
        /// de NavData del 29/09/2026 y desde entonces son **54 nm**; lo lee el muestreo de ruta
        /// (`AirspaceRouteSampler`) para saber cada cuánto pedir. Si todavía no hemos hablado con
        /// el servidor se usa el valor por defecto.
        /// </summary>
        public static double LastAirspaceRadiusNm { get; private set; } = AirspaceRouteSampler.DefaultRadiusNm;

        /// <summary>
        /// Hasta cuándo no volver a pedir espacios aéreos **de cada punto**, según la cabecera
        /// `Retry-After` del 503. Es por punto y no global a propósito: medido en vivo el
        /// 29/09/2026, de 16 muestras de una ruta SKCG→KBOS **12 devolvían 503 y 4 respondían**
        /// (las que el servidor tenía en caché) — con un bloqueo global, el primer 503 dejaría sin
        /// pedir los otros 15 puntos de la ruta durante cinco minutos.
        /// </summary>
        private static readonly ConcurrentDictionary<string, DateTime> _airspaceRetryAfterUtc
            = new ConcurrentDictionary<string, DateTime>();

        public static async Task<NavAirspacesResult> GetAirspacesAsync(double lat, double lon)
        {
            // Bucket to nearest integer degree to maximise cache hits across nearby calls
            string tileKey = $"{(int)Math.Round(lat)}:{(int)Math.Round(lon)}";

            // 1 — session in-memory
            if (_airspaceMemCache.TryGetValue(tileKey, out var memHit))
                return new NavAirspacesResult { Airspaces = memHit, RadiusNm = LastAirspaceRadiusNm };

            // 2 — SQLite persistent (7-day TTL)
            List<NavAirspace> fromDb = null;
            string cachedJson = NavDataCache.TryGetAirspace(tileKey);
            if (cachedJson != null)
            {
                fromDb = JsonConvert.DeserializeObject<List<NavAirspace>>(cachedJson);
                if (fromDb != null)
                {
                    _airspaceMemCache[tileKey] = fromDb;
                    return new NavAirspacesResult { Airspaces = fromDb, RadiusNm = LastAirspaceRadiusNm };
                }
            }

            // 503 con Retry-After: el servidor ya nos ha dicho cuándo volver **para este punto**.
            // Se devuelve lo que tuviéramos marcado como NO DISPONIBLE — nunca como "aquí no hay
            // espacios aéreos", que es justo lo que dejó el cielo vacío durante 2,5 meses según su
            // aviso. Los demás puntos de la ruta siguen su camino.
            if (_airspaceRetryAfterUtc.TryGetValue(tileKey, out var until) && DateTime.UtcNow < until)
                return Unavailable(fromDb);

            // 3 — HTTP fetch. La cobertura la declara el servidor (`radius_nm`), no la suponemos.
            try
            {
                string url = $"{AppConfig.NavDataApiUrlEffective.TrimEnd('/')}/airspaces/" +
                             $"?lat={lat.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)}" +
                             $"&lon={lon.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)}";
                using (var resp = await NavDataRequest.GetAsync(url).ConfigureAwait(false))
                {
                    if (resp.StatusCode == HttpStatusCode.ServiceUnavailable)
                    {
                        // La cabecera puede venir como Delta (segundos) o como Date (absoluta).
                        var retry = resp.Headers.RetryAfter;
                        TimeSpan wait = TimeSpan.Zero;
                        if (retry?.Delta is TimeSpan delta)          wait = delta;
                        else if (retry?.Date is DateTimeOffset when) wait = when - DateTimeOffset.UtcNow;

                        if (wait <= TimeSpan.Zero)            wait = TimeSpan.FromMinutes(5);
                        if (wait < TimeSpan.FromMinutes(1))   wait = TimeSpan.FromMinutes(1);
                        if (wait > TimeSpan.FromHours(1))     wait = TimeSpan.FromHours(1);
                        _airspaceRetryAfterUtc[tileKey] = DateTime.UtcNow + wait;
                        return Unavailable(fromDb);
                    }
                    if (!resp.IsSuccessStatusCode)
                        return Unavailable(fromDb);

                    string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var parsed  = JsonConvert.DeserializeObject<NavAirspacesResponse>(json);
                    if (parsed == null) return Unavailable(fromDb);

                    if (parsed.RadiusNm > 0) LastAirspaceRadiusNm = parsed.RadiusNm;

                    // Respondió: este punto deja de estar bloqueado.
                    _airspaceRetryAfterUtc.TryRemove(tileKey, out _);

                    var list = parsed.Airspaces ?? new List<NavAirspace>();
                    if (list.Count > 0)
                    {
                        _airspaceMemCache[tileKey] = list;
                        // A disco sólo lo COMPLETO: guardar 7 días una respuesta truncada
                        // convertiría una truncadura puntual en una falta permanente.
                        if (!parsed.Partial)
                            NavDataCache.StoreAirspace(tileKey, JsonConvert.SerializeObject(list));
                    }
                    return new NavAirspacesResult
                    {
                        Airspaces  = list,
                        RadiusNm   = LastAirspaceRadiusNm,
                        Partial    = parsed.Partial,
                        Source     = parsed.Source,
                        Capped     = parsed.Capped,
                        Countries  = parsed.Countries ?? new List<string>(),
                    };
                }
            }
            catch { return Unavailable(fromDb); }
        }

        /// <summary>Sin datos frescos: puede llevar encima lo último que supimos, pero el llamante
        /// tiene que poder distinguirlo de «el servidor dice que aquí no hay nada».</summary>
        private static NavAirspacesResult Unavailable(List<NavAirspace> known)
            => new NavAirspacesResult
            {
                Airspaces   = known ?? new List<NavAirspace>(),
                Unavailable = true,
                RadiusNm    = LastAirspaceRadiusNm,
            };

        // ── Cabin Announcements ───────────────────────────────────────────────────

        public static async Task<byte[]> FetchBytesAsync(string path)
        {
            try
            {
                string url = AppConfig.NavDataApiUrlEffective.TrimEnd('/') + "/" + path.TrimStart('/');
                using (var response = await NavDataRequest.GetAsync(url).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode) return null;
                    return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                }
            }
            catch { return null; }
        }

        public static async Task<BriefingCheckResult> CheckAnnouncementAsync(string phase, string lang)
        {
            try
            {
                string url = AppConfig.NavDataApiUrlEffective.TrimEnd('/')
                    + "/briefing/check/?phase=" + phase + "&lang=" + lang;
                using (var response = await NavDataRequest.GetAsync(url).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode) return null;
                    string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var obj = JObject.Parse(json);
                    return new BriefingCheckResult
                    {
                        Available = obj["available"]?.Value<bool>() ?? false,
                        Version   = obj["version"]?.ToString()     ?? "unknown",
                    };
                }
            }
            catch { return null; }
        }
    }

    /// <summary>
    /// Resultado de pedir espacios aéreos alrededor de un punto.
    ///
    /// Existe para que «no pude preguntar» y «aquí no hay nada» **no se confundan**: el cliente
    /// recibía una lista vacía en los dos casos, y durante una caída del upstream eso se pintaba
    /// como un cielo sin espacios aéreos. `Unavailable` significa que no hay datos frescos; puede
    /// traer encima lo último conocido.
    /// </summary>
    internal sealed class NavAirspacesResult
    {
        public List<NavAirspace> Airspaces { get; set; } = new List<NavAirspace>();

        /// <summary>Cobertura que declara el servidor para esta consulta (`radius_nm`).</summary>
        public double RadiusNm { get; set; }

        /// <summary>La respuesta llegó truncada (`partial`): es válida pero falta contenido.</summary>
        public bool Partial { get; set; }

        /// <summary>No hay datos frescos (503, error de red o `Retry-After` en curso).</summary>
        public bool Unavailable { get; set; }

        /// <summary>`"local"` (índice por país) u `"openaip_api"` (respaldo).</summary>
        public string Source { get; set; }

        /// <summary>Se recortó por número máximo de espacios; `RadiusNm` es el valor garantizado.</summary>
        public bool Capped { get; set; }

        /// <summary>Países que aportan espacios a esta respuesta.</summary>
        public List<string> Countries { get; set; } = new List<string>();
    }
}
