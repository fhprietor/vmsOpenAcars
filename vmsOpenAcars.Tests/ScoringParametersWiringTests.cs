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
            string path = Path.Combine("Fixtures", "acars-parameters-2026-12-05.json");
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
    }
}
