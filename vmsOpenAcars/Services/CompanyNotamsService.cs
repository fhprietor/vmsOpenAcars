using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Services
{
    /// <summary>De dónde salió el documento que se va a enseñar.</summary>
    internal enum CompanyNotamsSource
    {
        None,
        Login,
        Server,
        Cache
    }

    internal sealed class CompanyNotamsResult
    {
        internal CompanyNotamsDocument Document { get; set; }
        internal CompanyNotamsSource Source { get; set; }
        /// <summary>Motivo para el registro cuando no hubo documento o se usó la copia guardada.</summary>
        internal string Note { get; set; }

        internal int Count
        {
            get { return Document != null && Document.Data != null ? Document.Data.Count : 0; }
        }
    }

    /// <summary>
    /// **Los avisos de la aerolínea**: el documento que viene en el login (respuesta 34 de VHOLAR,
    /// 28/12/2026) y, en arranques sin login, `GET /api/acars/company-notams` con la `api_key` del
    /// piloto.
    ///
    /// Reglas:
    /// - Lo que trajo el login **manda en ese arranque**: el servidor acaba de aplicar el filtro y el
    ///   orden, y no se vuelve a preguntar lo mismo.
    /// - Sin login se consulta el endpoint. Si no contesta, se reutiliza **la última copia guardada**
    ///   (`%APPDATA%\vmsOpenAcars\company_notams.json`) y se le quitan los avisos ya caducados; el
    ///   piloto lo ve en el aviso y en el registro.
    /// - **Nunca lanza**: un fallo de red no puede impedir que arranque el ACARS.
    /// </summary>
    internal static class CompanyNotamsService
    {
        internal const string EndpointPath = "/api/acars/company-notams";
        private const int TimeoutSeconds = 10;

        private static readonly object Gate = new object();
        private static CompanyNotamsDocument _fromLogin;

        /// <summary>El motivo de la última consulta al endpoint, para el registro.</summary>
        internal static string LastFetchNote { get; private set; }

        /// <summary>`%APPDATA%\vmsOpenAcars\company_notams.json` — la última copia, por usuario.</summary>
        internal static string CachePath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "vmsOpenAcars", "company_notams.json");
            }
        }

        /// <summary>
        /// El login acaba de traer avisos (o el documento vacío). Se guarda para que lo enseñe la
        /// ventana principal y para que el próximo arranque sin red pueda reutilizarlo.
        /// </summary>
        internal static void RememberFromLogin(CompanyNotamsDocument document)
        {
            if (document == null) return;
            lock (Gate) { _fromLogin = document; }
            SaveCache(document);
        }

        /// <summary>
        /// Devuelve lo que hay que enseñar. `Document == null` significa «sin avisos y sin copia»;
        /// `Source` dice de dónde salió. **Nunca lanza.**
        /// </summary>
        internal static async Task<CompanyNotamsResult> AcquireAsync(string baseUrl, string apiKey)
        {
            CompanyNotamsDocument fromLogin;
            lock (Gate)
            {
                fromLogin = _fromLogin;
                _fromLogin = null; // solo vale para este arranque; si se vuelve a pedir, va a la red
            }

            if (fromLogin != null)
                return new CompanyNotamsResult
                {
                    Document = fromLogin,
                    Source = CompanyNotamsSource.Login
                };

            CompanyNotamsDocument fetched = await FetchAsync(baseUrl, apiKey).ConfigureAwait(false);
            if (fetched != null)
            {
                SaveCache(fetched);
                return new CompanyNotamsResult
                {
                    Document = fetched,
                    Source = CompanyNotamsSource.Server
                };
            }

            CompanyNotamsDocument cached = LoadCache();
            if (cached != null)
            {
                // La copia puede tener días: se cae lo caducado. La audiencia («ocultar a
                // certificados») no se puede decidir aquí; por eso se consulta al servidor cada
                // arranque y la copia es solo el respaldo sin conexión.
                CompanyNotamsDocument visible = cached.VisibleAt(DateTime.UtcNow);
                return new CompanyNotamsResult
                {
                    Document = visible,
                    Source = CompanyNotamsSource.Cache,
                    Note = LastFetchNote ?? "avisos: sin conexión, se usa la última copia guardada"
                };
            }

            return new CompanyNotamsResult
            {
                Document = null,
                Source = CompanyNotamsSource.None,
                Note = LastFetchNote
            };
        }

        private static async Task<CompanyNotamsDocument> FetchAsync(string baseUrl, string apiKey)
        {
            LastFetchNote = null;

            if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(apiKey))
            {
                LastFetchNote = "avisos: faltan la URL o la clave del piloto";
                return null;
            }

            try
            {
                string url = baseUrl.TrimEnd('/') + EndpointPath;

                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(TimeoutSeconds) })
                {
                    http.DefaultRequestHeaders.Add("x-api-key", apiKey);
                    http.DefaultRequestHeaders.Add("Accept", "application/json");

                    using (HttpResponseMessage response = await http.GetAsync(url).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode)
                        {
                            LastFetchNote = DescribeStatus((int)response.StatusCode);
                            return null;
                        }

                        string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        CompanyNotamsDocument document = CompanyNotamsContract.Parse(body);
                        if (document == null)
                        {
                            LastFetchNote = "avisos: respuesta ilegible";
                            return null;
                        }
                        return document;
                    }
                }
            }
            catch (Exception ex)
            {
                // Caída, timeout o DNS: se sigue con la copia guardada o sin avisos.
                LastFetchNote = "avisos: sin servicio (" + ex.GetType().Name + ")";
                return null;
            }
        }

        private static void SaveCache(CompanyNotamsDocument document)
        {
            try
            {
                if (document == null || string.IsNullOrEmpty(document.RawJson)) return;
                AtomicFile.WriteAllText(CachePath, document.RawJson, new UTF8Encoding(false));
            }
            catch
            {
                // Sin permiso de escritura se sigue: la copia es un extra, no un requisito.
            }
        }

        private static CompanyNotamsDocument LoadCache()
        {
            try
            {
                string path = CachePath;
                if (!File.Exists(path)) return null;
                return CompanyNotamsContract.Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            catch
            {
                return null;
            }
        }

        private static string DescribeStatus(int status)
        {
            switch (status)
            {
                case 401: return "avisos: la clave del piloto no es válida";
                case 403: return "avisos: sin acceso a los avisos de la aerolínea";
                case 404: return "avisos: la instalación no expone /api/acars/company-notams";
                case 429: return "avisos: demasiadas peticiones";
                default: return "avisos: HTTP " + status;
            }
        }
    }
}
