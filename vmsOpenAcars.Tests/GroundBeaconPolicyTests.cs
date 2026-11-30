using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **Beacon en tierra con motor en marcha** (1.0.7).
    ///
    /// El caso real: el piloto del BE58 (PIREP del 30/11/2026, SVMC→SVBM) reportó que «si enciendo el
    /// motor sin las beacon ni las nav no penaliza». Era cierto **por dos motivos**: las infracciones
    /// solo se evaluaban en el aire, y el chequeo que sí existía miraba la **transición** de motor
    /// apagado a encendido, que se había consumido antes de activarse el PIREP (`ENG1 pre-arrancado`).
    ///
    /// La regla y sus exenciones, como las fijó el mantenedor:
    /// - **beacon exento en hotel mode**: el freno de hélice puesto permite motor en marcha sin beacon;
    /// - **beacon exigido al liberar la hélice**: salir del hotel mode con el motor en marcha vuelve a
    ///   exigirlo, y eso ya lo captura `hotelMode == false`;
    /// - **switch compartido beacon/strobe (DH8D)**: encender strobes apaga el beacon por hardware.
    /// </summary>
    [TestClass]
    public class GroundBeaconPolicyTests
    {
        [TestMethod]
        public void MotorEnTierraSinBeacon_EsInfraccion()
        {
            Assert.IsTrue(GroundBeaconPolicy.IsViolation(
                pirepActive: true, onGround: true, enginesRunning: true,
                beaconOn: false, sharedSwitchExempt: false, hotelMode: false));
        }

        [TestMethod]
        public void ConElBeaconEncendido_No()
        {
            Assert.IsFalse(GroundBeaconPolicy.IsViolation(
                pirepActive: true, onGround: true, enginesRunning: true,
                beaconOn: true, sharedSwitchExempt: false, hotelMode: false));
        }

        [TestMethod]
        public void SinMotoresEnMarcha_No()
        {
            Assert.IsFalse(GroundBeaconPolicy.IsViolation(
                pirepActive: true, onGround: true, enginesRunning: false,
                beaconOn: false, sharedSwitchExempt: false, hotelMode: false));
        }

        [TestMethod]
        public void EnElAire_NoEsEsteChequeo()
        {
            Assert.IsFalse(GroundBeaconPolicy.IsViolation(
                pirepActive: true, onGround: false, enginesRunning: true,
                beaconOn: false, sharedSwitchExempt: false, hotelMode: false));
        }

        [TestMethod]
        public void SinPirepActivo_No()
        {
            // Retomar un vuelo con los motores ya en marcha no penaliza.
            Assert.IsFalse(GroundBeaconPolicy.IsViolation(
                pirepActive: false, onGround: true, enginesRunning: true,
                beaconOn: false, sharedSwitchExempt: false, hotelMode: false));
        }

        [TestMethod]
        public void EnHotelMode_ElBeaconNoHaceFalta()
        {
            // ATR con el freno de hélice puesto: motor en marcha y beacon apagado es correcto.
            Assert.IsFalse(GroundBeaconPolicy.IsViolation(
                pirepActive: true, onGround: true, enginesRunning: true,
                beaconOn: false, sharedSwitchExempt: false, hotelMode: true));
        }

        [TestMethod]
        public void AlLiberarLaHelice_ElBeaconVuelveASerObligatorio()
        {
            // Salir del hotel mode = soltar el freno de hélice: `hotelMode` pasa a false y con el
            // motor en marcha el beacon vuelve a exigirse. Es lo que pidió el mantenedor.
            Assert.IsTrue(GroundBeaconPolicy.IsViolation(
                pirepActive: true, onGround: true, enginesRunning: true,
                beaconOn: false, sharedSwitchExempt: false, hotelMode: false));
        }

        [TestMethod]
        public void SwitchCompartidoConStrobes_Exime()
        {
            Assert.IsTrue(GroundBeaconPolicy.IsSharedSwitchExempt(sharedSwitchAircraft: true, strobeOn: true));
            Assert.IsFalse(GroundBeaconPolicy.IsSharedSwitchExempt(sharedSwitchAircraft: true, strobeOn: false));
            Assert.IsFalse(GroundBeaconPolicy.IsSharedSwitchExempt(sharedSwitchAircraft: false, strobeOn: true));
        }

        [TestMethod]
        public void UnaInfraccionSonCincoPuntos()
        {
            Assert.AreEqual(5, GroundBeaconPolicy.ViolationPoints);
        }
    }
}
