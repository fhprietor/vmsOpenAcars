using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **El avión del OFP contra el de la licitación** (27/11/2026, reportado por un piloto).
    ///
    /// El caso real: una licitación por un **777F** —`Type = B77F`— y un OFP de SimBrief cuyo
    /// `aircraft` dice:
    ///
    /// ```
    /// <icaocode>B77L</icaocode>      <base_type>B77F</base_type>
    /// <icao_code>B77L</icao_code>    <list_type>B77F</list_type>   <internal_id>B77F</internal_id>
    /// <name>B777-F</name>
    /// ```
    ///
    /// **Es el mismo avión**: el 777F tiene designador ICAO de serie **B77L** (comparte designador con
    /// el 777-200LR), y `base_type`/`list_type`/`internal_id` publican la familia **B77F**, que es la
    /// que usa la aerolínea. Comparar solo `icao_code` avisaba de un «OFP MISMATCH» con el avión
    /// correcto y bloqueaba el vuelo.
    ///
    /// Lo que se fija: se acepta **cualquiera** de los identificadores del plan, pero **sin aflojar** la
    /// comparación — un **B77W** contra este mismo OFP no comparte ninguno y **sigue avisando**, que es
    /// el aviso que de verdad importa (−300ER contra −200LR/F son aviones distintos).
    /// </summary>
    [TestClass]
    public class SimbriefAircraftMatchTests
    {
        // Los cuatro identificadores del aircraft del OFP real, tal cual llegan.
        private static readonly string[] Ofp777F = { "B77L", "B77F", "B77F", "B77F", "B77L" };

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
        }
    }
}
