using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenACars.Tests
{
    /// <summary>
    /// **El contrato de `company_notams`** (VHOLAR, respuesta 34, 28/12/2026): el mismo documento
    /// que devuelve el login y `GET /api/acars/company-notams`.
    ///
    /// Lo que se fija aquí es lo que puede costar caro:
    /// - el ejemplo real del contrato se lee campo a campo;
    /// - el campo es **aditivo**: si falta o llega mal formado, el login sigue siendo bueno y el
    ///   cliente preguntará al endpoint;
    /// - una copia guardada **cae lo caducado** pero **no reordena** lo que el servidor ordenó;
    /// - el `count` que se enseña es el de avisos que de verdad hay, no un número que pueda mentir.
    /// </summary>
    [TestClass]
    public class CompanyNotamsContractTests
    {
        /// <summary>El documento literal de la respuesta 34 de VHOLAR (28/12/2026).</summary>
        private const string NotamsJson =
            "{\"version\":\"v1\",\"generated_at\":\"2026-12-28T23:15:00Z\",\"count\":1,\"data\":[" +
            "{\"id\":1,\"reference\":null,\"title\":\"OM-A REV 7 TRNG COURSE\"," +
            "\"body\":\"A0001/27 NOTAMN\\n...\",\"severity\":\"info\"," +
            "\"starts_at\":\"2026-12-28T22:54:00Z\",\"ends_at\":\"2027-03-31T23:59:00Z\"," +
            "\"updated_at\":\"2026-12-28T23:10:00Z\"}]}";

        [TestMethod]
        public void ElEjemploDelContratoSeLeeEntero()
        {
            CompanyNotamsDocument doc = CompanyNotamsContract.Parse(NotamsJson);

            Assert.IsNotNull(doc);
            Assert.AreEqual("v1", doc.Version);
            Assert.AreEqual(new DateTime(2026, 12, 28, 23, 15, 0, DateTimeKind.Utc), doc.GeneratedAt);
            Assert.AreEqual(1, doc.Count);
            Assert.AreEqual(1, doc.Data.Count);

            CompanyNotam n = doc.Data[0];
            Assert.AreEqual(1, n.Id);
            Assert.IsNull(n.Reference);
            Assert.AreEqual("OM-A REV 7 TRNG COURSE", n.Title);
            Assert.AreEqual("A0001/27 NOTAMN\n...", n.Body);
            Assert.AreEqual("info", n.Severity);
            Assert.AreEqual(new DateTime(2026, 12, 28, 22, 54, 0, DateTimeKind.Utc), n.StartsAt);
            Assert.AreEqual(new DateTime(2027, 3, 31, 23, 59, 0, DateTimeKind.Utc), n.EndsAt);
            Assert.AreEqual(new DateTime(2026, 12, 28, 23, 10, 0, DateTimeKind.Utc), n.UpdatedAt);
        }

        [TestMethod]
        public void UnDocumentoVacioEsValido()
        {
            CompanyNotamsDocument doc = CompanyNotamsContract.Parse(
                "{\"version\":\"v1\",\"generated_at\":\"2026-12-28T23:15:00Z\",\"count\":0,\"data\":[]}");

            Assert.IsNotNull(doc, "el campo existe siempre aunque no haya avisos");
            Assert.AreEqual(0, doc.Count);
            Assert.AreEqual(0, doc.Data.Count);
        }

        [TestMethod]
        public void ElLoginTraeElDocumentoYSigueSiendoBueno()
        {
            string body = "{\"api_key\":\"abc\",\"created\":false,\"user\":{\"ident\":\"VHR017\"}," +
                          "\"company_notams\":" + NotamsJson + "}";

            LoginResult r = AuthLoginContract.Parse(200, body);

            Assert.AreEqual(LoginOutcome.Ok, r.Outcome);
            Assert.AreEqual("abc", r.ApiKey);
            Assert.IsNotNull(r.CompanyNotams);
            Assert.AreEqual(1, r.CompanyNotams.Data.Count);
            Assert.AreEqual("OM-A REV 7 TRNG COURSE", r.CompanyNotams.Data[0].Title);
        }

        [TestMethod]
        public void SinElCampo_OLegible_ElLoginSigueSiendoBueno()
        {
            // Servidor anterior: no manda el campo. El cliente preguntará al endpoint.
            LoginResult sinCampo = AuthLoginContract.Parse(200, "{\"api_key\":\"abc\"}");
            Assert.AreEqual(LoginOutcome.Ok, sinCampo.Outcome);
            Assert.IsNull(sinCampo.CompanyNotams);

            // El campo existe pero no es el documento: tampoco puede tumbar el login.
            foreach (string raro in new[] { "\"basura\"", "[]", "42", "null", "{\"data\":\"no-es-lista\"}" })
            {
                LoginResult r = AuthLoginContract.Parse(
                    200, "{\"api_key\":\"abc\",\"company_notams\":" + raro + "}");
                Assert.AreEqual(LoginOutcome.Ok, r.Outcome, "company_notams=" + raro);
                Assert.IsNull(r.CompanyNotams, "company_notams=" + raro);
            }
        }

        [TestMethod]
        public void UnDocumentoIlegibleNoLanza()
        {
            foreach (string body in new[] { "", null, "{{{", "[]", "42", "{\"data\":\"no-es-lista\"}" })
                Assert.IsNull(CompanyNotamsContract.Parse(body), "cuerpo: " + (body ?? "<null>"));
        }

        [TestMethod]
        public void UnElementoRaroNoInvalidaElRestoYLasFechasMalasNoTumban()
        {
            CompanyNotamsDocument doc = CompanyNotamsContract.Parse(
                "{\"version\":\"v1\",\"data\":[\"no-es-objeto\"," +
                "{\"title\":\"Sin id ni fechas\",\"severity\":\"warning\",\"starts_at\":\"ayer\"}]}");

            Assert.IsNotNull(doc);
            Assert.AreEqual(1, doc.Data.Count);
            Assert.AreEqual(0, doc.Data[0].Id);
            Assert.AreEqual("Sin id ni fechas", doc.Data[0].Title);
            Assert.IsNull(doc.Data[0].StartsAt);
            Assert.IsNull(doc.Data[0].EndsAt);
            Assert.AreEqual(1, doc.Count, "count se recalcula con los avisos que de verdad hay");
        }

        [TestMethod]
        public void LaCopiaGuardadaQuitaLoCaducado_YRespetaLoSinFecha()
        {
            // A: vigente; B: vencida (ends_at pasada); C: aún no empieza; D: sin fechas.
            CompanyNotamsDocument doc = CompanyNotamsContract.Parse(
                "{\"version\":\"v1\",\"count\":4,\"data\":[" +
                "{\"id\":1,\"title\":\"Vigente\",\"ends_at\":\"2027-03-31T23:59:00Z\"}," +
                "{\"id\":2,\"title\":\"Vencida\",\"ends_at\":\"2026-12-01T00:00:00Z\"}," +
                "{\"id\":3,\"title\":\"Futura\",\"starts_at\":\"2027-06-01T00:00:00Z\"}," +
                "{\"id\":4,\"title\":\"Sin fechas\"}]}");

            CompanyNotamsDocument visible =
                doc.VisibleAt(new DateTime(2026, 12, 28, 23, 15, 0, DateTimeKind.Utc));

            CollectionAssert.AreEqual(new[] { 1L, 4L },
                new[] { visible.Data[0].Id, visible.Data[1].Id });
            Assert.AreEqual(2, visible.Count);
            Assert.AreEqual(2, visible.Data.Count);
            Assert.AreEqual(4, doc.Data.Count, "filtrar no modifica el documento original");
        }

        [TestMethod]
        public void LosLimitesDeVigenciaSonDelContrato()
        {
            DateTime now = new DateTime(2026, 12, 28, 23, 15, 0, DateTimeKind.Utc);
            var notam = new CompanyNotam { EndsAt = now };
            Assert.IsFalse(notam.IsVisibleAt(now), "ends_at es exclusivo: ya no es futuro");

            notam = new CompanyNotam { StartsAt = now };
            Assert.IsTrue(notam.IsVisibleAt(now), "starts_at es inclusivo: ya está cumplido");

            notam = new CompanyNotam();
            Assert.IsTrue(notam.IsVisibleAt(now), "vacío = sin límite");
        }

        [TestMethod]
        public void LaSeveridadSeTraducePorSuClave()
        {
            Assert.AreEqual("Notams_SeverityCritical", CompanyNotamsContract.SeverityKey("critical"));
            Assert.AreEqual("Notams_SeverityCritical", CompanyNotamsContract.SeverityKey(" CRITICAL "));
            Assert.AreEqual("Notams_SeverityWarning", CompanyNotamsContract.SeverityKey("warning"));
            Assert.AreEqual("Notams_SeverityWarning", CompanyNotamsContract.SeverityKey("caution"));
            Assert.AreEqual("Notams_SeverityInfo", CompanyNotamsContract.SeverityKey("info"));
            Assert.AreEqual("Notams_SeverityInfo", CompanyNotamsContract.SeverityKey(null));
            Assert.AreEqual("Notams_SeverityInfo", CompanyNotamsContract.SeverityKey("otra-cosa"));
        }

        [TestMethod]
        public void ElCuerpoRealDelEndpointSeLeeEntero()
        {
            string path = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "Fixtures", "company-notams-2026-12-28.json");
            Assert.IsTrue(System.IO.File.Exists(path), "falta el fixture del cable: " + path);

            CompanyNotamsDocument doc = CompanyNotamsContract.Parse(System.IO.File.ReadAllText(path));

            Assert.IsNotNull(doc);
            Assert.AreEqual("v1", doc.Version);
            Assert.AreEqual(1, doc.Count);
            CompanyNotam n = doc.Data[0];
            Assert.AreEqual(1, n.Id);
            Assert.AreEqual("OM-A REV 7 TRNG COURSE", n.Title);
            Assert.IsTrue(n.Body.Contains("CURRENT CERT VALID TIL 31 MAR 2027."));
            Assert.AreEqual("info", n.Severity);
            Assert.IsTrue(n.IsVisibleAt(new DateTime(2026, 12, 28, 23, 20, 0, DateTimeKind.Utc)));
        }

        [TestMethod]
        public void ElBloqueDelLogLlevaTituloReferenciaVigenciaYCuerpo()
        {
            var notam = new CompanyNotam
            {
                Id = 2,
                Reference = "A0001/27",
                Title = "OM-A REV 7 TRNG COURSE",
                Body = "Linea 1\r\nLinea 2",
                Severity = "warning",
                StartsAt = new DateTime(2026, 12, 28, 22, 54, 0, DateTimeKind.Utc),
                EndsAt = new DateTime(2027, 3, 31, 23, 59, 0, DateTimeKind.Utc),
                UpdatedAt = new DateTime(2026, 12, 28, 23, 10, 0, DateTimeKind.Utc)
            };

            string block = CompanyNotamsText.LogBlock(notam);

            Assert.IsTrue(block.Contains("OM-A REV 7 TRNG COURSE"), "falta el título");
            Assert.IsTrue(block.Contains("A0001/27"), "falta la referencia");
            Assert.IsTrue(block.Contains("28/12/2026 22:54 UTC"), "falta el inicio");
            Assert.IsTrue(block.Contains("31/03/2027 23:59 UTC"), "falta el fin");
            Assert.IsTrue(block.Contains("Linea 1\nLinea 2"), "el cuerpo conserva los saltos de línea");
            Assert.IsFalse(block.Contains("\r"), "el bloque del log usa saltos LF");
        }

        [TestMethod]
        public void ElRawJsonSirveParaLaCopiaGuardada()
        {
            CompanyNotamsDocument doc = CompanyNotamsContract.Parse(NotamsJson);
            CompanyNotamsDocument again = CompanyNotamsContract.Parse(doc.RawJson);

            Assert.IsNotNull(again);
            Assert.AreEqual(doc.Count, again.Count);
            Assert.AreEqual(doc.Data[0].Title, again.Data[0].Title);
            Assert.AreEqual(doc.Data[0].EndsAt, again.Data[0].EndsAt);
        }
    }
}
