using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Services;
using vmsOpenAcars.Models;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **La prueba de que el enganche funciona**: con un documento cargado, el scoring aplica los números
    /// del servidor; sin él, los de compilación.
    ///
    /// El documento real de `2026-12-05.2` coincide en valores con lo que el cliente hace en 1.0.15, así
    /// que **no sirve para distinguir**. Por eso aquí se parte de la fixture y se **cambia una banda**:
    /// si el enganche estuviera mal, el toque de −450 fpm seguiría costando 15 y este test lo diría.
    /// </summary>
    [TestClass]
    public class ScoringParametersWiringTests
    {
        private static string Fixture()
        {
            string path = Path.Combine("Fixtures", "acars-parameters-2026-12-07.json");
            Assert.IsTrue(File.Exists(path), "falta la fixture " + path);
            return File.ReadAllText(path);
        }

        [TestInitialize]
        public void Reset() => ScoringParameters.Clear();

        [TestCleanup]
        public void Cleanup() => ScoringParameters.Clear();

        private static int Deduction(string criterion, FlightScoreData data)
        {
            ScoringResult result = new ScoringService().Calculate(data);
            ScoringDeduction d = result.Deductions.FirstOrDefault(x => x.Criterion == criterion);
            return d == null ? 0 : (int)d.PointsDeducted;
        }

        private static FlightScoreData Landing(int rate, double gForce = 1.15, double bank = 0.8)
            => new FlightScoreData
            {
                LandingDataCaptured = true,
                LandingRate = rate,
                LandingGForce = gForce,
                LandingBank = bank,
                LandingPitch = 3.2,
            };

        [TestMethod]
        public void SinDocumento_SeUsaElValorDeCompilacion()
        {
            Assert.AreEqual(15, Deduction("Landing Rate", Landing(-450)), "la banda 400-500 del cliente");
        }

        [TestMethod]
        public void ConDocumento_MandaElServidor()
        {
            // Cambio deliberado: la banda de 400-500 pasa a costar 30 en vez de 15.
            string json = Fixture().Replace("{ \"up_to\": 500, \"deduction\": 15, \"label\": \"Hard\" }".Replace(" ", ""),
                                            "{ \"up_to\": 500, \"deduction\": 30, \"label\": \"Hard\" }".Replace(" ", ""));
            Assert.AreNotEqual(Fixture(), json, "la sustitución no aplicó: revisa el formato de la fixture");

            AcarsParameters p = AcarsParameters.Parse(json);
            Assert.IsTrue(p.Validate(out var errors), string.Join("; ", errors));
            ScoringParameters.Set(p, null);

            Assert.AreEqual(30, Deduction("Landing Rate", Landing(-450)), "el servidor manda");
        }

        [TestMethod]
        public void ConDocumento_ElRotuloTambienEsDelServidor()
        {
            string json = Fixture().Replace("{\"up_to\":null,\"deduction\":40,\"label\":\"Slam\"}",
                                            "{\"up_to\":null,\"deduction\":40,\"label\":\"Muy duro\"}");
            AcarsParameters p = AcarsParameters.Parse(json);
            Assert.IsTrue(p.Validate(out _));
            ScoringParameters.Set(p, null);

            ScoringResult result = new ScoringService().Calculate(Landing(-900));
            Assert.AreEqual("Muy duro", result.LandingRating,
                "el rótulo sale de la misma banda que los puntos, no de una tabla del cliente");
        }

        [TestMethod]
        public void ConDocumento_PitchUsaLosParamsDelServidor()
        {
            // El cliente da 0 entre 1 y 7 grados. El servidor aquí diría que 3,2 grados cuestan 4.
            string json = Fixture().Replace("\"mid_deduction\":5", "\"mid_deduction\":5")
                                   .Replace("\"smooth_min_deg\":1", "\"smooth_min_deg\":4");
            AcarsParameters p = AcarsParameters.Parse(json);
            Assert.IsTrue(p.Validate(out _));
            ScoringParameters.Set(p, null);

            int pitch = Deduction("Pitch Angle", Landing(-150, bank: 1.0));
            Assert.AreEqual(5, pitch, "3,2 grados caen ahora por debajo de smooth_min_deg (4)");
        }

        [TestMethod]
        public void UnConjuntoRechazado_DejaElScoringEnCompilacion()
        {
            // Si falta un criterio, el llamador no debe ponerlo como Active. Aquí se comprueba que
            // Clear() devuelve el comportamiento de compilación aunque antes hubiera documento.
            AcarsParameters p = AcarsParameters.Parse(Fixture());
            Assert.IsTrue(p.Validate(out _));
            ScoringParameters.Set(p, null);
            Assert.IsTrue(ScoringParameters.HasDocument);

            ScoringParameters.Clear();
            Assert.IsFalse(ScoringParameters.HasDocument);
            Assert.AreEqual(15, Deduction("Landing Rate", Landing(-450)), "vuelve el valor de compilación");
        }

        [TestMethod]
        public void ElBonusDeMotorUnico_AplicaElUmbralDelServidor()
        {
            AcarsParameters p = AcarsParameters.Parse(Fixture());
            Assert.IsTrue(p.Validate(out _));
            ScoringParameters.Set(p, null);

            // Umbral del 50 %: 60 % cobra, 40 % no. Antes el cliente solo tenia un bool.
            var sesenta = new FlightScoreData
            {
                LandingDataCaptured = true, LandingRate = -120, LandingGForce = 1.1, LandingBank = 0.5,
                LandingPitch = 3.0, SingleEngineTaxi = true, SingleEngineTaxiPercent = 60,
                EngineType = Models.ScoredEngineType.Turboprop,
            };
            Assert.AreEqual(5, new ScoringService().Calculate(sesenta).SingleEngineTaxiBonus,
                "60 % supera el umbral del 50 %");

            var cuarenta = new FlightScoreData
            {
                LandingDataCaptured = true, LandingRate = -120, LandingGForce = 1.1, LandingBank = 0.5,
                LandingPitch = 3.0, SingleEngineTaxi = true, SingleEngineTaxiPercent = 40,
                EngineType = Models.ScoredEngineType.Turboprop,
            };
            Assert.AreEqual(0, new ScoringService().Calculate(cuarenta).SingleEngineTaxiBonus,
                "40 % no llega al umbral");
        }

        // ══ Las cinco que la 1.0.18 dejó a medias ═══════════════════════════════
        //
        // El vuelo del estreno de la política para toda la flota (`EqmeaAlOvVO2zmnB`, v1.0.18) destapó
        // que la tabla `lights` del documento no tiene banda de cero y que `qnh` recibía el contador en
        // vez del Δ; y la auditoría del cableado, que `on_time`, `std_pressure`, `ivao` y la resta de
        // `minimums` seguían en constantes. Estos tests fijan los cinco enganches.

        private static FlightScoreData Vuelo() => Landing(-120, bank: 0.5);

        private static void ConDocumento(string json = null)
        {
            AcarsParameters p = AcarsParameters.Parse(json ?? Fixture());
            Assert.IsTrue(p.Validate(out var errors), string.Join("; ", errors));
            ScoringParameters.Set(p, null);
        }

        [TestMethod]
        public void CeroInfraccionesDeLuces_NoCuestanNada()
        {
            // **El defecto tal cual**: la banda `up_to: 1 → 5` de la revisión 2026-12-05.2 también
            // contiene el 0. El servidor lo arregló el 06/12/2026 publicando la banda `up_to: 0`
            // (revisión 2026-12-07.3), y esta es la comprobación de que el cliente hace lo mismo por
            // su cuenta.
            ConDocumento();

            var limpio = Vuelo();
            limpio.LightsViolations = 0;
            Assert.AreEqual(0, Deduction("Lights Compliance", limpio),
                "0 infracciones están dentro del criterio, no en su primera banda");

            var una = Vuelo();
            una.LightsViolations = 1;
            Assert.AreEqual(5, Deduction("Lights Compliance", una), "una infracción sigue costando 5");

            var dos = Vuelo();
            dos.LightsViolations = 2;
            Assert.AreEqual(10, Deduction("Lights Compliance", dos), "dos, el tope de 10");

            // **La guarda, no la suerte**: con un documento sin banda de cero —una revisión anterior,
            // o la tabla propia de otra aerolínea— el cliente sigue sin cobrar un vuelo limpio.
            ConDocumento(Fixture().Replace(
                "{\"id\":\"lights\",\"max\":10,\"bands\":[{\"up_to\":0,\"deduction\":0,\"label\":\"None\"},",
                "{\"id\":\"lights\",\"max\":10,\"bands\":["));
            var sinBandaDeCero = Vuelo();
            sinBandaDeCero.LightsViolations = 0;
            Assert.AreEqual(0, Deduction("Lights Compliance", sinBandaDeCero),
                "una tabla sin banda de cero no puede cobrar 0 infracciones");
        }

        [TestMethod]
        public void QNH_UsaElDelta_YaNoElContador()
        {
            ConDocumento();

            var cincoHpa = Vuelo();
            cincoHpa.QnhViolations = 1;
            cincoHpa.QnhMaxDeltaHpa = 5;
            Assert.AreEqual(5, Deduction("QNH Compliance", cincoHpa),
                "Δ5 hPa está fuera de la tolerancia de 2 y cuesta 5");

            var dosHpa = Vuelo();
            dosHpa.QnhViolations = 1;   // el contador dice que falló…
            dosHpa.QnhMaxDeltaHpa = 2;  // …pero el Δ está justo en el borde
            Assert.AreEqual(0, Deduction("QNH Compliance", dosHpa),
                "«hasta 2 hPa» es dentro de tolerancia");
        }

        [TestMethod]
        public void OnTime_UsaLaToleranciaYLosPuntosDelServidor()
        {
            ConDocumento();

            var tarde = Vuelo();
            tarde.DepartedLate = true;
            tarde.DepartureDelayMinutes = 12;
            Assert.AreEqual(5, Deduction("On-Time Departure", tarde), "12 min con la banda de 10");

            // **El servidor manda sobre el 10 del cliente**: con la banda en 20, 12 min no cuestan.
            ConDocumento(Fixture().Replace("{\"up_to\":10,\"deduction\":0,\"label\":\"On time\"}",
                                           "{\"up_to\":20,\"deduction\":0,\"label\":\"On time\"}"));
            Assert.AreEqual(0, Deduction("On-Time Departure", tarde),
                "la tolerancia es la del documento, no la constante del cliente");
        }

        [TestMethod]
        public void StdPressureYivao_LeenSuResta()
        {
            // Se cambian las dos restas a valores distintos de 5 para que el enganche se note.
            string json = Fixture()
                .Replace("{\"id\":\"std_pressure\",\"max\":5,\"params\":{\"resta\":5}}",
                         "{\"id\":\"std_pressure\",\"max\":5,\"params\":{\"resta\":8}}")
                .Replace("{\"id\":\"ivao\",\"max\":5,\"params\":{\"resta\":5}}",
                         "{\"id\":\"ivao\",\"max\":5,\"params\":{\"resta\":7}}");
            Assert.AreNotEqual(Fixture(), json, "las sustituciones no aplicaron");
            ConDocumento(json);

            var std = Vuelo();
            std.StdPressureViolation = true;
            Assert.AreEqual(8, Deduction("Standard Pressure", std), "la resta del documento");

            var offline = Vuelo();
            offline.WasOfflineFlight = true;
            Assert.AreEqual(7, Deduction("IVAO Presence", offline), "la resta del documento");
        }

        [TestMethod]
        public void Minimums_LeesuResta()
        {
            ConDocumento(Fixture().Replace(
                "{\"id\":\"minimums\",\"max\":5,\"params\":{\"resta\":5,\"tolerancia_ft\":15}}",
                "{\"id\":\"minimums\",\"max\":5,\"params\":{\"resta\":7,\"tolerancia_ft\":15}}"));

            var minimos = Vuelo();
            minimos.BelowMinimums = true;
            Assert.AreEqual(7, Deduction("Minimums Compliance", minimos),
                "los puntos de mínimos también son del documento");
        }
    }
}
