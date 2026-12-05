using System;
using System.Net.Http;
using System.Threading.Tasks;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Services
{
    /// <summary>
    /// **Trae el documento de `/api/acars/parameters`** y lo deja validado.
    ///
    /// Reglas del contrato que se respetan aquí:
    /// - `ETag` guardada y `If-None-Match`: un **304** es la respuesta normal y reutiliza el documento.
    /// - **No se cachea más de `max-age=300`**; vencido, se vuelve a preguntar con la misma `ETag`.
    /// - Se consulta **al arrancar y antes de prefilar**, nunca en vuelo: cambiar la política a mitad de
    ///   un vuelo produciría notas incoherentes.
    /// - **Nunca lanza.** Sin endpoint, `500` o `503`, el cliente vuela con sus valores de compilación y
    ///   lo dice **una vez** en el registro.
    /// - `401` no se reintenta: la clave no vale.
    ///
    /// El documento que devuelve **no se aplica aquí**: lo valida quien lo pide (`AcarsParameters.Validate`)
    /// y decide si se usa o se cae a compilación con aviso.
    /// </summary>
    internal static class AcarsParametersService
    {
        /// <summary>Lo que hay que anotar en el registro de esta consulta, o `null` si no hay nada.</summary>
        internal static string LastNote { get; private set; }

        private static readonly object Gate = new object();
        private static AcarsParameters _cached;
        private static string _etag;
        private static DateTime _fetchedUtc = DateTime.MinValue;
        private static bool _unavailableLogged;

        /// <summary>Segundos que vale un documento. El servidor manda 300; no se alarga.</summary>
        internal const int MaxCacheSeconds = 300;

        /// <summary>
        /// Pide el documento, con caché y `ETag`. Devuelve `null` si no se pudo, y deja el motivo en
        /// <see cref="LastNote"/>. **Nunca lanza.**
        /// </summary>
        internal static async Task<AcarsParameters> GetAsync(string baseUrl, string apiKey, bool forceRefresh = false)
        {
            LastNote = null;

            if (!forceRefresh)
            {
                AcarsParameters cached = TryGetCached();
                if (cached != null) return cached;
            }

            if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(apiKey))
                return null;

            try
            {
                string url = baseUrl.TrimEnd('/') + "/api/acars/parameters";

                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
                {
                    http.DefaultRequestHeaders.Add("x-api-key", apiKey);
                    http.DefaultRequestHeaders.Add("Accept", "application/json");

                    lock (Gate)
                    {
                        if (!string.IsNullOrEmpty(_etag)) http.DefaultRequestHeaders.TryAddWithoutValidation("If-None-Match", _etag);
                    }

                    using (var response = await http.GetAsync(url).ConfigureAwait(false))
                    {
                        // 304: el documento no cambió. Se reutiliza y se refresca la marca de tiempo.
                        if ((int)response.StatusCode == 304)
                        {
                            lock (Gate)
                            {
                                _fetchedUtc = DateTime.UtcNow;
                                if (_cached != null) return _cached;
                            }
                            LastNote = "parámetros: 304 sin documento en caché";
                            return null;
                        }

                        if (!response.IsSuccessStatusCode)
                        {
                            LastNote = DescribeStatus((int)response.StatusCode);
                            return null;
                        }

                        string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        AcarsParameters parsed = AcarsParameters.Parse(body);
                        if (parsed == null)
                        {
                            LastNote = "parámetros: respuesta ilegible";
                            return null;
                        }

                        string etag = response.Headers.ETag?.Tag;
                        lock (Gate)
                        {
                            _cached = parsed;
                            _etag = etag;
                            _fetchedUtc = DateTime.UtcNow;
                            _unavailableLogged = false;
                        }

                        return parsed;
                    }
                }
            }
            catch (Exception ex)
            {
                // Caída, timeout o DNS: el vuelo sigue con los valores de compilación. Se dice **una vez**
                // por sesión para no llenar el registro en cada arranque.
                lock (Gate)
                {
                    if (!_unavailableLogged)
                    {
                        _unavailableLogged = true;
                        LastNote = "parámetros: sin servicio (" + ex.GetType().Name + "), se usan los de compilación";
                    }
                }
                return null;
            }
        }

        /// <summary>Vigente si no han pasado más de <see cref="MaxCacheSeconds"/> y hay documento.</summary>
        private static AcarsParameters TryGetCached()
        {
            lock (Gate)
            {
                if (_cached == null) return null;
                if ((DateTime.UtcNow - _fetchedUtc).TotalSeconds > MaxCacheSeconds) return null;
                return _cached;
            }
        }

        /// <summary>La última revisión aplicada, para el registro del vuelo. `null` si nunca hubo documento.</summary>
        internal static string CurrentRevision
        {
            get { lock (Gate) { return _cached?.Revision; } }
        }

        /// <summary>Olvida lo cacheado. Para las pruebas o para forzar una consulta antes de prefilar.</summary>
        internal static void Invalidate()
        {
            lock (Gate) { _cached = null; _etag = null; _fetchedUtc = DateTime.MinValue; }
        }

        private static string DescribeStatus(int status)
        {
            switch (status)
            {
                case 401: return "parámetros: la clave del piloto no es válida";
                case 403: return "parámetros: sin acceso a los parámetros de la aerolínea";
                case 404: return "parámetros: la instalación no expone /api/acars/parameters";
                case 429: return "parámetros: demasiadas peticiones, se usan los de compilación";
                default: return "parámetros: HTTP " + status + ", se usan los de compilación";
            }
        }
    }
}
