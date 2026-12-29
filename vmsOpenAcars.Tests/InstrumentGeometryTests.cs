using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **La geometría de los indicadores analógicos**, sin WinForms: el arco de 270° y la cinta.
    /// La usa `FlightInfoPanel`; si el arco o la cinta se separaran de su valor, el reloj de N1 mentiría.
    /// </summary>
    [TestClass]
    public class InstrumentGeometryTests
    {
        [TestMethod]
        public void ElArco_ArrancaAbajoIzquierdaYTerminaAbajoDerecha()
        {
            // 0 % = 225° (abajo izquierda), 50 % = 360° (arriba), 100 % = 495° (abajo derecha).
            Assert.AreEqual(225.0, InstrumentGeometry.ArcAngleDeg(0, 0, 100), 0.001);
            Assert.AreEqual(360.0, InstrumentGeometry.ArcAngleDeg(50, 0, 100), 0.001);
            Assert.AreEqual(495.0, InstrumentGeometry.ArcAngleDeg(100, 0, 100), 0.001);
            Assert.AreEqual(270.0, InstrumentGeometry.ArcSweepFor(100, 0, 100), 0.001);
        }

        [TestMethod]
        public void UnValorFueraDeEscala_SeRecortaAlExtremo()
        {
            Assert.AreEqual(0.0, InstrumentGeometry.Fraction(-20, 0, 100), 0.001);
            Assert.AreEqual(1.0, InstrumentGeometry.Fraction(150, 0, 100), 0.001);
            Assert.AreEqual(225.0, InstrumentGeometry.ArcAngleDeg(-5, 0, 100), 0.001);
            Assert.AreEqual(495.0, InstrumentGeometry.ArcSweepFor(200, 0, 100) + 225.0, 0.001);
        }

        [TestMethod]
        public void ElArco_DeN1Del777_45PorCientoCaeEn920Grados()
        {
            // 45.2 % de 110 -> 0.4109 * 270 = 110.9° de barrido sobre 225.
            Assert.AreEqual(335.9, InstrumentGeometry.ArcAngleDeg(45.2, 0, 110), 0.1);
        }

        [TestMethod]
        public void Cinta_CentradaEnCero_PositivoAbajo()
        {
            // La cinta se desplaza en pantalla: un valor mayor que el centro va hacia ABAJO (pantalla).
            Assert.AreEqual(10.0, InstrumentGeometry.TapeOffsetPx(10, 0, 100, 100), 0.001);
            Assert.AreEqual(-10.0, InstrumentGeometry.TapeOffsetPx(-10, 0, 100, 100), 0.001);
            Assert.AreEqual(0.0, InstrumentGeometry.TapeOffsetPx(0, 0, 100, 100), 0.001);
        }

        [TestMethod]
        public void Cinta_SeRecortaALaVentanaVisible()
        {
            Assert.AreEqual(50.0, InstrumentGeometry.TapeOffsetPx(500, 0, 100, 50), 0.001);
            Assert.AreEqual(-50.0, InstrumentGeometry.TapeOffsetPx(-500, 0, 100, 50), 0.001);
        }

        [TestMethod]
        public void Cinta_SinDatoODatoRaro_NoDesplaza()
        {
            Assert.AreEqual(0.0, InstrumentGeometry.TapeOffsetPx(double.NaN, 0, 100, 50), 0.001);
            Assert.AreEqual(0.0, InstrumentGeometry.TapeOffsetPx(5, 0, 0, 50), 0.001);
        }
    }
}