using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenACars.Tests
{
    /// <summary>
    /// La comprobación de presión estándar no puede depender de que el addon actualice `0x0330`
    /// al pulsar STD. En el PIREP `MKal0Z40olvm8ayq` (VHR640, B777F, MSFS 2024, 1.0.23) el piloto
    /// pasó a STD a ~17.500 ft, `0x0330` siguió en 1007 hPa (MPTO) y a 19.000 ft se cobraron −5.
    /// FSUIPC publica la lectura del altímetro (`0x3324`) y la altitud de presión (`0x34B0`); en
    /// STD coinciden, con QNH 1007 la indicada va ~180 ft por encima de la de presión.
    /// </summary>
    [TestClass]
    public class StandardPressureTests
    {
        [TestMethod]
        public void EnStdLaIndicadaYLaPresionCoinciden()
        {
            Assert.IsTrue(StandardPressure.IsApplied(19000, 19000));
            Assert.IsTrue(StandardPressure.IsApplied(19000, 19000 + 60),
                "el margen del criterio: 2 hPa ≈ 54 ft, redondeado a 60");
            Assert.IsFalse(StandardPressure.IsApplied(19000, 19000 + 60.1),
                "pasado el margen ya no se da por STD por esta vía");
        }

        [TestMethod]
        public void ConQnh1007LaIndicadaVaPorEncimaDeLaPresion()
        {
            // 6 hPa de diferencia sobre el QNH de MPTO del vuelo VHR640.
            Assert.IsFalse(StandardPressure.IsApplied(19000 + 180, 19000));
        }

        [TestMethod]
        public void SinDatoNoSeAfirmaNada()
        {
            Assert.IsFalse(StandardPressure.IsApplied(0, 0));
            Assert.IsFalse(StandardPressure.IsApplied(19000, 0));
            Assert.IsFalse(StandardPressure.IsApplied(0, 19000));
            Assert.IsFalse(StandardPressure.IsApplied(double.NaN, 19000));
            Assert.IsFalse(StandardPressure.IsApplied(19000, double.PositiveInfinity));
        }
    }
}
