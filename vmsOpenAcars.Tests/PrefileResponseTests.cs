using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Models;
using vmsOpenAcars.Services;

namespace vmsOpenACars.Tests
{
    /// <summary>
    /// **La respuesta del prefile no puede tumbar el vuelo.**
    ///
    /// El 07/12/2026 un piloto no pudo empezar el VHR07CA (KMEM→KMSP, MD11): el registro traía
    /// `Newtonsoft.Json.JsonReaderException: Error reading JObject from JsonReader. Path '', line 0,
    /// position 0` con la pila dentro de `StartFlight`. Ese mensaje es **`JObject.Parse("")`**: el
    /// servidor había contestado con el cuerpo **vacío** y el cliente lo trataba como si fuera JSON.
    ///
    /// El contrato ya estaba escrito para el `route_warning` («una forma inesperada no rompe el
    /// prefile»); esto lo extiende al cuerpo entero. Lo que se fija aquí:
    /// * un cuerpo ilegible **no lanza** y **no inventa** un `PirepId` — `StartFlight` ya sabe qué
    ///   hacer sin id, y un id inventado sería un vuelo huérfano en phpVMS—;
    /// * el motivo viaja en `Diagnostic` para que el registro diga qué contestó el servidor;
    /// * un **error HTTP** con el cuerpo vacío se cuenta por su **código**, no como fallo de JSON.
    /// </summary>
    [TestClass]
    public class PrefileResponseTests
    {
        /// <summary>El caso del piloto, literal: cuerpo vacío y un 2xx.</summary>
        [TestMethod]
        public void ElCuerpoVacioNoTumbaElVuelo()
        {
            var result = ApiService.ParsePrefileResponse("", 201);

            Assert.IsNull(result.PirepId, "sin cuerpo no hay id que valga");
            Assert.IsFalse(result.Succeeded);
            Assert.IsNull(result.RouteWarning);
            StringAssert.Contains(result.Diagnostic, "201");
            StringAssert.Contains(result.Diagnostic, "cuerpo vacío");
        }

        /// <summary>
        /// Un proxy por delante del servidor contesta HTML cuando el backend se cae. No es JSON y no
        /// puede leerse como si lo fuera.
        /// </summary>
        [TestMethod]
        public void ElHtmlDeUnProxyNoSeLeeComoJson()
        {
            const string html = "<html>\r\n  <body><h1>502 Bad Gateway</h1></body>\r\n</html>";

            var result = ApiService.ParsePrefileResponse(html, 502);

            Assert.IsNull(result.PirepId);
            StringAssert.Contains(result.Diagnostic, "502");
            StringAssert.Contains(result.Diagnostic, "Bad Gateway");
            Assert.IsFalse(result.Diagnostic.Contains("\n"), "el registro es una línea: sin saltos");
        }

        /// <summary>La respuesta buena se sigue leyendo igual: el arreglo no cuesta nada.</summary>
        [TestMethod]
        public void LaRespuestaBuenaSeLeeIgual()
        {
            const string body =
                "{\"data\":{\"id\":\"aYZP527BrpMMkGAz\",\"created_at\":\"2026-11-16T18:00:00+00:00\"," +
                "\"route_warning\":{\"area\":\"SKR11 / BARRANQUILLA\",\"limits\":\"GND-FL999\"," +
                "\"leg\":\"KAGEM-EVPIP\",\"action\":\"revisar_ruta\"}}}";

            var result = ApiService.ParsePrefileResponse(body, 201);

            Assert.AreEqual("aYZP527BrpMMkGAz", result.PirepId);
            Assert.AreEqual(new DateTime(2026, 11, 16, 18, 0, 0, DateTimeKind.Utc),
                            result.ServerCreatedAt.ToUniversalTime());
            Assert.IsNotNull(result.RouteWarning);
            Assert.AreEqual("SKR11 / BARRANQUILLA", result.RouteWarning.Area);
            Assert.IsNull(result.Diagnostic, "un cuerpo entendido no necesita diagnóstico");
        }

        /// <summary>
        /// Un JSON válido **sin** `id` es otra cosa: el cuerpo se entendió y el servidor no creó el
        /// PIREP. No es un problema de lectura, así que no lleva diagnóstico.
        /// </summary>
        [TestMethod]
        public void UnJsonSinIdNoInventaPirepNiDiagnostico()
        {
            var result = ApiService.ParsePrefileResponse("{\"data\":{}}", 201);

            Assert.IsNull(result.PirepId);
            Assert.IsNull(result.Diagnostic);
        }

        /// <summary>Un JSON que no es objeto (`[]` devuelto por una ruta mal montada) tampoco lanza.</summary>
        [TestMethod]
        public void UnJsonQueNoEsObjetoNoLanza()
        {
            var result = ApiService.ParsePrefileResponse("[]", 200);

            Assert.IsNull(result.PirepId);
            Assert.IsNotNull(result.Diagnostic);
        }

        /// <summary>El error con JSON dice el mensaje del servidor, que es lo que el piloto necesita leer.</summary>
        [TestMethod]
        public void ElErrorDelServidorDiceSuMensaje()
        {
            var message = ApiService.DescribePrefileError(
                "{\"message\":\"Ya tienes un PIREP abierto para este vuelo\"}", 422);

            Assert.AreEqual("Ya tienes un PIREP abierto para este vuelo", message);
        }

        /// <summary>
        /// Y el error **sin** cuerpo se cuenta por su código: antes, este caso lanzaba
        /// `JsonReaderException` y el 500 real desaparecía del mensaje.
        /// </summary>
        [TestMethod]
        public void ElErrorSinCuerpoDiceElCodigoHttp()
        {
            var message = ApiService.DescribePrefileError("", 500);

            StringAssert.Contains(message, "HTTP 500");
            StringAssert.Contains(message, "cuerpo vacío");
        }

        /// <summary>El trozo que va al registro: una línea, y sin pasarse aunque el cuerpo sea enorme.</summary>
        [TestMethod]
        public void ElTrozoEsUnaLineaYCabe()
        {
            Assert.AreEqual("a b c", ApiService.Snippet("a\r\n\r\n b \t c"));

            var longText = new string('x', 500);
            Assert.AreEqual(161, ApiService.Snippet(longText).Length, "160 + el gancho");
        }
    }
}
