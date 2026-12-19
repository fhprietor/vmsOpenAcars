using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **El documento real de `/api/acars/parameters`** (VHOLAR, revision `2026-12-05.2`, capturado el
    /// 05/12/2026) y las dos reglas de validación cerradas con el servidor ese mismo día.
    ///
    /// La fixture es el cuerpo **literal** que sirve la instalación: 17 criterios, 7 con bandas y 10 con
    /// `params`, `centreline` ya en `0/3/7` y `pitch` con sus cuatro tramos.
    /// </summary>
    [TestClass]
    public class AcarsParametersTests
    {
        private static string Fixture()
        {
            string path = Path.Combine("Fixtures", "acars-parameters-2026-12-19.json");
            Assert.IsTrue(File.Exists(path), "falta la fixture " + path);
            return File.ReadAllText(path);
        }

        [TestMethod]
        public void ElDocumentoReal_SeLeeYValida()
        {
            AcarsParameters p = AcarsParameters.Parse(Fixture());
            Assert.IsNotNull(p);

            var errors = new List<string>();
            Assert.IsTrue(p.Validate(out errors), string.Join("; ", errors));

            Assert.AreEqual("v1", p.Version);
            // **Fijada a propósito**: cada vez que se sube la fixture hay que mirar el delta, porque una
            // revisión nueva puede cambiar una banda sin cambiar nada más. La 2026-12-07.3 (09/12/2026)
            // añadió la banda `up_to: 0 → 0` de `lights`; la `.3` subió `qnh.max` de 10 a 5 y no tocó nada más.
            // La 2026-12-19.1 (19/12/2026) añadió los cinco campos de aproximación circular a
            // `stabilized.params` (verificado en el cable el 19/12/2026).
            Assert.AreEqual("2026-12-19.1", p.Revision);
            Assert.AreEqual(100, p.BaseScore, 0.001);
            Assert.AreEqual(17, p.Criteria.Count, "los 17 id congelados");
            Assert.AreEqual(1, p.Bonus.Count, "un solo bonus");
            Assert.AreEqual(5, p.Bonus["single_engine_taxi"], 0.001);
            Assert.IsTrue(p.IsUsable);
        }

        [TestMethod]
        public void LasBandas_ReproducenLoQueHaceElClienteHoy()
        {
            AcarsParameters p = AcarsParameters.Parse(Fixture());
            p.Validate(out _);

            // Landing Rate: de 0 a -300 sin deducción (política del 05/12/2026).
            Assert.AreEqual(0, p.Criteria["landing_rate"].DeductionFor(-250, out _), 0.001);
            Assert.AreEqual(5, p.Criteria["landing_rate"].DeductionFor(-350, out _), 0.001);
            Assert.AreEqual(15, p.Criteria["landing_rate"].DeductionFor(-450, out _), 0.001);
            Assert.AreEqual(25, p.Criteria["landing_rate"].DeductionFor(-600, out _), 0.001);
            Assert.AreEqual(40, p.Criteria["landing_rate"].DeductionFor(-900, out _), 0.001);

            // Una tasa positiva no es un descenso: 0, no 40.
            Assert.AreEqual(0, p.Criteria["landing_rate"].DeductionFor(150, out _), 0.001);

            // Overspeed empieza en 0 -> 0: es lo que invalidaba la regla "up_to > 0".
            Assert.AreEqual(0, p.Criteria["overspeed"].DeductionFor(0, out _), 0.001);
            Assert.AreEqual(7, p.Criteria["overspeed"].DeductionFor(1, out _), 0.001);
            Assert.AreEqual(15, p.Criteria["overspeed"].DeductionFor(3, out _), 0.001);

            // Centreline 0/3/7: lo que el cliente ya hace.
            Assert.AreEqual(0, p.Criteria["centreline"].ParamDouble("puntos_bajo"));
            Assert.AreEqual(3, p.Criteria["centreline"].ParamDouble("puntos_medio"));
            Assert.AreEqual(7, p.Criteria["centreline"].ParamDouble("puntos_alto"));

            // El rótulo viene del servidor, no de una tabla del cliente.
            p.Criteria["landing_rate"].DeductionFor(-450, out string label);
            Assert.AreEqual("Hard", label);
        }

        [TestMethod]
        public void Pitch_LlegaConParams_YNoConBandas()
        {
            AcarsParameters p = AcarsParameters.Parse(Fixture());
            p.Validate(out _);

            AcarsCriterion pitch = p.Criteria["pitch"];
            Assert.IsFalse(pitch.IsBandBased, "pitch es no monótono: no cabe en bandas");
            Assert.AreEqual(-2, pitch.ParamDouble("low_max_deg"));
            Assert.AreEqual(10, pitch.ParamDouble("low_deduction"));
            Assert.AreEqual(1, pitch.ParamDouble("smooth_min_deg"));
            Assert.AreEqual(7, pitch.ParamDouble("smooth_max_deg"));
        }

        [TestMethod]
        public void OnTime_TomaElUmbralDeTiming()
        {
            AcarsParameters p = AcarsParameters.Parse(Fixture());
            p.Validate(out _);
            Assert.AreEqual(10, p.Criteria["on_time"].Bands[0].UpTo, "la banda refleja timing.on_time_departure_minutes");
            Assert.AreEqual(p.TimingDouble("on_time_departure_minutes"), p.Criteria["on_time"].Bands[0].UpTo);
        }

        // ---- las dos reglas cerradas con el servidor el 05/12/2026 ----

        [TestMethod]
        public void UnIdQueFalta_RechazaElConjuntoEntero()
        {
            // Regla de la respuesta 03 del servidor: nunca omiten un id, y si falta, se rechaza todo.
            string json = Fixture().Replace("\"id\":\"ivao\"", "\"id\":\"ivao_renombrado\"");
            AcarsParameters p = AcarsParameters.Parse(json);
            var errors = new List<string>();

            Assert.IsFalse(p.Validate(out errors), "sin 'ivao' el conjunto no puede aplicarse");
            Assert.IsFalse(p.IsUsable);
            StringAssert.Contains(string.Join(" ", errors), "ivao");
        }

        [TestMethod]
        public void UnParamDesconocido_SeIgnoraYSeAnota()
        {
            // Aditivo dentro de v1: el criterio se aplica con las claves conocidas.
            string json = Fixture().Replace("\"grados_umbral\":5", "\"grados_umbral\":5,\"campo_nuevo_v1_1\":42");
            AcarsParameters p = AcarsParameters.Parse(json);
            var errors = new List<string>();

            Assert.IsTrue(p.Validate(out errors), string.Join("; ", errors));
            Assert.IsTrue(p.IsUsable);
            StringAssert.Contains(string.Join(" ", p.Notes), "campo_nuevo_v1_1");
        }

        [TestMethod]
        public void UnCuerpoRaro_NoLanza()
        {
            Assert.IsNull(AcarsParameters.Parse(null));
            Assert.IsNull(AcarsParameters.Parse(""));
            Assert.IsNull(AcarsParameters.Parse("no es json"));
            Assert.IsNotNull(AcarsParameters.Parse("{}"), "un objeto vacío se lee; lo rechaza la validación");

            var vacio = AcarsParameters.Parse("{}");
            Assert.IsFalse(vacio.Validate(out var errors));
            StringAssert.Contains(string.Join(" ", errors), "version");
        }

        [TestMethod]
        public void UnaVersionDesconocida_SeRechaza()
        {
            string json = Fixture().Replace("\"version\":\"v1\"", "\"version\":\"v2\"");
            AcarsParameters p = AcarsParameters.Parse(json);
            Assert.IsFalse(p.Validate(out var errors));
            StringAssert.Contains(string.Join(" ", errors), "v2");
        }
    }
}