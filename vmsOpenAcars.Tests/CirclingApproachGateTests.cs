using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **El modo circular de la compuerta estabilizada** (revisión de parámetros `2026-12-19.1`,
    /// phpVMS). La geometría es la de la pista **04R de KBOS** que ya usan `ApproachThresholdTests`
    /// y `ApproachValidatorMinimumsTests` (umbral `42.35105895996094 / -71.01179504394531`, extremo
    /// `42.3768857171165 / -70.99929814791402`): su eje verdadero se calcula con `GeoMath`, no se
    /// inventa un rumbo.
    ///
    /// Lo que fijan estos tests, además de la aritmética: el umbral es **estricto** (30,0° no es
    /// circular), solo **IMC explícito** veta, la desviación debe **sostenerse** y un pico aislado
    /// no se confunde con una circular, y las cuatro condiciones pesan por separado.
    /// </summary>
    [TestClass]
    public class CirclingApproachGateTests
    {
        private const double Kbos04RThresholdLat = 42.35105895996094;
        private const double Kbos04RThresholdLon = -71.01179504394531;
        private const double Kbos04REndLat       = 42.3768857171165;
        private const double Kbos04REndLon       = -70.99929814791402;

        private static double Kbos04RTrueBearing()
            => GeoMath.BearingDeg(Kbos04RThresholdLat, Kbos04RThresholdLon, Kbos04REndLat, Kbos04REndLon);

        [TestMethod]
        public void ElEjeVerdaderoSeCalculaConLaGeometriaDeNavData()
        {
            double brg = Kbos04RTrueBearing();
            // 04R de KBOS: 33,4° magnético con mag_var -13,73 → ~19,67° verdadero (el dato que
            // documenta NavDataService). Aquí no se usa el 33,4 magnético: se usa el eje real.
            Assert.AreEqual(19.67, brg, 0.1);
        }

        [TestMethod]
        public void FueraDeEje_SuperaElUmbral_YEsEstricto()
        {
            double brg = Kbos04RTrueBearing();

            Assert.IsTrue(CirclingApproachGate.IsOffAxis(brg + 30.1, brg, 30.0));
            Assert.IsTrue(CirclingApproachGate.IsOffAxis(brg - 31.0, brg, 30.0), "también por el otro lado");
            Assert.IsFalse(CirclingApproachGate.IsOffAxis(brg + 30.0, brg, 30.0), "30,0° exactos no supera el umbral");
            Assert.IsFalse(CirclingApproachGate.IsOffAxis(brg - 25.0, brg, 30.0));

            // El ángulo se mide como diferencia mínima: 359,5° contra 0,5° son 1°, no 359°.
            Assert.IsFalse(CirclingApproachGate.IsOffAxis(359.5, 0.5, 30.0));
            Assert.IsFalse(CirclingApproachGate.IsOffAxis(340.0, 10.0, 30.0), "340 vs 10 = 30°, el umbral es estricto");
            Assert.IsTrue(CirclingApproachGate.IsOffAxis(339.0, 10.0, 30.0), "339 vs 10 = 31°");
        }

        [TestMethod]
        public void SoloImcExplicitoVeta()
        {
            Assert.IsTrue(CirclingApproachGate.IsImcVeto(MetarCondition.IMC));
            Assert.IsFalse(CirclingApproachGate.IsImcVeto(MetarCondition.VMC));
            Assert.IsFalse(CirclingApproachGate.IsImcVeto(MetarCondition.MVMC));
            Assert.IsFalse(CirclingApproachGate.IsImcVeto(MetarCondition.Unknown), "sin METAR no veta");
        }

        [TestMethod]
        public void LaDesviacionDebeSostenerse_NoEsUnPico()
        {
            var tracker = new CirclingOffAxisTracker();
            var t0 = new DateTime(2026, 12, 19, 14, 0, 0, DateTimeKind.Utc);

            tracker.Observe(true, t0);
            Assert.IsFalse(tracker.IsSustained(true, t0.AddSeconds(9.9), 10.0), "9,9 s no llega");
            Assert.IsTrue(tracker.IsSustained(true, t0.AddSeconds(10.0), 10.0), "10 s exactos sí");
            Assert.IsFalse(tracker.IsSustained(false, t0.AddSeconds(10.0), 10.0),
                "si en la compuerta ya está alineado, no hay circular");

            // Volver al eje re-arma el contador: dos tramos separados no se suman.
            tracker.Reset();
            tracker.Observe(true, t0);
            tracker.Observe(false, t0.AddSeconds(5));
            tracker.Observe(true, t0.AddSeconds(6));
            Assert.IsFalse(tracker.IsSustained(true, t0.AddSeconds(14), 10.0), "solo 8 s del segundo tramo");
            Assert.IsTrue(tracker.IsSustained(true, t0.AddSeconds(16), 10.0), "10 s del segundo tramo");
        }

        [TestMethod]
        public void SinArranquePrevioEnLaBanda_NoSeConcedeCircular()
        {
            var tracker = new CirclingOffAxisTracker();
            var t0 = new DateTime(2026, 12, 19, 14, 0, 0, DateTimeKind.Utc);

            // El avión llegó a la compuerta ya fuera de eje, pero no se rastreó antes (p. ej. la
            // fase Approach empezó por debajo de la banda de detección).
            Assert.IsFalse(tracker.IsSustained(true, t0, 10.0));
        }

        [TestMethod]
        public void LasCuatroCondicionesPesanPorSeparado()
        {
            Assert.IsTrue(CirclingApproachGate.ShouldEnterCircling(true, true, false, true));
            Assert.IsFalse(CirclingApproachGate.ShouldEnterCircling(false, true, false, true), "alineado en la compuerta");
            Assert.IsFalse(CirclingApproachGate.ShouldEnterCircling(true, false, false, true), "no sostenido");
            Assert.IsFalse(CirclingApproachGate.ShouldEnterCircling(true, true, true, true), "IMC explícito");
            Assert.IsFalse(CirclingApproachGate.ShouldEnterCircling(true, true, false, false), "sin eje de pista");
        }
    }
}
