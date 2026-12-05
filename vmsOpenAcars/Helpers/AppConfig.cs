using System.Configuration;

using vmsOpenAcars.Services;

namespace vmsOpenAcars.Helpers
{
    public static class AppConfig
    {
        // Polling
        /// <summary>
        /// **Parámetros del ACARS desde el servidor** (`/api/acars/parameters`). **Apagado por defecto**:
        /// esta funcionalidad cambia notas, así que se enciende a propósito en cada aerolínea hasta que
        /// haya una build probada en vuelo. `acars_parameters_enabled = true` lo activa.
        /// Apagado, el cliente se comporta exactamente como la 1.0.15.
        /// </summary>
        internal static bool AcarsParametersEnabled
        {
            get
            {
                string raw = ConfigurationManager.AppSettings["acars_parameters_enabled"];
                if (string.IsNullOrWhiteSpace(raw)) return false;
                return string.Equals(raw.Trim(), "true", System.StringComparison.OrdinalIgnoreCase)
                    || string.Equals(raw.Trim(), "1", System.StringComparison.Ordinal);
            }
        }

        /// <summary>
        /// **Pilotos que prueban los parámetros del servidor sin tocar el `.config`.**
        ///
        /// La 1.0.16 pedía `acars_parameters_enabled = true` para encenderlo, y editar un `.config` no es
        /// algo que se le pueda pedir a un piloto de pruebas. Esta lista enciende el interruptor **solo
        /// para esos ids** (`Pilot.Id`, el `user_id` de phpVMS).
        ///
        /// `acars_parameters_pilots` la sustituye (ids separados por comas) para añadir o quitar pilotos
        /// **sin publicar otra build**. El 41 va en el código para que la prueba funcione sin configurar
        /// nada; **vaciar la clave en el `.config` apaga la beta sin quitar nada del binario**.
        ///
        /// Es deuda deliberada y con fecha: cuando el vuelo de prueba valide la nota, la beta se retira y
        /// decide solo el interruptor de la aerolínea.
        /// </summary>
        internal const string AcarsParametersBetaPilots = "41";

        /// <summary>Ids de la lista de pruebas. `acars_parameters_pilots` manda sobre el valor de compilación.</summary>
        internal static string AcarsParametersPilotList
        {
            get
            {
                string raw = ConfigurationManager.AppSettings["acars_parameters_pilots"];
                return raw == null ? AcarsParametersBetaPilots : raw.Trim();
            }
        }

        /// <summary>
        /// ¿Este piloto tiene los parámetros del servidor encendidos? Lo está si la aerolínea lo encendió
        /// (`acars_parameters_enabled`) o si su id está en la lista de pruebas.
        /// </summary>
        internal static bool AcarsParametersEnabledFor(int pilotId)
        {
            if (AcarsParametersEnabled) return true;
            if (pilotId <= 0) return false;

            string list = AcarsParametersPilotList;
            if (string.IsNullOrWhiteSpace(list)) return false;

            foreach (string part in list.Split(new[] { (char)44 }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                int id;
                if (int.TryParse(part.Trim(), out id) && id == pilotId) return true;
            }
            return false;
        }
        /// <summary>
        /// **TechLog** (VHOLAR, 04/12/2026): consulta si la aeronave es despachable. **Encendido por
        /// defecto** —decision del mantenedor— y **ausente = encendido**: el `.config` ya instalado no
        /// trae la clave, y una consulta fallida solo cuesta un aviso en el registro, nunca el vuelo.
        /// `techlog_enabled = false` lo apaga por aerolinea.
        /// </summary>
        internal static bool TechLogEnabled
        {
            get
            {
                string raw = ConfigurationManager.AppSettings["techlog_enabled"];
                if (string.IsNullOrWhiteSpace(raw)) return true;
                return !string.Equals(raw.Trim(), "false", System.StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(raw.Trim(), "0", System.StringComparison.Ordinal);
            }
        }
        public static int PollingIntervalMs => GetInt("polling_interval_ms", 50);

        // Position update intervals by phase (seconds)
        public static int UpdateIntervalTaxi => GetInt("update_interval_taxi", 30);
        public static int UpdateIntervalTakeoff => GetInt("update_interval_takeoff", 5);
        public static int UpdateIntervalClimb => GetInt("update_interval_climb", 15);
        public static int UpdateIntervalCruise => GetInt("update_interval_cruise", 30);
        public static int UpdateIntervalDescent => GetInt("update_interval_descent", 15);
        public static int UpdateIntervalApproach => GetInt("update_interval_approach", 5);
        public static int UpdateIntervalOther => GetInt("update_interval_other", 30);

        // Event reporting
        /// <summary>
/// La piel del MCDU: carcasa de plástico y grupos hundidos como pantallas LCD. Apagado conserva los
/// colores y los biseles pero quita el grano, las manchas y las líneas de barrido, que es lo que cansa
/// cuando el log se lee durante horas.
/// </summary>
        public static bool McduLook => GetBool("mcdu_look", true);

        public static bool ReportGearChanges => GetBool("report_gear_changes", true);
        public static bool ReportFlapChanges => GetBool("report_flap_changes", true);
        public static bool ReportSpoilerChanges => GetBool("report_spoiler_changes", true);
        public static bool ReportLightChanges => GetBool("report_light_changes", true);
        public static bool ReportEngineChanges => GetBool("report_engine_changes", true);

        // Fuel tolerances
        /// <summary>Tolerance as integer percentage 0–100 (e.g. 10 = 10%). App.config key: fuel_tolerance_percent.</summary>
        public static double FuelTolerancePercent => GetDouble("fuel_tolerance_percent", 10.0);
        public static double FuelToleranceAbsolute => GetDouble("fuel_tolerance_absolute", 50);

        // phpVMS API
        public static string VmsApiUrl
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(SessionVmsApiUrl)) return SessionVmsApiUrl.Trim();
                return ConfigPlaceholders.OrEmpty(ConfigurationManager.AppSettings["vms_api_url"]);
            }
        }

        /// <summary>URL escrita en el login en esta sesión; `null` = la del `.config`.</summary>
        internal static string SessionVmsApiUrl { get; set; }

        /// <summary>
        /// Clave del piloto en phpVMS. Es el IKM del que se deriva la clave del sobre de NavData, así
        /// que solo se pasa a la derivación: **no se registra ni se escribe en ningún sitio**.
        /// </summary>
        public static string VmsApiKey => ApiKeyStore.HasKey
            ? ApiKeyStore.Current
            : ConfigPlaceholders.OrEmpty(ConfigurationManager.AppSettings["vms_api_key"]);

        /// <summary>
        /// `true` si hay URL y clave de phpVMS **utilizables**. La plantilla que se instala sola en el
        /// primer arranque trae `your_phpvms_url` y `your_phpvms_apikey`, que son marcadores y no datos
        /// (v1.0.0): sin esto, «no configurado» y «configurado con basura» se verían igual.
        /// </summary>
        public static bool IsConfigured
        {
            get
            {
                return !ConfigPlaceholders.IsMissing(ConfigurationManager.AppSettings["vms_api_url"])
                    && !ConfigPlaceholders.IsMissing(VmsApiKey);
            }
        }

        // NavData API — sin valores por defecto: los proporciona la aerolínea virtual
        // y el piloto los introduce en Settings. Cualquier credencial embebida aquí
        // acabaría comiteada al repositorio.
        public static string NavDataApiUrl => ConfigPlaceholders.OrEmpty(ConfigurationManager.AppSettings["navdata_api_url"]);

        /// <summary>
        /// Base de NavData **efectiva**: la `url` que entrega el sobre de phpVMS **tal cual** —el
        /// contrato dice que es la base completa, no el host— y, solo si el sobre no trae `url` (o
        /// viene vacía), la `navdata_api_url` del `.config`. Los llamantes deben usar esta, no la cruda.
        /// </summary>
        public static string NavDataApiUrlEffective
        {
            get { return NavDataKeyPolicy.ResolveUrl(NavDataKeyState.Url, NavDataApiUrl); }
        }

        /// <summary>
        /// `navdata_api_key` **cruda del `.config`**. Es solo diagnóstico: **no se usa para volar**.
        /// Una clave escrita aquí se ignora (ver <see cref="NavDataApiKeyEffective"/>).
        /// </summary>
        public static string NavDataApiKey => ConfigurationManager.AppSettings["navdata_api_key"] ?? "";

        /// <summary>
        /// Clave de NavData **efectiva**: **solo** la que phpVMS entregó en el sobre cifrado y vive en
        /// memoria (<see cref="NavDataKeyState"/>). Si no hay sobre, **no hay clave** y punto.
        ///
        /// El porqué de que el respaldo se quitara (decisión del mantenedor): la `navdata_api_key` del
        /// `.config` **es la misma clave que se filtró** —viajaba en el `.config` que se descarga del
        /// gestor de ficheros—, así que mientras existiera el respaldo el cliente seguiría volando en
        /// silencio con la clave comprometida y **enmascararía** que el sobre nuevo se ha roto.
        /// No hay fallback: se informa del motivo y se vuela sin NavData.
        ///
        /// No reintroducir aquí una lectura de `navdata_api_key` ni como último recurso.
        /// </summary>
        public static string NavDataApiKeyEffective => NavDataKeyState.Key;

        /// <summary>
        /// Base del proxy de teselas de NavData. **Vacío por defecto**: se deriva de `navdata_api_url`
        /// + `tiles`, así que no hay que configurar nada. Solo se define a mano si el proxy vive en
        /// otro sitio, y entonces debe apuntar a la ruta de teselas.
        /// </summary>
        public static string TileProxyUrl => ConfigurationManager.AppSettings["tile_proxy_url"] ?? "";

        // X-Origin-Domain: se usa el valor explícito de `navdata_api_domain` si está
        // configurado; si no, se deriva del host de vms_api_url (habitualmente el mismo
        // dominio que sirve el servicio NavData).
        public static string NavDataApiDomain
        {
            get
            {
                string configured = ConfigurationManager.AppSettings["navdata_api_domain"];
                if (!string.IsNullOrWhiteSpace(configured)) return configured.Trim();
                try
                {
                    string url = VmsApiUrl;
                    return string.IsNullOrWhiteSpace(url) ? "" : new System.Uri(url).Host;
                }
                catch { return ""; }
            }
        }

        // CARTO basemaps — teselas del mapa. La clave **no es un secreto** (es un token publicable y
        // restringible por web), pero tampoco viaja en la plantilla de distribución: vive en
        // App.config, que es local. Sin ella el mapa se ve con la marca de agua «API key required».
        // Ojo: debe crearse **sin restricción de web** —una app de escritorio no envía `Referer` y
        // CARTO responde 403 a una clave restringida—.
        public static string CartoApiKey => ConfigurationManager.AppSettings["carto_api_key"] ?? "";

        // LittleNavMap database (deprecated — kept for settings migration)
        public static string LnmDbPath => ConfigurationManager.AppSettings["lnm_db_path"] ?? "";

        // Landing log database
        /// <summary>Full path to the landing-log SQLite database (e.g. landing_log.sqlite).</summary>
        public static string LandingLogPath => ConfigurationManager.AppSettings["landing_log_path"] ?? "";

        // OSD Overlay (backing fields allow live updates from SettingsForm)
        private static bool _osdEnabled = GetBool("osd_enabled", true);
        public static bool OsdEnabled
        {
            get => _osdEnabled;
            set => _osdEnabled = value;
        }

        private static bool _osdSoundEnabled = GetBool("osd_sound_enabled", true);
        public static bool OsdSoundEnabled
        {
            get => _osdSoundEnabled;
            set => _osdSoundEnabled = value;
        }

        // Cabin Announcements (backing fields allow live updates from SettingsForm)
        private static bool _cabinAnnouncementsEnabled = GetBool("cabin_announcements_enabled", true);
        public static bool CabinAnnouncementsEnabled
        {
            get => _cabinAnnouncementsEnabled;
            set => _cabinAnnouncementsEnabled = value;
        }

        private static int _cabinAnnouncementsVolume = GetInt("cabin_announcements_volume", 80);
        public static int CabinAnnouncementsVolume
        {
            get => _cabinAnnouncementsVolume;
            set => _cabinAnnouncementsVolume = value;
        }
        private static int _osdDurationSeconds = GetInt("osd_duration_seconds", 4);
        public static int OsdDurationSeconds
        {
            get => _osdDurationSeconds;
            set => _osdDurationSeconds = value;
        }

        public static int OsdScreenIndex => GetInt("osd_screen_index", 1);

        private static int _osdOpacity = GetInt("osd_opacity", 90);
        /// <summary>OSD opacity as integer percentage 10–100 (e.g. 90 = 90%).</summary>
        public static int OsdOpacity
        {
            get => _osdOpacity;
            set => _osdOpacity = value;
        }

        // El OSD de zonas restringidas (Prohibited/Restricted/Danger) es opcional: el aviso
        // es intrusivo por diseño —Crítico, con chiming— y hay pilotos que vuelan en zonas
        // con muchas áreas activas y prefieren seguirlas solo en el log y en el mapa. El log
        // NO se suprime con este ajuste: siempre queda el registro y el polígono en el mapa.
        private static bool _osdAirspaceAlerts = GetBool("osd_airspace_alerts", true);
        public static bool OsdAirspaceAlerts
        {
            get => _osdAirspaceAlerts;
            set => _osdAirspaceAlerts = value;
        }

        // ── Líneas de depuración en el log visible (`debug_log`) ─────────────────
        // **Ausente = apagado**, que es justo lo que pide el mantenedor: el `.config` de todos los
        // pilotos ya instalados no trae la clave, y el log nace limpio sin tocar su configuración.
        // No se añade a `App.Release.config` ni a `App.config` a propósito: la plantilla no debe
        // repartir una preferencia que nace OFF.
        //
        // El valor vive en un campo estático porque la casilla de `SettingsForm` lo cambia en
        // caliente: `UIService.AddLog` lo lee **en el momento de decidir**, así que marcar o
        // desmarcar aplica a la línea siguiente, sin reiniciar y sin esperar al Guardar.
        //
        // OJO: esto es SOLO la línea visible. El espejo al PIREP (`AcarsLogMirror`) no se filtra:
        // esos volcados son los que permiten diagnosticar un addon (la línea del panel del PMDG
        // sirvió para localizar los fallos de la 0.9.74).
        private static bool _debugLogEnabled = GetBool("debug_log", false);
        public static bool DebugLogEnabled
        {
            get => _debugLogEnabled;
            set => _debugLogEnabled = value;
        }

        // ── Guía de rodaje: interruptor maestro del piloto ────────────────────────
        // `taxi_guidance_enabled` es el checkbox «Taxi guidance» de Settings. **Nace ACTIVADA**:
        // quien ya usaba la guía no puede notar el cambio (el valor por defecto de `GetBool` es
        // `true`, así que un `.config` sin la clave —el de todos los pilotos ya instalados— sigue
        // guiando). Apaga la guía **entera**: el popup de confirmación de ruta, los avisos del
        // RAAS, la voz, la evaluación de la ruta y la **traza densa**. Esto último importa: la
        // cadencia de 5 s existe solo para que NavData pueda medir la cobertura de un rodaje
        // guiado (ver `Helpers/UpdateIntervalPolicy.cs`), así que sin guía la traza vuelve a los
        // 30 s de `update_interval_taxi`. El valor se lee **en el momento de decidir** (el setter
        // es el que usa el formulario), no se copia: el cambio aplica en vuelo, sin reiniciar.
        private static bool _taxiGuidanceEnabled = GetBool("taxi_guidance_enabled", true);
        public static bool TaxiGuidanceEnabled
        {
            get => _taxiGuidanceEnabled;
            set => _taxiGuidanceEnabled = value;
        }

        // ── RAAS: guía de rodaje giro a giro (v0.9.14) ────────────────────────────
        // `raas_enabled` decide si sale el popup de rodaje al encender la luz de taxi; el ajuste
        // fino (voz sí/no y volumen) se elige en ese popup y se recuerda para el próximo vuelo.
        // **Y no es independiente del interruptor maestro**: con la guía apagada no hay RAAS que
        // valga, así que `RaasEnabled` (lo que leen los dos puntos que abren el popup) devuelve
        // **también** el estado del checkbox. Se deja `_raasEnabled` como clave propia para no
        // perder la posibilidad de apagarlo desde el `.config` sin tocar la UI.
        private static bool _raasEnabled = GetBool("raas_enabled", true);
        public static bool RaasEnabled
        {
            get => _raasEnabled && _taxiGuidanceEnabled;
            set => _raasEnabled = value;
        }

        private static bool _raasVoiceEnabled = GetBool("raas_voice_enabled", true);
        public static bool RaasVoiceEnabled
        {
            get => _raasVoiceEnabled;
            set => _raasVoiceEnabled = value;
        }

        private static int _raasVolume = GetInt("raas_volume", 80);
        public static int RaasVolume
        {
            get => _raasVolume;
            set => _raasVolume = value;
        }

        // ── Observación de la ruta de rodaje PROPUESTA (`planned`) ────────────────
        // Nace **apagado** y sin campo en Settings: no es una preferencia del piloto, es un
        // interruptor de distribución que se enciende **sin recompilar** el día que NavData
        // publique su almacén `TaxiRoutePlanned`. Su validador de ingesta **rechaza hoy** el
        // cuerpo por `missing_stand` y `route_too_short` (ver
        // `Helpers/TaxiPlannedObservationPolicy.cs`), así que cada vuelo guiado mandaba una
        // petición condenada. Si la clave falta o está mal escrita, `GetBool` cae al `false`:
        // degradar sin datos es la regla del repo.
        public static bool TaxiPlannedObservationEnabled
            => GetBool("taxi_planned_observation_enabled", false);

        // ── Meteo del aterrizaje como campo PERSONALIZADO del PIREP ───────────────
        // Nace **apagado** y sin campo en Settings, por el mismo motivo que la observación de la
        // ruta propuesta: un campo de `pirep_fields` **lo tiene que crear phpVMS primero**. Si se
        // manda un nombre que no existe, la API no lo pinta y no avisa — un fallo silencioso.
        //
        // Mientras esto siga apagado la meteo del aterrizaje **también viaja**, pero en el `notes`
        // del PIREP, que es texto libre y ya se usaba en el prefile: así el dato queda desde ya en
        // la base sin depender de que nadie cree el campo.
        //
        // Para encenderlo: que phpVMS cree el campo cuyo nombre está en
        // `Helpers/PirepFields.LandingWeatherName` (hoy "Landing Weather"), y poner esta clave a
        // `true` en el `.exe.config`. Ver `FlightManager.SendLandingWeatherField`.
        public static bool PirepLandingWeatherFieldEnabled
            => GetBool("pirep_landing_weather_field_enabled", false);

        /// <summary>Idioma de la interfaz ("es"/"en"): lo usa la voz del RAAS para elegir timbre.</summary>
        public static string Language => ConfigurationManager.AppSettings["language"] ?? "es";

        // ── Análisis del aterrizaje (métricas + traza del flare) al servidor ──────
        // **Encendido por defecto desde la 0.9.37**, que es cuando phpVMS desplegó su ingesta
        // (`POST /api/pireps/{id}/landing`, 11/10/2026): nuestro pedido lo dejaba apagado «hasta que
        // vuestro endpoint exista» y ya existe, así que la razón para tenerlo apagado desapareció.
        //
        // Si el endpoint contesta 400/401/403/404, **el vuelo se filea igual** y el dato sigue en el
        // `landing_log.sqlite` local: esto es un extra del análisis, nunca un requisito para
        // acreditar el vuelo. Con la clave ausente se trata como `true` —el `.config` ya instalado de
        // un piloto no la trae, y un dato que no se sube no se puede recuperar después—.
        public static bool PirepLandingAnalysisEnabled
            => GetBool("pirep_landing_analysis_enabled", true);

        private static int GetInt(string key, int defaultValue)
        {
            string value = ConfigurationManager.AppSettings[key];
            if (int.TryParse(value, out int result))
                return result;
            return defaultValue;
        }

        private static bool GetBool(string key, bool defaultValue)
        {
            string value = ConfigurationManager.AppSettings[key];
            if (bool.TryParse(value, out bool result))
                return result;
            return defaultValue;
        }

        private static double GetDouble(string key, double defaultValue)
        {
            string value = ConfigurationManager.AppSettings[key];
            if (double.TryParse(value,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out double result))
                return result;
            return defaultValue;
        }
    }
}
