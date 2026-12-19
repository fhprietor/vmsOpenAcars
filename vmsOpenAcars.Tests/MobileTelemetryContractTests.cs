using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using vmsOpenAcars.Core.Flight;
using vmsOpenAcars.Models;
using vmsOpenAcars.Models.Mobile;
using vmsOpenAcars.Services;
using vmsOpenAcars.Services.MobileProxy;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **Contrato móvil v1, fase 0.** La instantánea se ata a la captura real del vuelo VHR640
    /// (`MKal0Z40olvm8ayq`, B777F, MPTO→SKBO) que publica `Docs/PROXY-MOVIL.md` §4.3: es la única
    /// muestra completa de vuelo real que hay en el repositorio. El fixture guarda a la vez la
    /// entrada cruda (`RawTelemetryData` + estado de `FlightManager`) y el JSON exacto que espera
    /// el móvil, para que el test detecte cualquier campo que se renombre, se pierda o se rellene
    /// con un cero donde el contrato pide `null`.
    ///
    /// El resto de casos (simulador desconectado, datos ausentes) son reglas del contrato, no
    /// valores de vuelo: llevan datos mínimos a propósito y no pretenden pasar por una traza real.
    /// </summary>
    [TestClass]
    public class MobileTelemetryContractTests
    {
        private static readonly string[] ContractFields =
        {
            "lat", "lon", "altitude_msl_ft", "altitude_agl_ft", "radio_altitude_ft",
            "vertical_speed_fpm", "ground_speed_kt", "ias_kt", "heading_true_deg",
            "heading_mag_deg", "pitch_deg", "bank_deg", "g_force", "on_ground", "phase",
            "flaps_pct", "flaps_index", "flaps_label", "gear_down", "spoilers_deployed",
            "fuel_lbs", "qnh_hpa", "std_pressure_applied", "autopilot_engaged", "transponder"
        };

        private static JObject LoadFixture()
        {
            string path = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "Fixtures",
                "mobile-telemetry-vhr640-2026-12-18.json");
            return JObject.Parse(File.ReadAllText(path));
        }

        /// <summary>
        /// **La captura real de VHR640 produce exactamente el JSON del contrato**: los 25 campos,
        /// con sus nombres, sus valores y los tres `null` que el contrato permite. El rumbo
        /// verdadero (125.0) no se copia al magnético, que sigue `null`.
        /// </summary>
        [TestMethod]
        public void VueloRealVhr640_ElAdaptadorProduceElContratoExacto()
        {
            JObject fixture = LoadFixture();

            var raw = fixture["raw_telemetry"].ToObject<RawTelemetryData>();
            JObject flight = (JObject)fixture["flight_manager"];
            var phase = (FlightPhase)Enum.Parse(typeof(FlightPhase), flight["CurrentPhase"].Value<string>());
            double? agl = flight["TraceAglFt"].Value<double?>();
            bool spoilers = flight["AreSpoilersDeployed"].Value<bool>();
            bool autopilot = flight["AutopilotEngaged"].Value<bool>();

            MobileTelemetrySnapshot snapshot =
                MobileTelemetryAdapter.From(raw, phase, agl, spoilers, autopilot);

            Assert.IsNotNull(snapshot, "con una muestra del simulador tiene que haber instantánea");

            var actual = JObject.Parse(JsonConvert.SerializeObject(snapshot));
            var expected = (JObject)fixture["expected"];

            CollectionAssert.AreEquivalent(
                ContractFields, actual.Properties().Select(p => p.Name).ToArray(),
                "el DTO tiene que publicar exactamente los campos del contrato v1");

            foreach (string field in ContractFields)
            {
                JToken a = actual[field];
                JToken e = expected[field];
                Assert.IsNotNull(a, $"falta el campo {field} en la instantánea");
                Assert.IsNotNull(e, $"falta el campo {field} en el fixture");

                if (e.Type == JTokenType.Null)
                {
                    Assert.AreEqual(JTokenType.Null, a.Type,
                        $"{field} tiene que viajar como null, no como {a.Type}");
                    continue;
                }

                if (e.Type == JTokenType.Boolean || e.Type == JTokenType.String)
                {
                    Assert.AreEqual(e.Value<object>(), a.Value<object>(), $"valor de {field}");
                    continue;
                }

                Assert.AreEqual(e.Value<double>(), a.Value<double>(), 1e-9, $"valor de {field}");
            }

            // Se repite explícitamente el caso que el contrato prohíbe: el rumbo verdadero no se
            // usa para rellenar el magnético.
            Assert.AreEqual(125.0, actual["heading_true_deg"].Value<double>(), 1e-9);
            Assert.AreEqual(JTokenType.Null, actual["heading_mag_deg"].Type);
        }

        /// <summary>
        /// **La ruta de integración, con la misma captura real.** `FlightManager.UpdateTelemetry`
        /// recibe la muestra y `MobileTelemetryAdapter.From(FlightManager)` la publica. Sin vuelo
        /// activo (`ActivePirepId` vacío) la fase es `Idle` y no hay plan que dé un datum de AGL:
        /// el adaptador devuelve `null` en `altitude_agl_ft`, no el 0 de `CurrentAGL`.
        /// </summary>
        [TestMethod]
        public void FlightManagerConMuestraReal_ElAdaptadorLeeLaUltimaInstantanea()
        {
            JObject fixture = LoadFixture();
            var raw = fixture["raw_telemetry"].ToObject<RawTelemetryData>();

            var manager = new FlightManager(null, null);
            manager.UpdateTelemetry(raw);

            MobileTelemetrySnapshot snapshot = MobileTelemetryAdapter.From(manager);

            Assert.IsNotNull(snapshot, "tras una muestra del simulador hay instantánea");
            Assert.AreEqual(raw.Latitude, snapshot.Latitude, 1e-9);
            Assert.AreEqual(raw.Longitude, snapshot.Longitude, 1e-9);
            Assert.AreEqual(raw.AltitudeFeet, snapshot.AltitudeMslFt, 1e-9);
            Assert.AreEqual(raw.FlapsPercent, snapshot.FlapsPct, 1e-9);
            Assert.AreEqual(raw.FlapsIndex, snapshot.FlapsIndex);
            Assert.AreEqual(raw.FlapsLabel, snapshot.FlapsLabel);
            Assert.AreEqual(raw.HeadingDeg, snapshot.HeadingTrueDeg, 1e-9);
            Assert.IsNull(snapshot.HeadingMagDeg);
            Assert.AreEqual("Idle", snapshot.Phase);
            Assert.IsNull(snapshot.AltitudeAglFt,
                "sin plan activo no hay elevación de referencia: AGL nulo, no 0");
        }

        /// <summary>
        /// **Sin simulador no hay instantánea.** `FlightManager` sin ninguna muestra (o con
        /// `HasSimulatorData` falso) devuelve `null`, que en el contrato es «omite `data` y el
        /// status dice `connected=false`», no una telemetría con ceros.
        /// </summary>
        [TestMethod]
        public void SimuladorDesconectado_NoSeInventaTelemetria()
        {
            var manager = new FlightManager(null, null);

            Assert.IsNull(MobileTelemetryAdapter.From(manager),
                "un FlightManager recién creado no tiene muestra: no hay instantánea");
            Assert.IsNull(MobileTelemetryAdapter.From((FlightManager)null));
            Assert.IsNull(MobileTelemetryAdapter.From((RawTelemetryData)null,
                FlightPhase.Idle, null, false, false));
        }

        /// <summary>
        /// **Lo que falta viaja como `null`, no como cero.** Sin elevación de referencia el AGL es
        /// `null` (el plan de una licitación o un vuelo retomado no la traen); si el avión no
        /// publica el detente de flaps, `flaps_index` también es `null`. El JSON debe llevar la
        /// clave con `null` (no omitirla), que es lo que espera un cliente tipado.
        /// </summary>
        [TestMethod]
        public void DatosAusentes_SePublicanComoNullYNoComoCero()
        {
            var raw = new RawTelemetryData
            {
                Latitude = 4.701594,
                Longitude = -74.146947,
                AltitudeFeet = 8532,
                FlapsPercent = 83.34,
                FlapsIndex = null,
                FlapsLabel = "UP"
            };

            MobileTelemetrySnapshot snapshot =
                MobileTelemetryAdapter.From(raw, FlightPhase.Landing, null, false, false);

            Assert.IsNotNull(snapshot);
            Assert.IsNull(snapshot.AltitudeAglFt, "sin datum no se fabrica un AGL de 0");
            Assert.IsNull(snapshot.FlapsIndex, "sin detente publicado no se fabrica un índice");
            Assert.IsNull(snapshot.HeadingMagDeg, "sin rumbo magnético no se copia el verdadero");

            var json = JObject.Parse(JsonConvert.SerializeObject(snapshot));
            Assert.AreEqual(JTokenType.Null, json["altitude_agl_ft"].Type);
            Assert.AreEqual(JTokenType.Null, json["flaps_index"].Type);
            Assert.AreEqual(JTokenType.Null, json["heading_mag_deg"].Type);
            Assert.IsTrue(json.Properties().Any(p => p.Name == "altitude_agl_ft"),
                "la clave nula no se omite");
        }
    }


    [TestClass]
    public class MobileProxyAdapterTests
    {
        private static void SetAutoProperty(object target, string name, object value)
        {
            System.Reflection.FieldInfo field = target.GetType().GetField(
                "<" + name + ">k__BackingField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(field, "no se encontró el backing field de " + name);
            field.SetValue(target, value);
        }

        private static void SetPhase(FlightManager manager,
            FlightPhase phase)
        {
            System.Reflection.FieldInfo machineField = typeof(FlightManager).GetField(
                "_phaseMachine", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(machineField);
            object machine = machineField.GetValue(manager);
            System.Reflection.FieldInfo phaseField = machine.GetType().GetField(
                "<CurrentPhase>k__BackingField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(phaseField);
            phaseField.SetValue(machine, phase);
        }

        [TestMethod]
        public void StatusConVueloReal_ExponePirepFaseYHoras()
        {
            var fm = new FlightManager(null, null);
            SetPhase(fm, FlightPhase.Landing);
            SetAutoProperty(fm, "ActivePirepId", "MKal0Z40olvm8ayq");
            SetAutoProperty(fm, "FlightStartTime",
                new DateTime(2026, 12, 18, 21, 23, 34, DateTimeKind.Utc));

            DateTime lastTelemetry = new DateTime(2026, 12, 18, 22, 31, 4, DateTimeKind.Utc);
            MobileStatusSnapshot status =
                MobileStatusAdapter.From(
                    fm, true, "MSFS 2024", lastTelemetry);

            Assert.AreEqual("FDA-ACARS", status.App);
            Assert.IsFalse(string.IsNullOrEmpty(status.Version), "la versión de la app no puede ir vacía");
            Assert.AreEqual("MSFS 2024", status.Simulator);
            Assert.IsTrue(status.Connected);
            Assert.IsTrue(status.FlightActive);
            Assert.AreEqual("MKal0Z40olvm8ayq", status.PirepId);
            Assert.AreEqual("Landing", status.Phase);
            Assert.AreEqual("2026-12-18T21:23:34Z", status.FlightStartedUtc);
            Assert.AreEqual("2026-12-18T22:31:04Z", status.LastTelemetryUtc);

            JObject json = JObject.Parse(JsonConvert.SerializeObject(status));
            Assert.AreEqual("FDA-ACARS", json["app"].Value<string>());
            Assert.IsTrue(json["connected"].Value<bool>());
            Assert.IsTrue(json["flight_active"].Value<bool>());
            Assert.AreEqual("Landing", json["phase"].Value<string>());
        }

        [TestMethod]
        public void StatusConSimuladorDesconectado_EsUnaRespuestaValida()
        {
            var fm = new FlightManager(null, null);

            MobileStatusSnapshot status =
                MobileStatusAdapter.From(
                    fm, false, "Desconocido", null);

            Assert.IsFalse(status.Connected);
            Assert.IsFalse(status.FlightActive);
            Assert.IsNull(status.PirepId);
            Assert.AreEqual("Idle", status.Phase);
            Assert.IsNull(status.FlightStartedUtc);
            Assert.IsNull(status.LastTelemetryUtc);
        }

        [TestMethod]
        public void FlightConPlanReal_ExponeResumenSinRutasLocales()
        {
            var fm = new FlightManager(null, null);
            fm.SetActivePilot(new Pilot
            {
                Id = 55, PilotId = "55", Name = "Piloto VHR"
            });
            fm.SetActivePlan(new SimbriefPlan
            {
                FlightNumber = "640",
                Aircraft = "777F",
                Registration = "N676VH",
                AircraftIcao = "B77L",
                Origin = "MPTO",
                Destination = "SKBO",
                Alternate = "SKCL",
                Route = "DCT IRATA DCT ILTUR UQ122 TIRTO TIRT5E",
                CruiseAltitude = 35000,
                Distance = 505.0,
                OriginRunway = null,
                DestinationRunway = "14R",
                SidName = null,
                StarName = null,
                VrefKt = 150,
                // Aunque el plan interno los tenga, el contrato no debe publicarlos.
                LocalPdfPath = @"C:\secreto\ofp.pdf",
                PdfUrl = "https://secreto.local/ofp.pdf"
            });
            SetAutoProperty(fm, "ActivePirepId", "MKal0Z40olvm8ayq");

            MobileFlightSnapshot flight =
                MobileFlightAdapter.From(fm, null);
            string raw = JsonConvert.SerializeObject(flight);
            JObject json = JObject.Parse(raw);

            Assert.IsTrue(json["active"].Value<bool>());
            Assert.AreEqual("MKal0Z40olvm8ayq", json["pirep_id"].Value<string>());
            Assert.AreEqual("640", json["flight_number"].Value<string>());
            Assert.AreEqual("55", json["pilot"]["id"].Value<string>());
            Assert.AreEqual("Piloto VHR", json["pilot"]["name"].Value<string>());
            Assert.AreEqual("777F", json["aircraft"]["title"].Value<string>());
            Assert.AreEqual("N676VH", json["aircraft"]["registration"].Value<string>());
            Assert.AreEqual("B77L", json["aircraft"]["icao"].Value<string>());
            Assert.AreEqual(JTokenType.Null, json["aircraft"]["model"].Type);
            Assert.AreEqual("MPTO", json["plan"]["origin"].Value<string>());
            Assert.AreEqual("SKBO", json["plan"]["destination"].Value<string>());
            Assert.AreEqual("SKCL", json["plan"]["alternate"].Value<string>());
            Assert.AreEqual("DCT IRATA DCT ILTUR UQ122 TIRTO TIRT5E",
                json["plan"]["route"].Value<string>());
            Assert.AreEqual(35000, json["plan"]["cruise_altitude_ft"].Value<int>());
            Assert.AreEqual(505.0, json["plan"]["distance_nm"].Value<double>(), 1e-9);
            Assert.AreEqual(JTokenType.Null, json["plan"]["origin_runway"].Type);
            Assert.AreEqual("14R", json["plan"]["destination_runway"].Value<string>());
            Assert.AreEqual(JTokenType.Null, json["plan"]["sid"].Type);
            Assert.AreEqual(JTokenType.Null, json["plan"]["star"].Type);
            Assert.AreEqual(150, json["plan"]["vref_kt"].Value<int>());

            Assert.IsFalse(raw.Contains("secreto"), "las rutas locales del OFP no salen al móvil");
            Assert.IsFalse(raw.Contains("LocalPdfPath"));
            Assert.IsFalse(raw.Contains("PdfUrl"));
        }
    }

    [TestClass]
    public class MobileProxySecurityTests
    {
        private string _tempDir;

        [TestInitialize]
        public void Init()
        {
            _tempDir = Path.Combine(Path.GetTempPath(),
                "vmsOpenAcars-mobileproxy-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TestCleanup]
        public void Cleanup()
        {
            try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true); } catch { }
        }

        [TestMethod]
        public void DeviceToken_SeGuardaSoloElHashYSePuedeRevocar()
        {
            string path = Path.Combine(_tempDir, "devices.json");
            var store = new MobileProxyDeviceStore(path);

            string token;
            MobilePairedDevice device =
                store.Register("Pixel 9", DateTime.UtcNow, out token);

            Assert.IsTrue(token.StartsWith("d3"), "el token de dispositivo lleva el prefijo del contrato");
            Assert.IsTrue(device.DeviceId.StartsWith("dev_"));
            Assert.IsNotNull(store.FindByToken(token));

            string disk = File.ReadAllText(path);
            Assert.IsFalse(disk.Contains(token), "el token en claro no puede escribirse en disco");
            Assert.IsTrue(disk.Contains(
                MobileProxySecurity.Sha256Hex(token)),
                "en disco tiene que estar el hash SHA-256");

            // Otra instancia lee el mismo fichero y valida el token; revocar lo invalida para siempre.
            var reloaded = new MobileProxyDeviceStore(path);
            Assert.IsNotNull(reloaded.FindByToken(token));
            Assert.IsTrue(reloaded.Revoke(device.DeviceId));
            Assert.IsNull(reloaded.FindByToken(token));
            Assert.IsNull(
                new MobileProxyDeviceStore(path).FindByToken(token));
        }

        [TestMethod]
        public void Certificado_SeReutilizaEnLaMismaInstalacionYCambiaEnOtra()
        {
            string dirA = Path.Combine(_tempDir, "a");
            string dirB = Path.Combine(_tempDir, "b");

            MobileProxyCertificate first =
                MobileProxyCertificate.LoadOrCreate(dirA);
            MobileProxyCertificate second =
                MobileProxyCertificate.LoadOrCreate(dirA);
            MobileProxyCertificate other =
                MobileProxyCertificate.LoadOrCreate(dirB);

            Assert.IsTrue(first.Certificate.HasPrivateKey, "SslStream necesita la clave privada");
            Assert.AreEqual(first.FingerprintSha256, second.FingerprintSha256,
                "regenerar el certificado en cada arranque rompería el pin del móvil");
            Assert.AreNotEqual(first.FingerprintSha256, other.FingerprintSha256,
                "otra instalación tiene su propio certificado");
            Assert.AreEqual(95, first.FingerprintSha256.Length,
                "SHA-256 en hexadecimal separado por dos puntos (32×2 + 31)");
            Assert.AreEqual(first.FingerprintSha256, first.FingerprintSha256.ToUpperInvariant());
        }

        [TestMethod]
        public void TokenMatchesHash_NoConfundeTokenNiHash()
        {
            string token = MobileProxySecurity.NewToken("d3", 32);
            string hash = MobileProxySecurity.Sha256Hex(token);

            Assert.IsTrue(
                MobileProxySecurity.TokenMatchesHash(token, hash));
            Assert.IsFalse(
                MobileProxySecurity.TokenMatchesHash(token + "x", hash));
            Assert.IsFalse(
                MobileProxySecurity.TokenMatchesHash("", hash));
            Assert.IsFalse(
                MobileProxySecurity.TokenMatchesHash(token, null));
        }

        [DataTestMethod]
        [DataRow("127.0.0.1", true, "loopback")]
        [DataRow("192.168.1.20", true, "LAN doméstica")]
        [DataRow("10.0.0.5", true, "LAN privada")]
        [DataRow("172.16.4.2", true, "LAN privada 172.16/12")]
        [DataRow("172.31.255.254", true, "borde de 172.16/12")]
        [DataRow("169.254.10.3", true, "enlace local / hotspot sin DHCP")]
        [DataRow("8.8.8.8", false, "internet")]
        [DataRow("172.32.0.1", false, "fuera de 172.16/12")]
        [DataRow("fe80::1", true, "IPv6 enlace local")]
        [DataRow("fd00::1", true, "IPv6 unique local")]
        [DataRow("2001:4860:4860::8888", false, "IPv6 pública")]
        public void FiltroDeLan_SoloAceptaDireccionesLocales(string ip, bool expected, string why)
        {
            Assert.AreEqual(expected,
                MobileProxyNetwork.IsLanClient(System.Net.IPAddress.Parse(ip)),
                why);
        }

        [TestMethod]
        public void QrDelEmparejamiento_SeDibujaConElContenidoDelContrato()
        {
            var offer = new MobilePairingOffer
            {
                Url = "https://192.168.1.20:8443",
                Port = 8443,
                PairingToken = "q3" + new string('a', 48),
                FingerprintSha256 = "AA:BB:CC:DD:EE:FF:00:11:22:33:44:55:66:77:88:99:" +
                                    "AA:BB:CC:DD:EE:FF:00:11:22:33:44:55:66:77:88:99",
                ExpiresUtc = "2026-12-18T22:36:00Z"
            };

            using (System.Drawing.Bitmap bitmap = MobileProxyQr.Render(offer))
            {
                Assert.IsNotNull(bitmap);
                Assert.IsTrue(bitmap.Width > 100 && bitmap.Height > 100,
                    "el QR tiene que ser legible, no un píxel");
            }
        }
    }
}




