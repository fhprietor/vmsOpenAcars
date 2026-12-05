using System;
using Newtonsoft.Json.Linq;

namespace vmsOpenAcars.Helpers
{
    /// <summary>Estado del badge de aeronavegabilidad.</summary>
    internal enum TechLogBadge
    {
        /// <summary>Sin datos: endpoint apagado, caído o la aeronave no está accesible.</summary>
        None = 0,
        /// <summary>Despachable.</summary>
        Green = 1,
        /// <summary>Solo avisos: se puede volar, pero algo conviene saber.</summary>
        Amber = 2,
        /// <summary>No despachable: hay un blocker.</summary>
        Red = 3,
    }

    /// <summary>Lo que el cliente necesita de `GET /api/techlog/aircraft/{id}`.</summary>
    internal sealed class TechLogStatus
    {
        public TechLogBadge Badge;
        /// <summary>Texto para el piloto: el motivo si es rojo, el aviso si es ámbar.</summary>
        public string Summary;
        public bool Dispatchable;
        public bool OverrideAvailable;
        public string Registration;
        public string AircraftType;
        public double HealthPct;
        public double ConsumptionFactor;

        public bool IsUsable => Badge != TechLogBadge.None;
    }

    /// <summary>Lo que devuelve un `POST …/report` correcto (201), verificado el 04/12/2026.</summary>
    internal sealed class TechLogReportResult
    {
        public bool Ok;
        public int ReportId;
        /// <summary>`null` si el reporte no era NO-GO: solo abre entrada inmediata con `no_go: true`.</summary>
        public int? EntryId;
        public bool Dispatchable;
        /// <summary>Motivo del fallo, si `Ok` es false.</summary>
        public string Error;
    }

    /// <summary>
    /// **El reporte de defecto** (`POST /api/techlog/aircraft/{id}/report`, §4).
    ///
    /// Verificado contra el servicio real el 04/12/2026 en el avión de pruebas HK6247:
    /// `POST` con una descripción de 5 caracteres devuelve **400** con
    /// `details: "The description must be at least 10 characters."`, **sin crear nada**; y con un cuerpo
    /// válido y `no_go: false` devuelve **201** `{"report_id":1,"status":"pending","entry_id":null,
    /// "dispatchable":false}` —el `false` es el blocker previo del avión, no el reporte—.
    /// </summary>
    internal static class TechLogReportContract
    {
        internal const int DescriptionMin = 10;
        internal const int DescriptionMax = 1000;
        internal const int ReportsPerDay = 3;

        /// <summary>Cuerpo del POST. `system` vacío va como `"00"`, que es lo que pide §4.</summary>
        internal static string BuildBody(string system, string description, bool noGo)
        {
            string ata = string.IsNullOrWhiteSpace(system) ? "00" : system.Trim();
            var payload = new JObject
            {
                ["system"] = ata,
                ["description"] = (description ?? string.Empty).Trim(),
                ["no_go"] = noGo,
            };
            return payload.ToString(Newtonsoft.Json.Formatting.None);
        }

        /// <summary>Valida antes de salir a la red. Devuelve `null` si todo está bien.</summary>
        internal static string Validate(string system, string description)
        {
            string ata = (system ?? string.Empty).Trim();
            if (ata.Length > 0 && (ata.Length < 2 || ata.Length > 8))
                return "El sistema (ATA) debe tener entre 2 y 8 caracteres. Si no lo sabes, déjalo vacío.";

            string text = (description ?? string.Empty).Trim();
            if (text.Length < DescriptionMin)
                return "La descripción necesita al menos " + DescriptionMin + " caracteres.";
            if (text.Length > DescriptionMax)
                return "La descripción no puede pasar de " + DescriptionMax + " caracteres.";
            return null;
        }

        /// <summary>Lee un 201. Nunca lanza.</summary>
        internal static TechLogReportResult ParseResponse(string json)
        {
            var result = new TechLogReportResult();
            if (string.IsNullOrWhiteSpace(json)) { result.Error = "respuesta vacía"; return result; }

            try
            {
                JObject root = JObject.Parse(json);
                result.ReportId = root["report_id"]?.Value<int>() ?? 0;
                JToken entry = root["entry_id"];
                result.EntryId = (entry == null || entry.Type == JTokenType.Null)
                    ? (int?)null
                    : entry.Value<int>();
                result.Dispatchable = root["dispatchable"]?.Value<bool>() ?? false;
                result.Ok = result.ReportId > 0;
                if (!result.Ok) result.Error = "respuesta sin report_id";
                return result;
            }
            catch
            {
                result.Ok = false;
                result.Error = "respuesta ilegible";
                return result;
            }
        }
    }
    /// <summary>
    /// **El contrato de TechLog v1** (VHOLAR, 04/12/2026). Puro y defensivo: un campo nuevo del servidor
    /// no rompe nada (§7), y un cuerpo inesperado devuelve `None` en vez de lanzar.
    ///
    /// Las dos formas están **verificadas contra el servicio real** el 04/12/2026, y son las que usan
    /// los tests:
    ///
    /// Sano (N676VH, id 94): `dispatchable: true`, `blockers: []`, `warnings: []`,
    /// `airframe: {fh_total: 4.17, cycles_total: 1, health_pct: 46.67, consumption_factor: 1.08}`.
    ///
    /// No despachable (HK6247, id 4, entrada TEST-NOGO #5):
    /// `dispatchable: false`, `blockers[0].code = "nogo"`, `overridable: true`,
    /// y `open_entries[0].severity = "nogo"`, `mel_category: null`.
    ///
    /// **Lo que el servidor no dice y hay que saber**: el `type` del techlog **no sirve para comparar
    /// aviones** (N676VH es `B77F` aquí y `B77L` en el PIREP: el mismo avión con dos nombres, el caso
    /// de la 1.0.4). Se compara por `id`.
    /// **`health_pct` es el MÍNIMO de vida restante entre componentes** (VHOLAR, 05/12/2026): 50 significa que la pieza más gastada va por la mitad, y en HK6247 es la línea base de la flota (`fh_total: 0` = ningún PIREP aplicado al libro). **No bloquea ni avisa por sí solo** —los degradados salen en `warnings` por debajo del 15 %—, así que el badge no se pone rojo por salud: manda `dispatchable`. La lectura de «célula sin historial» que se escribió aquí el 04/12/2026 era **incorrecta**; la consecuencia práctica no cambia, pero el porqué sí.
    /// </summary>
    internal static class TechLogContract
    {
        /// <summary>Minutos que vale una respuesta. El contrato pide 60–120 s; el estado cambia al aceptarse un PIREP.</summary>
        internal const int CacheSeconds = 60;

        /// <summary>Lee un 200 de `GET /api/techlog/aircraft/{id}`. Nunca lanza.</summary>
        internal static TechLogStatus Parse(string json)
        {
            var status = new TechLogStatus { Badge = TechLogBadge.None, Summary = string.Empty };
            if (string.IsNullOrWhiteSpace(json)) return status;

            // **Todo** el parseo va dentro del try. Lo demostraron los tests: `health_pct` llega como
            // `46.67` (un doble) y pedirlo con `Value<int>()` lanza, y `blockers` puede no ser un array.
            // El contrato es explícito —«nunca lanza»—, así que un campo con otra forma devuelve None.
            try
            {
            JObject root = JObject.Parse(json);

            JToken aircraft = root["aircraft"];
            status.Registration = aircraft?["registration"]?.ToString();
            status.AircraftType = aircraft?["type"]?.ToString();

            JToken airframe = root["airframe"];
            status.HealthPct = airframe?["health_pct"]?.Value<double>() ?? 0.0;
            status.ConsumptionFactor = airframe?["consumption_factor"]?.Value<double>() ?? 1.0;

            // Sin `dispatchable` no hay dato (**None**), no un avión bloqueado: `{}` o una respuesta
            // recortada no pueden pintar el badge rojo.
            JToken dispatchable = root["dispatchable"];
            if (dispatchable == null || dispatchable.Type == JTokenType.Null)
                return status;

            status.Dispatchable = dispatchable.Value<bool>();
            status.OverrideAvailable = root["override_available"]?.Value<bool>() ?? false;

            // El mensaje del blocker **ya trae el código** entre paréntesis ("… (TEST-NOGO)"), así que
            // no se añade `open_entries[].code` al lado: se repetiría.
            string blocker = FirstMessage(root["blockers"]);
            string warning = FirstMessage(root["warnings"]);

            if (!status.Dispatchable)
            {
                bool overridable = AsArray(root["blockers"])?.First?["overridable"]?.Value<bool>() ?? false;
                status.Badge = TechLogBadge.Red;
                status.Summary = string.IsNullOrEmpty(blocker)
                    ? "No despachable"
                    : blocker;
                if (overridable) status.Summary += " · el piloto puede pedir un override al staff";
            }
            else if (!string.IsNullOrEmpty(warning))
            {
                status.Badge = TechLogBadge.Amber;
                status.Summary = warning;
            }
            else
            {
                status.Badge = TechLogBadge.Green;
                status.Summary = "Despachable";
            }

            return status;
            }
            catch
            {
                return new TechLogStatus { Badge = TechLogBadge.None, Summary = string.Empty };
            }
        }

        /// <summary>
        /// Traduce una respuesta de error a un estado **sin badge** con un motivo para el registro.
        /// No reintenta nada (§5): 401 es clave inválida, 403/404/400 son de estado o datos, y 429
        /// espera. Un fallo del endpoint **nunca** debe impedir volar (§6).
        /// </summary>
        internal static string DescribeError(int httpStatus, string body)
        {
            string detail = ExtractErrorDetail(body);

            switch (httpStatus)
            {
                case 401: return "TechLog: la clave del piloto no es válida; vuelve a iniciar sesión";
                case 403: return "TechLog: esta aeronave no está asignada a ti (ni reservada ni aparcada aquí)";
                case 404: return "TechLog: la aeronave no existe en el servidor";
                case 400: return "TechLog: petición rechazada — " + detail;
                case 429: return "TechLog: demasiadas peticiones; espera unos minutos";
                default:  return "TechLog: HTTP " + httpStatus + (string.IsNullOrEmpty(detail) ? "" : " — " + detail);
            }
        }

        /// <summary>
        /// El texto de error, que llega en **tres** formas distintas según el caso (§5): `details` en las
        /// excepciones de phpVMS, `errors.description[]` en la validación, y `message` en el throttle.
        /// </summary>
        internal static string ExtractErrorDetail(string body)
        {
            if (string.IsNullOrWhiteSpace(body)) return string.Empty;

            JObject root;
            try { root = JObject.Parse(body); }
            catch { return body.Length > 160 ? body.Substring(0, 160) : body; }

            try
            {
            string detail = root["details"]?.ToString();
            if (string.IsNullOrEmpty(detail)) detail = root["error"]?["message"]?.ToString();
            if (string.IsNullOrEmpty(detail)) detail = root["message"]?.ToString();
            if (string.IsNullOrEmpty(detail)) detail = (root["description"] as JArray)?.First?.ToString();
            if (string.IsNullOrEmpty(detail)) detail = root["error"]?.ToString();
            if (string.IsNullOrEmpty(detail)) detail = root["title"]?.ToString();

            if (string.IsNullOrEmpty(detail)) return string.Empty;
            return detail.Length > 160 ? detail.Substring(0, 160) : detail;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static JArray AsArray(JToken token)
        {
            var array = token as JArray;
            return array;
        }

        private static string FirstMessage(JToken token)
        {
            JArray array = AsArray(token);
            return array?.First?["message"]?.ToString() ?? string.Empty;
        }
    }
}
