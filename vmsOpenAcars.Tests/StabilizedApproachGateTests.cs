using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **La compuerta de la aproximación estabilizada por clase de avión** (1.0.6).
    ///
    /// Antes de la 1.0.6 la compuerta era 1.000 ft AGL y el alabeo 7° para todo el mundo, incluido un
    /// avión liviano en un circuito visual. El caso real que lo motivó: el PIREP
    /// `XwyN6293E3jBqy89`, un **BE58** (pistón) en SKLC→SKSM sancionado por «aproximación
    /// desestabilizada». Los valores de estos tests son los que se aplican en vuelo; cambiar uno sin
    /// cambiar el test cambia la puntuación de todos los pilotos.
    /// </summary>
    [TestClass]
    public class StabilizedApproachGateTests
    {
        [TestMethod]
        public void LosLigerosSeEvaluanA500Ft()
        {
            Assert.AreEqual(500.0, StabilizedApproachGate.GateAglFt(AircraftClass.Piston));
            Assert.AreEqual(500.0, StabilizedApproachGate.GateAglFt(AircraftClass.Turboprop));
            Assert.AreEqual(500.0, StabilizedApproachGate.GateAglFt(AircraftClass.Helicopter));
        }

        [TestMethod]
        public void LosJetsSiguenA1000Ft()
        {
            Assert.AreEqual(1000.0, StabilizedApproachGate.GateAglFt(AircraftClass.Jet));
        }

        [TestMethod]
        public void SinCategoriaConocida_NoCambiaNada()
        {
            // Lo que no se puede identificar se queda como estaba: 1.000 ft y 15°.
            Assert.AreEqual(1000.0, StabilizedApproachGate.GateAglFt(AircraftClass.Unknown));
            Assert.AreEqual(15.0, StabilizedApproachGate.MaxBankDeg(AircraftClass.Unknown));
            Assert.IsFalse(StabilizedApproachGate.IsLightAircraft(AircraftClass.Unknown));
        }

        [TestMethod]
        public void ElAlabeoSeRepartePorClase_YLosJetsNoSeAflojan()
        {
            Assert.AreEqual(30.0, StabilizedApproachGate.MaxBankDeg(AircraftClass.Piston),
                "30° es el máximo del criterio real (AC 120-71B)");
            Assert.AreEqual(20.0, StabilizedApproachGate.MaxBankDeg(AircraftClass.Turboprop));
            Assert.AreEqual(15.0, StabilizedApproachGate.MaxBankDeg(AircraftClass.Jet),
                "un jet sigue con 15°, no con los 30° del máximo real");

            // Y el orden importa: el jet nunca puede admitir más alabeo que el pistón.
            Assert.IsTrue(StabilizedApproachGate.MaxBankDeg(AircraftClass.Jet)
                        < StabilizedApproachGate.MaxBankDeg(AircraftClass.Piston));
        }

        [TestMethod]
        public void LaCompuertaSiempreEsPositiva()
        {
            // Un 0 dejaría el criterio sin compuerta y no penalizaría nunca.
            foreach (AircraftClass c in new[] { AircraftClass.Unknown, AircraftClass.Jet,
                                                AircraftClass.Turboprop, AircraftClass.Piston,
                                                AircraftClass.Helicopter })
            {
                Assert.IsTrue(StabilizedApproachGate.GateAglFt(c) > 0.0, c.ToString());
                Assert.IsTrue(StabilizedApproachGate.MaxBankDeg(c) > 0.0, c.ToString());
            }
        }

        [TestMethod]
        public void ElCasoQueLoMotivo_UnBE58EnSKSM()
        {
            // Un BE58 es pistón: se evalúa a 500 ft, no a 1.000. Y su alabeo de circuito visual
            // —siete grados— queda muy por debajo del máximo de 30°, así que no penaliza.
            Assert.IsTrue(StabilizedApproachGate.IsLightAircraft(AircraftClass.Piston));
            Assert.AreEqual(500.0, StabilizedApproachGate.GateAglFt(AircraftClass.Piston));
            Assert.IsTrue(System.Math.Abs(7.0) < StabilizedApproachGate.MaxBankDeg(AircraftClass.Piston));
        }
    }
}
