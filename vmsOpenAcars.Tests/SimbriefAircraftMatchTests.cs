using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **El avión del OFP contra el de la licitación**, por notación y sin aflojar el criterio.
    ///
    /// Caso real nº 1 (27/11/2026, reportado por un piloto): una licitación por un **777F**
    /// —`Type = B77F`— y un OFP de SimBrief cuyo `aircraft` dice:
    ///
    /// ```
    /// <icaocode>B77L</icaocode>      <base_type>B77F</base_type>
    /// <icao_code>B77L</icao_code>    <list_type>B77F</list_type>   <internal_id>B77F</internal_id>
    /// <name>B777-F</name>
    /// ```
    ///
    /// **Es el mismo avión**: el 777F comparte designador ICAO de serie con el 777-200LR (`B77L`),
    /// y `base_type`/`list_type`/`internal_id` publican la familia **B77F**, que es la que usa la
    /// aerolínea. Comparar solo `icao_code` avisaba de un «OFP MISMATCH» con el avión correcto y
    /// bloqueaba el vuelo. Lo que se fijó entonces: se acepta **cualquiera** de los identificadores
    /// del plan, pero **sin aflojar** — un **B77W** sigue avisando.
    ///
    /// Caso real nº 2 (30/11/2026, reportado por el mantenedor): **MD11F**. La licitación de VH
    /// pide `MD11F` y SimBrief devuelve, literal del XML de un MD-11F carguero recién generado:
    ///
    /// ```
    /// icaocode    = MD11      base_type   = MD1F
    /// icao_code   = MD11      list_type   = MD1F      internal_id = MD1F
    /// name = MD-11F   reg = N116SB   max_passengers = 25   supports_tlr = 2
    /// ```
    ///
    /// **La hipótesis de la que partió la 1.0.9 era falsa**: no es que el MD-11 publique `MD11` en
    /// los cuatro campos. `MD11` es el designador ICAO del tipo —para pasajeros y para carga—, y
    /// **`MD1F`** (un solo `1`) es el código **propio de SimBrief** para el subtipo de carga; no es
    /// un código ICAO. La igualdad exacta de la 1.0.4 no podía casar ni `MD11F` (convención de la
    /// aerolínea/addon) ni `MD1F` (subtipo del plan) con ninguno de los dos. Lo que salva el caso
    /// es la **regla de notación** sobre `icao_code = MD11`: `MD11F` → `MD11`.
    ///
    /// **La generalización que explica los dos casos**: SimBrief publica el designador ICAO del
    /// tipo en `icao_code`/`icaocode`, y un **código propio de subtipo** en
    /// `base_type`/`list_type`/`internal_id`; para el 777F ese subtipo es `B77F` y para el MD-11F
    /// es `MD1F`. No se equiparan: `MD1F` y `MD11` tienen canónicas distintas (`MD1` y `MD11`), y
    /// quitarlas dígitos para igualarlas sería demasiado peligroso.
    ///
    /// **La guarda que no se puede romper** es la del 777: `B77F` canoniza a `B77`, que no es
    /// `B77L` ni `B77W`; el test `B77W_ContraB77L_B77F_SigueAvisando` lo fija porque es justo lo
    /// que se puede perder al tocar la comparación.
    /// </summary>
    [TestClass]
    public class SimbriefAircraftMatchTests
    {
        // Los identificadores del aircraft del OFP real de la 1.0.4, tal cual llegan.
        private static readonly string[] Ofp777F = { "B77L", "B77F", "B77F", "B77F", "B77L" };

        // El OFP real del MD-11F del 30/11/2026, con los cinco valores literales que llegan a
        // `MatchesAny`, en el mismo orden que la llamada de `FlightPlannerForm`:
        // AircraftIcao, AircraftBaseType, AircraftListType, AircraftInternalId, Aircraft.
        private static readonly string[] OfpMd11FReal = { "MD11", "MD1F", "MD1F", "MD1F", "MD11" };

        // Dirección simétrica **sintética** (no es el OFP real): el plan publicaría solo el
        // designador ICAO del tipo. Sirve para fijar que la notación casa en los dos sentidos.
        private static readonly string[] OfpMd11 = { "MD11", "MD11", "MD11", "MD11" };

        [TestMethod]
        public void CasoReal_Md11F_SimBriefPublicaElIcaoMd11YElSubtipoMd1f()
        {
            // Los cinco valores literales del XML. `MD11F` casa por `icao_code = MD11` con la regla
            // de notación (`MD11F` → `MD11`), **no** por `base_type = MD1F`, que no es ICAO.
            Assert.IsTrue(AircraftTypeMatch.MatchesAny("MD11F", OfpMd11FReal),
                "casa por icao_code=MD11 y la notación; base_type=MD1F no coincide");
            Assert.IsTrue(AircraftTypeMatch.MatchesAny("MD11", OfpMd11FReal),
                "el designador ICAO del tipo es exacto contra icao_code");
            Assert.IsTrue(AircraftTypeMatch.MatchesAny("MD-11F", OfpMd11FReal),
                "el nombre comercial con guion también canoniza a MD11");
            Assert.IsTrue(AircraftTypeMatch.MatchesAny("MD1F", OfpMd11FReal),
                "el subtipo de SimBrief es exacto contra base_type/list_type/internal_id");
            // Y `MD1F` no es un comodín: sus canónicas son MD1 y MD11. Igualarlas exigiría quitar
            // dígitos, que es justo lo que no se hace.
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("MD11", new[] { "MD1F" }));
        }

        [TestMethod]
        public void Md11F_ContraLosCuatroMd11_SeAcepta()
        {
            // Variante sintética del caso real (el OFP real lleva además el subtipo MD1F, ver el
            // test del caso literal): la licitación pide MD11F y el plan solo publica el
            // designador ICAO del tipo, MD11.
            Assert.IsTrue(AircraftTypeMatch.MatchesAny("MD11F", OfpMd11),
                "MD11F no es un código ICAO; MD11 lo es para pasajeros y carga");
        }

        [TestMethod]
        public void Md11_ContraLosCuatroMd11F_Tambien()
        {
            // La dirección contraria, también sintética: la licitación pide el designador ICAO y el
            // plan publicaría `MD11F`, que no es el subtipo real (`MD1F`) pero sí la convención con
            // la F de carga. Se comprueba que la notación casa en los dos sentidos.
            Assert.IsTrue(AircraftTypeMatch.MatchesAny("MD11",
                new[] { "MD11F", "MD11F", "MD11F", "MD11F" }));
        }

        [TestMethod]
        public void Md11ConGuion_ContraMd11_SeAcepta()
        {
            // Por si la licitación lo escribe «MD-11F», que es el nombre comercial y no el código.
            Assert.IsTrue(AircraftTypeMatch.MatchesAny("MD-11F", OfpMd11));
            Assert.IsTrue(AircraftTypeMatch.MatchesAny("md-11f", new[] { " MD11 " }));
        }

        [TestMethod]
        public void Un777F_SeAceptaPorLaFamilia_AunqueElIcaoDigaB77L()
        {
            Assert.IsTrue(AircraftTypeMatch.MatchesAny("B77F", Ofp777F),
                "la licitación pide B77F y el base_type/list_type/internal_id dicen B77F");
        }

        [TestMethod]
        public void Y_SiLaLicitacionPideB77L_Tambien()
        {
            Assert.IsTrue(AircraftTypeMatch.MatchesAny("B77L", Ofp777F),
                "el icao_code dice B77L: la misma aeronave por el otro nombre");
        }

        [TestMethod]
        public void B77F_ContraB77L_Y_B77F_SigueAceptando()
        {
            // La guarda completa: el 777F sigue entrando por los dos nombres que publica SimBrief.
            Assert.IsTrue(AircraftTypeMatch.MatchesAny("B77F", new[] { "B77L", "B77F" }));
        }

        [TestMethod]
        public void B77W_ContraB77L_B77F_SigueAvisando()
        {
            // **Regresión de la 1.0.4**: la canonicalización quita la F final, pero B77F → B77 no
            // puede casar con B77L ni con B77W. Si esto dejara de fallar, el aviso que pidió el
            // mantenedor (un −300ER contra un OFP de −200LR/F) habría desaparecido.
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("B77W", new[] { "B77L", "B77F" }));
        }

        [TestMethod]
        public void B772_ContraB77W_B77L_SigueAvisando()
        {
            // Tampoco basta compartir el prefijo B77: eso era la familia, no la variante.
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("B772", new[] { "B77W", "B77L" }));
        }

        [TestMethod]
        public void LaCanonicalizacionNoEsUnComodin()
        {
            // Quitar la F no puede convertir la comparación en un «todo vale».
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("A20N", new[] { "A21N" }));
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("B738", new[] { "B739" }));
        }

        [TestMethod]
        public void LaFSoloSeQuitaAlFinal()
        {
            // A320F es la variante de carga de la convención: sí casa con A320.
            Assert.IsTrue(AircraftTypeMatch.MatchesAny("A320F", new[] { "A320" }));
            // Pero una F intermedia es parte del código y no se toca: A3F20 no es A320.
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("A3F20", new[] { "A320" }));
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("A320", new[] { "A3F20" }));
        }

        [TestMethod]
        public void UnB77W_ContraEseMismoOfp_SigueAvisando()
        {
            // Este es el aviso que no se puede perder: un 777-300ER no es un 777F.
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("B77W", Ofp777F));
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("B738", Ofp777F));
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("A20N", Ofp777F));
        }

        [TestMethod]
        public void LaComparacionSigueSiendoExacta_NoPorFamiliaSuelta()
        {
            // Si bastara el prefijo B77, el aviso de B77W desaparecería. No basta.
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("B772", new[] { "B77W", "B77L" }));
            Assert.IsTrue(AircraftTypeMatch.MatchesAny("B77W", new[] { "B77W", "B77L" }));
        }

        [TestMethod]
        public void ToleraMinusculasEspaciosYHuecos()
        {
            Assert.IsTrue(AircraftTypeMatch.MatchesAny(" b77f ", new[] { " B77F " }));
            Assert.IsTrue(AircraftTypeMatch.MatchesAny("B77F", new[] { null, "", "  ", "B77F" }),
                "un identificador vacío no bloquea a los demás");
        }

        [TestMethod]
        public void SinDatos_NoAcepta()
        {
            Assert.IsFalse(AircraftTypeMatch.MatchesAny(null, Ofp777F));
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("", Ofp777F));
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("   ", Ofp777F));
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("B77F", null));
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("B77F", new string[0]),
                "sin ningún identificador en el plan no se da por bueno");
            // `????` es el centinela de «el simulador no publicó el dato», no un tipo: sin el filtro
            // su forma canónica sería la cadena vacía y dos desconocidos se darían por iguales.
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("????", Ofp777F));
            Assert.IsFalse(AircraftTypeMatch.MatchesAny("????", new[] { "????" }));
        }
    }
}
