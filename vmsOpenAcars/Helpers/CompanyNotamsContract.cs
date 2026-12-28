using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace vmsOpenAcars.Helpers
{
    /// <summary>Un aviso de la aerolínea (company NOTAM) tal como lo publica phpVMS.</summary>
    internal sealed class CompanyNotam
    {
        internal long Id { get; set; }
        internal string Reference { get; set; }
        internal string Title { get; set; }
        internal string Body { get; set; }
        internal string Severity { get; set; }
        internal DateTime? StartsAt { get; set; }
        internal DateTime? EndsAt { get; set; }
        internal DateTime? UpdatedAt { get; set; }

        /// <summary>
        /// «¿Sigue vigente ahora?» con las dos fechas del contrato, **solo** para una copia que se
        /// reutiliza sin red: la respuesta fresca del servidor ya viene filtrada y no se toca. Sin
        /// fecha no se descarta nada (el contrato dice «vacío = sin límite»).
        /// </summary>
        internal bool IsVisibleAt(DateTime utcNow)
        {
            if (StartsAt.HasValue && StartsAt.Value > utcNow) return false;
            if (EndsAt.HasValue && EndsAt.Value <= utcNow) return false;
            return true;
        }
    }

    /// <summary>El documento `company_notams` completo (`version`, `generated_at`, `count`, `data`).</summary>
    internal sealed class CompanyNotamsDocument
    {
        internal string Version { get; set; }
        internal DateTime? GeneratedAt { get; set; }
        internal int Count { get; set; }
        internal List<CompanyNotam> Data { get; set; } = new List<CompanyNotam>();

        /// <summary>El JSON recibido, para guardar la última copia y poder reutilizarla sin red.</summary>
        internal string RawJson { get; set; }

        /// <summary>
        /// Copia con los avisos que siguen vigentes en <paramref name="utcNow"/>. **Conserva el orden
        /// del servidor**: el contrato ya lo entrega (crítico → precaución → información y, dentro de
        /// cada severidad, inicio más reciente primero); el cliente no reordena.
        /// </summary>
        internal CompanyNotamsDocument VisibleAt(DateTime utcNow)
        {
            var copy = new CompanyNotamsDocument
            {
                Version = Version,
                GeneratedAt = GeneratedAt,
                RawJson = RawJson
            };
            if (Data != null)
            {
                foreach (CompanyNotam notam in Data)
                {
                    if (notam != null && notam.IsVisibleAt(utcNow)) copy.Data.Add(notam);
                }
            }
            copy.Count = copy.Data.Count;
            return copy;
        }
    }

    /// <summary>
    /// **El contrato de `company_notams`** — el mismo documento que devuelve
    /// `GET /api/acars/company-notams` y que el login añade en su respuesta 200 (VHOLAR, respuesta 34,
    /// 28/12/2026).
    ///
    /// Decisiones que no son de estilo:
    /// - **El campo es aditivo y nunca tumba el login**: si falta (una instalación anterior) o llega
    ///   mal formado, el login sigue siendo bueno y el cliente consulta el endpoint. Un aviso no puede
    ///   dejar al piloto sin poder entrar.
    /// - **No se reordena ni se re-filtra lo que acaba de servir el servidor**: el servidor aplica el
    ///   filtro (activo, fechas y audiencia por certificación) y el orden. El cliente solo comprueba
    ///   fechas sobre una **copia guardada**, donde la audiencia y la vigencia ya pueden haber cambiado.
    /// - Un elemento con un campo raro no invalida los demás; un `data` que no es lista sí deja el
    ///   documento como ilegible (se trata como si no hubiera llegado).
    /// </summary>
    internal static class CompanyNotamsContract
    {
        /// <summary>Interpreta el documento del endpoint. Devuelve `null` si no es un JSON legible.</summary>
        internal static CompanyNotamsDocument Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                return FromToken(JToken.Parse(json));
            }
            catch
            {
                return null; // respuesta ilegible: el arranque sigue sin avisos
            }
        }

        /// <summary>
        /// Interpreta el objeto `company_notams` que viene dentro del login. Devuelve `null` si no es
        /// un objeto; el llamador lo trata como «no vino el campo».
        /// </summary>
        internal static CompanyNotamsDocument FromToken(JToken token)
        {
            var obj = token as JObject;
            if (obj == null) return null;

            JToken dataToken = obj["data"];
            if (dataToken != null && dataToken.Type != JTokenType.Null && dataToken.Type != JTokenType.Array)
                return null;

            var document = new CompanyNotamsDocument
            {
                Version = Text(obj["version"]),
                GeneratedAt = Date(obj["generated_at"])
            };

            var data = dataToken as JArray;
            if (data != null)
            {
                foreach (JToken item in data)
                {
                    var itemObject = item as JObject;
                    if (itemObject == null) continue; // un elemento raro no invalida el resto
                    document.Data.Add(ReadNotam(itemObject));
                }
            }

            // El `count` que manda el servidor es informativo; lo que el piloto ve son las entradas
            // que aquí quedan. Se recalcula para que no pueda haber un «3 avisos» con dos tarjetas.
            document.Count = document.Data.Count;
            document.RawJson = obj.ToString(Formatting.None);
            return document;
        }

        private static CompanyNotam ReadNotam(JObject obj)
        {
            var notam = new CompanyNotam
            {
                Id = Long(obj["id"]),
                Reference = Text(obj["reference"]),
                Title = Text(obj["title"]),
                Body = Text(obj["body"]),
                Severity = Text(obj["severity"]),
                StartsAt = Date(obj["starts_at"]),
                EndsAt = Date(obj["ends_at"]),
                UpdatedAt = Date(obj["updated_at"])
            };
            return notam;
        }

        /// <summary>
        /// La clave de idioma del rótulo de severidad. Los valores del contrato son `critical`,
        /// `warning` e `info`; se aceptan también las variantes largas u otras mayúsculas.
        /// </summary>
        internal static string SeverityKey(string severity)
        {
            switch ((severity ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "critical":
                case "crit":
                    return "Notams_SeverityCritical";
                case "warning":
                case "warn":
                case "caution":
                    return "Notams_SeverityWarning";
                default:
                    return "Notams_SeverityInfo";
            }
        }

        private static string Text(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null) return null;
            return token.ToString();
        }

        private static long Long(JToken token)
        {
            long value;
            string text = Text(token);
            return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : 0;
        }

        private static DateTime? Date(JToken token)
        {
            string text = Text(token);
            if (string.IsNullOrWhiteSpace(text)) return null;

            DateTimeOffset parsed;
            if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out parsed))
                return parsed.UtcDateTime;
            return null;
        }
    }
}
