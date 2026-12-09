using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models;

namespace vmsOpenACars.Tests
{
    /// <summary>
    /// **La fase viaja en cada línea de log, no un `SCH` fijo.**
    ///
    /// Hasta la 1.0.20 todas las líneas se mandaban con `SCH` y la fase se perdía en el servidor.
    /// Medido en el dump del VHR672 (`m2k3Nlla6KXje4Vo`, 08/12/2026): **213 de 213 con `SCH`**,
    /// mientras las posiciones del mismo vuelo sí llevaban BST/TXI/ICL/ENR/APR/FIN/LDG/ARR.
    ///
    /// Lo que se fija aquí: con vuelo, el código **es la fase** —y exactamente el mismo que el de las
    /// posiciones, porque los dos salen de `FlightPhaseHelper`—, y `SCH` solo aparece cuando no hay
    /// vuelo con el que espejar.
    /// </summary>
    [TestClass]
    public class AcarsLogStatusTests
    {
        [TestMethod]
        public void ConVuelo_LaLineaLLevaLaFase()
        {
            Assert.AreEqual("BST", AcarsLogStatus.For(true, FlightPhase.Boarding));
            Assert.AreEqual("PBT", AcarsLogStatus.For(true, FlightPhase.Pushback));
            Assert.AreEqual("TXI", AcarsLogStatus.For(true, FlightPhase.TaxiOut));
            Assert.AreEqual("TXI", AcarsLogStatus.For(true, FlightPhase.TaxiIn));
            Assert.AreEqual("TOF", AcarsLogStatus.For(true, FlightPhase.Takeoff));
            Assert.AreEqual("ICL", AcarsLogStatus.For(true, FlightPhase.Climb));
            Assert.AreEqual("ENR", AcarsLogStatus.For(true, FlightPhase.Enroute));
            Assert.AreEqual("APR", AcarsLogStatus.For(true, FlightPhase.Descent));
            Assert.AreEqual("FIN", AcarsLogStatus.For(true, FlightPhase.Approach));
            Assert.AreEqual("LDG", AcarsLogStatus.For(true, FlightPhase.Landing));
            Assert.AreEqual("ARR", AcarsLogStatus.For(true, FlightPhase.OnBlock));
            Assert.AreEqual("ARR", AcarsLogStatus.For(true, FlightPhase.Completed));
        }

        [TestMethod]
        public void SinVuelo_EsSch()
        {
            // El valor histórico. En la práctica no se manda: sin PIREP activo la línea ni se espeja.
            Assert.AreEqual("SCH", AcarsLogStatus.For(false, FlightPhase.Idle));
            Assert.AreEqual("SCH", AcarsLogStatus.For(false, FlightPhase.Enroute));
            Assert.AreEqual("SCH", AcarsLogStatus.NoFlight);
        }

        /// <summary>
        /// **La propiedad que importa**: log y posición no pueden decir cosas distintas de la misma
        /// fase. Si mañana se añade una fase, los dos la resuelven en el mismo sitio.
        /// </summary>
        [TestMethod]
        public void LaFaseDeLosLogsEsLaMismaQueLaDeLasPosiciones()
        {
            foreach (FlightPhase phase in System.Enum.GetValues(typeof(FlightPhase)))
                Assert.AreEqual(FlightPhaseHelper.GetStatusCode(phase), AcarsLogStatus.For(true, phase),
                                "fase " + phase);
        }
    }
}
