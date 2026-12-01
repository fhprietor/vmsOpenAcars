using System;
using System.Collections.Generic;
using System.Text;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// ¿El avión que vuela el simulador es el del OFP?
    ///
    /// La comparación **no puede ser de igualdad a secas**, y tampoco puede quedarse en la familia:
    ///
    /// - El simulador publica el **modelo ATC** —`atc_model` del `aircraft.cfg` por el offset
    ///   `0x0618` de FSUIPC, con `ExtractIcaoFromTitle` como respaldo—, que es un código de
    ///   **familia**: un PMDG 777 reporta `B777`, un 737-800 reporta `B737`, un 747-400 reporta
    ///   `B747`.
    /// - Pero también publica el **modelo completo** —`AircraftModel` (`0x0B26`) y el *title*
    ///   (`0x3D00`, el que se pinta como «✈️ Aeronave»)—, y ahí sí está la variante: el mantenedor
    ///   lo vio en su log con un PMDG 777-200LR (`✈️ Aeronave: 777-200LR` / `📋 ICAO: B777`).
    /// - SimBrief publica en `aircraft.icao_code` el **designador ICAO de tipo**, de variante:
    ///   `B77L`, `B77W`, `B738`, `B744`, `B789`.
    ///
    /// Así que la regla es **usar el dato más preciso que haya**, y solo degradar cuando falte:
    ///
    /// 1. Si del modelo/título sale un **designador de variante** y el OFP también trae uno, se
    ///    comparan **exactos**: un plan de 777-300ER (`B77W`) en un 777-200LR (`B77L`) **sí** avisa
    ///    —son aviones distintos, con consumo distinto—, que es lo que pidió el mantenedor.
    /// 2. Si no se puede resolver la variante (un addon que solo dice «777», o un modelo que no
    ///    está en la tabla), se cae a la **familia**: coinciden los tres primeros caracteres. Es lo
    ///    que evita el falso positivo que originó todo esto (simulador `B777` contra OFP `B77L`).
    /// 3. Sin dato (`????`, vacío) no se bloquea nada.
    ///
    /// La tabla de modelos es **best-effort**: si un avión no está, el resultado no es un aviso
    /// equivocado sino la comparación por familia. Y el aviso nunca bloquea: el diálogo pregunta.
    ///
    /// **Todo lo anterior supone que el designador lo publicó el simulador.** En X-Plane no es así:
    /// XPUIPC deja vacío el modelo ATC (`0x0618`) y su `0x3D00` es el nombre de la **carpeta**, del
    /// que deducíamos el tipo (`ToLissA320_V1p2p1` → `A320`, cuando el `.acf` dice `A20N`). Por eso
    /// la comparación recibe también <see cref="AircraftTypeSource"/>: un designador deducido se
    /// queda en la familia y uno leído del `.acf` manda sobre el título.
    /// </summary>
    internal static class AircraftTypeMatch
    {
        /// <summary>Lo que devuelve el cliente cuando el simulador no publica el dato.</summary>
        internal const string Unknown = "????";

        /// <summary>¿Hay dato de verdad, o es vacío / el centinela «????»?</summary>
        /// <summary>
        /// `true` si **alguno** de los códigos que publica el OFP coincide con el tipo que pide la
        /// licitación, comparando por **notación** y no por igualdad de cadena.
        ///
        /// Por qué (27/11/2026): un 777F trae `icao_code = B77L` —el designador ICAO de la serie— y
        /// `base_type`/`list_type`/`internal_id = B77F`. La licitación pedía **B77F**, así que comparar
        /// solo `icao_code` avisaba de un «OFP mismatch» con el avión correcto. Aceptar cualquiera de
        /// los cuatro mantiene el aviso donde importa: un **B77W** contra un **B77L** no comparte
        /// ninguno y sigue avisando.
        ///
        /// Por qué la canonicalización (30/11/2026, con el XML real de un MD-11F carguero): **`MD11`
        /// es el designador ICAO del MD-11 tanto en pasajeros como en carga**, y SimBrief lo publica
        /// en `icao_code`/`icaocode`; en `base_type`/`list_type`/`internal_id` publica su propio
        /// código de subtipo, que para el MD-11F es **`MD1F`** (un solo `1`) y que **no es ICAO**.
        /// `MD11F` tampoco es ICAO: es la convención de la aerolínea o del addon. Con igualdad exacta
        /// la licitación `MD11F` no casaba con `MD11` ni con `MD1F`, y el OFP correcto se rechazaba.
        /// Se comparan las formas canónicas —sin guiones, espacios ni puntos, y sin una `F` final de
        /// carga—, no las cadenas; el caso se resuelve por `icao_code = MD11` (`MD11F` → `MD11`).
        /// `MD1F` y `MD11` **no se equiparan**: sus canónicas son `MD1` y `MD11`.
        ///
        /// **Lo que no se relaja:** la canonicalización no es un comodín de familia. `B77F` canoniza a
        /// `B77`, que **no** es `B77L` ni `B77W`, así que el aviso de un B77W contra un OFP de
        /// B77L/B77F —lo que pidió el mantenedor en la 1.0.4— sigue saltando. Ese es el test que fija
        /// la guarda (`SimbriefAircraftMatchTests.B77W_ContraB77L_B77F_SigueAvisando`). Sin dato
        /// (`null`, vacío, `????`) se sigue degradando a `false`.
        /// </summary>
        internal static bool MatchesAny(string selected, params string[] ofpCodes)
        {
            // `????` no es un tipo: sin este filtro, su forma canónica sería la cadena vacía y dos
            // desconocidos se darían por iguales.
            if (ofpCodes == null || !IsKnown(selected)) return false;

            string objetivo = selected.Trim();
            string canonObjetivo = Canonical(objetivo);
            foreach (string codigo in ofpCodes)
            {
                if (!IsKnown(codigo)) continue;
                string actual = codigo.Trim();
                if (string.Equals(actual, objetivo, StringComparison.OrdinalIgnoreCase)) return true;
                if (canonObjetivo.Length > 0 &&
                    string.Equals(Canonical(actual), canonObjetivo, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>
        /// **La forma canónica de un designador: solo letras y dígitos, y sin una `F` final.**
        ///
        /// Quita lo que no distingue un tipo de otro en la práctica —guiones (`MD-11F`), espacios,
        /// puntos— y la `F` de carga, que **no es código ICAO**: `MD11F` y `MD11` son el mismo avión
        /// para SimBrief y para la licitación. La `F` solo se quita **al final**: `A3F20` conserva la
        /// suya y no colisiona con `A320`.
        ///
        /// No es una comparación por familia: `B77F` → `B77`, y `B77` no casa con `B77L` ni con
        /// `B77W`. Si se quitara más de lo que dice el nombre, el aviso de la 1.0.4 se perdería.
        /// Las mayúsculas son parte de la forma canónica, para poder comparar con `Ordinal`.
        /// </summary>
        private static string Canonical(string type)
        {
            var sb = new StringBuilder(type.Length);
            foreach (char c in type)
            {
                if (char.IsLetterOrDigit(c)) sb.Append(char.ToUpperInvariant(c));
            }
            if (sb.Length > 1 && sb[sb.Length - 1] == 'F') sb.Length--;
            return sb.ToString();
        }

        internal static bool IsKnown(string type)
            => !string.IsNullOrWhiteSpace(type)
               && !string.Equals(type.Trim(), Unknown, StringComparison.Ordinal);

        /// <summary>
        /// Misma familia = misma clave de familia: `B77` cubre B772/B773/B77L/B77W/B778/B779 y
        /// también el `B777` de familia que reporta el simulador; `B73` cubre 737-700/800/900;
        /// `A32` cubre **A319/A320/A321 y sus NEO** (ver `FamilyKey`). Un avión de otra familia
        /// (A320 contra B738, B77L contra A333) no pasa: ahí el aviso sigue siendo el correcto.
        /// </summary>
        internal static bool IsSameFamily(string simType, string planType)
        {
            if (!IsKnown(simType) || !IsKnown(planType)) return false;

            string a = simType.Trim().ToUpperInvariant();
            string b = planType.Trim().ToUpperInvariant();
            if (a == b) return true;

            // Menos de tres caracteres no identifica familia: se exige igualdad exacta (arriba).
            if (a.Length < 3 || b.Length < 3) return false;
            return string.Equals(FamilyKey(a), FamilyKey(b), StringComparison.Ordinal);
        }

        /// <summary>
        /// **La clave de familia de un designador: sus tres primeros caracteres, salvo la familia
        /// A320 de Airbus.**
        ///
        /// El CEO y el NEO **no comparten prefijo** y esto no es un detalle de estilo: `A320` empieza
        /// por `A32` y `A20N` por `A20`, igual que `A319`→`A31`, `A321`→`A32`, `A19N`→`A19` y
        /// `A21N`→`A21`. Con la regla de tres caracteres a secas, un A320 y un A20N salían de
        /// «familias» distintas y la degradación honesta —«no sé si es CEO o NEO, no acuso»— no
        /// funcionaba justo en el caso que la motivó: el ToLiss A320neo de X-Plane, cuyo nombre de
        /// carpeta (`ToLissA320_V1p2p1`) sugiere `A320` mientras su `.acf` dice `A20N`.
        ///
        /// Agrupar no relaja el aviso de verdad: cuando las dos partes traen designador de variante
        /// se comparan **exactos** (`A20N` contra un plan de `A320` sigue avisando). Esto solo decide
        /// el caso en que falta la variante, que es cuando no se puede saber.
        /// </summary>
        private static string FamilyKey(string upperType)
        {
            string prefix = upperType.Substring(0, 3);
            switch (prefix)
            {
                case "A19":      // A319neo
                case "A20":      // A320neo
                case "A21":      // A321neo
                case "A31":      // A318 / A319
                case "A32":      // A320 / A321
                    return "A32";
                default:
                    return prefix;
            }
        }

        /// <summary>
        /// ¿Es el mismo avión? Exacto cuando las dos partes tienen la variante, por familia cuando
        /// a alguna le falta.
        ///
        /// Se asume que el designador lo publicó el simulador (MSFS/P3D, `0x0618`). Cuando **no** es
        /// así, el que llama tiene que decirlo —ver la sobrecarga con <see cref="AircraftTypeSource"/>—:
        /// un designador deducido del título no puede decidir una comparación exacta.
        /// </summary>
        internal static bool IsSameAircraft(string simAtcModel, string simModel, string simTitle,
                                            string planType)
            => IsSameAircraft(simAtcModel, simModel, simTitle, planType, AircraftTypeSource.AtcModel);

        /// <summary>
        /// La misma pregunta, sabiendo **de dónde salió** el designador del simulador. Tres reglas y
        /// ninguna adivinanza:
        ///
        /// 1. <see cref="AircraftTypeSource.AcfFile"/> — en X-Plane el `.acf` **es la ficha del
        ///    avión**: `_ICAO` manda tal cual y el título no lo afina. Sin esto, un ToLiss A320neo
        ///    (`.acf` = `A20N`) se comparaba con la variante que saca `VariantFromText` del nombre de
        ///    su **carpeta** (`ToLissA320_V1p2p1` → `A320`) y el avión correcto avisaba de
        ///    discrepancia contra su propio OFP.
        /// 2. <see cref="AircraftTypeSource.TitleGuess"/> — el simulador no publicó el tipo y lo
        ///    dedujimos nosotros: se compara **por familia** y nunca exacto. Un «A320» deducido de una
        ///    carpeta no distingue un CEO de un NEO, así que no puede acusar a ninguno de los dos.
        /// 3. <see cref="AircraftTypeSource.AtcModel"/> — como siempre: la variante del
        ///    modelo/título afina la familia que publica el ATC (`B777` + `777-200LR` → `B77L`).
        /// </summary>
        internal static bool IsSameAircraft(string simAtcModel, string simModel, string simTitle,
                                            string planType, AircraftTypeSource source)
        {
            if (!IsKnown(simAtcModel) || !IsKnown(planType)) return false;

            if (source == AircraftTypeSource.TitleGuess)
                return IsSameFamily(simAtcModel, planType);

            if (source == AircraftTypeSource.AcfFile)
                return IsVariantDesignator(planType)
                    ? string.Equals(Normalize(simAtcModel), Normalize(planType), StringComparison.Ordinal)
                    : IsSameFamily(simAtcModel, planType);

            string variant = ResolveVariant(simModel, simTitle, simAtcModel);
            if (variant.Length > 0 && IsVariantDesignator(planType))
                return string.Equals(variant, Normalize(planType), StringComparison.Ordinal);

            return IsSameFamily(simAtcModel, planType);
        }

        /// <summary>
        /// **El designador ICAO que hay que publicar y comparar**, del dato más preciso que haya y
        /// sabiendo de dónde viene:
        ///
        /// - `AcfFile` y `TitleGuess`: el designador tal cual. En el primer caso porque es la ficha
        ///   del avión; en el segundo porque es lo único que hay —y quien lo pinte tiene que poder
        ///   decir que es deducido—.
        /// - `AtcModel`: la variante resuelta del modelo/título (`B77L`), o `""` si solo hay familia.
        ///
        /// `""` significa «no lo sé»: el que llama decide qué hacer en vez de recibir un invento.
        /// </summary>
        internal static string DesignatorFor(AircraftTypeSource source, string simModel,
                                             string simTitle, string simAtcModel)
        {
            if (!IsKnown(simAtcModel)) return "";

            if (source == AircraftTypeSource.AcfFile || source == AircraftTypeSource.TitleGuess)
                return Normalize(simAtcModel);

            return ResolveVariant(simModel, simTitle, simAtcModel);
        }

        /// <summary>Mayúsculas y sin espacios: así llega el offset y así se compara.</summary>
        private static string Normalize(string type) => type.Trim().ToUpperInvariant();

        /// <summary>
        /// La variante del avión del simulador, o "" si no se puede resolver. Mira primero el
        /// modelo y luego el título —cualquiera de los dos puede traer «777-200LR»— y, si ninguno
        /// lo dice, acepta el propio modelo ATC cuando ya es un designador de variante (`B77L`).
        /// </summary>
        internal static string ResolveVariant(string simModel, string simTitle, string simAtcModel)
        {
            string fromModel = VariantFromText(simModel);
            if (fromModel.Length > 0) return fromModel;

            string fromTitle = VariantFromText(simTitle);
            if (fromTitle.Length > 0) return fromTitle;

            return IsVariantDesignator(simAtcModel)
                ? simAtcModel.Trim().ToUpperInvariant()
                : "";
        }

        /// <summary>
        /// Designador ICAO de la variante a partir de un texto libre del simulador («777-200LR»,
        /// «PMDG 777-200LR British Airways», «737 MAX 8»). "" si no reconoce ninguno.
        /// </summary>
        internal static string VariantFromText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";

            string upper = text.ToUpperInvariant();
            foreach (var kv in ModelPatterns)          // de más específico a más genérico
                if (upper.Contains(kv.Key)) return kv.Value;

            return "";
        }

        /// <summary>¿Es un designador ICAO de variante conocido, y no un código de familia?</summary>
        internal static bool IsVariantDesignator(string type)
            => IsKnown(type) && VariantDesignators.Contains(type.Trim().ToUpperInvariant());

        // ── Tabla modelo → designador ICAO ────────────────────────────────────────
        // Se ordena por longitud del patrón descendente al construirla: «777-200LR» tiene que
        // ganarle a «777-200», y «737-800» a «737-8» (que es el MAX 8). Añadir un modelo que no
        // esté aquí no rompe nada: cae a la comparación por familia.
        private static readonly List<KeyValuePair<string, string>> ModelPatterns = BuildPatterns();
        private static readonly HashSet<string> VariantDesignators = BuildDesignators();

        private static List<KeyValuePair<string, string>> BuildPatterns()
        {
            var list = new List<KeyValuePair<string, string>>
            {
                // Boeing 777
                P("777-200LR", "B77L"), P("777-200ER", "B772"), P("777-200", "B772"),
                P("777-300ER", "B77W"), P("777-300", "B773"), P("777F", "B77F"),
                P("777-8", "B778"), P("777-9", "B779"),
                // Boeing 737
                P("737 MAX 10", "B3XM"), P("737 MAX 9", "B39M"), P("737 MAX 8", "B38M"),
                P("737 MAX 7", "B37M"), P("737-900", "B739"), P("737-800", "B738"),
                P("737-700", "B73G"), P("737-600", "B736"),
                // Boeing 747 / 767 / 787 / 757
                P("747-400", "B744"), P("747-8", "B748"),
                P("767-200", "B762"), P("767-300", "B763"), P("767-400", "B764"),
                P("787-10", "B78X"), P("787-9", "B789"), P("787-8", "B788"),
                P("757-200", "B752"), P("757-300", "B753"),
                // Airbus
                P("A320NEO", "A20N"), P("A321NEO", "A21N"), P("A319NEO", "A19N"),
                P("A318", "A318"), P("A319", "A319"), P("A320", "A320"), P("A321", "A321"),
                P("A330-200", "A332"), P("A330-300", "A333"),
                P("A330-800", "A338"), P("A330-900", "A339"),
                P("A340-300", "A343"), P("A340-600", "A346"),
                P("A350-1000", "A35K"), P("A350-900", "A359"),
                P("A380", "A388"),
                P("A220-100", "BCS1"), P("A220-300", "BCS3"),
                // Regionales
                P("ATR 72", "AT76"), P("ATR 42", "AT46"), P("AT72", "AT76"), P("AT76", "AT76"),
                P("E170", "E170"), P("E175", "E175"), P("E190", "E190"), P("E195", "E195"),
                P("CRJ-700", "CRJ7"), P("CRJ-900", "CRJ9"), P("CRJ-1000", "CRJX"),
                P("MD-11", "MD11"), P("Q400", "DH8D"), P("DASH 8", "DH8D")
            };
            list.Sort((a, b) => b.Key.Length.CompareTo(a.Key.Length));
            return list;
        }

        private static KeyValuePair<string, string> P(string pattern, string designator)
            => new KeyValuePair<string, string>(pattern, designator);

        private static HashSet<string> BuildDesignators()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in ModelPatterns) set.Add(kv.Value);
            return set;
        }
    }
}
