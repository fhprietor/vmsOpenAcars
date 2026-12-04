using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Services
{
    /// <summary>
    /// **TechLog v1 — solo lectura** (VHOLAR, 04/12/2026). Consulta si la aeronave del piloto es
    /// despachable y devuelve el motivo. El parseo vive en `Helpers/TechLogContract`, que es puro y
    /// tiene los dos cuerpos reales como casos de prueba.
    ///
    /// Reglas del contrato que se respetan aquí:
    /// - **Nunca lanza**: si el endpoint no está, el piloto vuela igual (§6). Un fallo devuelve
    ///   `Badge = None` y una línea para el registro.
    /// - **La base es la de la aerolínea** (`vms_api_url`), no un servicio central, y **acaba en `/`**:
    ///   por eso la ruta se concatena como `{base}api/techlog/...`, igual que hace `ApiService` con
    ///   `{base}api/user`. Concatenar `/api/techlog` daría `//api` (§2).
    /// - **Se usa la clave resuelta** (`AppConfig.VmsApiKey`: la del login), nunca `ConfigurationManager`:
    ///   leer la del `.config` fue exactamente el 401 de la 1.0.3.
    /// - **Caché de 60 s** (§3): el estado cambia al aceptarse un PIREP.
    /// - **401/403/404/400 no se reintentan** y **429 espera** (§5).
    /// </summary>
    internal static class TechLogService
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<int, CachedStatus> Cache = new Dictionary<int, CachedStatus>();

        private sealed class CachedStatus
        {
            public DateTime FetchedUtc;
            public TechLogStatus Status;
        }

        /// <summary>Consulta el estado, con caché de <see cref="TechLogContract.CacheSeconds"/>. Nunca lanza.</summary>
        internal static async Task<TechLogStatus> GetAsync(string baseUrl, string apiKey, int aircraftId)
        {
            TechLogStatus cached = TryGetCached(aircraftId);
            if (cached != null) return cached;

            var none = new TechLogStatus { Badge = TechLogBadge.None, Summary = string.Empty };
            if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(apiKey) || aircraftId <= 0)
                return none;

            try
            {
                string url = baseUrl.TrimEnd('/') + "/api/techlog/aircraft/" + aircraftId;

                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
                {
                    http.DefaultRequestHeaders.Add("x-api-key", apiKey);
                    http.DefaultRequestHeaders.Add("Accept", "application/json");

                    using (var response = await http.GetAsync(url).ConfigureAwait(false))
                    {
                        string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                        if (!response.IsSuccessStatusCode)
                        {
                            // Sin badge y con el motivo en el registro. No se cachea: un 403 puede
                            // resolverse reservando el avión y un 429 en un minuto.
                            none.Summary = TechLogContract.DescribeError((int)response.StatusCode, body);
                            return none;
                        }

                        TechLogStatus status = TechLogContract.Parse(body);
                        if (status.IsUsable) Store(aircraftId, status);
                        return status;
                    }
                }
            }
            catch (Exception ex)
            {
                // Caída, timeout o DNS: el vuelo sigue. El mensaje va al registro, no a un diálogo.
                none.Summary = "TechLog: no se pudo consultar (" + ex.GetType().Name + ")";
                return none;
            }
        }

        /// <summary>
        /// Envía un reporte de defecto (§4). **Nunca lanza** y **no reintenta** (§5): un 429 espera y avisa,
        /// y un 201 invalida la caché porque el estado del avión puede haber cambiado. El llamador decide
        /// si insiste; aquí solo se informa del resultado.
        /// </summary>
        internal static async Task<TechLogReportResult> ReportAsync(
            string baseUrl, string apiKey, int aircraftId, string system, string description, bool noGo)
        {
            var result = new TechLogReportResult();

            string invalid = TechLogReportContract.Validate(system, description);
            if (invalid != null) { result.Error = invalid; return result; }
            if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(apiKey) || aircraftId <= 0)
            { result.Error = "TechLog no configurado"; return result; }

            try
            {
                string url = baseUrl.TrimEnd('/') + "/api/techlog/aircraft/" + aircraftId + "/report";

                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
                {
                    http.DefaultRequestHeaders.Add("x-api-key", apiKey);
                    http.DefaultRequestHeaders.Add("Accept", "application/json");

                    var content = new StringContent(
                        TechLogReportContract.BuildBody(system, description, noGo),
                        System.Text.Encoding.UTF8, "application/json");

                    using (var response = await http.PostAsync(url, content).ConfigureAwait(false))
                    {
                        string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                        if (response.StatusCode == System.Net.HttpStatusCode.Created)
                        {
                            Invalidate(aircraftId);
                            return TechLogReportContract.ParseResponse(body);
                        }

                        result.Error = TechLogContract.DescribeError((int)response.StatusCode, body);
                        return result;
                    }
                }
            }
            catch (Exception ex)
            {
                result.Error = "No se pudo enviar el reporte (" + ex.GetType().Name + ")";
                return result;
            }
        }
        /// <summary>Olvida lo cacheado de una aeronave (antes de prefilar, o al aceptar un reporte).</summary>
        internal static void Invalidate(int aircraftId)
        {
            lock (Gate) { Cache.Remove(aircraftId); }
        }

        private static TechLogStatus TryGetCached(int aircraftId)
        {
            lock (Gate)
            {
                CachedStatus entry;
                if (!Cache.TryGetValue(aircraftId, out entry)) return null;
                if ((DateTime.UtcNow - entry.FetchedUtc).TotalSeconds > TechLogContract.CacheSeconds) return null;
                return entry.Status;
            }
        }

        private static void Store(int aircraftId, TechLogStatus status)
        {
            lock (Gate)
            {
                Cache[aircraftId] = new CachedStatus { FetchedUtc = DateTime.UtcNow, Status = status };
            }
        }
    }
}
