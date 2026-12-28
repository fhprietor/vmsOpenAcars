using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using vmsOpenAcars.Core.Flight;
using vmsOpenAcars.Core.Helpers;
using vmsOpenAcars.Models;
using vmsOpenAcars.Services;
using vmsOpenAcars.Services.Interfaces;
using vmsOpenAcars.Services.MobileProxy;
using vmsOpenAcars.UI;
using static vmsOpenAcars.Helpers.L;
using vmsOpenAcars.UI.Forms;
using System.Linq;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Db;
using vmsOpenAcars.Models.NavData;

namespace vmsOpenAcars.ViewModels
{
    public class MainViewModel
    {
        // Propiedades públicas
        public FlightManager FlightManager => _flightManager;
        public PhpVmsFlightService PhpVmsFlightService => _phpVmsFlightService;
        public SimbriefEnhancedService SimbriefEnhancedService => _simbriefEnhancedService;
        public IApiService ApiService => _apiService;
        public Pilot ActivePilot => _flightManager.ActivePilot;
        public ILandingLogService LandingLogService => _landingLogService;

        private readonly FlightManager _flightManager;
        private readonly FsuipcService _fsuipc;
        private readonly IApiService _apiService;
        private CancellationTokenSource _timerCts;
        private readonly PhpVmsFlightService _phpVmsFlightService;
        private readonly SimbriefEnhancedService _simbriefEnhancedService;
        private readonly IMetarService     _metarService;
        private readonly IvaoService       _ivaoService  = new IvaoService();
        private readonly INavDataService   _runwayService;
        private readonly ILandingLogService _landingLogService;
        private TelemetryCoordinator _tc;
        private AcarsReporter        _reporter;
        private MobileProxyService   _mobileProxy;

        private readonly Dictionary<string, IvaoAtcStation> _prevAtcStations
            = new Dictionary<string, IvaoAtcStation>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Los cruces que encuentra la comprobación **local** de la ruta (`RouteAirspaceCheck`), con el
        /// `navlog` del OFP y los polígonos que NavData ya devolvió para la ruta. Se recalculan cuando
        /// terminan de cargar los espacios aéreos y son el respaldo del aviso del servidor: si el
        /// prefile no trae `route_warning` (sin `simbrief_id`, o porque el servidor no pudo bajar el
        /// OFP), el cliente sigue teniendo su propia comprobación, por segmentos y no por muestras.
        /// </summary>
        private IList<RouteWarning> _localRouteWarnings = new List<RouteWarning>();

        // Eventos para comunicación con la UI (sin cambios)
        public event Action<string, Color> OnLog;

        /// <summary>
        /// Líneas de depuración **marcadas por el que las escribe** (v0.9.78), no por su texto: el
        /// aviso del enlace con el simulador está traducido y no se puede casar por prefijo.
        /// `MainForm` la enruta a `UIService.AddLogDebug`.
        /// </summary>
        public event Action<string, Color> OnLogDebug;
        public event Action<string> OnPositionUpdate;
        public event Action<double, double, double> OnMapPositionUpdate; // lat, lon, headingDeg
        public event Action<SimbriefPlan> OnPlanChanged;
        public event Action<FlightPhase> OnPhaseChanged;
        public event Action<FlightPhase> OnAirStatusChanged;
        public event Action<ValidationStatus> OnValidationStatusChanged;
        public event Action OnFlightInfoChanged;
        public event Action<string> OnSimulatorNameChanged;
        public event Action<bool> OnAcarsStatusChanged;
        public event Action<string> OnAirportChanged;
        public event Action<string, Color, bool> OnButtonStateChanged;
        public event Action OnOpenFlightPlanner;
        public event Action<string, string> OnShowMessage;
        public event Action<string> OnFlightNoChanged;
        public event Action<string> OnDepArrChanged;
        public event Action<string> OnAlternateChanged;
        public event Action<string> OnRouteChanged;
        public event Action<string> OnAircraftChanged;
        public event Action<string> OnFuelChanged;
        public event Action<string> OnTypeChanged;
        public event Action<string> OnRegistrationChanged;
        public event Func<string, string, EcamDialogButtons, Task<DialogResult>> OnShowConfirmation;
        public event Action OnFlightStarted;
        public event Action OnFlightEnded;
        public event Action<MetarData[]>     OnMetarUpdated;
        public event Action<MetarFetchState> OnMetarStateChanged;
        public event Action<string, OsdSeverity>    OnOsdMessage;
        internal event Action<OsdCardText.OsdCardPayload> OnOsdCard;
        internal event Action<IList<NavAirspace>>     OnAirspacesReady;
        internal event Action<IList<IvaoAtcStation>> OnAtcStationsUpdated;

        /// <summary>Pide mostrar el popup de rodaje (RAAS). Lo atiende `MainForm`.</summary>
        internal event Action<TaxiRoutePrompt> OnTaxiRoutePromptRequested;

        /// <summary>
        /// **Pide enseñar el aviso de ruta antes de conectar** y devuelve lo que decidió el piloto
        /// (`RouteReviewAnswer`): aceptar («he revisado la ruta», y el PIREP lleva
        /// `fields.route_ack = 1`), corregir el plan (el prefile se cancela y el vuelo no empieza) o
        /// `Unavailable` si no se pudo preguntar —y entonces se continúa **sin acuse**, porque una
        /// aceptación que el piloto no dio no se puede inventar—. Lo atiende `MainForm` con el
        /// `EcamDialog` de toda la aplicación, que es el aviso de la compuerta.
        ///
        /// El mensaje se compone aquí y no en el formulario: el texto dice el área, los límites y el
        /// tramo, que es lo que el piloto necesita para corregir el plan en SimBrief.
        /// </summary>
        public event Func<string, string, Task<RouteReviewAnswer>> OnRouteReviewRequested;

        /// <summary>Arranca la guía de rodaje con lo que eligió el piloto en el popup.</summary>
        internal void StartTaxiGuidance(string airport, string runway, string route,
                                        bool raasEnabled, bool voiceEnabled, int volume)
        {
            _tc?.StartTaxiGuidance(airport, runway, route, raasEnabled, voiceEnabled, volume);
            // La cadencia de rodaje se decide al **cambiar de fase**, pero el popup se confirma a
            // veces con el avión ya en `TaxiOut` (puesto remoto, sin pushback, donde el popup lo abre
            // la propia entrada en la fase) y sin otra transición a la vista. Se vuelve a decidir
            // aquí, con el estado real de la guía, para que el 1 Hz no dependa del orden de los
            // eventos. La regla sigue siendo la del helper: no se repite aquí.
            _fsuipc?.SetUpdateIntervalForPhase(_flightManager?.CurrentPhase ?? FlightPhase.Idle,
                                               _tc != null && _tc.IsTaxiGuidanceActive);
        }

        /// <summary>
        /// El piloto pide **cambiar la ruta de rodaje** —lo normal es que ATC se la acabe de dar por
        /// radio, después del pushback y de tener el avión listo—. Vuelve a abrir el popup con la
        /// sugerencia recalculada desde la posición actual, y manda lo que él teclee.
        /// </summary>
        internal void RequestTaxiRouteChange() => _tc?.RequestTaxiRouteChange();

        /// <summary>
        /// El piloto acaba de encender/apagar la guía de rodaje en Settings. La cadencia de la traza
        /// se decide al **cambiar de fase** y al arrancar la guía; si el interruptor se mueve con el
        /// avión ya rodando no hay ninguna transición a la vista, así que se vuelve a decidir aquí
        /// —mismo patrón que el volumen de los anuncios de cabina, que también aplica en caliente—.
        /// La regla de la cadencia no se repite: vive en <see cref="Helpers.UpdateIntervalPolicy"/>.
        /// </summary>
        internal void OnTaxiGuidanceSettingChanged(bool enabled)
        {
            _tc?.OnTaxiGuidanceSwitchChanged(enabled);
            _fsuipc?.SetUpdateIntervalForPhase(_flightManager?.CurrentPhase ?? FlightPhase.Idle,
                                               _tc != null && _tc.IsTaxiGuidanceActive);
        }

        public MainViewModel(
            FlightManager flightManager,
            FsuipcService fsuipc,
            IApiService apiService,
            PhpVmsFlightService phpVmsFlightService,
            SimbriefEnhancedService simbriefEnhancedService,
            IMetarService metarService,
            INavDataService navDataService,
            ILandingLogService landingLogService)
        {
            _flightManager           = flightManager;
            _fsuipc                  = fsuipc;
            _apiService              = apiService;
            _phpVmsFlightService     = phpVmsFlightService;
            _simbriefEnhancedService = simbriefEnhancedService;
            _metarService            = metarService;
            _runwayService           = navDataService;
            _landingLogService       = landingLogService;

            // El modo circular veta con el METAR del destino que ya mantiene `MetarService`: el
            // mismo que ve el piloto, sin pedir otro a la red en mitad de la aproximación.
            _flightManager.SetDestinationMetarConditionProvider(DestinationMetarCondition);

            SubscribeToEvents();
            WireAirspaceMonitor();
            _flightManager.IsOnAtcFrequency = IsAtcOnCom1;
            _tc = new TelemetryCoordinator(
                _flightManager, _fsuipc, navDataService, _airspaceMonitor,
                _cabinAnnouncements, landingLogService,
                new TelemetryCallbacks
                {
                    Log                     = (msg, color) => OnLog?.Invoke(msg, color),
                    LogDebug                = (msg, color) => OnLogDebug?.Invoke(msg, color),
                    OsdMessage              = (msg, sev)   => OnOsdMessage?.Invoke(msg, sev),
                    FlightInfoChanged       = ()            => OnFlightInfoChanged?.Invoke(),
                    MapPositionUpdate       = (lat,lon,hdg) => OnMapPositionUpdate?.Invoke(lat, lon, hdg),
                    PositionUpdate          = pos           => OnPositionUpdate?.Invoke(pos),
                    PhaseChanged            = p             => OnPhaseChanged?.Invoke(p),
                    AirStatusChanged        = p             => OnAirStatusChanged?.Invoke(p),
                    ValidationStatusChanged = vs            => OnValidationStatusChanged?.Invoke(vs),
                    AcarsStatusChanged      = ok            => OnAcarsStatusChanged?.Invoke(ok),
                    SimulatorNameChanged    = name          => OnSimulatorNameChanged?.Invoke(name),
                });
            _tc.WireEvents();

            // Anuncios de cabina: lo que suena deja línea en el log de vuelo (mismo canal que el
            // RAAS, para poder auditar después si el PA salió y en qué modo) y las dos fases que
            // hablan del tiempo refrescan el METAR del destino antes de locutar.
            _cabinAnnouncements.Log            = message => OnLog?.Invoke(message, Theme.SecondaryText);
            _cabinAnnouncements.ContextRefresh = RefreshCabinContextAsync;

            // RAAS: el coordinador decide *cuándo* preguntar (luz de taxi / TaxiOut); el
            // formulario principal es quien pinta el popup y devuelve la elección.
            // OJO: esto va DESPUÉS de crear `_tc` — `SubscribeToEvents()` corre antes y ahí
            // `_tc` todavía es null (fue un NullReferenceException en el arranque).
            _tc.OnTaxiRoutePromptRequested += p => OnTaxiRoutePromptRequested?.Invoke(p);

            _reporter = new AcarsReporter(
                _flightManager, _apiService, _fsuipc,
                landingLogService, simbriefEnhancedService, _tc,
                metarService,
                new AcarsReporterCallbacks
                {
                    Log                     = (msg, color) => OnLog?.Invoke(msg, color),
                    OsdMessage              = (msg, sev)   => OnOsdMessage?.Invoke(msg, sev),
                    OsdCard                 = card          => OnOsdCard?.Invoke(card),
                    ButtonStateChanged      = (lbl, c, en) => OnButtonStateChanged?.Invoke(lbl, c, en),
                    FlightEnded             = ()            => OnFlightEnded?.Invoke(),
                    AirportChanged          = icao          => OnAirportChanged?.Invoke(icao),
                    ValidationStatusChanged = vs            => OnValidationStatusChanged?.Invoke(vs),
                    ResetTelemetry          = ()            => _tc?.Reset(),
                    ShowConfirmation        = (msg, t, b)   => OnShowConfirmation?.Invoke(msg, t, b),
                    SetActivePlan           = plan          => SetActivePlan(plan),
                    UpdateFlightInfo        = ()            => UpdateFlightInfo(),
                });

            _procTracker.Log          = (msg, color) => OnLog?.Invoke(msg, color);
            _procTracker.OsdMessage   = (msg, sev)   => OnOsdMessage?.Invoke(msg, sev);
            _procTracker.OnSpdViolation = ()          => { if (_reporter != null) _reporter.ProcSpdViolations++; };
        }

        private void WireAirspaceMonitor()
        {
            _airspaceMonitor.OnAirspaceAlert       += a => LogBoundedAirspace(a, "AIRSPACE",       OsdSeverity.Critical);
            _airspaceMonitor.OnAirspaceApproaching += a => LogBoundedAirspace(a, "AIRSPACE AHEAD", OsdSeverity.Warning);

            _airspaceMonitor.OnAirspaceOverflight += a =>
            {
                string icao  = a.ExtractIcao() ?? a.Name;
                string upper = a.UpperLimit?.Display ?? "UNL";
                OnLog?.Invoke(
                    $"⚠️ OVERFLIGHT  {a.Type.ToUpper()}  {icao}  [ABOVE {upper}]  DO NOT DESCEND",
                    Theme.Warning);
                   if (AppConfig.OsdAirspaceAlerts && !AirspaceOsdPolicy.IsLogOnly(a.Type))
                    OnOsdMessage?.Invoke(
                        $"ABOVE  {icao}  DO NOT DESCEND",
                        OsdSeverity.Warning);
            };

            _airspaceMonitor.OnAirspaceEntered += (a, freq) =>
            {
                string icao    = a.ExtractIcao() ?? a.Name;
                string freqStr = freq != null ? $"  {freq.Mhz} MHz" : string.Empty;
                OnLog?.Invoke($"📡 {a.Type}  {icao}{freqStr}", Theme.MainText);
                   // El OSD de espacios aereos es opcional (Settings -> OSD) y las CTA no van nunca:
                   // en el PIREP `nk2a96dl5vO0B2ab` el piloto apago la casilla y siguio viendo 19 avisos
                   // en la llegada a TJSJ, casi todos fronteras de clase E que no piden nada.
                   if (AppConfig.OsdAirspaceAlerts && !AirspaceOsdPolicy.IsLogOnly(a.Type))
                       OnOsdMessage?.Invoke($"{a.Type}  {icao}{freqStr}", OsdSeverity.Info);
            };

            _airspaceMonitor.OnAirspaceExited += a =>
            {
                string icao = a.ExtractIcao() ?? a.Name;
                OnLog?.Invoke($"📡 {a.Type}  {icao}  —  left", Theme.SecondaryText);
            };

            _airspaceMonitor.OnAtcUpdated += stations =>
            {
                var nowMap = stations.ToDictionary(s => s.Callsign,
                    StringComparer.OrdinalIgnoreCase);

                // New or changed stations (ATIS excluded from log)
                foreach (var s in stations.Where(s => s.Position != "ATIS"))
                {
                    IvaoAtcStation prev;
                    bool isNew     = !_prevAtcStations.TryGetValue(s.Callsign, out prev);
                    bool isChanged = !isNew
                        && (prev.Frequency != s.Frequency || prev.AtisText != s.AtisText);
                    if (isNew || isChanged)
                    {
                        string freq = s.Frequency > 0 ? $" {s.Frequency:F3}" : string.Empty;
                        OnLog?.Invoke($"📻 {s.Icao}  {s.Position}{freq}", Theme.SecondaryText);
                    }
                }

                // Stations that went offline
                foreach (var prev in _prevAtcStations.Values.Where(s => s.Position != "ATIS"))
                {
                    if (!nowMap.ContainsKey(prev.Callsign))
                        OnLog?.Invoke($"📻 {prev.Icao}  {prev.Position}  offline",
                            Theme.SecondaryText);
                }

                _prevAtcStations.Clear();
                foreach (var s in stations)
                    _prevAtcStations[s.Callsign] = s;

                OnAtcStationsUpdated?.Invoke(stations);
            };
        }

        private void LogBoundedAirspace(NavAirspace a, string tag, OsdSeverity sev)
{
    // La invasión de una zona acotada se anota **siempre**, antes de decidir si se pinta: el OSD se
    // puede apagar en Settings y la infracción no. Con una invasión el PIREP se filea en revisión
    // (`Helpers/PirepStatePolicy`).
    //
    // **`Danger` no es una invasión** (`Helpers/AirspaceViolationPolicy`, v0.9.73): su aviso se pinta
    // y se locuta igual —es una zona de peligro y merece saberse—, pero el PIREP no se manda a
    // revisión. En la auditoría de los 10 PIREP marcados, 2 eran `Danger`. La regla vive en el
    // helper y en `FlightManager.RegisterAirspaceViolation`; aquí no se repite.
    //
    // **Dentro del corredor del procedimiento planificado no se marca** (v1.1.3,
    // `Helpers/ProcedureCorridor`): en `NnBoVyqDoQrenRwO` (VHR5555) la STAR `DIMI2F` nace 7,7 NM
    // dentro de SKR50 (GND–18.000 ft) con mínimos de 13.000 ft en DIMIL; el piloto la voló a
    // 14.993/10.611 ft y el PIREP quedó marcado por estar 3 min 35 s dentro de la zona a 18.000→
    // 11.300 ft. La autorización de ATC el ACARS no la ve; el corredor del procedimiento planificado
    // sí. El aviso se sigue pintando y registrando: lo que no se hace es mandar el vuelo a revisión.
    bool outsideCorridor = true;
    if (tag == "AIRSPACE")
    {
        SimbriefPlan plan = _flightManager?.ActivePlan;
        if (plan != null && _fsuipc != null
            && ProcedureCorridor.IsInsidePlannedProcedure(
                   plan, _fsuipc.CurrentLatitude, _fsuipc.CurrentLongitude))
            outsideCorridor = false;

        if (outsideCorridor)
            _flightManager?.RegisterAirspaceViolation(a.Type, a.ExtractIcao() ?? a.Name);
    }

    string icao   = a.ExtractIcao() ?? a.Name;
    string type   = a.Type.ToUpper();
    string bounds = $"[{a.LowerLimit?.Display ?? "SFC"} – {a.UpperLimit?.Display ?? "UNL"}]";
    OnLog?.Invoke(outsideCorridor
        ? $"⚠️ {tag}  {type}  {icao}  {bounds}"
        : $"⚠️ {tag}  {type}  {icao}  {bounds}  —  inside planned procedure", Theme.Warning);

    // El OSD de espacios aéreos es opcional (Settings → OSD). El log de arriba y
    // el polígono en el mapa no se ven afectados: esto solo silencia el aviso en
    // pantalla, que es Crítico y con chime.
    if (AppConfig.OsdAirspaceAlerts)
        OnOsdMessage?.Invoke($"{tag}  {type}  {icao}", sev);
}

        private void TriggerAirspaceLoadAsync(string orig, string dest)
        {
            Task.Run(async () =>
            {
                await _airspaceMonitor.InitRouteAsync(orig, dest,
                    _fsuipc?.CurrentLatitude ?? 0, _fsuipc?.CurrentLongitude ?? 0);
                var spaces = _airspaceMonitor.GetAirspaces();
                if (spaces.Count > 0)
                {
                    // El número no es adorno: son los espacios que hay DENTRO de la cobertura
                    // muestreada de la ruta, no los que hay en el mundo. La procedencia y los países
                    // se pintan porque un corredor servido por el respaldo (`openaip_api`) o con un
                    // país ausente es un hueco de cobertura que NavData puede cerrar.
                    var extra = new System.Text.StringBuilder();
                    if (_airspaceMonitor.LastAirspaceLoadPartial) extra.Append(" · partial");
                    if (_airspaceMonitor.LastAirspaceLoadCapped)  extra.Append(" · capped (denso)");
                    if (_airspaceMonitor.LastAirspaceLoadSource.Length > 0)
                        extra.Append(" · source=").Append(_airspaceMonitor.LastAirspaceLoadSource);
                    var paises = _airspaceMonitor.LastAirspaceLoadCountries;
                    if (paises.Count > 0) extra.Append(" · ").Append(string.Join(",", paises));
                    OnLog?.Invoke($"🗺️ {spaces.Count} airspaces — {_airspaceMonitor.LastAirspaceLoadSamples} route samples{extra}", Theme.SecondaryText);
                    OnAirspacesReady?.Invoke(spaces);
                }
                else if (_airspaceMonitor.LastAirspaceLoadUnavailable)
                {
                    // Ni un espacio y sin datos frescos: NO es «no hay espacios aéreos», es que no
                    // se pudo preguntar. Decirlo así evita el falso «cielo vacío».
                    OnLog?.Invoke("🗺️ Airspace data unavailable (NavData 503) — retrying later", Theme.Warning);
                }

                // La comprobación de ruta, por segmentos, con lo que acaba de cargarse. Va aquí y no
                // al arrancar el vuelo para que el aviso esté listo antes de pulsar START, y se
                // recalcula cada vez que se recarga la ruta.
                RecomputeLocalRouteCheck();
            });
        }

        /// <summary>
        /// Recalcula la comprobación local de la ruta. **Nunca lanza**: si falta el plan, si el
        /// `navlog` no trae coordenadas o si los espacios aéreos no llegaron, la lista queda vacía y
        /// decide el aviso del servidor. Es un aviso complementario, no un requisito del vuelo.
        /// </summary>
        private void RecomputeLocalRouteCheck()
        {
            try
            {
                var plan = _flightManager?.ActivePlan;
                var spaces = _airspaceMonitor.GetAirspaces();
                _localRouteWarnings = plan?.Waypoints != null && plan.Waypoints.Count > 1
                                   && spaces != null && spaces.Count > 0
                    ? RouteAirspaceCheck.Find(plan.Waypoints, spaces)
                    : new List<RouteWarning>();

                if (_localRouteWarnings.Count > 0)
                    OnLog?.Invoke(_("Log_RouteCheckLocalHit", _localRouteWarnings.Count,
                                    _localRouteWarnings[0].Describe()), Theme.Warning);
            }
            catch
            {
                _localRouteWarnings = new List<RouteWarning>();
            }
        }

        public IList<IvaoAtcStation> GetAtcStations() => _airspaceMonitor.GetAtcStations();
        internal IList<NavAirspace>  GetAirspaces()   => _airspaceMonitor.GetAirspaces();

        private bool IsAtcOnCom1()
        {
            double com1 = _fsuipc?.Com1FrequencyMhz ?? 0;
            if (com1 < 118.0) return false;
            var stations = _airspaceMonitor.GetAtcStations();
            return stations.Any(s => Math.Abs(s.Frequency - com1) < 0.005);
        }
        internal FsuipcService.AircraftCategory GetAircraftCategory()
        {
            var cat = _fsuipc?.EngineCategory ?? FsuipcService.AircraftCategory.Unknown;
            if (cat != FsuipcService.AircraftCategory.Unknown) return cat;
            return _fsuipc?.GetAircraftCategory() ?? FsuipcService.AircraftCategory.Unknown;
        }

        private void SubscribeToEvents()
        {
            _flightManager.OnLog               += OnFlightManagerLog;
            _flightManager.OnOsdMessage        += OnFlightManagerOsd;
            _flightManager.PhaseChanged        += OnFlightPhaseChanged;
            _flightManager.OnPositionValidated += OnPositionValidated;
            _flightManager.OnAirportChanged    += OnAirportChanged;
            _flightManager.OnLandingDetected   += OnLandingDetected;
            _flightManager.OnBlockDetected     += OnBlockDetected;
            _flightManager.OnTakeoffDetected   += OnTakeoffDetected;
            _flightManager.OnTaxiPositionUpdate += HandleTaxiPositionUpdate;

            _metarService.OnMetarUpdated += metars => OnMetarUpdated?.Invoke(metars);
            _metarService.OnStateChanged += state  => OnMetarStateChanged?.Invoke(state);
            _metarService.OnLog          += (msg, color) => OnLog?.Invoke(msg, color);
        }
        private FlightPhase _prevPhase = FlightPhase.Idle;
        private readonly CabinAnnouncementService      _cabinAnnouncements  = new CabinAnnouncementService();
        private readonly AirspaceMonitorService        _airspaceMonitor     = new AirspaceMonitorService();
        private readonly ProcedureRestrictionTracker   _procTracker         = new ProcedureRestrictionTracker();
        private const int CheckpointIntervalSeconds = 60;

        // ── Anuncios de cabina: contexto de la locución ──────────────────────────

        private CabinAnnouncementContext _cabinContext;

        /// <summary>
        /// Datos de vuelo que usan las plantillas habladas. La ciudad del destino sale de la caché
        /// de NavData —si el aeropuerto aún no está cacheado el texto dice el código deletreado, que
        /// se entiende, en vez de quedarse a medias— y la meteo se conserva entre refrescos cuando
        /// la llamada nueva no trae dato.
        /// </summary>
        private void RefreshCabinContext(SimbriefPlan plan, int? temperatureC = null, string condition = null)
        {
            if (plan == null) return;

            NavAirportInfo navInfo = null;
            try { navInfo = NavDataClient.GetAirportInfo(plan.Destination); } catch { }

            _cabinContext = new CabinAnnouncementContext
            {
                AirlineName     = _flightManager?.ActivePilot?.AirlineName,
                FlightNumber    = plan.FlightNumber,
                // Nombre y ciudad llegan abreviados y sin tildes («El Dorado Intl» / «Bogota»):
                // `CabinAnnouncementScript.AirportPhrase` los convierte en «Aeropuerto
                // Internacional El Dorado de Bogota». Sin nombre se cae a la ciudad y al código.
                AirportName     = navInfo?.Name ?? _cabinContext?.AirportName,
                City            = navInfo?.City ?? _cabinContext?.City,
                DestinationCode = string.IsNullOrWhiteSpace(plan.DestinationIata)
                                    ? plan.Destination : plan.DestinationIata,
                // La longitud es lo único que permite decir una hora local: no hay zona horaria.
                DestinationLongitude = navInfo?.Lon ?? _cabinContext?.DestinationLongitude,
                TemperatureC    = temperatureC ?? _cabinContext?.TemperatureC,
                Condition       = condition    ?? _cabinContext?.Condition,
            };

            _cabinAnnouncements.SetFlightContext(_cabinContext);
        }

        /// <summary>
        /// Refresco del METAR del destino antes de locutar `top_of_descent` y `taxi_in`. En un vuelo
        /// largo la temperatura de la salida ya no vale, y leer una temperatura falsa es peor que no
        /// leer ninguna: el servicio acota la espera a 3 s y, si no llega, omite la frase.
        /// </summary>
        private async Task RefreshCabinContextAsync()
        {
            SimbriefPlan plan = _flightManager?.ActivePlan;
            if (plan == null || string.IsNullOrWhiteSpace(plan.Destination)) return;

            try
            {
                NavWeather weather = await NavDataClient.GetWeatherAsync(plan.Destination)
                                                            .ConfigureAwait(false);
                RefreshCabinContext(plan, weather?.TemperatureC, weather?.Condition);
            }
            catch { }
        }

        /// <summary>
        /// Condición del METAR del aeropuerto pedido según `MetarService.CurrentMetars` (el METAR
        /// que pinta la UI). Si no hay entrada para ese ICAO devuelve `Unknown`: solo `IMC`
        /// explícito veta el modo circular.
        /// </summary>
        private MetarCondition DestinationMetarCondition(string icao)
        {
            if (string.IsNullOrWhiteSpace(icao) || _metarService?.CurrentMetars == null)
                return MetarCondition.Unknown;

            foreach (MetarData m in _metarService.CurrentMetars)
            {
                if (m == null) continue;
                if (string.Equals(m.RequestedIcao, icao, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(m.FetchedIcao, icao, StringComparison.OrdinalIgnoreCase))
                    return m.Condition;
            }
            return MetarCondition.Unknown;
        }

        private void OnRawDataUpdated(object sender, RawTelemetryData e)
        {
            _metarService?.UpdatePosition(e.Latitude, e.Longitude);
            var curPhase = _flightManager?.CurrentPhase;
            if (curPhase == FlightPhase.Climb || curPhase == FlightPhase.Descent)
                _procTracker.Check(e.Latitude, e.Longitude, e.IndicatedAirspeedKt);
        }

        private void OnFlightManagerLog(string msg, Color color) => OnLog?.Invoke(msg, color);
        private void OnFlightManagerOsd(string msg, OsdSeverity sev) => OnOsdMessage?.Invoke(msg, sev);
        private void OnFlightPhaseChanged(FlightPhase phase)
        {
            // Cadencia de reporte de posición a phpVMS según la fase (5 s en despegue y
            // aproximación, 30 s en crucero; **1 s en rodaje mientras la guía está activa**, que es
            // lo que hace medible la cobertura de la traza de NavData). Sin esta llamada el intervalo
            // se quedaba fijo en su valor inicial (30 s) y toda la tabla de update_interval_* de
            // App.config era código muerto.
            _fsuipc?.SetUpdateIntervalForPhase(phase, _tc != null && _tc.IsTaxiGuidanceActive);

            if (phase == FlightPhase.TaxiOut) CheckIvaoAtBlocksOffWithGrace();

            _tc?.OnPhaseChanged(phase, _prevPhase);

            switch (phase)
            {
                case FlightPhase.TaxiOut:     OnOsdMessage?.Invoke("TAXI OUT",     OsdSeverity.Info); break;
                case FlightPhase.TakeoffRoll: OnOsdMessage?.Invoke("TAKEOFF ROLL", OsdSeverity.Info); break;
                case FlightPhase.Enroute:     OnOsdMessage?.Invoke("CRUISE",       OsdSeverity.Info); break;
                case FlightPhase.Descent:     OnOsdMessage?.Invoke("DESCENDING",   OsdSeverity.Info); break;
                case FlightPhase.Approach:    OnOsdMessage?.Invoke("APPROACH",     OsdSeverity.Info); break;
                case FlightPhase.OnBlock:     OnOsdMessage?.Invoke("ON BLOCK",     OsdSeverity.Info); break;
                case FlightPhase.Climb:
                    if (_prevPhase == FlightPhase.AfterLanding)
                        OnOsdMessage?.Invoke("TOUCH AND GO", OsdSeverity.Warning);
                    break;
            }

            _prevPhase = phase;

            OnPhaseChanged?.Invoke(phase);
            if ((phase == FlightPhase.OnBlock || phase == FlightPhase.Completed)
                && !string.IsNullOrEmpty(_flightManager.ActivePirepId))
                OnButtonStateChanged?.Invoke("SEND PIREP", Color.Green, true);
        }

        /// <summary>
        /// El −5 de IVAO se decide con **la misma gracia** que las luces de `TaxiOut` (v0.9.40): el
        /// PIREP real `XPNkY9jDneZ6ByGQ` declaró el rodaje a las **01:58:56** con el avión aún en el
        /// pushback y el piloto se conectó **1 segundo después** (01:58:57): el cargo estuvo a un
        /// pelo. Se espera <see cref="ApproachValidator.TaxiOutLightsGraceSec"/> y solo se consulta
        /// si la fase sigue siendo `TaxiOut`; un falso rodaje que revirtió a `Pushback` no cuesta
        /// nada. Y como la consulta es **después** de la gracia, al piloto que se conecta tarde le
        /// sigue contando como conectado.
        /// </summary>
        private async void CheckIvaoAtBlocksOffWithGrace()
        {
            await Task.Delay(TimeSpan.FromSeconds(ApproachValidator.TaxiOutLightsGraceSec));
            if (_flightManager == null) return;
            if (!PhaseEntryGrace.PhaseHeld(_flightManager.CurrentPhase, FlightPhase.TaxiOut)) return;
            await CheckIvaoAtBlocksOffAsync();
        }

        private async Task CheckIvaoAtBlocksOffAsync()
        {
            var pilot = _flightManager.ActivePilot;
            if (pilot?.IvaoId <= 0) return;
            bool? isOnline = await _ivaoService.IsOnlineAsync(pilot.IvaoId);
            if (isOnline == true)        OnLog?.Invoke(_("Ivao_Online",         pilot.IvaoId), Theme.Success);
            else if (isOnline == false) { OnLog?.Invoke(_("Ivao_OfflinePenalty", pilot.IvaoId), Theme.Warning); _flightManager.MarkOfflineFlight(); }
            else                         OnLog?.Invoke(_("Ivao_FeedUnavailable"), Theme.Warning);
        }
        private void OnPositionValidated(ValidationStatus status) => OnValidationStatusChanged?.Invoke(status);
        private void OnTakeoffDetected(int speed, int altitude, int verticalSpeed)
            => OnLog?.Invoke(_("Log_TakeoffDetected", speed, altitude, verticalSpeed), Theme.Success);
        private void OnBlockDetected()    => _reporter?.HandleBlockDetected();
        private void OnLandingDetected(int vs, double g, double p, double b)
            => _reporter?.HandleLandingDetected(vs, g, p, b);

        private void HandleTaxiPositionUpdate(
            double lat, double lon, double heading, string airport, bool isTaxiIn)
            => _tc?.HandleTaxiPositionUpdate(lat, lon, heading, airport, isTaxiIn);

        public void Start()
        {
            _fsuipc?.Start();
            _timerCts = new CancellationTokenSource();
            var timerTask = RunTimerLoopAsync(_timerCts.Token);
            LogLnmDatabaseStatus();
            if (AppConfig.MobileProxyEnabled) StartMobileProxy();
        }

        /// <summary>
        /// El proxy móvil sólo se crea cuando se enciende: con el ajuste ausente (apagado) no se
        /// genera certificado ni se abre ningún puerto. `OnMobileProxySettingChanged` lo aplica en
        /// caliente desde Ajustes sin reiniciar la app.
        /// </summary>
        internal MobileProxyService MobileProxy => _mobileProxy;

        internal void OnMobileProxySettingChanged(bool enabled)
        {
            if (enabled) StartMobileProxy();
            else StopMobileProxy();
        }

        private void StartMobileProxy()
        {
            try
            {
                // Si el servicio existía pero estaba apagado (o un arranque anterior falló), se
                // reconstruye: así relee puerto/interfaz del `.config` y no reutiliza los del
                // arranque anterior.
                if (_mobileProxy != null && !_mobileProxy.IsRunning)
                {
                    _mobileProxy.Dispose();
                    _mobileProxy = null;
                }
                if (_mobileProxy == null)
                    _mobileProxy = new MobileProxyService(
                        new FlightMobileSnapshotSource(_flightManager, _fsuipc));
                if (!_mobileProxy.IsRunning)
                {
                    _mobileProxy.Start();
                    OnLog?.Invoke(_("Log_MobileProxyStarted", _mobileProxy.Url), Theme.Success);
                }
            }
            catch (Exception ex)
            {
                // Diagnóstico local del fallo de arranque (no viaja al móvil). Incluye el método
                // exacto y la traza completa para distinguir puerto, certificado o clave.
                try
                {
                    System.IO.File.WriteAllText(
                        System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                            "vmsOpenACars-mobileproxy-error.txt"),
                        DateTime.UtcNow.ToString("o") + Environment.NewLine + ex.ToString());
                }
                catch { /* el diagnóstico no puede tapar el aviso */ }
                OnLog?.Invoke(_("Log_MobileProxyError", DescribeException(ex)), Theme.Warning);
            }
        }

        /// <summary>
        /// El tipo de la excepción, el método que falló y la cadena de causas, para que «no se pudo
        /// iniciar» diga si fue el puerto, el certificado o el acceso a la carpeta.
        /// </summary>
        private static string DescribeException(Exception exception)
        {
            var parts = new List<string>();
            for (Exception current = exception; current != null; current = current.InnerException)
            {
                string site = current.TargetSite != null && current.TargetSite.DeclaringType != null
                    ? " [" + current.TargetSite.DeclaringType.Name + "." + current.TargetSite.Name + "]"
                    : "";
                parts.Add(current.GetType().Name + site + ": " + current.Message);
            }
            if (exception != null && !string.IsNullOrEmpty(exception.StackTrace))
            {
                string[] frames = exception.StackTrace.Split(
                    new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (frames.Length > 0) parts.Add("at " + frames[0].Trim());
            }
            return string.Join(" -> ", parts);
        }

        private void StopMobileProxy()
        {
            try
            {
                if (_mobileProxy != null && _mobileProxy.IsRunning)
                {
                    _mobileProxy.Stop();
                    OnLog?.Invoke(_("Log_MobileProxyStopped"), Theme.SecondaryText);
                }
            }
            catch { /* apagar el proxy nunca puede impedir cerrar la app */ }
        }

        private void LogLnmDatabaseStatus()
        {
            Task navCheck = Task.Run(async () =>
            {
                // La credencial de NavData se pide UNA vez por sesión, antes del primer uso: el `.config`
                // ya no lleva `navdata_api_key` **en ningún entorno** —la del fichero era la clave que se
                // filtró, y su respaldo enmascaraba que el sobre nuevo se rompiera—, así que la clave
                // llega solo en el sobre cifrado (límite del servidor: 30/min por piloto). Si no hay
                // credencial —falta `vms_api_url`/`vms_api_key`, 503 `navdata-not-configured`, 401, un
                // GCM que no sabemos abrir o la red caída— el vuelo sigue igual, sin NavData, pero se
                // dice **una vez** y **con el motivo**: sin el respaldo, «no hay clave» es un hecho que
                // hay que poder diagnosticar.
                await NavDataKeyProvider.EnsureAsync().ConfigureAwait(false);

                if (string.IsNullOrEmpty(AppConfig.NavDataApiKeyEffective))
                {
                    string reasonKey = NavDataKeyProvider.LastReasonKey;
                    OnLog?.Invoke(_("Log_NavDataNoKey",
                                    string.IsNullOrEmpty(reasonKey) ? "—" : _(reasonKey)),
                                  Theme.Warning);
                }

                var result = await NavDataClient.TestApiAsync().ConfigureAwait(false);
                if (!result.Reachable)
                    OnLog?.Invoke(_("Log_NavDataApiDown", AppConfig.NavDataApiUrl), Theme.Warning);
                else if (!result.KeyValid)
                    OnLog?.Invoke(_("Log_NavDataApiNoKey"), Theme.Warning);
                else
                {
                    // Una sola línea, y la que corresponde. Antes se imprimía siempre la de «activo» y
                    // **además** la de expirado: dos renglones seguidos que se contradecían («AIRAC
                    // 2611 — activo» arriba, «AIRAC 2611 expirado el …» abajo). Con el AIRAC vencido
                    // manda la de expirado, que ya lleva ciclo y fecha; la de activo solo sale cuando
                    // el ciclo está vigente.
                    if (NavDataClient.IsAiracExpired)
                    {
                        OnLog?.Invoke(_("Log_NavDataAiracExpired", NavDataClient.AiracCycle, NavDataClient.AiracValidUntil), Theme.Warning);
                        OnOsdMessage?.Invoke($"AIRAC {NavDataClient.AiracCycle}  EXPIRED", OsdSeverity.Warning);
                    }
                    else
                    {
                        // La vigencia va en la propia línea, y en formato ISO: el campo de NavData no
                        // tiene formato fijo, y sin fecha el ciclo no dice hasta cuándo sirve. Si el
                        // dato falta o no parsea, se usa la variante sin fecha —nunca «hasta » vacío—.
                        string validUntil = AiracStatusLine.FormatValidUntil(NavDataClient.AiracValidUntil);
                        OnLog?.Invoke(validUntil.Length > 0
                                ? _("Log_NavDataApiOk", AppConfig.NavDataApiUrl, result.NavStatus?.AiracCycle, validUntil)
                                : _("Log_NavDataApiOkNoDate", AppConfig.NavDataApiUrl, result.NavStatus?.AiracCycle),
                            Theme.Success);
                    }
                }
            });
        }

        private void LogNavDataPrefetch(string icao, bool isOrigin)
        {
            _runwayService.PrefetchAirport(icao);
            Task t = Task.Run(() =>
            {
                // GetRunways/etc. block via GetResult until prefetch task completes
                var rwys  = NavDataClient.GetRunways(icao);
                var twys  = NavDataClient.GetTaxiways(icao);
                var parks = NavDataClient.GetParkings(icao);
                var apps  = NavDataClient.GetApproaches(icao);
                var info  = NavDataClient.GetAirportInfo(icao);

                // TA/TL: preferir el dato del NavData del aeropuerto; si no viene, usar el
                // respaldo regional por país. Antes, la ausencia del dato dejaba sin
                // aviso de TA/TL, sin check de 1013 en subida y sin gate de QNH por TL.
                if (isOrigin)
                {
                    double ta = info?.TransitionAltitudeFt > 0
                        ? info.TransitionAltitudeFt.Value
                        : TransitionDefaults.GetTransitionAltitudeFt(info);
                    if (ta > 0)
                    {
                        _flightManager.SetOriginTransitionAlt(ta);
                        if (!(info?.TransitionAltitudeFt > 0))
                            OnLog?.Invoke(string.Format(_("Log_TransitionAltFallback"), icao, (int)ta), Theme.Warning);
                    }
                }
                else
                {
                    double tl = info?.TransitionLevelFt > 0
                        ? info.TransitionLevelFt.Value
                        : TransitionDefaults.GetTransitionLevelFt(info);
                    if (tl > 0)
                    {
                        _flightManager.SetDestTransitionLevel(tl);
                        if (!(info?.TransitionLevelFt > 0))
                            OnLog?.Invoke(string.Format(_("Log_TransitionLevelFallback"), icao, (int)Math.Round(tl / 100.0)), Theme.Warning);
                    }
                }

                if (rwys.Count == 0 && twys.Count == 0)
                    OnLog?.Invoke(_("Log_NavDataPrefetchEmpty", icao), Theme.Warning);
                else
                    OnLog?.Invoke(_("Log_NavDataPrefetchOk", icao, rwys.Count, twys.Count, parks.Count, apps.Count), Theme.Success);
            });
        }

        public void Stop()
        {
            StopMobileProxy();
            _timerCts?.Cancel();
            _fsuipc?.Stop();
            (_metarService as IDisposable)?.Dispose();
            _ivaoService?.Dispose();
        }

        private async Task RunTimerLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try { await Task.Delay(1000, ct); }
                catch (TaskCanceledException) { break; }
                try { await OnTimerTickAsync(); }
                catch (Exception ex) { OnLog?.Invoke($"Timer error: {ex.Message}", Theme.Danger); }
            }
        }

        private async Task OnTimerTickAsync()
        {
            UpdateFlightInfo();

            OnFlightInfoChanged?.Invoke();   // Esto llamará a UpdateFlightInfoPanel()

            if (!string.IsNullOrEmpty(_flightManager?.ActivePirepId) && _tc?.LastTelemetry != null)
            {
                if (DateTime.UtcNow - _tc.LastPositionUpdate >= _tc.PositionUpdateInterval)
                {
                    bool success = await _apiService.SendPositionUpdate(_flightManager.ActivePirepId, _tc.LastTelemetry);
                    if (success)
                    {
                        _tc.LastPositionUpdate = DateTime.UtcNow;
                        await _flightManager.UpdateFlightProgress();
                        _tc.LastTelemetry = null;
                    }
                    OnAcarsStatusChanged?.Invoke(success);
                }

                // Checkpoint de penalizaciones cada 60 s
                if (_reporter?.ShouldSendCheckpoint(CheckpointIntervalSeconds) == true)
                    await _reporter.SendScoringCheckpointAsync();
            }
            UpdateSimulatorName();
        }

        private void UpdateSimulatorName()
        {
            OnSimulatorNameChanged?.Invoke(_fsuipc?.IsConnected == true ? _fsuipc.SimulatorName : "AWAITING SIM");
        }

        public async Task TriggerMetarFetchAsync() => await _metarService.FetchNowAsync();

        /// <summary>
        /// **Pide los parámetros al servidor y los activa.** Es el interruptor de todo el enganche: hasta
        /// que esto no corre, `ScoringParameters.Active` es `null` y el cliente se comporta como antes.
        ///
        /// Regla dura del contrato (§4): si el conjunto se rechaza, se usan los valores de compilación **y
        /// se dice en el registro**. Nunca se aplica medio conjunto sin decirlo. Y la `revision` viaja al
        /// PIREP, para poder explicar una nota días después.
        /// </summary>
        internal async Task LoadParametersAsync()
        {

            // **Para toda la flota desde la 1.0.18**: la beta por id de piloto se retiró el 06/12/2026,
            // con el vuelo de prueba (`JQZxdGR0vNamkZ9p`) ya validado. El interruptor sigue existiendo
            // para que una aerolínea vuelva a las tablas de compilación con
            // `acars_parameters_enabled = false`; **ausente = encendido**.
            if (!AppConfig.AcarsParametersEnabled) return;

            AcarsParameters parameters = await AcarsParametersService.GetAsync(
                AppConfig.VmsApiUrl, AppConfig.VmsApiKey).ConfigureAwait(true);

            if (parameters == null)
            {
                // Sin documento no hay nada que aplicar: se mantiene lo de compilación y, si el servicio
                // dejó un motivo, se anota una vez.
                string motivo = AcarsParametersService.LastNote;
                if (!string.IsNullOrEmpty(motivo))
                    OnLog?.Invoke("ℹ️ " + motivo, Theme.SecondaryText);
                return;
            }

            var errors = new List<string>();
            if (!parameters.Validate(out errors))
            {
                ScoringParameters.Clear();
                // **Llegaron, pero no se aplican.** Decirlo con la procedencia delante distingue este
                // caso del servidor caído, que se anota en la rama de `parameters == null`.
                OnLog?.Invoke($"⚠️ parámetros recibidos del servidor pero rechazados — " +
                              $"{parameters.Revision ?? "sin revisión"}: " +
                              string.Join("; ", errors) + " · se usan los de compilación", Theme.Warning);
                return;
            }

            ScoringParameters.Set(parameters, null);

            foreach (string note in parameters.Notes)
                OnLog?.Invoke("ℹ️ parámetros: " + note, Theme.SecondaryText);

            // **La procedencia va en el texto**, no solo la revisión: el piloto (y el PIREP, que
            // espeja todo el registro) tiene que poder decir de dónde salió la nota. Es la misma
            // línea que viaja al `notes` del PIREP como `| Parámetros <revisión>`.
            OnLog?.Invoke($"✅ parámetros recibidos del servidor — " +
                          $"{parameters.Revision ?? "sin revisión"} " +
                          $"({parameters.Criteria.Count} criterios" +
                          (parameters.Notes.Count > 0 ? ", con avisos" : "") + ")", Theme.Success);

            // La revisión se guarda para el PIREP: es lo que permite explicar la nota después.
            LastParametersRevision = parameters.Revision;
        }

        /// <summary>Revisión aplicada en el último vuelo. Va al `notes` del PIREP.</summary>
        internal string LastParametersRevision { get; private set; }

        /// <summary>
        /// **Pide los avisos de la aerolínea** una vez por arranque: lo que trajo el login manda en
        /// ese arranque; si no hubo login, se consulta `/api/acars/company-notams` y, sin red, se
        /// reutiliza la última copia guardada. La ventana principal decide cómo enseñarlos.
        /// Nunca lanza: el servicio degrada y aquí solo queda el motivo en el registro.
        /// </summary>
        internal async Task<CompanyNotamsResult> LoadCompanyNotamsAsync()
        {
            CompanyNotamsResult result = await CompanyNotamsService.AcquireAsync(
                AppConfig.VmsApiUrl, AppConfig.VmsApiKey).ConfigureAwait(true);

            if (result == null) return null;

            if (result.Document == null)
            {
                if (!string.IsNullOrEmpty(result.Note))
                    OnLog?.Invoke("ℹ️ " + result.Note, Theme.SecondaryText);
                return result;
            }

            if (result.Count == 0) return result;

            // Los avisos quedan también en la pantalla del log, no solo en el modal: el piloto
            // puede releerlos después y el registro conserva el texto tal como se recibió.
            // `UIService.AddLog` inserta al principio del RichTextBox, así que se recorren al revés
            // para que el orden final sea el del servidor (crítico → precaución → información) y
            // el resumen quede arriba del todo.
            for (int i = result.Document.Data.Count - 1; i >= 0; i--)
            {
                CompanyNotam notam = result.Document.Data[i];
                string block = CompanyNotamsText.LogBlock(notam);
                if (string.IsNullOrWhiteSpace(block)) continue;
                OnLog?.Invoke(block, SeverityColor(notam.Severity));
            }

            if (result.Source == CompanyNotamsSource.Cache)
                OnLog?.Invoke(_("Log_CompanyNotamsCached", result.Count), Theme.Warning);
            else
                OnLog?.Invoke(_("Log_CompanyNotams", result.Count), Theme.SecondaryText);

            return result;
        }

        /// <summary>Color de la línea del log según la severidad del aviso (el cuerpo va con ella).</summary>
        private static Color SeverityColor(string severity)
        {
            switch ((severity ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "critical":
                case "crit":
                    return Theme.Danger;
                case "warning":
                case "warn":
                case "caution":
                    return Theme.Warning;
                default:
                    return Theme.SecondaryText;
            }
        }

        public SimbriefPlan ActivePlan => _flightManager?.ActivePlan;

        public void UpdateProcedureOverrides(
            string originRwy, string sidName, string destRwy, string starName)
        {
            var plan = _flightManager?.ActivePlan;
            if (plan == null) return;
            if (originRwy != null) plan.OriginRunway      = originRwy;
            if (sidName   != null) plan.SidName           = sidName;
            if (destRwy   != null) plan.DestinationRunway = destRwy;
            if (starName  != null) plan.StarName          = starName;
        }

        public void SetActivePlan(SimbriefPlan plan)
        {
            if (plan == null) return;
            _flightManager.SetActivePlan(plan);

            // **Antes de prefilar es cuando toca preguntar los parámetros** (`CONTRATO-PARAMETROS-ACARS`
            // §3): cambiar la política a mitad de un vuelo produciría notas incoherentes. Si el documento
            // se rechaza, el scoring sigue con sus valores de compilación y se dice en el registro.
            FireAndForget.Run(LoadParametersAsync,
                ex => OnLog?.Invoke("⚠️ Parámetros de FDA-ACARS: " + ex.Message, Theme.Warning),
                "carga de parámetros");

            // El plan cambió: los cruces del anterior no valen. Se vacían aquí y se recalculan en
            // `TriggerAirspaceLoadAsync`, que es lo que tarda (aire + polígonos).
            _localRouteWarnings = new List<RouteWarning>();

            // Advisory: advertir si el avión del OFP no coincide con el del simulador
            if (_fsuipc.IsConnected)
            {
                string simType  = _fsuipc.AircraftIcao  ?? "";
                string simModel = _fsuipc.AircraftModel ?? "";
                string simTitle = _fsuipc.AircraftTitle ?? "";
                string planType = plan.AircraftIcao     ?? "";
                AircraftTypeSource typeSource = _fsuipc.AircraftIcaoSource;
                if (AircraftTypeMatch.IsKnown(simType) && AircraftTypeMatch.IsKnown(planType)
                    && !string.Equals(simType, planType, StringComparison.OrdinalIgnoreCase))
                {
                    string simVariant = AircraftTypeMatch.DesignatorFor(typeSource, simModel, simTitle, simType);
                    if (AircraftTypeMatch.IsSameAircraft(simType, simModel, simTitle, planType, typeSource))
                    {
                        // Aceptado por familia porque falta la variante: se dice en gris, sin rojo.
                        if (simVariant.Length == 0)
                            OnLog?.Invoke(_("Log_AircraftVariant", simType, planType), Theme.SecondaryText);
                    }
                    else
                    {
                        string simShown = simVariant.Length > 0
                            ? simVariant + " (" + simType + ")" : simType;
                        OnLog?.Invoke(
                            $"⚠️ Aircraft mismatch — Simulator: {simShown} / OFP: {planType}",
                            Theme.Warning);
                    }
                }
            }

            OnPlanChanged?.Invoke(plan);
            UpdateFlightInfo();
            _metarService.SetStations(plan.Origin, plan.Destination, plan.Alternate);
            if (_fsuipc.IsConnected)
            {
                _flightManager.UpdatePositionValidation(_fsuipc.CurrentLatitude, _fsuipc.CurrentLongitude);
                OnValidationStatusChanged?.Invoke(_flightManager.PositionValidationStatus);
            }
            OnButtonStateChanged?.Invoke("START", Color.FromArgb(200, 100, 0), true);

            // Resolve SID/STAR restrictions async — populates fixes for OSD + scoring
            if (_reporter != null) _reporter.ProcSpdViolations = 0;
            Task.Run(() => _procTracker.Load(plan));

            // Start airspace + IVAO polling immediately so the map shows ATC before flight start
            TriggerAirspaceLoadAsync(plan.Origin, plan.Destination);
        }

        public void UpdateFlightInfo()
        {
            var p = _flightManager?.ActivePlan;
            OnFlightNoChanged?.Invoke(p != null ? $"FLT NO: {p.Airline}{p.FlightNumber}"        : "FLT NO: ----");
            OnDepArrChanged?.Invoke(  p != null ? $"DEP/ARR: {p.Origin}/{p.Destination}"        : "DEP/ARR: ----/----");
            OnAlternateChanged?.Invoke(p != null ? $"ALTN: {p.Alternate ?? "N/A"}"              : "ALTN: ----");
            OnRouteChanged?.Invoke(   p != null ? $"ROUTE: {p.Route}"                           : "ROUTE: ----");
            OnAircraftChanged?.Invoke(p != null ? $"ACFT: {p.AircraftIcao}"                     : "ACFT: ----");
            OnFuelChanged?.Invoke(    p != null ? $"FUEL: {p.BlockFuel:F0} {p.Units ?? "kg"}"   : "FUEL: ---- kg");
            OnTypeChanged?.Invoke(    p != null ? $"TYPE: {p.Aircraft}"                         : "TYPE: ----");
            OnRegistrationChanged?.Invoke(p != null ? $"REG: {p.Registration}"                  : "REG: ----");
        }

        /// <summary>
        /// Despacha el botón START/ABORT/ENVIAR. **El argumento es el comando, no el rótulo**: el
        /// comando es estable (`START`/`ABORT`/`SEND PIREP`) y el rótulo se traduce en `MainForm`.
        /// Hasta v0.9.42 llegaba el texto visible y esta comparación dependía del idioma: traducir el
        /// botón lo habría dejado mudo.
        /// </summary>
        public async Task HandleStartStopButton(string command)
        {
            switch (command)
            {
                case "START":      await StartFlight(); break;
                case "ABORT":      await AbortFlight(); break;
                case "SEND PIREP": await SendPirep();   break;
            }
        }

        private async Task StartFlight()
        {
            if (!_flightManager.CanStartFlight())
            {
                OnLog?.Invoke("⛔ No se cumplen las condiciones para iniciar el vuelo", Theme.Warning);
                return;
            }
            var plan = _flightManager.ActivePlan;
            if (plan == null) { OnLog?.Invoke("⛔ No flight plan loaded", Theme.Warning); return; }
            if (!_fsuipc.IsConnected)
            {
                OnLog?.Invoke("❌ Simulator not connected. Cannot verify fuel quantity.", Theme.Danger);
                return;
            }

            if (!await ValidateAircraftTypeAsync(plan)) return;

            double? fuelKg = await ValidateAndLogFuelAsync(plan);
            if (fuelKg == null) return;

            await CheckIvaoStatusAsync();

            bool started = await _flightManager.StartFlight(plan, _flightManager.ActivePilot, fuelKg.Value);
            if (!started) return;

            // El aviso de ruta se enseña **antes de conectar**, que es el momento en el que el
            // piloto todavía puede corregir el plan en SimBrief. Si elige corregirlo, el prefile se
            // cancela y el vuelo no empieza: nunca se desconecta nada a medias.
            if (!await ReviewRouteBeforeConnectAsync())
            {
                await _flightManager.AbortFlight();
                OnButtonStateChanged?.Invoke("START", Color.FromArgb(200, 100, 0), false);
                _tc?.Reset();
                _reporter?.Reset();
                _procTracker.ResetProgress();
                OnFlightEnded?.Invoke();
                return;
            }

            // **La política de puntuación también al PIREP.** La línea de `LoadParametersAsync` se
            // emite al cargar el plan, cuando el PIREP todavía no existe, y el espejo solo manda con
            // PIREP activo: por eso el 08/12/2026 el vuelo VHR672 no la tenía en `logs` aunque el
            // registro local sí. Se repite aquí, ya creado, para que el dump de un PIREP pueda
            // explicar la nota sin la máquina del piloto (VHOLAR, respuestas 29 y 30 del 09/12/2026).
            if (!string.IsNullOrEmpty(LastParametersRevision))
                OnLog?.Invoke($"📋 Política de puntuación del vuelo: {LastParametersRevision}", Theme.MainText);

            OnFlightStartedAsync(plan);
        }

        /// <summary>
        /// **La revisión previa de la ruta.** Junta el aviso del servidor (`route_warning` del prefile,
        /// que es el que descarga el OFP) con la comprobación local por segmentos, y pregunta al
        /// piloto. Devuelve `true` si puede seguir (sin aviso, o «he revisado la ruta») y `false` si
        /// eligió corregir el plan.
        ///
        /// El servidor manda: si trae aviso, ese es el que se enseña. El local solo se usa cuando el
        /// servidor no avisó —sin `simbrief_id`, o porque no pudo bajar el OFP—, y se dice de dónde
        /// sale cada uno: atribuirle al servidor un aviso nuestro confundiría la auditoría.
        ///
        /// **No bloquea por sí sola**: el prefile ya está hecho y el servidor no ha impedido nada.
        /// La única salida que no continúa es la que elige el piloto, y entonces se cancela el PIREP
        /// de este intento, que es lo que hace `CANCEL`.
        /// </summary>
        private async Task<bool> ReviewRouteBeforeConnectAsync()
        {
            RouteWarning server = _flightManager.RouteWarning;
            IList<RouteWarning> local = _localRouteWarnings ?? new List<RouteWarning>();

            RouteWarning shown = server ?? (local.Count > 0 ? local[0] : null);
            if (shown == null) return true;

            // **Si el cruce cae dentro del corredor del procedimiento planificado, el aviso es
            // informativo** (phpVMS, respuesta 33 §3): la ruta planificada entra en la zona dentro
            // de su propio SID/STAR publicado (en VHR5555 la STAR DIMI2F nace 7,7 NM dentro de
            // SKR50), así que no se pide «RUTA REVISADA» ni se acusa `route_ack`. El campo
            // `route_warning` del servidor sigue igual y se guarda; fuera del corredor, la ventana
            // de siempre. Sin plan o sin Geo de la zona, `IsWarningInProcedure` devuelve false y
            // el comportamiento es el de siempre (degradar sin datos).
            if (ProcedureCorridor.IsWarningInProcedure(
                    _flightManager.ActivePlan, shown, _airspaceMonitor.GetAirspaces()))
            {
                OnLog?.Invoke(_("Log_RouteWarningInProcedure", shown.Describe()), Theme.MainText);
                return true;
            }

            string message = BuildRouteReviewMessage(shown, local);
            if (OnRouteReviewRequested == null)
            {
                // Sin UI que pregunte (pruebas, o un host que no cablee el evento) se degrada a
                // avisar en el registro: el vuelo NO se bloquea por esto, y no se apunta un acuse
                // que nadie dio.
                OnLog?.Invoke("⚠️ " + shown.Describe(), Theme.Warning);
                return true;
            }

            RouteReviewAnswer answer = await OnRouteReviewRequested(message, _("RouteReview_Title"));

            if (answer == RouteReviewAnswer.CorrectPlan)
            {
                OnLog?.Invoke(_("Log_RouteCorrectionChosen", shown.Describe()), Theme.Warning);
                return false;
            }

            if (answer == RouteReviewAnswer.Dismissed)
            {
                // Lo vio y lo cerró: sigue, y **no** se apunta acuse. Que quede en el registro es
                // justo la diferencia entre «cerró el aviso» y «no se pudo preguntar».
                OnLog?.Invoke(_("Log_RouteReviewDismissed", shown.Describe()), Theme.Warning);
                return true;
            }

            if (answer == RouteReviewAnswer.Unavailable)
            {
                OnLog?.Invoke(_("Log_RouteReviewUnavailable", shown.Describe()), Theme.Warning);
                return true;
            }

            _flightManager.AcknowledgeRouteWarning(shown);
            OnLog?.Invoke(_("Log_RouteAcknowledged", shown.Describe()), Theme.Warning);

            // El aviso local que el servidor no vio también se anota: si el cliente lo enseñó, el
            // piloto lo vio, y el acuse cubre los dos.
            if (server != null && local.Count > 0)
                OnLog?.Invoke(_("Log_RouteCheckLocalHit", local.Count, local[0].Describe()), Theme.SecondaryText);

            return true;
        }

        /// <summary>
        /// El texto del aviso: área, límites, tramo y **de dónde sale**. Es lo que el piloto necesita
        /// para corregir el plan en SimBrief, así que no se resume: se dan los tres datos tal como
        /// vienen.
        /// </summary>
        private string BuildRouteReviewMessage(RouteWarning shown, IList<RouteWarning> local)
        {
            var text = new System.Text.StringBuilder();
            text.AppendLine(_("RouteReview_Header"));
            text.AppendLine();
            text.AppendLine(_("RouteReview_Area")   + ": " + NonEmpty(shown.Area));
            text.AppendLine(_("RouteReview_Limits") + ": " + NonEmpty(shown.Limits));
            text.AppendLine(_("RouteReview_Leg")    + ": " + NonEmpty(shown.Leg));
            text.AppendLine(_("RouteReview_Source") + ": " +
                (shown.FromServer ? _("RouteReview_ServerSource") : _("RouteReview_LocalSource")));

            // Los demás cruces que solo ve el cliente, en una línea: si hay más de uno, el piloto
            // tiene que saber que la ruta no tiene un problema suelto.
            var extras = new List<string>();
            if (local != null)
                foreach (var w in local)
                {
                    if (ReferenceEquals(w, shown)) continue;
                    extras.Add(w.Describe());
                    if (extras.Count == 3) break;
                }
            if (extras.Count > 0)
                text.AppendLine(_("RouteReview_AlsoLocal") + ": " + string.Join(" · ", extras));

            text.AppendLine();
            text.AppendLine(_("RouteReview_Advice"));
            text.AppendLine(_("RouteReview_Advisory"));
            text.AppendLine();
            text.Append(_("RouteReview_Choice"));
            return text.ToString();
        }

        private static string NonEmpty(string value)
            => string.IsNullOrWhiteSpace(value) ? "?" : value.Trim();

        private async Task<bool> ValidateAircraftTypeAsync(SimbriefPlan plan)
        {
            string simType  = _fsuipc.AircraftIcao  ?? "";
            string simModel = _fsuipc.AircraftModel ?? "";
            string simTitle = _fsuipc.AircraftTitle ?? "";
            string planType = plan.AircraftIcao     ?? "";
            AircraftTypeSource typeSource = _fsuipc.AircraftIcaoSource;
            if (!AircraftTypeMatch.IsKnown(simType) || !AircraftTypeMatch.IsKnown(planType))
                return true;
            if (string.Equals(simType, planType, StringComparison.OrdinalIgnoreCase))
                return true;

            // El modelo ATC es de familia («B777» en un PMDG 777-200LR) y SimBrief da el tipo ICAO
            // de variante («B77L»): con igualdad exacta el avión correcto salía como discrepancia.
            // El modelo/título completo del simulador («✈️ Aeronave: 777-200LR») sí trae la
            // variante, así que cuando se puede resolver se compara exacto —un plan de 777-300ER
            // en un 777-200LR es otra versión del mismo avión y SÍ se avisa— y solo se cae a la
            // familia cuando el dato no permite más precisión.
            //
            // **De dónde sale el designador decide cuánto se puede apretar** (ver
            // `AircraftTypeSource`): en X-Plane el tipo se lee del `.acf` del avión y manda sobre el
            // título, que allí es el nombre de la carpeta; y si no se pudo leer, es una suposición y
            // la comparación se queda en la familia. Así un ToLiss A320neo (`.acf` = A20N) deja de
            // avisar contra su propio OFP sin dejar de avisar contra el de un CEO.
            string simVariant = AircraftTypeMatch.DesignatorFor(typeSource, simModel, simTitle, simType);
            if (AircraftTypeMatch.IsSameAircraft(simType, simModel, simTitle, planType, typeSource))
            {
                // Aceptado por familia porque falta la variante en algún lado: que quede en el log.
                if (simVariant.Length == 0)
                    OnLog?.Invoke(_("Log_AircraftVariant", simType, planType), Theme.SecondaryText);
                return true;
            }

            string simShown = simVariant.Length > 0 ? simVariant + " (" + simType + ")" : simType;
            bool sameFamily = AircraftTypeMatch.IsSameFamily(simType, planType);
            string detail = sameFamily
                ? "The OFP was generated for a different version of the same aircraft family. Fuel and performance data may not be accurate."
                : "The OFP was generated for a different aircraft type. Fuel and performance data may not be accurate.";
            string warnMsg = $"⚠️ AIRCRAFT MISMATCH\n\nSimulator: {simShown}\nOFP (SimBrief): {planType}\n\n{detail}\n\nDo you want to start the flight anyway?";
            OnLog?.Invoke($"⚠️ Aircraft mismatch — Sim: {simShown} / OFP: {planType}", Theme.Warning);
            if (OnShowConfirmation != null && await OnShowConfirmation(warnMsg, "AIRCRAFT MISMATCH", EcamDialogButtons.YesNo) != DialogResult.Yes)
                return false;
            return true;
        }

        private async Task<double?> ValidateAndLogFuelAsync(SimbriefPlan plan)
        {
            double actualFuelLbs = _fsuipc.CurrentFuelLbs;
            double actualFuelKg  = actualFuelLbs * 0.453592;
            double plannedFuel   = plan.BlockFuel;
            double plannedFuelKg = plan.Units?.ToUpper() == "LBS" ? plannedFuel * 0.453592 : plannedFuel;
            double diffKg        = actualFuelKg - plannedFuelKg;
            double diffPlanUnits = plan.Units?.ToUpper() == "LBS" ? diffKg / 0.453592 : diffKg;
            if (!IsFuelWithinTolerance(plannedFuelKg, actualFuelKg))
            {
                double toleranceKg = Math.Max(50.0, plannedFuelKg * 0.05);
                string msg = $"❌ FUEL VALIDATION FAILED\n\nPlanned: {plannedFuelKg:F0} kg\nSimulator: {actualFuelKg:F0} kg\nDifference: {Math.Abs(diffKg):F0} kg\nTolerance: {toleranceKg:F0} kg";
                OnLog?.Invoke(msg, Theme.Danger);
                if (OnShowConfirmation != null) await OnShowConfirmation(msg, "FUEL ERROR", EcamDialogButtons.OK);
                return null;
            }
            string sym = diffPlanUnits > 0 ? "+" : "";
            OnLog?.Invoke(_("Log_FuelDiff", sym, $"{Math.Abs(diffPlanUnits):F0}", plan.Units ?? "kg"), Theme.MainText);
            OnLog?.Invoke(_("Log_FuelValidOk", $"{Math.Max(50.0, plannedFuelKg * 0.05):F0}"), Theme.Success);
            OnLog?.Invoke(_("Log_FuelPlanned", $"{plannedFuel:F0}", plan.Units, $"{plannedFuelKg:F0}"), Theme.MainText);
            OnLog?.Invoke(_("Log_FuelSim", $"{actualFuelLbs:F0}", $"{actualFuelKg:F0}"), Theme.MainText);
            return actualFuelKg;
        }

        private async Task CheckIvaoStatusAsync()
        {
            var pilot = _flightManager.ActivePilot;
            if (pilot?.IvaoId <= 0) return;
            bool? online = await _ivaoService.IsOnlineAsync(pilot.IvaoId);
            if (online == false) OnLog?.Invoke(_("Log_IvaoOffline", pilot.IvaoId), Theme.Warning);
            else if (online == true) OnLog?.Invoke(_("Log_IvaoOnline", pilot.IvaoId), Theme.Success);
        }

        private void OnFlightStartedAsync(SimbriefPlan plan)
        {
            // La aeronave **con la misma función que el bloque del gráfico**: se resuelve la variante
            // del modelo/título (`B77L` en un PMDG 777-200LR, `B38M` en un 737 MAX 8) y el addon entre
            // corchetes. Antes el log publicaba el crudo del modelo ATC —`B777`— mientras el bloque
            // enseñaba `B77L`: dos formatos de la misma identidad que ahora no pueden divergir.
            //
            // El **origen del designador** viaja con la identidad: en X-Plane el tipo sale del `.acf`
            // del avión cargado y manda sobre el título, que allí es el nombre de la carpeta
            // (`ToLissA320_V1p2p1` → `A20N`). Sin eso la línea decía `A320` con un A320neo.
            string acLine = AircraftIdentity.LogLine(_fsuipc.AircraftModel, _fsuipc.AircraftTitle,
                                                     _fsuipc.AircraftIcao, _fsuipc.AircraftIcaoSource);
            OnLog?.Invoke(_("Log_SimRunning", _fsuipc.SimulatorName), Theme.MainText);
            OnLog?.Invoke(acLine, Theme.MainText);

            string pirepId = _flightManager.ActivePirepId;
            if (!string.IsNullOrEmpty(pirepId))
            {
                double sLat = _flightManager.CurrentLat, sLon = _flightManager.CurrentLon;
                int    sHdg = (int)_fsuipc.CurrentHeading;
                AcarsPosition Pos(string log) => new AcarsPosition { lat = sLat, lon = sLon, heading = sHdg, log = log, type = 2, status = "SCH", source = "vmsOpenAcars" };
                var logs = new[] {
                    $"{AppInfo.Name} v{AppInfo.Version}",
                    SystemInfoHelper.CpuSummary, SystemInfoHelper.GpuSummary, SystemInfoHelper.OsSummary,
                    NavDataClient.IsReachable && !string.IsNullOrEmpty(NavDataClient.AiracCycle) ? $"NavData API: AIRAC {NavDataClient.AiracCycle}" : null
                }.Where(s => !string.IsNullOrEmpty(s)).Select(Pos).ToArray();
                Task.Run(async () => await _apiService.SendPositionUpdate(pirepId, new AcarsPositionUpdate { positions = logs }));
            }

            LogNavDataPrefetch(plan.Origin,      isOrigin: true);
            LogNavDataPrefetch(plan.Destination, isOrigin: false);
            OnButtonStateChanged?.Invoke("ABORT", Color.Red, true);
            _reporter.LogPlanSummary(plan);
            OnLog?.Invoke(_("FlightStarted"), Theme.Success);
            OnFlightStarted?.Invoke();
            OnOsdMessage?.Invoke("FDA-ACARS ACTIVE", OsdSeverity.Success);

            _tc?.Reset();
            _reporter?.Reset();
            _procTracker.ResetProgress();

            // Después de `_tc.Reset()` a propósito: el reset vacía también el contexto de los
            // anuncios, así que fijarlo antes lo habría borrado y la bienvenida se locutaría sin
            // aerolínea ni destino.
            RefreshCabinContext(plan);

            Task.Run(async () => await _cabinAnnouncements.PrefetchAsync(
                plan.Origin, plan.Destination,
                _flightManager.ActivePilot?.AirlineCountry ?? "",
                _flightManager.ActivePilot?.AircraftSeats  ?? 0));
            TriggerAirspaceLoadAsync(plan.Origin, plan.Destination);
        }

        private bool IsFuelWithinTolerance(double plannedKg, double actualKg)
            => actualKg > 0 && plannedKg > 0 && Math.Abs(actualKg - plannedKg) <= Math.Max(50.0, plannedKg * 0.05);
        public async Task CancelFlight()
        {
            if (await _flightManager.CancelFlight())
            {
                OnButtonStateChanged?.Invoke("START", Color.FromArgb(200, 100, 0), false);
                _tc?.Reset();
                _reporter?.Reset();
                _procTracker.ResetProgress();
                OnLog?.Invoke("✖️ Vuelo cancelado", Theme.Warning);
                OnFlightEnded?.Invoke();  // <-- añadir
            }
        }

        public async Task AbortFlight()
        {
            if (OnShowConfirmation != null)
            {
                var result = await OnShowConfirmation("ABORT FLIGHT?\n\nThis will cancel the current flight.", "CONFIRM ABORT", EcamDialogButtons.YesNo);
                if (result != DialogResult.Yes) return;
            }

            if (await _flightManager.AbortFlight())
            {
                OnButtonStateChanged?.Invoke("START", Color.FromArgb(200, 100, 0), false);
                _tc?.Reset();
                _reporter?.Reset();
                _procTracker.ResetProgress();
                OnLog?.Invoke("✖️ Flight aborted", Theme.Warning);
                OnFlightEnded?.Invoke();
            }
        }

        public Task SendPirep() => _reporter.SendPirep();

        /// <summary>
        /// ¿Se le puede ofrecer al piloto **cerrar el vuelo a mano**? Vuelo abierto y fase todavía sin
        /// llegar a `OnBlock`: en ese estado `SEND PIREP` no existe y cancelar —que borra el PIREP— es
        /// la única salida de la interfaz. Ver `FlightManager.CanForceOnBlock`.
        /// </summary>
        public bool CanCloseFlightManually => _flightManager?.CanForceOnBlock ?? false;

        /// <summary>
        /// **Cierre manual del vuelo**: hace el mismo cierre que la detección automática y deja la fase
        /// en `OnBlock`, que es lo que habilita `SEND PIREP`. Es la salida del PIREP real
        /// `RBmrBApLOjWlYmO2`, donde un falso touch-and-go dejó la máquina en `Climb` para siempre y al
        /// piloto sin más opción que cancelar (que borra el PIREP).
        /// </summary>
        /// <returns><c>true</c> si llegó a cerrar el vuelo.</returns>
        public bool CloseFlightManually() => _flightManager?.ForceOnBlock() ?? false;

        public Task<bool> CheckAndCleanActivePireps() => _reporter.CheckAndCleanActivePireps();

        public async Task<bool> Login()
        {
            try
            {
                OnLog?.Invoke(L._("LoggingIn"), Theme.MainText);
                var result = await _apiService.GetPilotData();

                if (result.Data != null)
                {
                    Pilot pilot = result.Data;
                    _flightManager.SetActivePilot(pilot);

                    // El prefetch arranca siempre (la ficha sirve para el mapa, elevación y el resto
                    // de consumidores) y no se espera si el simulador no está conectado. Con el
                    // simulador conectado se espera de forma ACOTADA antes de la primera validación:
                    // así la primera línea del registro ya usa NavData si la red está sana y no sale
                    // el falso `YOU SHOULD BE AT SVTM (5.4 NM)` del caso SVTM (phpVMS daba
                    // -61.43333; NavData -61.528889, 0.42 NM frente a 5.35 NM). Si agota la espera,
                    // phpVMS respalda y la telemetría posterior revalida en cuanto llegue la ficha.
                    NavDataClient.PrefetchAirport(pilot.CurrentAirport);

                    OnLog?.Invoke(string.Format(L._("LoginSuccess"), pilot.Name, pilot.Rank), Theme.Success);
                    OnLog?.Invoke(_("Log_AirportAssigned", pilot.CurrentAirport), Theme.MainText);
                    OnAirportChanged?.Invoke(pilot.CurrentAirport);
                    OnAcarsStatusChanged?.Invoke(true);

                    if (_fsuipc.IsConnected)
                    {
                        try
                        {
                            var navTask = Task.Run(() => NavDataClient.GetAirportInfo(pilot.CurrentAirport));
                            await Task.WhenAny(navTask, Task.Delay(2000));
                        }
                        catch
                        {
                            // NavData caído o sin clave: nunca puede tumbar ni colgar el login;
                            // phpVMS sigue siendo la referencia de respaldo.
                        }

                        _flightManager.UpdatePositionValidation(
                            _fsuipc.CurrentLatitude, _fsuipc.CurrentLongitude);
                        OnLog?.Invoke(_("Log_AltitudeFt", $"{_fsuipc.CurrentAltitudeFeet:F0}"), Theme.MainText);
                        OnValidationStatusChanged?.Invoke(_flightManager.PositionValidationStatus);
                    }
                    await _reporter.CheckAndResumeFlight(pilot);
                    return true;
                }

                OnLog?.Invoke(_("Log_LoginError", result.Error), Theme.Danger);
                OnAcarsStatusChanged?.Invoke(false);
                return false;
            }
            catch (Exception ex)
            {
                OnLog?.Invoke(_("Log_LoginException", ex.Message), Theme.Danger);
                OnAcarsStatusChanged?.Invoke(false);
                return false;
            }
        }

        public void OpenFlightPlanner()
        {
            if (_flightManager?.ActivePilot == null)
                OnLog?.Invoke("⚠️ Debes iniciar sesión primero", Theme.Warning);
            else
                OnOpenFlightPlanner?.Invoke();
        }

        public void ShowOFP()
        {
            // Mantenido como fallback; el flujo principal pasa por DownloadOFPPdfAsync
            var plan = _flightManager?.ActivePlan;
            if (plan == null)
                OnShowMessage?.Invoke("No hay OFP cargado. Usa DISPATCH para generar uno en SimBrief.", "Info");
            else
                OnShowMessage?.Invoke($"OFP: {plan.Route}\nCombustible: {plan.BlockFuel} {plan.Units}", "Operational Flight Plan");
        }

        public bool HasOFPPdf() => !string.IsNullOrEmpty(_flightManager?.ActivePlan?.PdfUrl);

        public string GetOFPTitle()
        {
            var plan = _flightManager?.ActivePlan;
            return plan != null ? $"{plan.Origin} → {plan.Destination}" : "OFP";
        }

        public string GetCachedOFPPath()
        {
            string path = _flightManager?.ActivePlan?.LocalPdfPath;
            return (!string.IsNullOrEmpty(path) && System.IO.File.Exists(path)) ? path : null;
        }

        public async System.Threading.Tasks.Task<string> DownloadOFPPdfAsync()
        {
            var plan = _flightManager?.ActivePlan;
            string url = plan?.PdfUrl;
            if (string.IsNullOrEmpty(url)) return null;

            // Usar caché si el archivo todavía existe
            if (!string.IsNullOrEmpty(plan.LocalPdfPath) && System.IO.File.Exists(plan.LocalPdfPath))
                return plan.LocalPdfPath;

            string tempPath = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"vmsOFP_{Guid.NewGuid():N}.pdf");

            // El OFP lo sirve SimBrief, no phpVMS: usar el cliente de terceros para
            // no filtrar la API key del piloto al descargar el PDF.
            var response = await Services.Http.HttpClientProvider.Simbrief.GetAsync(url);
            response.EnsureSuccessStatusCode();

            using (var fs = new System.IO.FileStream(tempPath, System.IO.FileMode.Create, System.IO.FileAccess.Write))
                await response.Content.CopyToAsync(fs);

            plan.LocalPdfPath = tempPath;
            return tempPath;
        }

        public Task<string> TestCabinAnnouncementAsync(string phase)
            => _cabinAnnouncements.TestAnnouncementAsync(phase);

        public void SetCabinVolume(int volume)
            => _cabinAnnouncements.SetVolume(volume);

        public void LoadFlightFromBid(Flight flight)
        {
            if (flight == null) return;
            _flightManager.SetActivePlan(new SimbriefPlan
            {
                FlightNumber   = flight.FlightNumber, Airline        = flight.Airline,
                Origin         = flight.Departure,    Destination    = flight.Arrival,
                Route          = flight.Route,        Alternate      = "",
                CruiseAltitude = flight.Level,        Distance       = flight.Distance,
                EstTimeEnroute = flight.FlightTime * 60,
                AircraftIcao   = flight.AircraftType, Aircraft       = flight.AircraftType,
                BlockFuel      = 0, ZeroFuelWeight = 0, PayLoad      = 0
            });
            UpdateFlightInfo();
            OnLog?.Invoke(_("Log_FlightFromBid"), Theme.MainText);
        }

        public async Task<List<Flight>> LoadPilotBids()
        {
            try
            {
                if (_flightManager.ActivePilot == null)
                {
                    OnLog?.Invoke(_("Log_NoPilot"), Theme.Warning);
                    return new List<Flight>();
                }
                return await _apiService.GetPilotBids() ?? new List<Flight>();
            }
            catch (Exception ex)
            {
                OnLog?.Invoke(_("Log_BidsLoadError", ex.Message), Theme.Danger);
                return new List<Flight>();
            }
        }

    }
}
