using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenACars.Tests
{
    /// <summary>
    /// El portero de flaps puede disparar por un cambio de **banda** sin que cambie el **detente**.
    /// En VHR640 (`MKal0Z40olvm8ayq`, B777F, 1.0.23) el registro dijo `5 → 15` con el mando en 5;
    /// al rotular por `0x0BFC` el mismo disparo escribiría `5 → 5`. La regla: solo se anuncia si
    /// el rótulo cambia; el portero sigue actualizando su banda para no perder el siguiente cambio.
    /// </summary>
    [TestClass]
    public class FlapChangePolicyTests
    {
        [TestMethod]
        public void ElMismoRotuloNoSeAnuncia()
        {
            Assert.IsFalse(FlapChangePolicy.ShouldAnnounce("5", "5"));
            Assert.IsFalse(FlapChangePolicy.ShouldAnnounce("UP", "UP"));
        }

        [TestMethod]
        public void UnRotuloDistintoSiSeAnuncia()
        {
            Assert.IsTrue(FlapChangePolicy.ShouldAnnounce("5", "15"));
            Assert.IsTrue(FlapChangePolicy.ShouldAnnounce("25", "30"));
        }

        [TestMethod]
        public void SinRotuloSeTrataComoVacio()
        {
            Assert.IsFalse(FlapChangePolicy.ShouldAnnounce(null, ""));
            Assert.IsTrue(FlapChangePolicy.ShouldAnnounce(null, "5"));
        }
    }
}
