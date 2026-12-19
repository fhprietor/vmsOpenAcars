using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using vmsOpenAcars.Models.Mobile;
using vmsOpenAcars.Services.MobileProxy;

namespace vmsOpenACars.Tests
{
    /// <summary>
    /// El servidor de la fase 1, de punta a punta sobre loopback: TLS autofirmado, HTTP/1.1,
    /// emparejamiento, Bearer, límites y WebSocket. No hay simulador ni `FlightManager`: la fuente
    /// es un doble que devuelve las instantáneas que prepara cada test. La captura real de VHR640
    /// se usa para la telemetría.
    /// </summary>
    [TestClass]
    public class MobileProxyServerTests
    {
        private readonly List<MobileProxyService> _services = new List<MobileProxyService>();
        private readonly List<string> _tempDirs = new List<string>();

        [TestCleanup]
        public void Cleanup()
        {
            foreach (MobileProxyService service in _services)
            {
                try { service.Stop(); } catch { }
            }
            _services.Clear();
            foreach (string dir in _tempDirs)
            {
                try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
            }
            _tempDirs.Clear();
        }

        private sealed class FakeSource : IMobileProxySnapshotSource
        {
            public MobileTelemetrySnapshot Telemetry { get; set; }
            public MobileStatusSnapshot Status { get; set; }
            public MobileFlightSnapshot Flight { get; set; }

            public MobileTelemetrySnapshot GetTelemetry() => Telemetry;

            public MobileStatusSnapshot GetStatus(DateTime? lastTelemetryUtc)
            {
                MobileStatusSnapshot s = Status ?? new MobileStatusSnapshot
                {
                    App = "FDA-ACARS",
                    Version = "1.1.0",
                    Simulator = "Desconocido",
                    Connected = false,
                    FlightActive = false,
                    Phase = "Idle"
                };
                return new MobileStatusSnapshot
                {
                    App = s.App,
                    Version = s.Version,
                    Simulator = s.Simulator,
                    Connected = s.Connected,
                    FlightActive = s.FlightActive,
                    PirepId = s.PirepId,
                    Phase = s.Phase,
                    FlightStartedUtc = s.FlightStartedUtc,
                    LastTelemetryUtc = MobileTime.Utc(lastTelemetryUtc)
                };
            }

            public MobileFlightSnapshot GetFlight()
                => Flight ?? new MobileFlightSnapshot { Active = false };
        }

        private MobileProxyService NewService(FakeSource source, Func<DateTime> clock = null)
        {
            string dir = Path.Combine(Path.GetTempPath(),
                "vmsOpenACars-mobileproxy-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            _tempDirs.Add(dir);

            MobileProxyCertificate cert = MobileProxyCertificate.LoadOrCreate(dir);
            var store = new MobileProxyDeviceStore(Path.Combine(dir, "devices.json"));
            var service = new MobileProxyService(
                source, store, cert, IPAddress.Loopback, 0, clock);
            _services.Add(service);
            return service;
        }

        private static MobileTelemetrySnapshot LoadTelemetryFixture()
        {
            string path = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "Fixtures",
                "mobile-telemetry-vhr640-2026-12-18.json");
            JObject root = JObject.Parse(File.ReadAllText(path));
            return root["expected"].ToObject<MobileTelemetrySnapshot>();
        }

        private static MobileStatusSnapshot SampleStatus(string phase = "Approach", bool connected = true)
        {
            return new MobileStatusSnapshot
            {
                App = "FDA-ACARS",
                Version = "1.1.0",
                Simulator = "MSFS 2024",
                Connected = connected,
                FlightActive = true,
                PirepId = "MKal0Z40olvm8ayq",
                Phase = phase,
                FlightStartedUtc = "2026-12-18T21:23:34Z"
            };
        }

        private static MobileFlightSnapshot SampleFlight()
        {
            return new MobileFlightSnapshot
            {
                Active = true,
                PirepId = "MKal0Z40olvm8ayq",
                FlightNumber = "640",
                Pilot = new MobilePilot { Id = "55", Name = "Piloto VHR" },
                Aircraft = new MobileAircraft
                {
                    Title = "777F", Registration = "N676VH", Icao = "B77L", Model = null
                },
                Plan = new MobilePlanSummary
                {
                    Origin = "MPTO",
                    Destination = "SKBO",
                    Alternate = "SKCL",
                    Route = "DCT IRATA DCT ILTUR UQ122 TIRTO TIRT5E",
                    CruiseAltitudeFt = 35000,
                    DistanceNm = 505.0,
                    DestinationRunway = "14R",
                    VrefKt = 150
                }
            };
        }

        private static HttpClient NewClient()
        {
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback =
                    (request, cert, chain, errors) => true
            };
            return new HttpClient(handler);
        }

        private static async Task<JObject> PairAsync(
            HttpClient client, MobileProxyService service, string token = null)
        {
            string pairingToken = token;
            if (pairingToken == null)
            {
                MobilePairingOffer offer = service.CreatePairingOffer();
                Assert.IsNotNull(offer, "el proxy tiene que estar encendido para generar el QR");
                pairingToken = offer.PairingToken;
            }

            string body = JsonConvert.SerializeObject(new
            {
                pairing_token = pairingToken,
                device_name = "Pixel 9"
            });
            var content = new StringContent(body, Encoding.UTF8, "application/json");
            HttpResponseMessage response = await client.PostAsync("api/v1/pair", content);
            string text = await response.Content.ReadAsStringAsync();
            Assert.AreEqual(200, (int)response.StatusCode, text);
            return JObject.Parse(text);
        }

        private static async Task<HttpResponseMessage> GetAsync(
            HttpClient client, string path, string bearer = null)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, path);
            if (bearer != null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            return await client.SendAsync(request);
        }

        private static async Task<JObject> ErrorAsync(HttpResponseMessage response)
        {
            string text = await response.Content.ReadAsStringAsync();
            return JObject.Parse(text);
        }

        private static async Task<bool> WaitUntilAsync(Func<Task<bool>> condition, int timeoutMs = 4000)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                if (await condition()) return true;
                await Task.Delay(100);
            }
            return false;
        }

        [TestMethod]
        public async Task HealthNoPideTokenYNoExponeDatosDelVuelo()
        {
            var source = new FakeSource
            {
                Telemetry = LoadTelemetryFixture(),
                Status = SampleStatus()
            };
            MobileProxyService service = NewService(source);
            service.Start();
            Assert.IsTrue(service.IsRunning);
            Assert.AreEqual(IPAddress.Loopback, service.BindAddress);

            using (HttpClient client = NewClient())
            {
                client.BaseAddress = new Uri(service.Url + "/");

                HttpResponseMessage health = await GetAsync(client, "api/v1/health");
                string text = await health.Content.ReadAsStringAsync();
                Assert.AreEqual(200, (int)health.StatusCode, text);
                JObject json = JObject.Parse(text);
                Assert.AreEqual(1, json["v"].Value<int>());
                Assert.AreEqual(1, json["schema"].Value<int>());
                Assert.AreEqual("ok", json["status"].Value<string>());
                Assert.IsNull(json["data"], "health no lleva datos del vuelo");
                Assert.IsFalse(text.Contains("MKal0Z40olvm8ayq"));
                Assert.IsFalse(text.Contains("777F"));

                HttpResponseMessage status = await GetAsync(client, "api/v1/status");
                Assert.AreEqual(401, (int)status.StatusCode);
                JObject error = await ErrorAsync(status);
                Assert.AreEqual("UNAUTHORIZED", error["error"]["code"].Value<string>());
            }
        }

        [TestMethod]
        public async Task Emparejamiento_UnSoloUsoYRevocacionDelDispositivo()
        {
            var source = new FakeSource { Status = SampleStatus() };
            MobileProxyService service = NewService(source);
            service.Start();

            using (HttpClient client = NewClient())
            {
                client.BaseAddress = new Uri(service.Url + "/");

                MobilePairingOffer offer = service.CreatePairingOffer();
                Assert.IsTrue(offer.Url.StartsWith("https://127.0.0.1:"), offer.Url);
                Assert.AreEqual(service.Port, offer.Port);
                Assert.IsTrue(offer.PairingToken.StartsWith("q3"));
                Assert.AreEqual(service.FingerprintSha256, offer.FingerprintSha256);
                StringAssert.EndsWith(offer.Url, ":" + service.Port);

                JObject pair = await PairAsync(client, service, offer.PairingToken);
                string deviceToken = pair["device_token"].Value<string>();
                string deviceId = pair["device_id"].Value<string>();
                Assert.IsTrue(deviceToken.StartsWith("d3"));
                Assert.IsTrue(deviceId.StartsWith("dev_"));
                Assert.AreEqual("FDA-ACARS", pair["server"]["name"].Value<string>());
                Assert.AreEqual(1, pair["server"]["schema"].Value<int>());
                Assert.AreEqual(service.SessionId, pair["server"]["session_id"].Value<string>());

                // Reutilizar el pairing_token no vuelve a dar token.
                HttpResponseMessage reused = await client.PostAsync(
                    "api/v1/pair",
                    new StringContent(JsonConvert.SerializeObject(new
                    {
                        pairing_token = offer.PairingToken,
                        device_name = "Otro"
                    }), Encoding.UTF8, "application/json"));
                Assert.AreEqual(401, (int)reused.StatusCode);
                Assert.AreEqual("PAIRING_USED",
                    (await ErrorAsync(reused))["error"]["code"].Value<string>());

                HttpResponseMessage status = await GetAsync(client, "api/v1/status", deviceToken);
                string text = await status.Content.ReadAsStringAsync();
                Assert.AreEqual(200, (int)status.StatusCode, text);
                JObject json = JObject.Parse(text);
                Assert.AreEqual("FDA-ACARS", json["data"]["app"].Value<string>());
                Assert.AreEqual("MSFS 2024", json["data"]["simulator"].Value<string>());
                Assert.IsTrue(json["data"]["connected"].Value<bool>());
                Assert.AreEqual("MKal0Z40olvm8ayq", json["data"]["pirep_id"].Value<string>());
                Assert.AreEqual(service.SessionId, json["session_id"].Value<string>());

                Assert.IsTrue(service.RevokeDevice(deviceId));
                HttpResponseMessage afterRevoke =
                    await GetAsync(client, "api/v1/status", deviceToken);
                Assert.AreEqual(401, (int)afterRevoke.StatusCode);
                Assert.AreEqual("UNAUTHORIZED",
                    (await ErrorAsync(afterRevoke))["error"]["code"].Value<string>());
            }
        }

        [TestMethod]
        public async Task PairingCaducado_A5MinutosSeRechazaYUnNuevoQrInvalidaElAnterior()
        {
            DateTime now = new DateTime(2026, 12, 18, 22, 0, 0, DateTimeKind.Utc);
            var source = new FakeSource { Status = SampleStatus() };
            MobileProxyService service = NewService(source, () => now);
            service.Start();

            using (HttpClient client = NewClient())
            {
                client.BaseAddress = new Uri(service.Url + "/");

                MobilePairingOffer expired = service.CreatePairingOffer();
                now = now.AddMinutes(5).AddSeconds(1);
                HttpResponseMessage response = await client.PostAsync(
                    "api/v1/pair",
                    new StringContent(JsonConvert.SerializeObject(new
                    {
                        pairing_token = expired.PairingToken,
                        device_name = "Pixel 9"
                    }), Encoding.UTF8, "application/json"));
                Assert.AreEqual(401, (int)response.StatusCode);
                Assert.AreEqual("PAIRING_EXPIRED",
                    (await ErrorAsync(response))["error"]["code"].Value<string>());

                // Un QR nuevo invalida el anterior aunque todavía no haya caducado.
                MobilePairingOffer first = service.CreatePairingOffer();
                MobilePairingOffer second = service.CreatePairingOffer();
                Assert.AreNotEqual(first.PairingToken, second.PairingToken);
                HttpResponseMessage oldToken = await client.PostAsync(
                    "api/v1/pair",
                    new StringContent(JsonConvert.SerializeObject(new
                    {
                        pairing_token = first.PairingToken,
                        device_name = "Pixel 9"
                    }), Encoding.UTF8, "application/json"));
                Assert.AreEqual(401, (int)oldToken.StatusCode);
                Assert.AreEqual("UNAUTHORIZED",
                    (await ErrorAsync(oldToken))["error"]["code"].Value<string>());
            }
        }

        [TestMethod]
        public async Task TelemetryYFlight_ContratoConBearerYBadQueFaltaData()
        {
            var source = new FakeSource
            {
                Telemetry = null,
                Status = SampleStatus(),
                Flight = SampleFlight()
            };
            MobileProxyService service = NewService(source);
            service.Start();

            using (HttpClient client = NewClient())
            {
                client.BaseAddress = new Uri(service.Url + "/");
                JObject pair = await PairAsync(client, service);
                string bearer = pair["device_token"].Value<string>();

                HttpResponseMessage emptyTelemetry = await GetAsync(client, "api/v1/telemetry", bearer);
                string emptyText = await emptyTelemetry.Content.ReadAsStringAsync();
                Assert.AreEqual(200, (int)emptyTelemetry.StatusCode, emptyText);
                JObject emptyJson = JObject.Parse(emptyText);
                Assert.AreEqual(1, emptyJson["v"].Value<int>());
                Assert.AreEqual(0, emptyJson["seq"].Value<long>());
                Assert.IsNull(emptyJson["data"], "sin simulador la telemetría no lleva data");

                // Ahora llega la captura real de VHR640 y el siguiente tick la publica.
                MobileTelemetrySnapshot fixture = LoadTelemetryFixture();
                source.Telemetry = fixture;
                Assert.IsTrue(await WaitUntilAsync(async () =>
                {
                    HttpResponseMessage r = await GetAsync(client, "api/v1/telemetry", bearer);
                    JObject j = JObject.Parse(await r.Content.ReadAsStringAsync());
                    return j["data"] != null && j["seq"].Value<long>() > 0;
                }), "la telemetría real no llegó al endpoint en el plazo");

                HttpResponseMessage telemetry = await GetAsync(client, "api/v1/telemetry", bearer);
                JObject tjson = JObject.Parse(await telemetry.Content.ReadAsStringAsync());
                Assert.IsTrue(tjson["seq"].Value<long>() > 0);
                Assert.AreEqual(4.701594, tjson["data"]["lat"].Value<double>(), 1e-9);
                Assert.AreEqual(8532, tjson["data"]["altitude_msl_ft"].Value<double>(), 1e-9);
                Assert.AreEqual(JTokenType.Null, tjson["data"]["heading_mag_deg"].Type);
                Assert.AreEqual("FLAPS 25", tjson["data"]["flaps_label"].Value<string>());
                Assert.AreEqual(83.34, tjson["data"]["flaps_pct"].Value<double>(), 1e-9);

                HttpResponseMessage flightResponse = await GetAsync(client, "api/v1/flight", bearer);
                string flightText = await flightResponse.Content.ReadAsStringAsync();
                Assert.AreEqual(200, (int)flightResponse.StatusCode, flightText);
                JObject flight = JObject.Parse(flightText);
                Assert.AreEqual("MKal0Z40olvm8ayq", flight["data"]["pirep_id"].Value<string>());
                Assert.AreEqual("777F", flight["data"]["aircraft"]["title"].Value<string>());
                Assert.AreEqual("SKBO", flight["data"]["plan"]["destination"].Value<string>());
                Assert.IsFalse(flightText.Contains("secreto"));
                Assert.IsFalse(flightText.Contains("PdfUrl"));
            }
        }

        [TestMethod]
        public async Task WebSocket_HelloEventosYPong()
        {
            var source = new FakeSource
            {
                Status = SampleStatus("Approach"),
                Flight = SampleFlight()
            };
            MobileProxyService service = NewService(source);
            service.Start();

            using (HttpClient client = NewClient())
            {
                client.BaseAddress = new Uri(service.Url + "/");
                JObject pair = await PairAsync(client, service);
                string bearer = pair["device_token"].Value<string>();

                // .NET Framework 4.8 no expone `RemoteCertificateValidationCallback` en
                // `ClientWebSocketOptions`; el test acepta el certificado autofirmado del proxy
                // por el callback global de TLS (solo en este proceso de pruebas).
                ServicePointManager.ServerCertificateValidationCallback =
                    (sender, cert, chain, errors) => true;
                using (var ws = new ClientWebSocket())
                {
                    ws.Options.SetRequestHeader("Authorization", "Bearer " + bearer);
                    string wsUrl = service.Url.Replace("https://", "wss://") + "/api/v1/stream";
                    await ws.ConnectAsync(new Uri(wsUrl), CancellationToken.None);

                    JObject hello = await ReceiveJsonAsync(ws);
                    Assert.IsNotNull(hello);
                    Assert.AreEqual("hello", hello["type"].Value<string>());
                    Assert.AreEqual(1, hello["v"].Value<int>());
                    Assert.AreEqual(service.SessionId, hello["session_id"].Value<string>());
                    Assert.AreEqual(service.SessionId, hello["data"]["session_id"].Value<string>());
                    Assert.AreEqual(hello["latest_seq"].Value<long>(),
                        hello["data"]["latest_seq"].Value<long>());

                    // Un cambio de estado y la telemetría real deben llegar como eventos.
                    source.Telemetry = LoadTelemetryFixture();
                    source.Status = SampleStatus("Landing");

                    JObject telemetry = await ReceiveUntilAsync(ws,
                        m => m["type"].Value<string>() == "telemetry");
                    Assert.IsNotNull(telemetry, "no llegó el evento telemetry");
                    Assert.AreEqual(4.701594, telemetry["data"]["lat"].Value<double>(), 1e-9);
                    Assert.AreEqual("Landing", telemetry["data"]["phase"].Value<string>());

                    JObject status = await ReceiveUntilAsync(ws,
                        m => m["type"].Value<string>() == "status" &&
                             m["data"]["phase"].Value<string>() == "Landing");
                    Assert.IsNotNull(status, "no llegó el evento status del cambio de fase");
                    Assert.AreEqual("MKal0Z40olvm8ayq", status["data"]["pirep_id"].Value<string>());

                    JObject phase = await ReceiveUntilAsync(ws,
                        m => m["type"].Value<string>() == "phase" &&
                             m["data"]["phase"].Value<string>() == "Landing");
                    Assert.IsNotNull(phase, "no llegó el evento phase");

                    await ws.SendAsync(
                        new ArraySegment<byte>(Encoding.UTF8.GetBytes("{\"type\":\"ping\"}")),
                        WebSocketMessageType.Text, true, CancellationToken.None);
                    JObject pong = await ReceiveUntilAsync(ws,
                        m => m["type"].Value<string>() == "pong");
                    Assert.IsNotNull(pong, "el servidor no respondió pong al ping del móvil");
                    Assert.AreEqual(1, pong["v"].Value<int>());
                }

                // Sin Bearer el upgrade no se concede.
                using (var unauthorized = new ClientWebSocket())
                {
                    string wsUrl = service.Url.Replace("https://", "wss://") + "/api/v1/stream";
                    try
                    {
                        await unauthorized.ConnectAsync(new Uri(wsUrl), CancellationToken.None);
                        Assert.Fail("el stream sin token no puede conectar");
                    }
                    catch (WebSocketException)
                    {
                        // Esperado: el servidor responde 401 al upgrade.
                    }
                }
            }
        }

        [TestMethod]
        public async Task CuerpoDemasiadoGrande_SeRechazaCon413()
        {
            var source = new FakeSource { Status = SampleStatus() };
            MobileProxyService service = NewService(source);
            service.Start();

            using (HttpClient client = NewClient())
            {
                client.BaseAddress = new Uri(service.Url + "/");
                string big = new string('a', MobileProxyLimits.MaxRequestBodyBytes + 100);
                var content = new StringContent(big, Encoding.UTF8, "application/json");
                HttpResponseMessage response = await client.PostAsync("api/v1/pair", content);
                Assert.AreEqual(413, (int)response.StatusCode);
                string text = await response.Content.ReadAsStringAsync();
                JObject json = JObject.Parse(text);
                Assert.AreEqual("PAYLOAD_TOO_LARGE", json["error"]["code"].Value<string>());
            }
        }

        private static async Task<JObject> ReceiveJsonAsync(ClientWebSocket ws, int timeoutMs = 5000)
        {
            byte[] buffer = new byte[8192];
            using (var cts = new CancellationTokenSource(timeoutMs))
            {
                WebSocketReceiveResult result = await ws.ReceiveAsync(
                    new ArraySegment<byte>(buffer), cts.Token);
                if (result.MessageType == WebSocketMessageType.Close) return null;
                return JObject.Parse(Encoding.UTF8.GetString(buffer, 0, result.Count));
            }
        }

        private static async Task<JObject> ReceiveUntilAsync(
            ClientWebSocket ws, Func<JObject, bool> predicate, int timeoutMs = 6000)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                int remaining = (int)Math.Max(1, (deadline - DateTime.UtcNow).TotalMilliseconds);
                try
                {
                    JObject message = await ReceiveJsonAsync(ws, remaining);
                    if (message == null) return null;
                    if (predicate(message)) return message;
                }
                catch (OperationCanceledException) { return null; }
            }
            return null;
        }
    }
}
