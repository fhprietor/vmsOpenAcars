using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **El contrato de TechLog v1** (VHOLAR, 04/12/2026).
    ///
    /// Los dos cuerpos de abajo son **literales del servicio real**, capturados el 04/12/2026 con la
    /// clave de VHR055: uno sano (N676VH) y uno bloqueado (HK6247, entrada TEST-NOGO #5 abierta por el
    /// staff). Y los errores son los literales de §5 menos el 400, que también se capturó:
    /// `{"type":"…validation-exception","title":"Validation Error","details":"The description must be at
    /// least 10 characters."…}`.
    ///
    /// Lo que estos tests fijan, más allá de los campos: que el `type` del techlog **no** es un
    /// identificador de avión (N676VH es B77F aquí y B77L en el PIREP), que `health_pct: 50` con cero
    /// horas **no** es rojo, y que un cuerpo raro devuelve `None` en vez de lanzar.
    /// </summary>
    [TestClass]
    public class TechLogContractTests
    {
        // GET /api/techlog/aircraft/94 — N676VH, literal del servicio el 04/12/2026.
        private const string Sano =
            "{\"version\":\"v1\",\"aircraft\":{\"id\":94,\"registration\":\"N676VH\",\"type\":\"B77F\"," +
            "\"airport_id\":\"MMMX\"},\"airframe\":{\"fh_total\":4.17,\"cycles_total\":1," +
            "\"health_pct\":46.67,\"consumption_factor\":1.08},\"dispatchable\":true,\"blockers\":[]," +
            "\"warnings\":[],\"next_due\":{\"kind\":\"line\",\"due_fh\":48},\"override_available\":true," +
            "\"open_entries\":[]}";

        // GET /api/techlog/aircraft/4 — HK6247 con TEST-NOGO, literal del servicio el 04/12/2026.
        private const string Bloqueado =
            "{\"version\":\"v1\",\"aircraft\":{\"id\":4,\"registration\":\"HK6247\",\"type\":\"A21N\"," +
            "\"airport_id\":\"MMMX\"},\"airframe\":{\"fh_total\":0,\"cycles_total\":0,\"health_pct\":50," +
            "\"consumption_factor\":1.075},\"dispatchable\":false,\"blockers\":[{\"code\":\"nogo\"," +
            "\"entry_id\":5,\"since\":\"2026-12-04T18:27:21+00:00\",\"message\":\"Avería de prueba para " +
            "integración vmsOpenAcars (TEST-NOGO)\",\"overridable\":true}],\"warnings\":[]," +
            "\"next_due\":{\"kind\":\"line\",\"due_fh\":48},\"override_available\":true,\"open_entries\":" +
            "[{\"id\":5,\"code\":\"TEST-NOGO\",\"system\":\"00\",\"title\":\"Avería de prueba para " +
            "integración vmsOpenAcars\",\"severity\":\"nogo\",\"state\":\"open\",\"mel_category\":null," +
            "\"mel_reference\":null,\"due_at\":null}]}";

        [TestMethod]
        public void UnAvionSano_EsVerde()
        {
            var s = TechLogContract.Parse(Sano);
            Assert.AreEqual(TechLogBadge.Green, s.Badge);
            Assert.IsTrue(s.Dispatchable);
            Assert.AreEqual("N676VH", s.Registration);
            Assert.AreEqual("B77F", s.AircraftType);
            Assert.AreEqual(46.67, s.HealthPct, 0.01);
            Assert.AreEqual(1.08, s.ConsumptionFactor, 0.001);
            Assert.IsTrue(s.OverrideAvailable);
        }

        [TestMethod]
        public void UnNogo_EsRojoConElMotivoDelServidor()
        {
            var s = TechLogContract.Parse(Bloqueado);
            Assert.AreEqual(TechLogBadge.Red, s.Badge);
            Assert.IsFalse(s.Dispatchable);
            StringAssert.Contains(s.Summary, "Avería de prueba para integración vmsOpenAcars");
            StringAssert.Contains(s.Summary, "override");
        }

        [TestMethod]
        public void LaSaludBajaNoPoneRojoPorSiSola()
        {
            // health_pct 50 con 0 horas es una célula sin historial, no una avería: manda `dispatchable`.
            var s = TechLogContract.Parse(Bloqueado.Replace("\"health_pct\":50", "\"health_pct\":12"));
            Assert.AreEqual(TechLogBadge.Red, s.Badge, "rojo por el blocker, no por la salud");

            var sano = TechLogContract.Parse(Sano.Replace("\"health_pct\":46.67", "\"health_pct\":8"));
            Assert.AreEqual(TechLogBadge.Green, sano.Badge, "un avión sano con salud baja sigue siendo despachable");
        }

        [TestMethod]
        public void SoloAvisos_EsAmbar()
        {
            string conAviso = Sano.Replace("\"warnings\":[]",
                "\"warnings\":[{\"code\":\"degraded\",\"message\":\"Neumáticos al 20 % de vida.\"}]");
            var s = TechLogContract.Parse(conAviso);
            Assert.AreEqual(TechLogBadge.Amber, s.Badge);
            StringAssert.Contains(s.Summary, "Neumáticos al 20 %");
        }

        [TestMethod]
        public void UnCuerpoRaro_DevuelveNoneYNoLanza()
        {
            Assert.AreEqual(TechLogBadge.None, TechLogContract.Parse(null).Badge);
            Assert.AreEqual(TechLogBadge.None, TechLogContract.Parse("").Badge);
            Assert.AreEqual(TechLogBadge.None, TechLogContract.Parse("no es json").Badge);
            Assert.AreEqual(TechLogBadge.None, TechLogContract.Parse("{}").Badge);
            // Un campo nuevo del futuro (§7) no rompe: se ignora.
            Assert.AreEqual(TechLogBadge.Green, TechLogContract.Parse(Sano.Replace("\"version\":\"v1\",",
                "\"version\":\"v1\",\"campo_nuevo\":{\"x\":1},")).Badge);
        }

        [TestMethod]
        public void LosErroresDelContrato_SeTraducenSinReintentar()
        {
            StringAssert.Contains(TechLogContract.DescribeError(401,
                "{\"error\":{\"code\":\"401\",\"message\":\"Invalid or missing API key\"}}"), "clave");
            StringAssert.Contains(TechLogContract.DescribeError(403,
                "{\"type\":\"https://phpvms.net/errors/http-exception\",\"title\":\"Aircraft is not available to this pilot\",\"details\":\"nope\",\"status\":403}"), "reservada");
            StringAssert.Contains(TechLogContract.DescribeError(429,
                "{\"message\":\"Too Many Attempts.\"}"), "espera");
            StringAssert.Contains(TechLogContract.DescribeError(429,
                "{\"error\":\"report_limit_reached\",\"message\":\"Too many reports today\"}"), "espera");
            // El 400 real, con la descripción corta: el detalle sale de `details`.
            StringAssert.Contains(TechLogContract.DescribeError(400,
                "{\"type\":\"…/validation-exception\",\"title\":\"Validation Error\",\"details\":\"The description must be at least 10 characters.\",\"status\":400}"),
                "at least 10 characters");
        }

        [TestMethod]
        public void ElCacheNoValeParaSiempre()
        {
            // 60–120 s pide el contrato; el valor está fijado aquí para que un cambio no pase inadvertido.
            Assert.AreEqual(60, TechLogContract.CacheSeconds);
        }
    }
}
