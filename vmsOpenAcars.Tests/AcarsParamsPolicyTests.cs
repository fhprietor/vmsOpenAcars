using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **Los diez criterios que llegan con `params`**, evaluados con el documento real
    /// (`2026-12-05.2`). Cada test comprueba lo que el cliente hace hoy con la constante, pero leyendo el
    /// valor del servidor: si mañana cambian un número, esto lo detecta.
    /// </summary>
    [TestClass]
    public class AcarsParamsPolicyTests
    {
        private static AcarsParameters _parameters;

        [ClassInitialize]
        public static void Load(TestContext context)
        {
            string path = Path.Combine("Fixtures", "acars-parameters-2026-12-19.json");
            Assert.IsTrue(File.Exists(path), "falta la fixture " + path);
            _parameters = AcarsParameters.Parse(File.ReadAllText(path));
            Assert.IsTrue(_parameters.Validate(out var errors), string.Join("; ", errors));
        }

        private static AcarsCriterion C(string id) => _parameters.Criteria[id];

        [TestMethod]
        public void Pitch_CuatroTramos_IncluidoElHueco()
        {
            // < -2 -> 10 | -2..1 -> 5 | 1..7 -> 0 | > 7 -> 5. No es una escalera.
            Assert.AreEqual(10d, AcarsParamsPolicy.PitchDeduction(C("pitch"), -3), 0.001);
            Assert.AreEqual(5d, AcarsParamsPolicy.PitchDeduction(C("pitch"), -1), 0.001);
            Assert.AreEqual(0, AcarsParamsPolicy.PitchDeduction(C("pitch"), 3.2), 0.001, "el toque del PIREP real de SKBO");
            Assert.AreEqual(0d, AcarsParamsPolicy.PitchDeduction(C("pitch"), 7), 0.001);
            Assert.AreEqual(5, AcarsParamsPolicy.PitchDeduction(C("pitch"), 8), 0.001, "el hueco 7-8");
        }

        [TestMethod]
        public void Centreline_TresTramos()
        {
            Assert.AreEqual(0d, AcarsParamsPolicy.CentrelineDeduction(C("centreline"), 5), 0.001);
            Assert.AreEqual(3d, AcarsParamsPolicy.CentrelineDeduction(C("centreline"), 20), 0.001);
            Assert.AreEqual(7d, AcarsParamsPolicy.CentrelineDeduction(C("centreline"), 45), 0.001);
        }

        [TestMethod]
        public void Tdz_ProporcionalALaPista()
        {
            // 3.000 m = 9.842 ft; zona ideal = 15 % = 1.476 ft, con suelo de 1.500 -> 1.500.
            Assert.AreEqual(0d, AcarsParamsPolicy.TouchdownZoneDeduction(C("tdz"), 1200, 9842), 0.001);
            Assert.AreEqual(3.5, AcarsParamsPolicy.TouchdownZoneDeduction(C("tdz"), 3000, 9842), 0.001);
            Assert.AreEqual(7d, AcarsParamsPolicy.TouchdownZoneDeduction(C("tdz"), 6000, 9842), 0.001);
        }

        [TestMethod]
        public void Localizer_ConTope()
        {
            Assert.AreEqual(0d, AcarsParamsPolicy.LocalizerDeduction(C("localizer"), 0), 0.001);
            Assert.AreEqual(1d, AcarsParamsPolicy.LocalizerDeduction(C("localizer"), 1), 0.001);
            Assert.AreEqual(2, AcarsParamsPolicy.LocalizerDeduction(C("localizer"), 5), 0.001, "cap 2");
        }

        [TestMethod]
        public void Minimums_YProcedimiento()
        {
            Assert.AreEqual(5d, AcarsParamsPolicy.MinimumsDeduction(C("minimums"), true), 0.001);
            Assert.AreEqual(0d, AcarsParamsPolicy.MinimumsDeduction(C("minimums"), false), 0.001);
            Assert.AreEqual(15d, AcarsParamsPolicy.MinimumsToleranceFt(C("minimums")), 0.001);

            Assert.AreEqual(3d, AcarsParamsPolicy.ProcedureSpeedDeduction(C("procedure_speed"), 1), 0.001);
            Assert.AreEqual(9d, AcarsParamsPolicy.ProcedureSpeedDeduction(C("procedure_speed"), 3), 0.001);
            Assert.AreEqual(10, AcarsParamsPolicy.ProcedureSpeedDeduction(C("procedure_speed"), 9), 0.001, "cap 10");
        }

        [TestMethod]
        public void EngineStab_LaCompuertaEsN2()
        {
            Assert.AreEqual(58, AcarsParamsPolicy.EngineStabN2MinPct(C("engine_stab")), 0.001);
            Assert.AreEqual(40d, AcarsParamsPolicy.EngineStabOilMinC(C("engine_stab")).Value, 0.001, "nullable");
            Assert.AreEqual(5d, AcarsParamsPolicy.EngineStabDeduction(C("engine_stab"), true), 0.001);
            Assert.AreEqual(0d, AcarsParamsPolicy.EngineStabDeduction(C("engine_stab"), false), 0.001);
        }

        [TestMethod]
        public void LosDeUnaCifra()
        {
            Assert.AreEqual(5d, AcarsParamsPolicy.FlatDeduction(C("std_pressure"), true), 0.001);
            Assert.AreEqual(0d, AcarsParamsPolicy.FlatDeduction(C("ivao"), false), 0.001);
            Assert.AreEqual(5d, AcarsParamsPolicy.FlatDeduction(C("ivao"), true), 0.001);
        }

        [TestMethod]
        public void Stabilized_LosSieteUmbralesDelServidor()
        {
            var s = AcarsParamsPolicy.StabilizedFrom(C("stabilized"));
            Assert.AreEqual(1000, s.GateAglJetFt, 0.001);
            Assert.AreEqual(500, s.GateAglLightFt, 0.001);
            Assert.AreEqual(5, s.SpeedBelowVrefKt, 0.001);
            Assert.AreEqual(15, s.SpeedAboveVrefKt, 0.001);
            Assert.AreEqual(1000, s.SinkMaxFpm, 0.001);
            Assert.AreEqual(7, s.BankMaxDeg, 0.001);
            Assert.IsTrue(s.GearRequired);
            Assert.AreEqual(50, s.FlapsMinPct, 0.001);

            // Circular (revisión 2026-12-19.1): cinco campos aditivos. El banqueo de la recta (7)
            // no es el de circular (30), y el ángulo de detección (30) es otro parámetro.
            Assert.AreEqual(400, s.GateAglCirclingFt, 0.001);
            Assert.AreEqual(30, s.CirclingAxisDeg, 0.001);
            Assert.AreEqual(30, s.CirclingBankMaxDeg, 0.001);
            Assert.AreEqual(1500, s.CirclingDetectAglFt, 0.001);
            Assert.AreEqual(10, s.CirclingDetectDwellS, 0.001);
        }

        [TestMethod]
        public void Stabilized_SinCamposDeCircular_UsaElValorDeCompilacion()
        {
            // La fixture 2026-12-07.3 no traía los campos de circular: el documento viejo sigue
            // siendo válido y el modo circular usa 400/30/30/1500/10.
            string path = Path.Combine("Fixtures", "acars-parameters-2026-12-07.json");
            AcarsParameters p = AcarsParameters.Parse(File.ReadAllText(path));
            Assert.IsTrue(p.Validate(out _));
            var s = AcarsParamsPolicy.StabilizedFrom(p.Criteria["stabilized"]);
            Assert.AreEqual(400, s.GateAglCirclingFt, 0.001);
            Assert.AreEqual(30, s.CirclingAxisDeg, 0.001);
            Assert.AreEqual(30, s.CirclingBankMaxDeg, 0.001);
            Assert.AreEqual(1500, s.CirclingDetectAglFt, 0.001);
            Assert.AreEqual(10, s.CirclingDetectDwellS, 0.001);
        }

        [TestMethod]
        public void Stabilized_ValoresDeCircularFueraDeRango_Degradan()
        {
            // El cliente no obedece a ciegas: una compuerta 0 dejaría el criterio sin evaluar y un
            // ángulo 0 marcaría cualquier alineación como circular.
            string path = Path.Combine("Fixtures", "acars-parameters-2026-12-19.json");
            string json = File.ReadAllText(path)
                .Replace("\"gate_agl_circling_ft\":400", "\"gate_agl_circling_ft\":0")
                .Replace("\"circling_axis_deg\":30", "\"circling_axis_deg\":0")
                .Replace("\"circling_bank_max_deg\":30", "\"circling_bank_max_deg\":-1")
                .Replace("\"circling_detect_agl_ft\":1500", "\"circling_detect_agl_ft\":0")
                .Replace("\"circling_detect_dwell_s\":10", "\"circling_detect_dwell_s\":0");
            AcarsParameters p = AcarsParameters.Parse(json);
            Assert.IsTrue(p.Validate(out _), "la estructura sigue siendo válida");
            var s = AcarsParamsPolicy.StabilizedFrom(p.Criteria["stabilized"]);
            Assert.AreEqual(400, s.GateAglCirclingFt, 0.001);
            Assert.AreEqual(30, s.CirclingAxisDeg, 0.001);
            Assert.AreEqual(30, s.CirclingBankMaxDeg, 0.001);
            Assert.AreEqual(1500, s.CirclingDetectAglFt, 0.001);
            Assert.AreEqual(10, s.CirclingDetectDwellS, 0.001);
        }

        [TestMethod]
        public void SingleEngineTaxi_UmbralDelBonus()
        {
            Assert.AreEqual(50d, _parameters.SingleEngineThresholdPct.Value, 0.001);
            Assert.AreEqual(5d, AcarsParamsPolicy.SingleEngineTaxiBonus(_parameters, 52), 0.001);
            Assert.AreEqual(0d, AcarsParamsPolicy.SingleEngineTaxiBonus(_parameters, 40), 0.001);
        }

        [TestMethod]
        public void SinDocumento_LosPoliticasDevuelvenNaN()
        {
            // double.NaN = "no hay parámetro": el llamador decide caer al valor de compilación.
            Assert.IsTrue(double.IsNaN(AcarsParamsPolicy.PitchDeduction(null, 3)));
            Assert.IsTrue(double.IsNaN(AcarsParamsPolicy.CentrelineDeduction(null, 20)));
            Assert.IsTrue(double.IsNaN(AcarsParamsPolicy.FlatDeduction(null, true)));
            Assert.IsTrue(double.IsNaN(AcarsParamsPolicy.SingleEngineTaxiBonus(null, 90)));
        }
    }
}
