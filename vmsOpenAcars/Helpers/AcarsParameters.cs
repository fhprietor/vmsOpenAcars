using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace vmsOpenAcars.Helpers
{
    /// <summary>Una banda del documento: cota superior sobre la magnitud, puntos y rótulo.</summary>
    internal sealed class AcarsBand
    {
        /// <summary>`null` en la banda final ("el resto").</summary>
        internal double? UpTo;
        internal double Deduction;
        internal string Label;

        /// <summary>¿El valor cae en esta banda? La final lo hace siempre.</summary>
        internal bool Contains(double magnitude) => !UpTo.HasValue || magnitude <= UpTo.Value;
    }

    /// <summary>
    /// Un criterio del documento. Unos llegan con **bandas** y otros con **`params`** (la forma la decide
    /// su `id`, no el criterio: `pitch` es no monótono y no cabe en una escalera de `up_to`).
    /// </summary>
    internal sealed class AcarsCriterion
    {
        internal string Id;
        internal double Max;
        internal bool PositiveIsZero;
        internal readonly List<AcarsBand> Bands = new List<AcarsBand>();
        internal JObject Params;

        internal bool IsBandBased => Bands.Count > 0;

        /// <summary>Puntos que resta un valor, con los rótulos del servidor. `null` si el criterio no es de bandas.</summary>
        internal double DeductionFor(double magnitude, out string label)
        {
            label = null;
            if (!IsBandBased) return 0;

            if (PositiveIsZero && magnitude >= 0) magnitude = 0;
            else if (magnitude < 0) magnitude = -magnitude;

            foreach (AcarsBand band in Bands)
            {
                if (!band.Contains(magnitude)) continue;
                label = band.Label;
                return band.Deduction;
            }
            return 0;
        }

        internal double? ParamDouble(string name)
        {
            JToken token = Params?[name];
            if (token == null || token.Type == JTokenType.Null) return null;
            try { return token.Value<double>(); } catch { return null; }
        }

        internal bool? ParamBool(string name)
        {
            JToken token = Params?[name];
            if (token == null || token.Type == JTokenType.Null) return null;
            try { return token.Value<bool>(); } catch { return null; }
        }
    }

    /// <summary>
    /// **El documento de `/api/acars/parameters`** (v1), tal como lo sirve VHOLAR desde el 05/12/2026.
    ///
    /// Este tipo **no decide nada del vuelo**: lee, valida y deja el documento listo. Aplicarlo es trabajo
    /// de los evaluadores, y el orden está fijado en `Docs/CONTRATO-PARAMETROS-ACARS.md` §4.2.
    ///
    /// **Dos reglas cerradas con el servidor el 05/12/2026**, que se implementan aquí:
    ///
    /// - **`params` con claves desconocidas: se ignoran y se anotan.** v1 es aditivo; rechazar el criterio
    ///   por un campo nuevo dejaría sin puntuar a la flota que aún no ha actualizado el cliente. El
    ///   validador del servidor ya impide que un typo llegue al cable, así que una clave rara solo puede
    ///   venir de un servidor más nuevo.
    /// - **Un `id` que falta: se rechaza el conjunto entero.** Aplicar unos criterios del servidor y otros
    ///   de compilación produce una nota mezclada que no se puede explicar en el PIREP, que es para lo que
    ///   existe la `revision`.
    /// </summary>
    internal sealed class AcarsParameters
    {
        /// <summary>Los 17 `id` congelados. Si falta uno, el conjunto se rechaza.</summary>
        internal static readonly string[] KnownCriteria =
        {
            "landing_rate", "g_force", "bank", "qnh", "overspeed", "lights", "on_time",
            "pitch", "stabilized", "tdz", "centreline", "localizer", "minimums",
            "procedure_speed", "std_pressure", "engine_stab", "ivao",
        };

        /// <summary>Versión del contrato que entiende este cliente.</summary>
        internal const string SupportedVersion = "v1";

        internal string Version;
        internal string Revision;
        internal string EffectiveAt;
        internal double BaseScore = 100;

        internal readonly Dictionary<string, AcarsCriterion> Criteria =
            new Dictionary<string, AcarsCriterion>(StringComparer.Ordinal);

        /// <summary>Puntos que suma un bonus, por `id`.</summary>
        internal readonly Dictionary<string, double> Bonus = new Dictionary<string, double>(StringComparer.Ordinal);

        /// <summary>Umbral de porcentaje de tiempo del bonus `single_engine_taxi`. `null` si no viene.</summary>
        internal double? SingleEngineThresholdPct;

        internal double SingleEngineBonusPoints
        {
            get { double points; return Bonus.TryGetValue("single_engine_taxi", out points) ? points : 0; }
        }

        internal JObject Timing;
        internal JObject Fleet;
        internal JObject Ui;

        /// <summary>Lo que se anota en el registro: revisión y avisos de lo que se ignoró.</summary>
        internal readonly List<string> Notes = new List<string>();

        internal bool IsUsable { get; private set; }

        internal double? TimingDouble(string name)
        {
            JToken token = Timing?[name];
            if (token == null || token.Type == JTokenType.Null) return null;
            try { return token.Value<double>(); } catch { return null; }
        }

        internal bool? TimingBool(string name)
        {
            JToken token = Timing?[name];
            if (token == null || token.Type == JTokenType.Null) return null;
            try { return token.Value<bool>(); } catch { return null; }
        }

        /// <summary>Lee un 200. **Nunca lanza**: un cuerpo raro devuelve `null`.</summary>
        internal static AcarsParameters Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;

            try
            {
                JObject root = JObject.Parse(json);
                var parameters = new AcarsParameters
                {
                    Version = root["version"]?.ToString(),
                    Revision = root["revision"]?.ToString(),
                    EffectiveAt = root["effective_at"]?.ToString(),
                    Timing = root["timing"] as JObject,
                    Fleet = root["fleet"] as JObject,
                    Ui = root["ui"] as JObject,
                };

                JObject scoring = root["scoring"] as JObject;
                parameters.BaseScore = scoring?["base"]?.Value<double>() ?? 100;

                JArray criteria = scoring?["criteria"] as JArray;
                if (criteria != null)
                {
                    foreach (JToken item in criteria)
                    {
                        AcarsCriterion criterion = ParseCriterion(item as JObject);
                        if (criterion?.Id == null) continue;
                        parameters.Criteria[criterion.Id] = criterion;
                    }
                }

                JArray bonus = scoring?["bonus"] as JArray;
                if (bonus != null)
                {
                    foreach (JToken item in bonus)
                    {
                        string id = item?["id"]?.ToString();
                        if (id == null) continue;
                        parameters.Bonus[id] = item["points"]?.Value<double>() ?? 0;
                        if (id == "single_engine_taxi")
                            parameters.SingleEngineThresholdPct = item["threshold_pct"]?.Value<double>();
                    }
                }

                return parameters;
            }
            catch
            {
                return null;
            }
        }

        private static AcarsCriterion ParseCriterion(JObject source)
        {
            if (source == null) return null;
            string id = source["id"]?.ToString();
            if (string.IsNullOrWhiteSpace(id)) return null;

            var criterion = new AcarsCriterion
            {
                Id = id.Trim(),
                Max = source["max"]?.Value<double>() ?? 0,
                PositiveIsZero = source["positive_is_zero"]?.Value<bool>() ?? false,
                Params = source["params"] as JObject,
            };

            JArray bands = source["bands"] as JArray;
            if (bands != null)
            {
                foreach (JToken item in bands)
                {
                    JToken upTo = item?["up_to"];
                    criterion.Bands.Add(new AcarsBand
                    {
                        UpTo = (upTo == null || upTo.Type == JTokenType.Null) ? (double?)null : upTo.Value<double>(),
                        Deduction = item["deduction"]?.Value<double>() ?? 0,
                        Label = item["label"]?.ToString() ?? string.Empty,
                    });
                }
            }

            return criterion;
        }

        /// <summary>
        /// Los siete pasos de `CONTRATO-PARAMETROS-ACARS.md` §4.2, **en el mismo orden** que el servidor.
        /// Si devuelve `false`, el llamador usa los valores de compilación y lo dice en el registro.
        /// </summary>
        internal bool Validate(out List<string> errors)
        {
            errors = new List<string>();
            Notes.Clear();
            IsUsable = false;

            // 1. Versión conocida.
            if (!string.Equals(Version, SupportedVersion, StringComparison.Ordinal))
            {
                errors.Add("version desconocida: " + (Version ?? "(sin version)"));
                return false;
            }

            // 2. Los 17 id. Si falta uno, el conjunto entero se rechaza.
            var missing = new List<string>();
            foreach (string id in KnownCriteria)
                if (!Criteria.ContainsKey(id)) missing.Add(id);
            if (missing.Count > 0)
            {
                errors.Add("faltan criterios: " + string.Join(", ", missing));
                return false;
            }

            // 3. id desconocido: se ignora y se anota.
            var unknown = new List<string>();
            foreach (string id in Criteria.Keys)
                if (Array.IndexOf(KnownCriteria, id) < 0) unknown.Add(id);
            if (unknown.Count > 0)
                Notes.Add("criterios desconocidos ignorados [" + string.Join(", ", unknown) + "]");

            // 4. Cada criterio con bandas.
            double sumMax = 0;
            foreach (KeyValuePair<string, AcarsCriterion> pair in Criteria)
            {
                AcarsCriterion criterion = pair.Value;
                if (criterion.Max < 0) { errors.Add(criterion.Id + ": max negativo"); return false; }
                sumMax += criterion.Max;

                if (!criterion.IsBandBased) continue;

                double previous = double.MinValue;
                int nulls = 0;
                foreach (AcarsBand band in criterion.Bands)
                {
                    if (band.Deduction < 0) { errors.Add(criterion.Id + ": deduction negativa"); return false; }
                    if (band.Deduction > criterion.Max) { errors.Add(criterion.Id + ": deduction > max"); return false; }
                    if (string.IsNullOrWhiteSpace(band.Label) || band.Label.Length > 20)
                    { errors.Add(criterion.Id + ": label vacío o > 20"); return false; }

                    if (!band.UpTo.HasValue) { nulls++; continue; }
                    if (band.UpTo.Value < 0) { errors.Add(criterion.Id + ": up_to negativo"); return false; }
                    if (band.UpTo.Value < previous) { errors.Add(criterion.Id + ": bandas desordenadas"); return false; }
                    previous = band.UpTo.Value;
                }

                // Exactamente una cota nula y en la última posición. Sin esto, la banda que aplica es
                // una lotería; el servidor exige lo mismo al guardar.
                if (nulls != 1 || criterion.Bands[criterion.Bands.Count - 1].UpTo.HasValue)
                {
                    errors.Add(criterion.Id + ": falta la banda final (up_to null) o no está al final");
                    return false;
                }
            }

            // 5. params: las claves desconocidas se ignoran y se anotan.
            foreach (KeyValuePair<string, AcarsCriterion> pair in Criteria)
            {
                if (pair.Value.Params == null) continue;
                foreach (JProperty property in pair.Value.Params.Properties())
                    if (Array.IndexOf(KnownParams(pair.Key), property.Name) < 0)
                        Notes.Add("params desconocidos [" + pair.Key + ":" + property.Name + "]");
            }

            // 6. Suma de max > 0.
            if (sumMax <= 0)
            {
                errors.Add("la suma de max es 0: desactivaría la puntuación entera");
                return false;
            }

            IsUsable = true;
            return true;
        }

        /// <summary>
        /// Las claves de `params` que este cliente sabe evaluar, por criterio. Una clave que no esté aquí
        /// **no es un error**: se ignora y se anota (§4.1 del contrato).
        /// </summary>
        internal static string[] KnownParams(string criterionId)
        {
            switch (criterionId)
            {
                case "pitch":
                    return new[] { "low_max_deg", "low_deduction", "smooth_min_deg", "smooth_max_deg", "mid_deduction", "high_deduction" };
                case "stabilized":
                    return new[] { "gate_agl_jet_ft", "gate_agl_light_ft", "speed_below_vref_kt", "speed_above_vref_kt",
                                   "sink_max_fpm", "sink_min_fpm", "bank_max_deg", "gear_required", "flaps_min_pct",
                                   "pitch_min_deg", "pitch_max_deg",
                                   // Circular (phpVMS, revisión 2026-12-19.1). Tres ángulos que no son lo
                                   // mismo: `bank_max_deg` es el de la recta, `circling_axis_deg` detecta y
                                   // `circling_bank_max_deg` sanciona en circular.
                                   "gate_agl_circling_ft", "circling_axis_deg", "circling_bank_max_deg",
                                   "circling_detect_agl_ft", "circling_detect_dwell_s" };
                case "tdz":
                    return new[] { "min_ft", "pct_de_pista", "techo_ft", "pct_mitad_pista" };
                case "centreline":
                    return new[] { "bajo_ft", "medio_ft", "alta_ft", "puntos_bajo", "puntos_medio", "puntos_alto" };
                case "localizer":
                    return new[] { "grados_umbral", "cap", "ils_tolerancia_mhz" };
                case "minimums":
                    return new[] { "resta", "tolerancia_ft" };
                case "procedure_speed":
                    return new[] { "puntos_por_violacion", "cap" };
                case "engine_stab":
                    return new[] { "n2_min_pct", "oil_min_c", "resta" };
                case "std_pressure":
                case "ivao":
                    return new[] { "resta" };
                default:
                    return new string[0];
            }
        }
    }
}
