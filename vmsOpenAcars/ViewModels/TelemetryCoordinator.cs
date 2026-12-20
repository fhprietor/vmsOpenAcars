using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using vmsOpenAcars.Core.Flight;
using vmsOpenAcars.Db;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models;
using vmsOpenAcars.Services;
using vmsOpenAcars.Services.Interfaces;
using vmsOpenAcars.UI;
using vmsOpenAcars.UI.Forms;
using static vmsOpenAcars.Helpers.L;

namespace vmsOpenAcars.ViewModels
{
    internal sealed class TelemetryCoordinator
    {
        // ── Dependencies ──────────────────────────────────────────────────────────
        private readonly FlightManager            _flightManager;
        private readonly FsuipcService            _fsuipc;
        private readonly INavDataService          _navDataService;
        private readonly AirspaceMonitorService   _airspaceMonitor;
        private readonly CabinAnnouncementService _cabinAnnouncements;
        private readonly ILandingLogService       _landingLogService;
        private readonly TelemetryCallbacks        _cb;

        // ── Taxi position tracking ────────────────────────────────────────────────
        private bool     _wasOnRunwayForEntry;
        private bool     _wasOnRunwayForExit;
        /// <summary>Un aviso de backtrack por entrada en pista (ver `Helpers/BacktrackCallout`).</summary>
        private readonly BacktrackCallout _backtrack = new BacktrackCallout();
        private int      _pendingRunwayOnCount;
        private int      _pendingRunwayOffCount;
        private DateTime _lastRunwayVacatedTime = DateTime.MinValue;
        private string   _lastLoggedTaxiway;
        private string   _lastHoldingShortRwy;
        private string   _lastTaxiPositionMsg;
        private string   _pendingTaxiway;
        private int      _pendingTaxiwayCount;
        private const double TaxiwayChangeHeadingThreshold = 25.0;

        // ── RAAS: guía de rodaje giro a giro (v0.9.14) ────────────────────────────
        // La guía se activa desde el popup que sale al encender la luz de taxi o al detectarse
        // el TaxiOut; a partir de ahí los avisos se evalúan sobre la **telemetría cruda** (1 Hz),
        // no sobre el envío de posiciones a phpVMS: ese va cada 30 s en rodaje, y a 15 kt son
        // 230 m entre muestra y muestra — demasiado para avisar de un hold-short a 150 m.
        private readonly RaasAdvisor   _raas = new RaasAdvisor();
        private TaxiRoutePlan          _raasPlan;
        private string                 _raasAirport;
        private string                 _raasRunway;
        // Última calle del plan por la que el avión ha estado: es la referencia para decir a qué
        // calle volver cuando se sale de la ruta (en VHR4908, `K P A A3`: salió por `N` y el
        // aviso tiene que nombrar `A`, no `K`; ver `RaasAdvisor.ResolveGuidance`).
        private int                    _raasLastRouteIndex = -1;
        private bool                   _raasGuidanceActive;
        private bool                   _raasPromptShown;
        // Segundo aviso del vuelo, ya en el punto de inicio del rodaje (fin del pushback o TaxiOut
        // de un puesto remoto), y lo que el grafo propuso la primera vez para poder comparar.
        private bool                   _raasRepromptShown;
        private string                 _raasSuggestedText;
        // La observación de la ruta PROPUESTA (`planned`) se manda **una sola vez por vuelo**: el
        // límite acordado con NavData es «un POST por rodaje de salida» y el segundo popup solo
        // recalcula desde el punto de inicio, así que un segundo envío contaría dos veces la misma
        // maniobra. El flag también es lo que garantiza que un fallo de red se registre **una vez**
        // y no en cada reintento.
        private bool                   _plannedRouteSent;
        // Umbral de la pista elegida, resuelto una vez al empezar la guía: el motor de avisos
        // necesita saber si el avión se ACERCA a ella, y eso se pregunta 1 vez por segundo.
        private double                 _raasThresholdLat = double.NaN;
        private double                 _raasThresholdLon = double.NaN;
        private DateTime               _lastRaasEval = DateTime.MinValue;
        private static readonly TimeSpan RaasInterval = TimeSpan.FromSeconds(1);

        /// <summary>Pide al UI que muestre el popup de rodaje (una vez por vuelo).</summary>
        internal event Action<TaxiRoutePrompt> OnTaxiRoutePromptRequested;

        // ── Approach track capture ────────────────────────────────────────────────
        private RunwayTouchdownResult _approachThreshold;
        private string                _approachDestination;
        private DateTime              _lastApproachCapture = DateTime.MinValue;
        private DateTime              _lastApproachAirportQuery = DateTime.MinValue;
        private bool                  _reconfirmingApproachAirport;

        // Diversion gating (v0.9.9). NavData matches an airport on heading + cross-track
        // against an infinite centerline, so an arrival that merely overflies an aligned
        // airfield keeps matching it. Committing a diversion needs three filters: the
        // lateral tolerance below, "established on a final" (SelectApproachThreshold, which
        // also requires being before the threshold), and this many consecutive polls
        // agreeing — roughly DiversionConfirmPolls × the 5 s reconfirmation throttle.
        private const double MaxCrossTrackNm      = 3.0;
        private const int    DiversionConfirmPolls = 2;
        private string _pendingDiversionIcao;
        private int    _pendingDiversionIcaoCount;

        // Last alternate airport the endpoint proposed that passed the lateral filter, even
        // if it never qualified as a final. Used as a touchdown-runway candidate so a real
        // diversion is still caught when the approach itself was not a straight-in final.
        private string _lastAlternateCandidateIcao;

        // Deduplication key of the last discarded match ("SKTL|ct", "SKTL|final"), so the
        // per-poll diagnostics don't repeat one identical line down the whole descent.
        private string _lastRejectedMatchKey;

        // Approach track points, captured during Descent/Approach for the landing log.
        // Guarded by _approachBufferLock because it is genuinely touched from two threads:
        // points are appended on the FSUIPC polling thread (ProcessRawData) while
        // ReconfirmApproachRunway clears it from a Task.Run (runway change / diversion).
        // A bare List<T> mutated from both was the kind of corruption that shows up as
        // dropped points or an IndexOutOfRange deep inside List.Add.
        private readonly List<ApproachTrackPoint> _approachBuffer = new List<ApproachTrackPoint>();
        private readonly object _approachBufferLock = new object();

        // ── Traza fina del flare (v0.9.32) ────────────────────────────────────────
        // La regla de cuándo se arma y se desarma vive en `Helpers/FlareCapturePolicy` (pura, con
        // test); aquí solo está el cableado. El porqué de la frecuencia está en `FlareInterval`:
        // **10 Hz sobre la telemetría cruda**, que corre a `polling_interval_ms` = 50 ms (20 Hz).
        // No se sube el ritmo global del vuelo: se muestrea solo entre el armado y ~2 s después del
        // toque, y el tope de muestras lo decide la política (400).
        private readonly FlareCapturePolicy  _flare          = new FlareCapturePolicy();
        private readonly FlareSampleBuffer   _flareBuffer    = new FlareSampleBuffer(FlareCapturePolicy.MaxSamples);
        private DateTime _lastFlareSample = DateTime.MinValue;
        private DateTime? _flareTouchdownUtc;

        // Congelado del umbral que armó la captura: al salir de Approach el `_approachThreshold`
        // se suelta (L461), pero la traza sigue viva 2 s tras el toque y necesita la distancia
        // contra el MISMO umbral. `double.NaN` = sin congelar (aún no armado, o respaldo por AGL).
        private double _flareThresholdLat     = double.NaN;
        private double _flareThresholdLon     = double.NaN;
        private double _flareThresholdHeading = double.NaN;
        // Offset del umbral desplazado, congelado junto al umbral: la distancia de la traza se
        // mide desde el umbral **legal** (restando este offset), igual que `touchdown_dist_ft`.
        private double _flareThresholdOffsetFt;

        // ── El cero del radioaltímetro (18/11/2026) ──────────────────────────────
        // `radio_alt_ft` es la altura de **ruedas**, no la indicación cruda: el mismo A320 da
        // 0,1–0,7 ft en el ToLiss y 12,15 en el Fenix, así que el cero del addon viaja con el vuelo.
        // Se mide como la mediana de las muestras **en tierra al principio** (antes del primer
        // despegue), que es cuando el avión está sobre la superficie y el tren comprimido. Si el
        // vuelo empieza en el aire (retomado) la lista queda vacía y el cero es `null`: no se
        // inventa un cero por tipo.
        private readonly List<double> _groundRadarSamples = new List<double>();
        private readonly object _radioZeroLock = new object();
        private double? _radioAltZeroFt;
        private bool _radioAltZeroLocked;

        /// <summary>
        /// El cero del radar de este vuelo, en pies, o `null` si no se pudo medir. Lo consume
        /// `AcarsReporter` al persistir el vuelo (`radio_alt_zero_ft` en `metrics`) y la conversión
        /// de cada muestra a altura de ruedas.
        /// </summary>
        internal double? RadioAltZeroFt
        {
            get { lock (_radioZeroLock) return _radioAltZeroFt; }
        }

        /// <summary>
        /// Cadencia de la traza del flare: **100 ms (10 Hz)**.
        ///
        /// Medido antes de elegirla: el bucle de telemetría ya corre a **20 Hz** (`polling_interval_ms`
        /// = 50 ms en `App.config`) y el coste de leer cualquier offset es **cero adicional**, porque
        /// `FSUIPCConnection.Process()` ya trae **todos** los offsets registrados en una sola llamada
        /// por ciclo y este código solo lee las propiedades en memoria que deja `ReadAllOffsets()`.
        /// A 10 Hz, los ~6 s de captura entre 1 500 ft del umbral y el toque son **~60 muestras**
        /// (con el margen posterior, ~80); a 2 s, que es el muestreo de `approach_track`, serían
        /// 3–4. Duplicar la frecuencia no compra nada en un tramo de 6 s, y no tocar el ciclo
        /// existente garantiza que el hilo de telemetría no cambia de carga.
        /// </summary>
        private static readonly TimeSpan FlareInterval = TimeSpan.FromMilliseconds(100);

        /// <summary>Number of captured approach points. Safe to read from any thread.</summary>
        internal int ApproachBufferCount
        {
            get { lock (_approachBufferLock) return _approachBuffer.Count; }
        }

        /// <summary>Copy of the captured track, for consumers that need to iterate it.</summary>
        internal List<ApproachTrackPoint> SnapshotApproachBuffer()
        {
            lock (_approachBufferLock) return new List<ApproachTrackPoint>(_approachBuffer);
        }

        internal void ClearApproachBuffer()
        {
            lock (_approachBufferLock) _approachBuffer.Clear();
        }

        private void AddApproachPoint(ApproachTrackPoint point)
        {
            lock (_approachBufferLock)
            {
                point.SeqNo = _approachBuffer.Count;
                _approachBuffer.Add(point);
            }
        }

        // ── Traza del flare: consumidores ─────────────────────────────────────────

        /// <summary>Muestras del flare capturadas. Seguro de leer desde cualquier hilo.</summary>
        internal int FlareBufferCount => _flareBuffer.Count;

        /// <summary>Copia de la traza del flare, para persistirla sin el cerrojo tomado.</summary>
        internal List<FlareTrackPoint> SnapshotFlareBuffer() => _flareBuffer.Snapshot();

        /// <summary>¿La captura del flare llegó a armarse en este aterrizaje?</summary>
        internal bool FlareCaptureStarted => _flare.EverStarted;

        /// <summary>
        /// **Por qué se cerró la captura** (`stopped:…`), o `null` si no llegó a cerrarse. Se lee al
        /// copiar el registro —antes del reset del vuelo, como el resto de la traza— y va al payload
        /// como `trace_stop_reason`. Ver `FlareCapturePolicy.StopReason`.
        /// </summary>
        internal string FlareStopReason => _flare.StopReason;

        internal void ClearFlareBuffer()
        {
            _flareBuffer.Clear();
            _flare.Reset();
            _flareTouchdownUtc = null;
            _lastFlareSample = DateTime.MinValue;
            _flareThresholdLat = double.NaN;
            _flareThresholdLon = double.NaN;
            _flareThresholdHeading = double.NaN;
            _flareThresholdOffsetFt = 0.0;
        }

        /// <summary>
        /// **La captura de alta frecuencia del flare**, colgada del ciclo de telemetría cruda.
        ///
        /// Tres cosas que no puede hacer: subir el ritmo global del vuelo (aquí no se toca el
        /// intervalo adaptativo de `FsuipcService`), bloquearse (todo es aritmética y una lista con
        /// cerrojo, sin red ni I/O) y crecer sin tope (lo decide la política: 400 muestras).
        ///
        /// Se ejecuta en las fases de aproximación **y** mientras la captura siga viva, porque el
        /// toque puede cambiar la fase antes de que se cumpla el margen posterior.
        /// </summary>
        private void CaptureFlareSample(RawTelemetryData e, double aglFt, double? traceAglFt,
                                        bool landingPhase)
        {
            DateTime now = DateTime.UtcNow;
            bool capturing = _flare.Capturing;
            if (!capturing && !landingPhase) return;

            // El armado se evalúa en cada ciclo (es una comparación de dos números, no hay motivo
            // para perder el primer tramo); la muestra se guarda a 10 Hz.
            if (capturing && (now - _lastFlareSample) < FlareInterval) return;

            double? distFt = FlareDistanceFt(e);

            var decision = _flare.Update(now, aglFt, distFt, e.IsOnGround, _flareTouchdownUtc, landingPhase);
            if (decision.Action == FlareCaptureAction.Start)
            {
                // Congela el umbral que armó la captura: es lo que impide que `dist_ft` caiga a 0
                // cuando, al tocar, la fase sale de Approach y `_approachThreshold` se suelta.
                FreezeFlareThreshold();
                _cb.Log?.Invoke(string.Format(_("Lnm_FlareCaptureStart"),
                    _approachThreshold != null ? _approachThreshold.RunwayName : "—",
                    distFt.HasValue ? (int)distFt.Value : -1), Theme.Success);
            }
            else if (decision.Action == FlareCaptureAction.Stop)
                _cb.Log?.Invoke(string.Format(_("Lnm_FlareCaptureStop"),
                    decision.SampleCount, decision.Reason), Theme.SecondaryText);

            if (!decision.KeepSampling) return;

            _lastFlareSample = now;
            // `radio_alt_ft` es altura de **ruedas**: la indicación cruda menos el cero del addon
            // medido al principio del vuelo. Sin cero (vuelo retomado en el aire) va `null`, no la
            // indicación cruda disfrazada: un «10 ft» del ToLiss y uno del Fenix no son lo mismo.
            double? raZero = RadioAltZeroFt;
            double? radioAlt = RadioAltPolicy.WheelHeight(
                e.RadarAltitudeFeet > 0.0 ? e.RadarAltitudeFeet : (double?)null, raZero);

            _flareBuffer.Append(new FlareTrackPoint
            {
                TimestampUtc = now,
                DistFt       = distFt ?? 0.0,
                // El AGL de la traza: `null` sin datum, y **sin el 0 forzado del toque** (ese 0 es
                // un cierre, no una medida). El armado y el cierre de la captura usan el `aglFt`
                // interno, que sí es numérico.
                AglFt        = traceAglFt,
                // La altitud MSL, sin restar nada: es el datum que phpVMS necesita para calcular la
                // altura funcional contra la elevación de pista interpolada.
                AltMslFt     = e.AltitudeFeet,
                RadioAltFt   = radioAlt,
                // El radioaltímetro es el instrumento del flare, pero **0 no es un dato**: los
                // addons que no publican `0x31E4` dejan el offset a cero, y un cero guardado se
                // leería como «avión en el suelo» en mitad del descenso.
                RadarAltFt   = e.RadarAltitudeFeet > 0.0 ? e.RadarAltitudeFeet : (double?)null,
                IasKt        = e.IndicatedAirspeedKt,
                VsFpm        = e.VerticalSpeedFpm,
                PitchDeg     = e.PitchDeg,
                BankDeg      = e.BankDeg,
                GsKt         = e.GroundSpeedKt,
                Eng1Pct      = e.N1_1 > 0f ? (double?)e.N1_1 : null,
                Eng2Pct      = e.N1_2 > 0f ? (double?)e.N1_2 : null,
                // El N2 es el +0x08 del bloque FLOAT64 de cada motor (`0x2008`/`0x2108`, %), el mismo
                // campo que en un pistón es el RPM. Se guarda con el mismo criterio que el N1 —un 0 es
                // «no lo publica» o «motor parado», y no hay manera de distinguirlos, así que va
                // `null` en vez de un cero que se leería como parado—.
                // Hasta la 1.0.9 se leía `0x2220`/`0x2420`, que no son N2: el vuelo 19 del logbook
                // del piloto (MD-11F, `Lqp1y7MRjlnnEWZb`) guardó aquí 65.515 % – 13.025.521 %.
                Eng1N2Pct    = e.N2_1 > 0f ? (double?)e.N2_1 : null,
                Eng2N2Pct    = e.N2_2 > 0f ? (double?)e.N2_2 : null,
                FlapsPct     = e.FlapsPercent,
                // El detente real, junto al porcentaje: `FlapsIndex` ya viene en `null` cuando el
                // avión no publica `0x0BFC` (lo decide `FlapSetting.DetentOrNull` en FsuipcService),
                // así que aquí no se reinterpreta. Un 0 sería «flaps arriba», que es un dato.
                FlapsIndex   = e.FlapsIndex,
                SpoilersDeployed = e.SpoilersDeployed,
                OnGround     = e.IsOnGround,
            });
        }

        /// <summary>
        /// Distancia al umbral para la traza del flare, en pies y **negativa pasado el umbral**
        /// (el mismo convenio que `flare_track.dist_ft`). Mide desde el umbral **legal** de
        /// aterrizaje: suma `OffsetThresholdFt` al proyección sobre el extremo físico, para que el
        /// cero coincida con `touchdown_dist_ft` y la marca `TD`/las bandas de la TDZ no queden
        /// corridas en pistas con umbral desplazado. Mientras la captura no está armada usa el
        /// umbral **en vivo** (`_approachThreshold`), que es lo que decide el armado; una vez
        /// armada usa el umbral **congelado** por <see cref="FreezeFlareThreshold"/>, para que el
        /// tramo posterior al toque siga posicionado en la pista aunque la fase ya no sea Approach.
        /// </summary>
        private double? FlareDistanceFt(RawTelemetryData e)
        {
            double lat, lon, heading, offset;
            if (!double.IsNaN(_flareThresholdLat))
            {
                lat = _flareThresholdLat;
                lon = _flareThresholdLon;
                heading = _flareThresholdHeading;
                offset = _flareThresholdOffsetFt;
            }
            else if (_approachThreshold != null)
            {
                lat = _approachThreshold.ThresholdLat;
                lon = _approachThreshold.ThresholdLon;
                heading = _approachThreshold.ThresholdHeading;
                offset = _approachThreshold.OffsetThresholdFt ?? 0.0;
            }
            else
            {
                return null;
            }

            var (distNm, _) = NavDataService.ComputeApproachMetrics(lat, lon, heading, e.Latitude, e.Longitude);
            // `distNm` es negativo pasado el umbral FÍSICO. Se suma el offset del umbral desplazado
            // para medir desde el umbral **legal** (el mismo cero que `touchdown_dist_ft`): en una
            // pista con offset de 496 ft, tocar a 698 ft del extremo físico es 202 ft del legal.
            return distNm * TouchdownCloseupGeometry.FeetPerNm + offset;
        }

        /// <summary>
        /// Congela las coordenadas del umbral en el instante en que se arma la captura. Solo la
        /// primera vez (si ya está congelado no pisa el umbral original) y solo si había umbral
        /// resuelto: con el respaldo por AGL no hay distancia y no hay nada que congelar.
        /// </summary>
        private void FreezeFlareThreshold()
        {
            if (!double.IsNaN(_flareThresholdLat) || _approachThreshold == null) return;
            _flareThresholdLat = _approachThreshold.ThresholdLat;
            _flareThresholdLon = _approachThreshold.ThresholdLon;
            _flareThresholdHeading = _approachThreshold.ThresholdHeading;
            _flareThresholdOffsetFt = _approachThreshold.OffsetThresholdFt ?? 0.0;
        }

        // ── UI delta tracking ─────────────────────────────────────────────────────
        private int    _lastUiAltitude;
        private int    _mapUpdateCounter;
        private int    _lastUiSpeed;
        private string _lastUiPhase    = string.Empty;
        private string _lastUiPosition = string.Empty;

        // ── Cabin state ───────────────────────────────────────────────────────────
        private bool     _cabinCruiseSent;
        private bool     _cabinOnRunwaySent;
        private bool     _cabinAfterTakeoffSent;
        private bool     _cabinPushbackSent;
        private bool     _cabinSlidesDisarmSent;
        private bool     _cabinTaxiInSent;
        /// <summary>
        /// Disparador de puertas del PA de pushback: se arma al **ver** una salida abierta y no se
        /// desarma en el vuelo (`CabinPushbackPolicy.ArmOnOpenDoors`). Si el addon no publica
        /// `0x3367` nunca se arma y el aviso lo deciden las otras cuatro señales.
        /// </summary>
        private bool     _cabinDoorsSeenOpen;
        /// <summary>Vimos el freno de parqueo puesto: convierte su lectura en «se acaba de soltar».</summary>
        private bool     _cabinParkingBrakeWasSet;
        private DateTime _lastRunwayExitCheck = DateTime.MinValue;
        private DateTime _cabinCruiseCheckStart = DateTime.MinValue;

        /// <summary>Cuándo tiene sentido anunciar turbulencia (`Helpers/TurbulenceAdvisor`).</summary>
        private readonly TurbulenceAdvisor _turbulence = new TurbulenceAdvisor();
        internal double  LastGroundSpeedKt { get; private set; }

        // ── Airspace throttle ─────────────────────────────────────────────────────
        private DateTime _lastAirspaceCheckUtc = DateTime.MinValue;

        // ── Telemetry state ───────────────────────────────────────────────────────
        private AcarsPosition _lastSentPosition;
        internal AcarsPositionUpdate LastTelemetry      { get; set; }
        internal DateTime            LastPositionUpdate { get; set; } = DateTime.MinValue;

        /// <summary>
        /// Suelo del envío de posiciones: 5 s de siempre, **1 s con la guía de rodaje activa**. Sin
        /// bajarlo, este suelo se come el 1 Hz que sí permite el intervalo adaptativo de
        /// `FsuipcService`: la traza se quedaría en 5 s. Ver <see cref="UpdateIntervalPolicy"/>.
        /// </summary>
        internal TimeSpan PositionUpdateInterval =>
            TimeSpan.FromSeconds(UpdateIntervalPolicy.SendFloorSeconds(IsTaxiGuidanceActive, 5));

        // ── Aircraft info guard ───────────────────────────────────────────────────
        private bool _aircraftInfoShown;

        // ─────────────────────────────────────────────────────────────────────────

        internal TelemetryCoordinator(
            FlightManager             flightManager,
            FsuipcService             fsuipc,
            INavDataService           navDataService,
            AirspaceMonitorService    airspaceMonitor,
            CabinAnnouncementService  cabinAnnouncements,
            ILandingLogService        landingLogService,
            TelemetryCallbacks        callbacks)
        {
            _flightManager      = flightManager;
            _fsuipc             = fsuipc;
            _navDataService     = navDataService;
            _airspaceMonitor    = airspaceMonitor;
            _cabinAnnouncements = cabinAnnouncements;
            _landingLogService  = landingLogService;
            _cb                 = callbacks;
        }

        // ── Event wiring ──────────────────────────────────────────────────────────

        internal void WireEvents()
        {
            UnwireEvents();
            _fsuipc.TelemetryUpdated    += OnTelemetryUpdated;
            _fsuipc.Connected           += OnFsuipcConnected;
            _fsuipc.Disconnected        += OnFsuipcDisconnected;
            _fsuipc.ConnectionFailed    += OnFsuipcConnectionFailed;
            _fsuipc.TakeoffDetected     += OnTakeoffDetectedEvent;
            _fsuipc.TouchdownDetected   += OnTouchdownDetectedEvent;
            _fsuipc.GearChanged         += OnGearChanged;
            _fsuipc.FlapsChanged        += OnFlapsChanged;
            _fsuipc.SpoilersChanged     += OnSpoilersChanged;
            _fsuipc.ParkingBrakeChanged += OnParkingBrakeChanged;
            _fsuipc.EnginesChanged      += OnEnginesChanged;
            _fsuipc.RawDataUpdated      += OnRawDataUpdated;
            _fsuipc.OnAircraftInfoReady += OnAircraftInfoReady;
            _fsuipc.NavLightChanged     += OnNavLightChanged;
            _fsuipc.StrobeLightChanged  += OnStrobeLightChanged;
            _fsuipc.LandingLightChanged += OnLandingLightChanged;
            _fsuipc.BeaconChanged       += OnBeaconChanged;
            _fsuipc.TaxiLightChanged    += OnTaxiLightChanged;
        }

        internal void UnwireEvents()
        {
            _fsuipc.TelemetryUpdated    -= OnTelemetryUpdated;
            _fsuipc.Connected           -= OnFsuipcConnected;
            _fsuipc.Disconnected        -= OnFsuipcDisconnected;
            _fsuipc.ConnectionFailed    -= OnFsuipcConnectionFailed;
            _fsuipc.TakeoffDetected     -= OnTakeoffDetectedEvent;
            _fsuipc.TouchdownDetected   -= OnTouchdownDetectedEvent;
            _fsuipc.GearChanged         -= OnGearChanged;
            _fsuipc.FlapsChanged        -= OnFlapsChanged;
            _fsuipc.SpoilersChanged     -= OnSpoilersChanged;
            _fsuipc.ParkingBrakeChanged -= OnParkingBrakeChanged;
            _fsuipc.EnginesChanged      -= OnEnginesChanged;
            _fsuipc.RawDataUpdated      -= OnRawDataUpdated;
            _fsuipc.OnAircraftInfoReady -= OnAircraftInfoReady;
            _fsuipc.NavLightChanged     -= OnNavLightChanged;
            _fsuipc.StrobeLightChanged  -= OnStrobeLightChanged;
            _fsuipc.LandingLightChanged -= OnLandingLightChanged;
            _fsuipc.BeaconChanged       -= OnBeaconChanged;
            _fsuipc.TaxiLightChanged    -= OnTaxiLightChanged;
        }

        // ── Post-PIREP reset ──────────────────────────────────────────────────────

        internal void Reset()
        {
            LastTelemetry          = null;
            LastPositionUpdate     = DateTime.MinValue;
            _cabinAnnouncements.Reset();
            _airspaceMonitor.Reset();
            _cabinCruiseSent       = false;
            _cabinOnRunwaySent     = false;
            _cabinAfterTakeoffSent = false;
            _cabinPushbackSent      = false;
            _cabinSlidesDisarmSent  = false;
            _cabinTaxiInSent        = false;
            _cabinDoorsSeenOpen     = false;
            _cabinParkingBrakeWasSet = false;
            _lastRunwayExitCheck    = DateTime.MinValue;
            _cabinCruiseCheckStart = DateTime.MinValue;
            _turbulence.Reset();
            _backtrack.Reset();        // vuelo nuevo: la maniobra anterior no se arrastra

            // RAAS: vuelo nuevo → se vuelve a preguntar la pista y se suelta la guía anterior.
            _raasGuidanceActive = false;
            _raasPlan           = null;
            _raasAirport        = null;
            _raasRunway         = null;
            _raasPromptShown    = false;
            _raasRepromptShown  = false;
            _raasSuggestedText  = null;
            _raasLastRouteIndex = -1;
            _plannedRouteSent    = false;
            _raasThresholdLat   = double.NaN;
            _raasThresholdLon   = double.NaN;
            _raas.ResetRouteState();
            _lastRaasEval       = DateTime.MinValue;
            RaasVoice.Cancel();

            // La traza del flare se vacía con el vuelo: la captura del aterrizaje anterior no puede
            // colarse en el siguiente. El reset va DESPUÉS de que `AcarsReporter` haya persistido
            // (`SaveLandingRecord` corre en el camino de `SendPirep`), igual que el buffer de
            // aproximación.
            ClearFlareBuffer();

            // El cero del radar es de ESTE vuelo: el siguiente puede ser otro addon (0,2 ft en un
            // ToLiss, 12,15 en un Fenix) y heredarlo sería peor que no tenerlo.
            lock (_radioZeroLock)
            {
                _groundRadarSamples.Clear();
                _radioAltZeroFt      = null;
                _radioAltZeroLocked  = false;
            }
        }

        // ── Phase change ──────────────────────────────────────────────────────────

        internal void OnPhaseChanged(FlightPhase phase, FlightPhase prevPhase)
        {
            // RAAS: el TaxiOut es la otra señal de «voy a rodar» (hay quien no enciende la luz de
            // taxi, o la enciende antes de arrancar). El popup sale una sola vez por vuelo.
            if (phase == FlightPhase.TaxiOut && prevPhase != FlightPhase.TaxiOut)
                RequestTaxiRoutePrompt("taxi out");

            if (phase == FlightPhase.Boarding && _navDataService.IsAvailable)
            {
                double dLat  = _flightManager.CurrentLat;
                double dLon  = _flightManager.CurrentLon;
                string depAp = _flightManager.ActivePlan?.Origin ?? _flightManager.CurrentAirport;
                Task.Run(() => LookupDepartureParking(depAp, dLat, dLon));
            }

            if (phase == FlightPhase.TakeoffRoll)
            {
                _wasOnRunwayForEntry  = false;
                _wasOnRunwayForExit   = false;
                _pendingRunwayOnCount = 0;
                _lastLoggedTaxiway    = null;
                _lastHoldingShortRwy  = null;
                _lastTaxiPositionMsg  = null;
                _pendingTaxiway       = null;
                _pendingTaxiwayCount  = 0;
                if (_navDataService.IsAvailable)
                {
                    double lat = _flightManager.CurrentLat;
                    double lon = _flightManager.CurrentLon;
                    double hdg = _flightManager.CurrentHeading;
                    string dep = _flightManager.ActivePlan?.Origin ?? _flightManager.CurrentAirport;
                    Task.Run(() => LookupTakeoffRunwayData(dep, lat, lon, hdg));
                }
            }
            else if (phase == FlightPhase.TaxiIn && prevPhase == FlightPhase.AfterLanding)
            {
                _lastLoggedTaxiway    = null;
                _lastTaxiPositionMsg  = null;
                _pendingTaxiway       = null;
                _pendingTaxiwayCount  = 0;
                _pendingRunwayOnCount = 0;
            }
            else if (phase == FlightPhase.OnBlock && _navDataService.IsAvailable)
            {
                double aLat  = _flightManager.CurrentLat;
                double aLon  = _flightManager.CurrentLon;
                string arrAp = _approachDestination ?? _flightManager.ActivePlan?.Destination ?? _flightManager.CurrentAirport;
                Task.Run(() => LookupArrivalParking(arrAp, aLat, aLon));
            }

            // {Descent, Approach} treated as one logical "approaching" superstate now
            // that diversion detection runs in both — reset only when entering the pair
            // from outside it, not on every Descent→Approach transition, so a runway
            // already resolved during Descent survives that transition instead of being
            // wiped and reacquired.
            bool enteringApproachSuperstate =
                (phase == FlightPhase.Descent || phase == FlightPhase.Approach) &&
                prevPhase != FlightPhase.Descent && prevPhase != FlightPhase.Approach;
            bool leavingApproachSuperstate =
                (prevPhase == FlightPhase.Descent || prevPhase == FlightPhase.Approach) &&
                phase != FlightPhase.Descent && phase != FlightPhase.Approach;

            if (enteringApproachSuperstate && _navDataService.IsAvailable)
            {
                ClearApproachBuffer();
                _lastApproachCapture      = DateTime.MinValue;
                _lastApproachAirportQuery = DateTime.MinValue;
                _approachThreshold        = null;
                _approachDestination      = null;
                _lastAlternateCandidateIcao = null;
                _lastRejectedMatchKey     = null;
                ResetPendingDiversion();
            }
            else if (leavingApproachSuperstate)
            {
                _approachThreshold = null;
                _lastAlternateCandidateIcao = null;
                _lastRejectedMatchKey = null;
                ResetPendingDiversion();
            }

            switch (phase)
            {
                // ── Anuncios de cabina ────────────────────────────────────────────
                // La lista sigue el calendario de una tripulación real, no la de fases de la app:
                // puerta cerrada al empujar (aquí no había nada), rodaje de salida, «cabin crew
                // seats for landing» en aproximación y bienvenida a puesto al llegar. Los tres que
                // no tienen grabación en NavData se locutan con SAPI (`CabinVoice`).
                // El pushback NO va aquí: lo decide `CabinPushbackPolicy` con las cinco señales
                // (puertas, beacon con freno puesto, beacon, freno liberado y esta entrada en fase
                // como red) desde `TickCabinPushback`. Así el aviso puede sonar en `Boarding`, antes
                // de que la fase llegue —y de que el avión se mueva—.
                case FlightPhase.TaxiOut:
                    _cabinAnnouncements.QueueAnnouncement("taxi_out");
                    break;
                case FlightPhase.Descent:
                    _cabinAnnouncements.QueueAnnouncement("top_of_descent");
                    _airspaceMonitor.TriggerIvaoRefresh();
                    break;
                case FlightPhase.Approach:
                    _cabinAnnouncements.QueueAnnouncement("approach");
                    _airspaceMonitor.TriggerIvaoRefresh();
                    break;
                // La llegada (orden de cabina + bienvenida) NO va en la entrada de fase: `AfterLanding`
                // se declara en el tick del toque y `TaxiIn` a 40 kt, las dos con el avión aún en la
                // pista. Las dispara `TickCabinArrival` cuando NavData dice que ya no está sobre
                // ninguna (Helpers/CabinRunwayExitPolicy), y en ese orden: primero la tripulación.
                case FlightPhase.OnBlock:
                    _cabinAnnouncements.QueueAnnouncement("on_block");
                    break;
            }

        }

        /// <summary>
        /// La bienvenida a destino (`taxi_in`): cuando el avión **ya no está sobre la pista**.
        /// `AfterLanding` se declara en el tick del toque (145 kt en `r4JNk2b2bBMJd8lD`) y `TaxiIn` a
        /// 40 kt, así que ninguna de las dos sirve: el detector de pista de NavData es el que decide
        /// (`CabinRunwayExitPolicy`). El desarme de toboganes **ya no va aquí** (v0.9.66): lo dispara
        /// el freno de parqueo en `TaxiIn` (`CabinArrivalPolicy`), porque esta señal geométrica es
        /// sensible al rumbo y en el retroceso de pista de `3b0oBlXD5ZolKPM4` sonó con la pista por
        /// delante.
        /// Se consulta a 2 Hz porque `FindRunwayEntry` recorre pistas y calles del aeropuerto.
        /// </summary>
        private void TickCabinArrival(RawTelemetryData e)
        {
            if (_cabinTaxiInSent) return;

            FlightPhase phase = _flightManager?.CurrentPhase ?? FlightPhase.Idle;
            if (phase != FlightPhase.AfterLanding && phase != FlightPhase.TaxiIn) return;
            if (e.GroundSpeedKt > CabinRunwayExitPolicy.MaxRolloutKt) return;
            if ((DateTime.UtcNow - _lastRunwayExitCheck).TotalSeconds < 0.5) return;
            _lastRunwayExitCheck = DateTime.UtcNow;

            // `null` = no se pudo saber (sin NavData o sin aeropuerto de llegada): no bloquea.
            bool? onRunway = null;
            // El aeropuerto resuelto al tocar tierra manda: en un desvío el del plan ya no es el que
            // se está rodando (`_approachDestination` lo fija `LookupRunwayData`).
            string arrival = _approachDestination ?? _flightManager?.ActivePlan?.Destination;
            if (_navDataService != null && _navDataService.IsAvailable && !string.IsNullOrEmpty(arrival))
                onRunway = _navDataService.FindRunwayEntry(arrival, e.Latitude, e.Longitude,
                                                            e.HeadingDeg) != null;

            if (!CabinRunwayExitPolicy.IsClearOfRunway(phase, e.GroundSpeedKt, onRunway)) return;

            _cabinTaxiInSent = true;
            _cabinAnnouncements.QueueAnnouncement("taxi_in");
        }

        /// <summary>
        /// El PA de pushback, con la primera de sus cinco señales: puertas cerradas, beacon con el
        /// freno puesto, beacon, freno liberado y entrada en fase (`CabinPushbackPolicy`). Se evalúa
        /// en cada tick crudo **y no en el evento del freno o de la luz** porque así no se pierde la
        /// transición de las puertas ni hay que repetir la decisión en tres sitios.
        /// </summary>
        private void TickCabinPushback(RawTelemetryData e)
        {
            if (_cabinPushbackSent) return;

            // El disparador de puertas se arma al ver una abierta y no se desarma en el vuelo: un
            // «todas cerradas» sin haberlas visto abiertas no prueba nada (offset sin publicar).
            _cabinDoorsSeenOpen = CabinPushbackPolicy.ArmOnOpenDoors(_cabinDoorsSeenOpen, e.AnyExitOpen);
            if (e.ParkingBrakeOn) _cabinParkingBrakeWasSet = true;

            FlightPhase phase = _flightManager?.CurrentPhase ?? FlightPhase.Idle;
            var state = new CabinPushbackState
            {
                Announced          = false,
                BeaconOn           = e.BeaconLightOn,
                ParkingBrakeSet    = e.ParkingBrakeOn,
                ParkingBrakeWasSet = _cabinParkingBrakeWasSet,
                DoorsSeenOpen      = _cabinDoorsSeenOpen,
            };

            if (CabinPushbackPolicy.Decide(phase, state, !e.AnyExitOpen)
                == CabinPushbackTrigger.None) return;

            _cabinPushbackSent = true;
            _cabinAnnouncements.QueueAnnouncement("pushback");
        }
        // ── Raw data handler ──────────────────────────────────────────────────────

        private void OnRawDataUpdated(object sender, RawTelemetryData e)
        {
            _flightManager?.UpdateTelemetry(e);
            ProcessRawData(e);
        }

        /// <summary>
        /// Mide el cero del radioaltímetro **una vez por vuelo**, con las muestras en tierra del
        /// principio. Se bloquea en la primera muestra en el aire: si el vuelo empezó en el aire
        /// (retomado) la lista está vacía y el cero queda `null`, que es la respuesta honesta.
        ///
        /// Se guarda la **mediana**, no la media: el radar en tierra tiene saltos de varios pies y
        /// una media los reparte por todo el vuelo. El tope de 2.000 muestras (100 s a 20 Hz) evita
        /// que un rodaje largo haga crecer la lista sin límite; la mediana de los primeros 100 s es
        /// igual de buena.
        /// </summary>
        private void CaptureRadioAltZero(RawTelemetryData e)
        {
            if (_radioAltZeroLocked) return;

            if (e.IsOnGround)
            {
                if (e.RadarAltitudeFeet <= 0.0) return;
                lock (_radioZeroLock)
                {
                    if (_groundRadarSamples.Count < 2000)
                        _groundRadarSamples.Add(e.RadarAltitudeFeet);
                }
                return;
            }

            lock (_radioZeroLock)
            {
                if (_radioAltZeroLocked) return;
                _radioAltZeroLocked = true;
                _radioAltZeroFt = RadioAltPolicy.ZeroFrom(_groundRadarSamples);
            }
        }

        internal void ProcessRawData(RawTelemetryData e)
        {
            CaptureRadioAltZero(e);

            bool altChanged   = Math.Abs((int)e.AltitudeFeet - _lastUiAltitude) > 10;
            bool speedChanged = Math.Abs((int)e.GroundSpeedKt - _lastUiSpeed) > 1;
            string posStr     = $"{e.Latitude:F4}/{e.Longitude:F4}";
            bool posChanged   = posStr != _lastUiPosition;
            string phaseStr   = _flightManager?.CurrentPhase.ToString() ?? string.Empty;
            bool phaseChanged = phaseStr != _lastUiPhase;

            if (altChanged || speedChanged || posChanged || phaseChanged)
            {
                _lastUiAltitude = (int)e.AltitudeFeet;
                _lastUiSpeed    = (int)e.GroundSpeedKt;
                _lastUiPosition = posStr;
                _lastUiPhase    = phaseStr;
                _cb.FlightInfoChanged?.Invoke();
            }

            if (++_mapUpdateCounter >= 5)
            {
                _mapUpdateCounter = 0;
                _cb.MapPositionUpdate?.Invoke(e.Latitude, e.Longitude, e.HeadingDeg);
            }

            if (_flightManager?.CurrentPhase != FlightPhase.Idle &&
                (DateTime.UtcNow - _lastAirspaceCheckUtc).TotalSeconds >= 30)
            {
                _lastAirspaceCheckUtc = DateTime.UtcNow;
                _airspaceMonitor.CheckPosition(e.Latitude, e.Longitude, e.AltitudeFeet,
                    e.HeadingDeg, e.GroundSpeedKt);
                _airspaceMonitor.UpdateAircraftState(
                    e.Latitude, e.Longitude,
                    _flightManager.CurrentPhase,
                    _flightManager.ActivePlan?.Destination);
            }

            LastGroundSpeedKt = e.GroundSpeedKt;

            EvaluateRaas(e);

            // Pushback: la primera de sus cinco señales, también en el tick crudo porque las puertas
            // no tienen evento propio y la transición se perdería (v0.9.66).
            TickCabinPushback(e);

            // Llegada: cuando el avión ya no está sobre la pista (ni en el toque ni a 40 kt).
            TickCabinArrival(e);

            // ── Cabin after-takeoff check ─────────────────────────────────────────
            // El anuncio que sí existe en una operación real y faltaba: «ya pueden usar sus
            // dispositivos» a 10 000 ft, que es donde deja de haber restricción. No se espera al
            // crucero aunque sea el mismo umbral de altitud: entre los 10 000 ft y el nivel de
            // crucero pueden pasar veinte minutos y el anuncio es de ese primer momento. Una sola
            // vez por vuelo, igual que el de crucero.
            if (!_cabinAfterTakeoffSent &&
                (_flightManager?.CurrentPhase == FlightPhase.Climb ||
                 _flightManager?.CurrentPhase == FlightPhase.Enroute))
            {
                double aglAfterTakeoff = e.AltitudeFeet - (_flightManager.ActivePlan?.OriginElevation ?? 0);
                if (aglAfterTakeoff > 10000)
                {
                    _cabinAfterTakeoffSent = true;
                    _cabinAnnouncements.QueueAnnouncement("after_takeoff");
                }
            }

            // ── Cabin cruise check ────────────────────────────────────────────────
            if (_flightManager?.CurrentPhase == FlightPhase.Enroute && !_cabinCruiseSent)
            {
                double agl = e.AltitudeFeet - (_flightManager.ActivePlan?.OriginElevation ?? 0);
                if (agl > 10000)
                {
                    if (_cabinCruiseCheckStart == DateTime.MinValue)
                        _cabinCruiseCheckStart = DateTime.UtcNow;
                    else if ((DateTime.UtcNow - _cabinCruiseCheckStart).TotalSeconds >= 30)
                    {
                        _cabinCruiseSent = true;
                        _cabinAnnouncements.QueueAnnouncement("cruise");
                    }
                }
                else
                {
                    _cabinCruiseCheckStart = DateTime.MinValue;
                }
            }

            // ── Turbulencia ───────────────────────────────────────────────────────
            // Se mide con lo que YA se lee en cada ciclo: el factor de carga (`0x11BA`). La tasa
            // vertical **ya no decide** — es derivada, ruidosa y dominada por el perfil de subida:
            // en el PIREP `5ow69vzDNW5ZMayB` saltaba entre 700 y 5 536 fpm subiendo, y con reversos
            // de VS el detector llamaba turbulencia a un ascenso normal. Lo que distingue la
            // turbulencia es la **oscilación** de g, no su desvío (`Helpers/TurbulenceAdvisor`).
            // No se usa la señal de cinturones de la cabina porque su offset no se lee hoy —afirmar
            // que el comandante la encendió sería inventar— y porque el piloto suele dejarla puesta
            // todo el vuelo, con lo que como disparador no distingue nada.
            // El AGL es contra el terreno (`0x0020`), así que no depende de la fase ni del destino.
            DateTime now = DateTime.UtcNow;
            FlightPhase phase = _flightManager?.CurrentPhase ?? FlightPhase.Idle;
            bool airborne = _flightManager != null && !e.IsOnGround && phase.IsAirborne();
            double terrainAgl = e.AltitudeFeet - e.GroundAltitudeFeet;

            TurbulenceCallout turbulence = _turbulence.Feed(now, e.GForce, airborne, terrainAgl);

            if (turbulence == TurbulenceCallout.Onset)
            {
                _cabinAnnouncements.QueueAnnouncement("turbulence_on");
                _cb.Log?.Invoke($"〰️ Turbulencia: g {e.GForce:F2} · VS {e.VerticalSpeedFpm:F0} fpm",
                    Theme.Warning);
            }
            else if (turbulence == TurbulenceCallout.Cleared)
            {
                // El aviso de que se puede volver a circular solo se da en crucero: en subida o en
                // descenso ese permiso es falso (y en descenso dice justo lo contrario la cabina).
                bool announce = CabinCalloutPolicy.AnnouncesTurbulenceCleared(phase);
                if (announce) _cabinAnnouncements.QueueAnnouncement("turbulence_off");

                _cb.Log?.Invoke(announce
                        ? "〰️ Turbulencia superada"
                        : $"〰️ Turbulencia superada en {phase}: sin aviso de cabina (solo se avisa en crucero)",
                    Theme.SecondaryText);
            }

            // ── Approach track capture ────────────────────────────────────────────
            // Runs during Descent too, not just Approach — a severe diversion (e.g. to
            // an airport much higher/lower than the planned destination) can keep the
            // phase machine from ever reaching FlightPhase.Approach at all (see
            // FlightPhaseStateMachine's Descent case: both its transition conditions are
            // computed relative to the PLANNED destination). Without this, diversion
            // detection would never run for that flight.
            var currentPhase = _flightManager?.CurrentPhase;
            // El AGL se calcula para las dos capturas: la de 2 s lo usa como puerta y la del flare
            // como **respaldo de armado** cuando la geometría del umbral no está disponible. Es el
            // mismo `CurrentAGL` que ya gobierna las transiciones de fase, no un AGL nuevo.
            double computedAgl = _flightManager?.CurrentAGL ?? 0.0;
            // El AGL que va a la **traza** puede ser `null` (plan de licitación/retomado, sin datum);
            // el `computedAgl` interno sigue siendo numérico para las transiciones y el armado.
            double? traceAgl = _flightManager?.TraceAglFt;
            if (currentPhase == FlightPhase.Approach || currentPhase == FlightPhase.Descent)
            {
                // Keep re-confirming the approaching airport/runway via NavData's
                // nearest/approach-airport match — not just resolving once — subject to the
                // gate in Helpers/DiversionQueryGate (MSL ceiling; see below). Parallel runways sharing an
                // initial fix (e.g. SKBO 14L/14R via AMVES) are geometrically ambiguous
                // right at that fix; the match only becomes reliable once the aircraft
                // diverges onto a specific final course, so a single early resolution can
                // lock in the wrong runway for the rest of the approach. The endpoint's
                // score is cross-track-dominated (validated by NavData for SKBO 14L/14R,
                // ~355 m separation) — trusted directly, no local tie-break needed.
                // La puerta es un helper puro (`Helpers/DiversionQueryGate`, con test) porque la
                // condición de antes —`computedAgl > 1000`— colgaba de la elevación del destino
                // PLANEADO y se rompía justo en el caso que más importa: el vuelo real
                // `wk0896ajpxKalPrp` (SKBQ→SKCL) alternó a SKMR (41 ft) y, a 3 181 ft MSL sobre
                // SKCL (3 162 ft), el AGL salió 19 ft —y negativo, de −43 a −3 111 ft, en el 100 %
                // de los sondeos de las dos finales—, así que la consulta no se hizo NI UNA VEZ y
                // SKMR nunca llegó a ser candidato (con la posición real el servidor lo devuelve en
                // todos los sondeos y los seis filtros pasan con holgura). La referencia pasa a ser
                // el avión (**altitud MSL**, 10 000 ft de techo) y sin ese dato la puerta se comporta
                // como hoy. NO se toca `CurrentAGL`: que siga usando la elevación del destino hasta
                // que haya desvío confirmado es deliberado —mientras no sepas sobre qué campo estás
                // no hay otra referencia— y es el círculo que esta puerta rompe.
                if (DiversionQueryGate.ShouldQuery(
                        _navDataService.IsAvailable, _reconfirmingApproachAirport,
                        computedAgl, e.AltitudeFeet,
                        (DateTime.UtcNow - _lastApproachAirportQuery).TotalSeconds))
                {
                    _lastApproachAirportQuery = DateTime.UtcNow;
                    Task.Run(() => ReconfirmApproachRunway(
                        e.Latitude, e.Longitude, e.HeadingDeg, e.AltitudeFeet));
                }

                if (_approachThreshold != null
                    && computedAgl < 3000
                    && _landingLogService.IsAvailable
                    && (DateTime.UtcNow - _lastApproachCapture).TotalSeconds >= 2.0)
                {
                    _lastApproachCapture = DateTime.UtcNow;
                    var (distNm, lateralFt) = NavDataService.ComputeApproachMetrics(
                        _approachThreshold.ThresholdLat,
                        _approachThreshold.ThresholdLon,
                        _approachThreshold.ThresholdHeading,
                        e.Latitude, e.Longitude);

                    if (ApproachBufferCount == 0)
                    {
                        _cb.Log?.Invoke(
                            string.Format(_("Lnm_ApproachCaptureStart"),
                                _approachThreshold.RunwayName,
                                (int)computedAgl,
                                distNm.ToString("F1")),
                            Theme.Success);
                    }

                    // El viento **de este punto**, no el del toque: la traza existe para contar la
                    // evolución entre 5 NM y el umbral, y hasta v0.9.61 solo se guardaba la lectura
                    // del contacto. Se copia de `FsuipcService` en el mismo ciclo (el offset ya
                    // viene en el `Process()` de 20 Hz, así que no cuesta una lectura más) y se
                    // guarda NULL cuando el simulador publica el centinela 0/0 o no hay conexión:
                    // un 0/0 persistido sería un viento del norte en calma inventado.
                    double? windDirDeg  = null;
                    double? windSpeedKt = null;
                    if (!FinalWindSummary.IsMissingSample(
                            _fsuipc.IsConnected, _fsuipc.CurrentWindSpeedKt, _fsuipc.CurrentWindDirDeg))
                    {
                        windDirDeg  = _fsuipc.CurrentWindDirDeg;
                        windSpeedKt = _fsuipc.CurrentWindSpeedKt;
                    }

                    AddApproachPoint(new ApproachTrackPoint
                    {
                        Lat        = e.Latitude,
                        Lon        = e.Longitude,
                        AltFt      = e.AltitudeFeet,
                        AglFt      = computedAgl,
                        IasKt      = e.IndicatedAirspeedKt,
                        VsFpm      = e.VerticalSpeedFpm,
                        HeadingDeg = e.HeadingDeg,
                        DistNm     = distNm,
                        LateralFt  = lateralFt,
                        WindDirDeg = windDirDeg,
                        WindSpeedKt = windSpeedKt
                    });
                }
            }

            // ── Traza fina del flare ──────────────────────────────────────────────
            // Va **después** de la traza de 2 s y solo se ocupa del tramo final: la política decide
            // si toca armar (últimos 1 500 ft al umbral, o 1 000 ft AGL de respaldo), seguir o
            // cerrar. El AGL sale de `CurrentAGL`, que es el que ya usa el resto del vuelo.
            CaptureFlareSample(e, computedAgl, traceAgl, currentPhase == FlightPhase.Approach
                                                  || currentPhase == FlightPhase.Landing
                                                  || currentPhase == FlightPhase.Descent);
        }

        // Resolves/re-confirms the airport+runway being approached via NavData's
        // nearest/approach-airport endpoint. Switches _approachThreshold whenever the
        // matched runway or airport differs from the currently resolved one (parallel-
        // runway correction, or a genuine diversion). Runs off the RawDataUpdated thread
        // via Task.Run — network I/O, must not block telemetry processing.
        //
        // A diversion is only committed once six independent filters agree, because
        // "the endpoint returned another airport" is on its own a very weak signal (it
        // matches on heading and lateral offset only, against an *infinite* centerline):
        //   1. lateral plausibility — within MaxCrossTrackNm of the extended centerline;
        //   2. angular plausibility — within MaxFinalConeAngleDeg at the threshold;
        //   3. vertical plausibility — a usable descent gradient down to that field;
        //   4. nearer than the planned destination — you don't divert past where you were
        //      already going;
        //   5. established on final — SelectApproachThreshold, which also requires being
        //      BEFORE the threshold;
        //   6. persistence — consecutive polls agreeing, so a single sample can't fire the
        //      OSD alert and repoint the effective destination.
        private async Task ReconfirmApproachRunway(
            double lat, double lon, double heading, double altitudeMslFt)
        {
            _reconfirmingApproachAirport = true;
            try
            {
                var match = await _navDataService.FindApproachAirport(lat, lon, heading);
                if (match == null) return;

                string plannedDest = _flightManager.ActivePlan?.Destination;
                bool diverted = !string.IsNullOrEmpty(plannedDest) &&
                    !match.Icao.Equals(plannedDest, StringComparison.OrdinalIgnoreCase);

                // ── Pre-filter: el propio plan de vuelo ──────────────────────────
                // Si el avión está dentro del corredor de la llegada que él mismo presentó,
                // entonces está exactamente donde su plan dice, y que el matcher nombre otro
                // aeródromo solo puede ser la llegada pasando cerca de él. Es la comprobación
                // más directa de todas y la única que usa lo que el piloto planificó, no solo
                // geometría. Medido con el OFP real del vuelo SKRG→SKBQ: los puntos de su
                // llegada dan 0 NM y el avión estuvo a 25–33 NM de esa traza durante todo el
                // descenso del falso SKTL (se había ido hacia SKCG), así que esta regla no
                // toca ese caso — actúa en el opuesto, el de la aproximación a KBOS.
                //
                // Un desvío real empieza precisamente por salirse de la llegada, así que como
                // mucho retrasa la detección lo que tardes en abandonar el corredor (~5 NM).
                if (diverted && RouteCorridor.IsOnArrival(
                        _flightManager.ActivePlan?.Waypoints, lat, lon))
                {
                    RevertDiversionIfAny(match.Icao);
                    LogRejectedMatchOnce(match.Icao + "|onArrival", string.Format(
                        _("Lnm_DiversionRejectedOnArrival"), match.Icao, plannedDest));
                    return;
                }

                // ── Filter 1: lateral plausibility ────────────────────────────────
                // A STAR turn can transiently point the aircraft at a nearby airfield's
                // runway while it is still far off that runway's extended centerline (real
                // case: SKGY matched with heading_diff_deg 3.1° but cross_track_nm 11.36).
                if (match.CrossTrackNm.HasValue && match.CrossTrackNm.Value > MaxCrossTrackNm)
                {
                    if (diverted)
                    {
                        ResetPendingDiversion();
                        LogRejectedMatchOnce(match.Icao + "|ct", string.Format(
                            _("Lnm_DiversionRejectedCrossTrack"),
                            match.Icao, FormatNm(match.CrossTrackNm)));
                    }
                    else
                    {
                        // Endpoint says "planned destination" — contradicts any diversion flag.
                        RevertDiversionIfAny(match.Icao);
                    }
                    return;
                }

                // Remember the last alternate the endpoint considered plausible (lateral filter
                // passed) even if we don't act on it: if the flight later lands there without
                // ever satisfying the final-approach tests (circling approach, short final),
                // LookupRunwayData uses this as a touchdown candidate.
                if (diverted) _lastAlternateCandidateIcao = match.Icao;

                // ── Filter 2: angular plausibility ────────────────────────────────
                // A fixed lateral cut-off cannot separate a real final from a coincidental
                // alignment, because both get matched ~19 NM out: the genuine diversion to
                // SKCG was 0.70 NM off (2.1°) while the false SKTL match was 2.99 NM off
                // (9.0°) — and the old 3 NM cut-off passed the false one by 0.007 NM, for a
                // single 5 s poll before it drifted out of range. As an angle the two are a
                // factor of four apart, which is the margin that actually holds.
                if (!NavDataService.IsWithinFinalCone(match.CrossTrackNm, match.DistToThresholdNm))
                {
                    if (diverted)
                    {
                        ResetPendingDiversion();
                        LogRejectedMatchOnce(match.Icao + "|cone", string.Format(
                            _("Lnm_DiversionRejectedCone"), match.Icao,
                            FormatNm(match.CrossTrackNm), FormatNm(match.DistToThresholdNm)));
                    }
                    else
                    {
                        RevertDiversionIfAny(match.Icao);
                    }
                    return;
                }

                // ── Filter 3: vertical plausibility ──────────────────────────────
                // Landing somewhere means descending toward it on a usable gradient. The
                // false SKTL match ran 906–2 224 ft/NM (8.5°–20.1°) and got WORSE as the
                // aircraft approached, because it was descending past a field it was never
                // going to; the real diversion to SKCG held 260 ft/NM (2.4°). Measured
                // against the matched airport's own elevation, so a high-plateau destination
                // can't mask a sea-level alternate.
                if (diverted)
                {
                    double? matchedElevFt = _navDataService.GetAirportElevationFt(match.Icao);
                    if (!NavDataService.IsPlausibleDiversionDescent(
                            altitudeMslFt, matchedElevFt, match.DistToThresholdNm))
                    {
                        ResetPendingDiversion();
                        double aglFt = altitudeMslFt - (matchedElevFt ?? 0);
                        LogRejectedMatchOnce(match.Icao + "|grad", string.Format(
                            _("Lnm_DiversionRejectedDescent"), match.Icao,
                            aglFt.ToString("F0"), FormatNm(match.DistToThresholdNm)));
                        return;
                    }
                }

                // ── Filter 4: the alternate must be nearer than the planned destination ──
                // Otherwise the matcher can name a small airfield that merely has a runway
                // better aligned with the current heading while the real destination is right
                // there. Real case (KBOS): 28M was named as the diversion 15.1 NM away while
                // the aircraft was 6.5 NM from Logan — the destination was inside the 20 NM
                // match radius, it just had no runway within 15° of the heading during the
                // turn. Diverting to something two miles past your destination makes no sense.
                if (diverted)
                {
                    double? plannedDistNm = _navDataService.GetAirportDistanceNm(plannedDest, lat, lon);
                    if (!NavDataService.IsPlausibleDiversionDistance(match.AirportDistanceNm, plannedDistNm))
                    {
                        ResetPendingDiversion();
                        LogRejectedMatchOnce(match.Icao + "|far", string.Format(
                            _("Lnm_DiversionRejectedFarther"), match.Icao,
                            FormatNm(match.AirportDistanceNm), plannedDest, FormatNm(plannedDistNm)));
                        return;
                    }
                }

                // ── Filter 5: established on a final for the matched runway ───────
                // NavData's cross-track is measured against an infinite centerline, so an
                // aircraft can sit right on that line while being tens of NM PAST the
                // threshold and thousands of feet up. SelectApproachThreshold rejects those
                // positions (along > 0 = past the threshold), and projects on the runway's
                // TRUE bearing, which the endpoint's own metric agrees with.
                var newThreshold = _navDataService.GetRunwayThreshold(match.Icao, lat, lon, heading);
                if (newThreshold == null)
                {
                    if (diverted)
                    {
                        ResetPendingDiversion();
                        LogRejectedMatchOnce(match.Icao + "|final", string.Format(
                            _("Lnm_DiversionRejectedNotOnFinal"),
                            match.Icao, FormatNm(match.DistToThresholdNm),
                            FormatNm(match.AirportDistanceNm)));
                    }
                    else
                    {
                        // Planned destination reconfirmed (if only by ICAO) → a diversion
                        // flag already set can only be wrong. Reverting is the safe
                        // direction: a genuine diversion keeps matching the alternate.
                        RevertDiversionIfAny(match.Icao);
                    }
                    return;
                }

                // ── Filter 6: persistence ────────────────────────────────────────
                // Only for committing a diversion. Requires the same alternate to be
                // confirmed by consecutive polls (~5 s apart), which no fly-by can do.
                if (diverted && !ConfirmPendingDiversion(match.Icao)) return;

                // Accepted: a later rejection is new information worth logging again.
                _lastRejectedMatchKey = null;

                bool revertedNow = false;
                if (diverted)
                {
                    // Flag the diversion as soon as it is genuinely established, which is
                    // still early enough for the QNH/ILS gates: those fire at TL−1000 ft /
                    // 1000 ft AGL, i.e. after the aircraft is on the final we just proved.
                    if (!match.Icao.Equals(_flightManager.DivertedAirport, StringComparison.OrdinalIgnoreCase))
                    {
                        _approachDestination = match.Icao;
                        _flightManager.SetEffectiveDestination(match.Icao);
                        _flightManager.SetDivertedAirport(match.Icao);

                        double? divertedElevFt = _navDataService.GetAirportElevationFt(match.Icao);
                        if (divertedElevFt.HasValue)
                            _flightManager.SetArrivalAirportElevation(divertedElevFt.Value);

                        _cb.Log?.Invoke(
                            string.Format(_("Lnm_DiversionDetected"), plannedDest, match.Icao),
                            Theme.Danger);
                        _cb.OsdMessage?.Invoke($"DIVERTING TO {match.Icao}", OsdSeverity.Critical);
                    }
                }
                else
                {
                    revertedNow = RevertDiversionIfAny(match.Icao);
                }

                bool runwayChanged = _approachThreshold == null
                    || !string.Equals(_approachDestination, match.Icao, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(_approachThreshold.RunwayName, match.RunwayName, StringComparison.OrdinalIgnoreCase);

                if (!runwayChanged) return;

                bool wasResolved = _approachThreshold != null;
                _approachThreshold   = newThreshold;
                _approachDestination = match.Icao;

                // La pista resuelta se publica también en `FlightManager`: es la que el registro
                // del vuelo usará si la geometría del toque no llega a resolverse, y ese registro
                // se guarda después de que este coordinador haya soltado el umbral.
                _flightManager.SetApproachRunway(newThreshold.RunwayName);
                ClearApproachBuffer();
                _lastApproachCapture = DateTime.MinValue;

                // Tras un desvío revertido el cambio de pista es la misma noticia, no otra.
                if (!diverted && wasResolved && !revertedNow)
                    _cb.Log?.Invoke($"↻ RUNWAY UPDATED — {match.RunwayName} ({match.Icao})", Theme.Warning);

                // Recargar el ILS/approach implica llamadas a NavData: no debe bloquear el
                // hilo de telemetría, y sus fallos deben quedar registrados en vez de
                // perderse sin observar.
                FireAndForget.Run(
                    () =>
                    {
                        LoadApproachData(_approachDestination, match.RunwayName);
                        return Task.CompletedTask;
                    },
                    ex => _cb.Log?.Invoke($"⚠️ No se pudo recargar el approach: {ex.Message}", Theme.Warning),
                    "carga de approach");
            }
            finally { _reconfirmingApproachAirport = false; }
        }

        /// <summary>
        /// Reverts a diversion flag once the endpoint reconfirms the planned destination.
        /// The planned destination is the status quo ante, so this is the safe direction:
        /// if the diversion were genuine the endpoint would keep returning the alternate.
        /// Returns true when a flag was actually cleared.
        /// </summary>
        private bool RevertDiversionIfAny(string confirmedIcao)
        {
            ResetPendingDiversion();
            if (_flightManager.DivertedAirport == null) return false;

            _flightManager.ClearDivertedAirport();
            _lastAlternateCandidateIcao = null;
            _cb.Log?.Invoke(string.Format(_("Lnm_DiversionReverted"), confirmedIcao), Theme.Warning);
            return true;
        }

        /// <summary>
        /// Logs why an endpoint match was discarded, suppressing repeats: the endpoint keeps
        /// returning the same airfield on every 5 s poll while the aircraft overflies it, so
        /// without this the log would repeat one identical line all the way down the descent.
        /// </summary>
        private void LogRejectedMatchOnce(string key, string message)
        {
            if (string.Equals(_lastRejectedMatchKey, key, StringComparison.Ordinal)) return;
            _lastRejectedMatchKey = key;
            _cb.Log?.Invoke(message, Theme.SecondaryText);
        }

        /// <summary>
        /// Requires <see cref="DiversionConfirmPolls"/> consecutive polls to name the same
        /// alternate before a diversion is committed. Returns true once that is satisfied.
        /// </summary>
        private bool ConfirmPendingDiversion(string icao)
        {
            if (string.Equals(_pendingDiversionIcao, icao, StringComparison.OrdinalIgnoreCase))
                _pendingDiversionIcaoCount++;
            else
            {
                _pendingDiversionIcao      = icao;
                _pendingDiversionIcaoCount = 1;
            }
            return _pendingDiversionIcaoCount >= DiversionConfirmPolls;
        }

        private void ResetPendingDiversion()
        {
            _pendingDiversionIcao      = null;
            _pendingDiversionIcaoCount = 0;
        }

        /// <summary>Formats a nullable NM value for the diagnostic log ("?" when absent).</summary>
        private static string FormatNm(double? value)
            => value.HasValue ? value.Value.ToString("F1") : "?";


        // ── Telemetry handler ─────────────────────────────────────────────────────

        private void OnTelemetryUpdated(object sender, TelemetryData e)
        {
            _cb.PositionUpdate?.Invoke($"{e.Latitude:F3}/{e.Longitude:F3}");
            _cb.PhaseChanged?.Invoke(_flightManager.CurrentPhase);
            _cb.AirStatusChanged?.Invoke(_flightManager.CurrentPhase);
            if (string.IsNullOrEmpty(_flightManager.ActivePirepId))
                _flightManager.UpdatePositionValidation(e.Latitude, e.Longitude);
            _cb.ValidationStatusChanged?.Invoke(_flightManager.PositionValidationStatus);
            PrepareTelemetry(e);
        }

        private void PrepareTelemetry(TelemetryData e)
        {
            if (string.IsNullOrEmpty(_flightManager?.ActivePirepId)) return;

            // La referencia sale con la marca de «ya aterrizó»: si el vuelo tocó tierra, el campo de
            // debajo es el de llegada **en cualquier fase**. Sin eso, la fase equivocada del PIREP
            // `RBmrBApLOjWlYmO2` (en `Climb` con el avión aparcado) medía el AGL contra la elevación del
            // **origen** y publicaba 264 ft con el avión en el suelo.
            double refElevation = _flightManager.ArrivalAirportElevationFt
                ?? FlightPhaseHelper.GetTerrainElevation(_flightManager.CurrentPhase,
                                                         _flightManager.ActivePlan,
                                                         _flightManager.HasTouchedDownThisFlight);
            double aglRelative  = e.AltitudeFeet - refElevation;
            bool radarAvailable = !e.IsOnGround && e.RadarAltitudeFeet > 0.0;
            double aglFinal     = radarAvailable ? e.RadarAltitudeFeet : Math.Max(0.0, aglRelative);

            var position = new AcarsPosition
            {
                type         = 0,
                nav_type     = e.NavType,
                order        = e.Order,
                name         = GetPhaseName(_flightManager.CurrentPhase),
                status       = FlightPhaseHelper.GetStatusCode(_flightManager.CurrentPhase),
                lat          = e.Latitude,
                lon          = e.Longitude,
                distance     = Math.Round(_flightManager.TotalDistanceKm * 0.539957, 2),
                heading      = (int)Math.Round(e.HeadingDeg, 0),
                altitude     = Math.Round(e.AltitudeFeet, 0),
                altitude_agl = Math.Round(aglFinal, 0),
                altitude_msl = Math.Round(e.AltitudeFeet, 0),
                vs           = Math.Round(e.VerticalSpeedFpm, 0),
                gs           = (int)Math.Round(e.GroundSpeedKt, 0),
                ias          = (int)Math.Round(e.IndicatedAirspeedKt, 0),
                transponder  = e.Transponder,
                autopilot    = e.AutopilotEngaged,
                // En LIBRAS a propósito, sin convertir: es el valor crudo del offset 0x126C y
                // phpVMS también espera libras en la masa (`internal_units.fuel = 'lbs'`). El
                // PIREP sí convierte de kg a lbs (Helpers/PirepMassUnits.cs): no tocar esta línea
                // «para igualarla» con el payload.
                fuel         = Math.Round(e.FuelLbs, 1),
                pitch        = e.PitchDeg,
                bank         = e.BankDeg,
                sim_time     = DateTime.UtcNow,
                source       = "vmsOpenAcars"
            };

            if (HasSignificantChange(position))
            {
                _lastSentPosition = position;
                LastTelemetry     = new AcarsPositionUpdate { positions = new[] { position } };
            }
        }

        private bool HasSignificantChange(AcarsPosition newPos)
        {
            if (_lastSentPosition == null) return true;

            // El umbral de posición es el que decide la densidad **real** de la traza: 0,0003° son
            // ~33 m, o sea una muestra cada 4–6 s a velocidad de rodaje, y con la guía activa eso
            // volvería a capar el 1 Hz que sí permite el intervalo adaptativo. Con guía se baja al
            // paso de ~1 s de rodaje lento; sin ella no cambia nada. Ver UpdateIntervalPolicy.
            double posThreshold = UpdateIntervalPolicy.TaxiTracePosThresholdDeg(IsTaxiGuidanceActive);
            const int    hdgThreshold = 5;
            const int    altThreshold = 30;
            const int    spdThreshold = 5;
            const int    vsThreshold  = 100;
            bool posChanged   = Math.Abs(newPos.lat - _lastSentPosition.lat) > posThreshold
                             || Math.Abs(newPos.lon - _lastSentPosition.lon) > posThreshold;
            bool hdgChanged   = Math.Abs((newPos.heading ?? 0) - (_lastSentPosition.heading ?? 0)) > hdgThreshold;
            bool altChanged   = Math.Abs((newPos.altitude ?? 0) - (_lastSentPosition.altitude ?? 0)) > altThreshold;
            bool spdChanged   = Math.Abs((newPos.gs ?? 0) - (_lastSentPosition.gs ?? 0)) > spdThreshold;
            bool vsChanged    = Math.Abs((newPos.vs ?? 0) - (_lastSentPosition.vs ?? 0)) > vsThreshold;
            bool phaseChanged = newPos.status != _lastSentPosition.status;
            return posChanged || hdgChanged || altChanged || spdChanged || vsChanged || phaseChanged;
        }

        // ── FSUIPC connection ─────────────────────────────────────────────────────

        private void OnFsuipcConnected(object sender, EventArgs e)
        {
            double lat = _fsuipc.CurrentLatitude;
            double lon = _fsuipc.CurrentLongitude;
            _flightManager.SetSimulatorConnected(true, lat, lon);
            _cb.SimulatorNameChanged?.Invoke(_fsuipc.SimulatorName);
            _cb.AcarsStatusChanged?.Invoke(true);
            _cb.Log?.Invoke(_("Log_SimulatorConnected", _fsuipc.SimulatorName), Theme.SecondaryText);
            SystemInfoHelper.SetSimVersion(_fsuipc.SimulatorName);
            if (!string.IsNullOrEmpty(SystemInfoHelper.SimSummary))
                _cb.Log?.Invoke(SystemInfoHelper.SimSummary, Theme.SecondaryText);
            if (_flightManager.ActivePilot != null)
            {
                _flightManager.UpdatePositionValidation(lat, lon);
                _cb.ValidationStatusChanged?.Invoke(_flightManager.PositionValidationStatus);
            }
        }

        private void OnFsuipcDisconnected(object sender, EventArgs e)
        {
            _cb.SimulatorNameChanged?.Invoke("AWAITING SIM");
            _cb.AcarsStatusChanged?.Invoke(false);
            _cb.ValidationStatusChanged?.Invoke(_flightManager.PositionValidationStatus);
        }

        /// <summary>
        /// **El piloto se entera de por qué no hay simulador.** La excepción real va al log (tipo y
        /// mensaje) y, si es acceso denegado, además el aviso accionable: el sim o FSUIPC7 corre
        /// elevado y el ACARS no, así que Windows (UIPI) corta la tubería sin diálogo. Lo preferible
        /// es abrir el simulador sin elevación; si su instalación lo exige, elevar el ACARS iguala el
        /// nivel. Nada de esto bloquea el vuelo: el servicio sigue reintentando con backoff y el
        /// piloto puede filear cuando el enlace se abra.
        /// </summary>
        private void OnFsuipcConnectionFailed(Exception ex)
        {
            // Desde la 0.9.78 la excepción cruda y el aviso de «no disponible» son **depuración
            // marcada explícitamente**: el aviso está traducido —«The connection to the simulator…»
            // en inglés, «No se pudo abrir la conexión…» en español— y no se puede casar por prefijo.
            // La línea de acceso denegado se queda visible: es la única accionable (elevar el ACARS
            // o abrir el simulador sin elevación) y el piloto tiene que poder leerla.
            _cb.LogDebug?.Invoke(
                _("Log_SimLinkFailed", ex.GetType().Name, ex.Message),
                Theme.SecondaryText);

            bool denied = SimLinkFailure.IsAccessDenied(ex);
            if (denied)
            {
                _cb.Log?.Invoke(_(SimLinkFailure.MessageKeyFor(ex)), Theme.Warning);
                _cb.OsdMessage?.Invoke(_("Osd_SimLinkAccessDenied"), OsdSeverity.Warning);
                return;
            }

            _cb.LogDebug?.Invoke(_(SimLinkFailure.UnavailableKey), Theme.SecondaryText);
        }

        // ── Aircraft info ─────────────────────────────────────────────────────────

        private void OnAircraftInfoReady()
        {
            if (_aircraftInfoShown) return;
            _aircraftInfoShown = true;

            if (_fsuipc.AircraftManufacturer != "Unknown")
                _cb.Log?.Invoke(_("Log_Manufacturer", _fsuipc.AircraftManufacturer), Theme.SecondaryText);
            if (_fsuipc.AircraftIcao != "????")
            {
                // El modelo ATC es de familia («B777» en un PMDG 777-200LR) y el título trae la
                // variante: si se puede resolver, se enseña ESA y el crudo entre paréntesis, para
                // que el log diga lo mismo que decide la validación contra el OFP (v0.9.16).
                //
                // **Y se dice de dónde sale**, que en X-Plane es la diferencia entre acertar y no:
                // allí el `0x3D00` es el nombre de la carpeta, así que el tipo sale del `.acf` del
                // avión (`A20N`) o, si no se pudo leer, es una suposición sobre la carpeta
                // (`ToLissA320_V1p2p1` → `A320`). Publicar las dos cosas igual fue lo que hizo creer
                // que el ACARS «detectaba un CEO» (ver `AircraftTypeSource`).
                AircraftTypeSource source = _fsuipc.AircraftIcaoSource;
                string designator = AircraftTypeMatch.DesignatorFor(source, _fsuipc.AircraftModel,
                                                                    _fsuipc.AircraftTitle,
                                                                    _fsuipc.AircraftIcao);
                string line;
                if (source == AircraftTypeSource.TitleGuess)
                    line = _("Log_IcaoDeduced", _fsuipc.AircraftIcao);
                else if (source == AircraftTypeSource.AcfFile)
                    line = _("Log_IcaoFromAcf", designator);
                else
                    line = designator.Length > 0 && designator != _fsuipc.AircraftIcao
                        ? _("Log_IcaoResolved", designator, _fsuipc.AircraftIcao)
                        : _("Log_ICAO", _fsuipc.AircraftIcao);

                _cb.Log?.Invoke(line, Theme.SecondaryText);
            }
            if (!string.IsNullOrEmpty(_fsuipc.AircraftTitle) && _fsuipc.AircraftTitle != "Unknown")
                _cb.Log?.Invoke(_("Log_Aircraft", _fsuipc.AircraftTitle), Theme.MainText);
            // El código de aerolínea del plan solo desempata si el título lo escribe: sin
            // evidencia en el título, no hay línea (v0.9.79).
            string livery = _fsuipc.GetAircraftLivery(_flightManager?.ActivePlan?.Airline);
            if (livery != AircraftLivery.Unknown && livery != _fsuipc.AircraftIcao)
                _cb.Log?.Invoke(_("Log_Livery", livery), Theme.SecondaryText);
        }

        // ── Hardware event handlers ───────────────────────────────────────────────

        private void OnTakeoffDetectedEvent(object sender, TakeoffData data)
        {
            _cb.Log?.Invoke(_("Log_AccurateTakeoff"), Theme.Success);
            _cb.Log?.Invoke(_("Log_TakeoffRotation",    $"{data.RotationIasKt:F0}"),        Theme.MainText);
            _cb.Log?.Invoke(_("Log_TakeoffGroundSpeed", $"{data.GroundSpeedKt:F0}"),        Theme.MainText);
            _cb.Log?.Invoke(_("Log_PitchBank",          $"{data.PitchDeg:F1}", $"{data.BankDeg:F1}"), Theme.MainText);
            _cb.Log?.Invoke(_("Log_TakeoffHeading",     $"{data.HeadingDeg:F0}"),           Theme.MainText);
            if (data.EngineType == "N1")
                _cb.Log?.Invoke(_("Log_TakeoffN1",      $"{data.Eng1N1Pct:F0}", $"{data.Eng2N1Pct:F0}"), Theme.MainText);
            else if (data.EngineType == "PROP RPM")
                _cb.Log?.Invoke(_("Log_TakeoffPropRpm", $"{data.Eng1Rpm:F0}", $"{data.Eng2Rpm:F0}"), Theme.MainText);
            else if (data.EngineType == "PISTON RPM")
                _cb.Log?.Invoke(_("Log_TakeoffRpm",     $"{data.Eng1Rpm:F0}", $"{data.Eng2Rpm:F0}"), Theme.MainText);
            _cb.Log?.Invoke(_("Log_TakeoffFlaps",  FlapText(data.FlapsLabel, data.FlapsPosition * 100)), Theme.MainText);
            _cb.Log?.Invoke(_("Log_OatWind", $"{data.OatCelsius:F0}", $"{data.WindSpeedKt:F0}", $"{data.WindDirDeg:F0}"), Theme.MainText);
        }

        private void OnTouchdownDetectedEvent(object sender, TouchdownData data)
        {
            // El toque cierra la traza fina del flare: la política la deja viva un margen para
            // capturar la frenada y el morro bajando, y luego la sella. Es el único consumidor de
            // la marca de tiempo, y se guarda aquí (en el hilo de telemetría) porque la muestra
            // que decide el cierre también vive ahí.
            _flareTouchdownUtc = data != null ? data.Timestamp : (DateTime?)null;

            // El rótulo sale de **la misma tabla** que la deducción del scoring (`Helpers/GForceBands`).
            // Antes eran dos tablas y el toque de **1,72 g** del PIREP `ez9OqzRnYxbnGLR8` se pintó
            // «Normal» mientras cobraba los 15 puntos de la banda máxima.
            // El G del evento de FSUIPC puede venir a 0 si el evento llegó tarde (el caso del
            // primer vuelo 0.9.75): el `TouchdownState` capturó el G del frame del toque y es el
            // que se puntúa. El log pinta ese, no el hueco del evento.
            double gforce = data.GForcePeak > 0.0 ? data.GForcePeak : _flightManager.TouchdownGForce;
            string rating = _(GForceBands.LabelKey(gforce));
            _cb.Log?.Invoke(_("Log_AccurateTouchdown"), Theme.Success);
            _cb.Log?.Invoke(_("Log_TouchdownVs",        $"{data.VerticalSpeedFpm:F0}"),     Theme.MainText);
            _cb.Log?.Invoke(_("Log_TouchdownGForce",    $"{gforce:F2}", rating),            Theme.MainText);
            _cb.Log?.Invoke(_("Log_TouchdownSpeed",     $"{data.IasKt:F0}", $"{data.GroundSpeedKt:F0}"), Theme.MainText);
            _cb.Log?.Invoke(_("Log_PitchBank",          $"{data.PitchDeg:F1}", $"{data.BankDeg:F1}"), Theme.MainText);
            _cb.Log?.Invoke(_("Log_TouchdownFlapsSpoilers", FlapText(data.FlapsLabel, data.FlapsPosition * 100), $"{data.SpoilersPosition * 100:F0}"), Theme.MainText);
            // Reversas: **no** se pintan aquí. En el tick del toque todavía están guardadas, así que la
            // línea decía siempre «0% / 0%» (20:25:39 en `5ow69vzDNW5ZMayB`) y parecía que no se habían
            // detectado. Se publican cuando se despliegan (`FlightManager` → `FirstDetection`) y se
            // resumen al entrar en TaxiIn.
            _cb.Log?.Invoke(_("Log_TouchdownBrakes",    $"{data.BrakeLeft * 100:F0}", $"{data.BrakeRight * 100:F0}", data.AutoBrakeLabel), Theme.MainText);
            _cb.Log?.Invoke(_("Log_OatWind", $"{data.OatCelsius:F0}", $"{data.WindSpeedKt:F0}", $"{data.WindDirDeg:F0}"), Theme.MainText);

            if (_navDataService.IsAvailable)
            {
                // **La posición del primer contacto**, no la del evento de FSUIPC. En el primer
                // vuelo 0.9.75 (`nELjXrV8mvZg2PZK`) el evento llegó a las 02:41:26 y el toque fue a
                // las 02:40:53: 33 s de rodadura después, la posición/rumbo ya no estaban en el
                // footprint de la 35, `FindTouchdownRunway` devolvía null y los cinco campos de la
                // Capa 2 (umbral, extremo, TCH, senda) se quedaban a null. El `TouchdownState` los
                // capturó en el instante bueno y es la fuente correcta para resolver la pista.
                // **La guarda es imprescindible: sin captura todavía, el estado vale CERO.**
                //
                // `OnPollingTick` llama `DetectEvents()` **antes** de `EmitRawData()`, y es
                // `EmitRawData` → `ApplyRawData` → máquina de fases el que llama `RegisterTouchdown`
                // y captura posición y rumbo. O sea que en este punto, en un toque normal, la
                // captura **aún no ha corrido** y `TouchdownLat/Lon/HeadingDeg` son `0,0,0`: sin
                // esta guarda se sobrescribían con ceros la posición y el rumbo **buenos** del
                // evento y `FindTouchdownRunway` buscaba una pista en el golfo de Guinea, con rumbo
                // 0° —fuera del cono de ±15° de cualquier pista—. Medido en tres vuelos seguidos
                // (`JQZxdGR0vNamkZ9p`, `x4bm4zvZLN45jOPL`, `aXe8zaopRMv5x6bn`), **3 de 3**, con la
                // pista conocida por la aproximación (`APPROACH CAPTURE: RWY 20`) y el registro
                // literal «NavMap: runway not found for SKAR (heading 0°)»: la Capa 2 entera salía
                // `null` en el payload y phpVMS avisaba de que no podía situar el umbral.
                //
                // La razón original de preferir el estado sigue vigente y por eso el orden es este:
                // cuando el evento llega **tarde** (33 s en `nELjXrV8mvZg2PZK`) la captura ya
                // existe y manda ella; cuando llega a tiempo, manda el evento, que en este mismo
                // ciclo acaba de leer posición y rumbo del simulador.
                if (_flightManager.TouchdownDataCaptured)
                {
                    data.LatitudeDeg  = _flightManager.TouchdownLat;
                    data.LongitudeDeg = _flightManager.TouchdownLon;
                    data.HeadingDeg   = _flightManager.TouchdownHeadingDeg;
                }
                Task.Run(() => LookupRunwayData(data));
            }
        }

        private void OnGearChanged(int oldPos, int newPos)
        {
            string status = newPos == 1 ? "DOWN" : "UP";
            double msl    = _fsuipc.CurrentAltitudeFeet;
            double elev   = newPos == 0
                ? (_flightManager.ActivePlan?.OriginElevation      ?? 0)
                : (_flightManager.ActivePlan?.DestinationElevation ?? 0);
            int    agl    = (int)(msl - elev);
            string aglStr = agl > 50 ? $" ({agl} ft AGL)" : "";
            _cb.Log?.Invoke(_("Log_GearChanged", status, aglStr), Theme.MainText);
        }

        private void OnFlapsChanged(double oldPercent, double newPercent, string oldLabel, string newLabel) =>
            _cb.Log?.Invoke(_("Log_FlapsChanged", FlapText(oldLabel, oldPercent), FlapText(newLabel, newPercent)),
                            Theme.SecondaryText);

        /// <summary>
        /// **Lo que se escribe en una línea de flaps**: la marca del panel (`1`, `5`, `15`…) cuando el
        /// simulador la resolvió, y el porcentaje del recorrido del mando cuando no. `FlapsLabel` ya
        /// trae el `%` en el caso degradado; aquí no se añade otro.
        /// </summary>
        private static string FlapText(string label, double percent)
            => !string.IsNullOrEmpty(label) ? label : $"{percent:F0}%";

        private void OnSpoilersChanged(bool deployed) =>
            _cb.Log?.Invoke(deployed ? _("Log_SpoilersDeployed") : _("Log_SpoilersRetracted"), Theme.Warning);

        private void OnParkingBrakeChanged(bool engaged)
        {
            _cb.Log?.Invoke(engaged ? _("Log_ParkingBrakeSet") : _("Log_ParkingBrakeReleased"), Theme.MainText);

            // Freno puesto en plena fase de pushback = fin del empuje (el remolque suelta ahí).
            // El avión queda parado, con las manos libres: es el mejor momento para revisar la
            // ruta si el puesto de destino del pushback cambia la primera calle del rodaje.
            if (engaged && _flightManager != null && _flightManager.CurrentPhase == FlightPhase.Pushback)
                RequestTaxiRoutePrompt("after pushback");

            // Freno puesto con el avión rodando la llegada = en el puesto: la orden de desarmar
            // toboganes (v0.9.66). La fase lo separa del freno que se pone al acabar el pushback
            // (en `3b0oBlXD5ZolKPM4`, 01:57:51 en `Pushback`, que no debe anunciar la llegada).
            if (engaged) TryAnnounceSlidesDisarm();
        }

        /// <summary>
        /// «Desarmen los toboganes y realicen el chequeo cruzado»: en el puesto, con el freno de
        /// parqueo recién puesto y la fase de llegada rodando (`CabinArrivalPolicy`). Antes colgaba
        /// de `CabinRunwayExitPolicy`, que declara «fuera de pista» por geometría y es sensible al
        /// rumbo: en el retroceso de `3b0oBlXD5ZolKPM4` sonó con la pista todavía por delante.
        /// </summary>
        private void TryAnnounceSlidesDisarm()
        {
            FlightPhase phase    = _flightManager?.CurrentPhase ?? FlightPhase.Idle;
            bool        hasLanded = _flightManager?.HasTouchedDownThisFlight ?? false;
            if (!CabinArrivalPolicy.ShouldAnnounceSlidesDisarm(
                    phase, hasLanded, true, _cabinSlidesDisarmSent)) return;

            _cabinSlidesDisarmSent = true;
            _cabinAnnouncements.QueueAnnouncement("slides_disarm");
        }

        private void OnEnginesChanged(bool running) =>
            _cb.Log?.Invoke(running ? _("Log_EnginesStarted") : _("Log_EnginesShutdown"),
                running ? Theme.Success : Theme.Warning);

        // ── Light change handlers ─────────────────────────────────────────────────

        private void OnNavLightChanged(bool on) =>
            _cb.Log?.Invoke(on ? _("Log_NavLightsOn", AglSuffix()) : _("Log_NavLightsOff", AglSuffix()),
                Theme.MainText);

        private void OnStrobeLightChanged(bool on)
        {
            _cb.Log?.Invoke(on ? _("Log_StrobeLightsOn", AglSuffix()) : _("Log_StrobeLightsOff", AglSuffix()),
                Theme.MainText);
            if (on && !_cabinOnRunwaySent && LastGroundSpeedKt <= 40
                && _flightManager?.CurrentPhase != FlightPhase.Idle)
            {
                _cabinOnRunwaySent = true;
                _cabinAnnouncements.QueueAnnouncement("on_runway");
            }
        }

        private void OnLandingLightChanged(bool on)
        {
            _cb.Log?.Invoke(on ? _("Log_LandingLightsOn", AglSuffix()) : _("Log_LandingLightsOff", AglSuffix()),
                Theme.MainText);
            if (on && !_cabinOnRunwaySent && LastGroundSpeedKt <= 40
                && _flightManager?.CurrentPhase != FlightPhase.Idle)
            {
                _cabinOnRunwaySent = true;
                _cabinAnnouncements.QueueAnnouncement("on_runway");
            }
        }

        private void OnBeaconChanged(bool on)
        {
            _cb.Log?.Invoke(on ? _("Log_BeaconOn", AglSuffix()) : _("Log_BeaconOff", AglSuffix()),
                Theme.MainText);

            // El PA de pushback no se dispara aquí: `TickCabinPushback` lo decide con el estado
            // completo —beacon, freno, puertas y fase— y así el orden de los cinco disparadores vive
            // en un único helper puro (v0.9.66).
        }

        // ── Taxi position tracking ─────────────────────────────────────────────────

        /// <summary>
        /// Escribe el aviso de retroceso **una sola vez por maniobra**. La decisión de si toca es de
        /// `Helpers/BacktrackCallout`; aquí solo se elige el texto: al entrar en pista se nombra la
        /// calle por la que se retrocede, y en la llegada el aviso es el corto de siempre.
        /// </summary>
        private void AnnounceBacktrack(RunwayEntry entry, bool withTaxiway)
        {
            string line = withTaxiway && !string.IsNullOrEmpty(entry.TaxiwayName)
                ? string.Format(_("Lnm_RunwayBacktrackTwy"), entry.RunwayName, entry.TaxiwayName)
                : string.Format(_("Lnm_RunwayBacktrack"), entry.RunwayName);

            _cb.Log?.Invoke(line, Theme.Warning);
            _cb.OsdMessage?.Invoke($"BACKTRACK  RWY {entry.RunwayName}", OsdSeverity.Warning);
        }

        internal void HandleTaxiPositionUpdate(
            double lat, double lon, double heading, string airport, bool isTaxiIn)
        {
            if (!_navDataService.IsAvailable || string.IsNullOrEmpty(airport)) return;

            Task.Run(() =>
            {
                var  entry     = _navDataService.FindRunwayEntry(airport, lat, lon, heading);
                bool onRunway  = entry != null;

                if (onRunway) { _pendingRunwayOnCount++;  _pendingRunwayOffCount = 0; }
                else         { _pendingRunwayOnCount = 0; _pendingRunwayOffCount++; }
                bool confirmedOnRunway  = onRunway  && _pendingRunwayOnCount  >= 2;
                bool confirmedOffRunway = !onRunway && _pendingRunwayOffCount >= 3;

                // **Un aviso de backtrack por maniobra** (`Helpers/BacktrackCallout`): la misma
                // entrada en pista no se anuncia dos veces. En el PIREP `ez9OqzRnYxbnGLR8` la misma
                // maniobra de la 17 salió a las 02:26:15 y a las 02:26:39 porque las dos ramas —salida
                // y llegada— llevaban su propia bandera y la fase cambió a `TaxiIn` con el avión aún
                // en la pista.
                bool announceBacktrack = _backtrack.ShouldAnnounce(
                    confirmedOnRunway, entry?.IsBacktrack == true);

                if (!isTaxiIn)
                {
                    if (confirmedOnRunway && !_wasOnRunwayForEntry)
                    {
                        _lastLoggedTaxiway   = null;
                        _lastHoldingShortRwy = null;
                        _lastTaxiPositionMsg = null;
                        _pendingTaxiway      = null;
                        _pendingTaxiwayCount = 0;
                        if (entry.IsBacktrack)
                        {
                            if (announceBacktrack) AnnounceBacktrack(entry, withTaxiway: true);
                        }
                        else
                        {
                            if (!string.IsNullOrEmpty(entry.TaxiwayName))
                                _cb.Log?.Invoke(string.Format(_("Lnm_RunwayEntered"), entry.RunwayName, entry.TaxiwayName), Theme.Takeoff);
                            else
                                _cb.Log?.Invoke(string.Format(_("Lnm_RunwayEnteredNoTwy"), entry.RunwayName), Theme.Takeoff);
                            _cb.OsdMessage?.Invoke($"ENTERING RWY {entry.RunwayName}", OsdSeverity.Warning);
                        }
                    }
                    _wasOnRunwayForEntry = confirmedOnRunway;
                }
                else
                {
                    if (confirmedOnRunway && announceBacktrack)
                    {
                        _lastLoggedTaxiway   = null;
                        _pendingTaxiway      = null;
                        _pendingTaxiwayCount = 0;
                        AnnounceBacktrack(entry, withTaxiway: false);
                    }
                    _wasOnRunwayForExit = confirmedOnRunway;
                    if (confirmedOffRunway && _wasOnRunwayForExit
                        && (DateTime.UtcNow - _lastRunwayVacatedTime).TotalSeconds > 30)
                    {
                        _lastRunwayVacatedTime = DateTime.UtcNow;
                        string twy = _navDataService.FindNearestTaxiway(airport, lat, lon, heading);
                        if (!string.IsNullOrEmpty(twy))
                            _cb.Log?.Invoke(string.Format(_("Lnm_RunwayVacated"), twy), Theme.Success);
                        else
                            _cb.Log?.Invoke(_("Lnm_RunwayVacatedNoTwy"), Theme.Success);
                        _cb.OsdMessage?.Invoke("RWY VACATED", OsdSeverity.Info);
                    }
                    _wasOnRunwayForExit = confirmedOnRunway;
                }

                if (!onRunway)
                {
                    string twy  = _navDataService.FindNearestTaxiway(airport, lat, lon, heading);
                    string next = _navDataService.FindNextIntersection(airport, lat, lon, heading);

                    if (!string.IsNullOrEmpty(twy))
                    {
                        if (twy != _lastLoggedTaxiway)
                        {
                            bool headingDiverged = true;
                            if (!string.IsNullOrEmpty(_lastLoggedTaxiway))
                            {
                                double curBrg = _navDataService.FindTaxiwaySegmentBearing(
                                    airport, _lastLoggedTaxiway, lat, lon);
                                if (!double.IsNaN(curBrg))
                                {
                                    double d1 = Math.Abs(heading - curBrg) % 360.0;
                                    if (d1 > 180.0) d1 = 360.0 - d1;
                                    double d2 = Math.Abs(heading - (curBrg + 180.0) % 360.0) % 360.0;
                                    if (d2 > 180.0) d2 = 360.0 - d2;
                                    headingDiverged = Math.Min(d1, d2) > TaxiwayChangeHeadingThreshold;
                                }
                            }

                            if (headingDiverged)
                            {
                                if (twy == _pendingTaxiway) _pendingTaxiwayCount++;
                                else { _pendingTaxiway = twy; _pendingTaxiwayCount = 1; }

                                if (_pendingTaxiwayCount >= 3)
                                {
                                    _pendingTaxiway      = null;
                                    _pendingTaxiwayCount = 0;
                                    _lastLoggedTaxiway   = twy;
                                    string msg = !string.IsNullOrEmpty(next)
                                        ? string.Format(_("Lnm_TaxiPosition"), twy, next)
                                        : string.Format(_("Lnm_TaxiwayChange"), twy);
                                    _lastTaxiPositionMsg = msg;
                                    _cb.Log?.Invoke(msg, Theme.Taxi);
                                }
                            }
                            else { _pendingTaxiway = null; _pendingTaxiwayCount = 0; }
                        }
                        else
                        {
                            _pendingTaxiway      = null;
                            _pendingTaxiwayCount = 0;
                            string msg = !string.IsNullOrEmpty(next)
                                ? string.Format(_("Lnm_TaxiPosition"), twy, next)
                                : string.Format(_("Lnm_TaxiwayChange"), twy);
                            if (msg != _lastTaxiPositionMsg)
                            {
                                _lastTaxiPositionMsg = msg;
                                _cb.Log?.Invoke(msg, Theme.Taxi);
                            }
                        }
                    }

                    if (!isTaxiIn)
                    {
                        var hp = _flightManager.CurrentGroundSpeed <= 1.5
                            ? _navDataService.FindHoldingPoint(airport, lat, lon, heading, _raasRunway)
                            : null;
                        if (hp != null && hp.RunwayName != _lastHoldingShortRwy)
                        {
                            _lastHoldingShortRwy = hp.RunwayName;
                            if (!string.IsNullOrEmpty(hp.TaxiwayName))
                                _cb.Log?.Invoke(string.Format(_("Lnm_HoldingShort"), hp.RunwayName, hp.TaxiwayName), Theme.Taxi);
                            else
                                _cb.Log?.Invoke(string.Format(_("Lnm_HoldingShortNoTwy"), hp.RunwayName), Theme.Taxi);
                        }
                        else if (hp == null && _lastHoldingShortRwy != null)
                        {
                            _lastHoldingShortRwy = null;
                        }
                    }
                }
            });
        }

        // ── NavData lookups ───────────────────────────────────────────────────────

        // ── RAAS: activación, avisos y guía giro a giro ───────────────────────────

        /// <summary>
        /// Enciende la guía con la pista y la ruta que eligió el piloto en el popup. La ruta es
        /// texto libre separado por espacios; si queda vacía, no hay guía (pero sí avisos de
        /// hold-short, que no dependen de la ruta).
        /// </summary>
        internal void StartTaxiGuidance(string airport, string runway, string routeText,
                                        bool raasEnabled, bool voiceEnabled, int volume)
        {
            _raasAirport        = airport;
            _raasRunway         = runway;
            _raasPlan           = TaxiRoutePlan.Parse(routeText);
            // Ruta nueva (o «cambiar ruta de rodaje (ATC)»): la progresión anterior no vale.
            _raasLastRouteIndex = -1;
            // La ruta que acaba de confirmar el piloto va al PIREP, en su campo personalizado: es la
            // única copia que sobrevive al log local, y la que NavData podrá agregar después.
            _flightManager.SendTaxiRouteFields(runway, routeText);
            _raasGuidanceActive = raasEnabled;
            _raas.ResetRouteState();

            ResolveRunwayThreshold(airport, runway, out double tLat, out double tLon);
            _raasThresholdLat = tLat;
            _raasThresholdLon = tLon;

            AppConfig.RaasVoiceEnabled = voiceEnabled;
            AppConfig.RaasVolume       = volume;
            RaasVoice.Log = msg => _cb.Log?.Invoke("⚠️ RAAS: " + msg, Theme.Warning);
            RaasVoice.Configure(raasEnabled && voiceEnabled, volume, AppConfig.Language);

            if (raasEnabled)
            {
                _cb.Log?.Invoke($"🎙️ GUÍA DE RODAJE: PISTA {runway}" +
                                (_raasPlan.Names.Count > 0 ? $"  VÍA {_raasPlan.ToText()}" : ""),
                                Theme.Taxi);
                if (voiceEnabled && !RaasVoice.Available)
                    _cb.Log?.Invoke("⚠️ RAAS: sin voz SAPI en este equipo — avisos solo en pantalla",
                                    Theme.Warning);
            }
        }

        internal void StopTaxiGuidance()
        {
            _raasGuidanceActive = false;
            _raasPlan           = null;
            _raas.ResetRouteState();
            RaasVoice.Cancel();
        }

        /// <summary>
        /// El piloto acaba de mover el interruptor «Taxi guidance» de Settings. Con la guía apagada
        /// hay que cortar la voz **ya encolada**: sin esto, apagar el ajuste en pleno rodaje dejaría
        /// sonar el aviso que estaba en la cola y el piloto oiría voz con la guía apagada. Los
        /// avisos nuevos no hacen falta cortarlos aquí: los filtra <see cref="EvaluateRaas"/>, que
        /// consulta <see cref="IsTaxiGuidanceActive"/> en cada sondeo.
        /// </summary>
        internal void OnTaxiGuidanceSwitchChanged(bool enabled)
        {
            if (!enabled) RaasVoice.Cancel();
        }

        /// <summary>
        /// ¿Hay guía de rodaje activa? Es el dato que decide la **cadencia de envío de posiciones en
        /// rodaje**: con guía, 5 s; sin ella, el valor configurado (ver
        /// <see cref="Helpers.UpdateIntervalPolicy"/>). Se lee en el momento de decidir, no se copia:
        /// así el reset de vuelo o un popup cancelado no dejan encendida una cadencia que ya no toca.
        /// **Y cuenta el interruptor del piloto** (`taxi_guidance_enabled`, el checkbox «Taxi
        /// guidance» de Settings): apagarlo con el avión rodando devuelve la traza a los 30 s de
        /// siempre en el acto, sin esperar a un cambio de fase, porque esta propiedad se consulta
        /// cada vez que se decide el intervalo.
        /// </summary>
        internal bool IsTaxiGuidanceActive => _raasGuidanceActive && AppConfig.TaxiGuidanceEnabled;

        /// <summary>
        /// Umbral de la pista elegida, para poder medir si el avión se acerca a ella. Sin dato
        /// (pista que no está en el dataset) se devuelve NaN y el motor decide por insistencia.
        /// </summary>
        private static void ResolveRunwayThreshold(string airport, string runway,
                                                   out double lat, out double lon)
        {
            lat = double.NaN;
            lon = double.NaN;
            try
            {
                var rwy = NavDataClient.GetRunways(airport)
                    .FirstOrDefault(r => string.Equals(r.Name, runway,
                                                       StringComparison.OrdinalIgnoreCase));
                if (rwy == null) return;
                lat = rwy.ThresholdLat;
                lon = rwy.ThresholdLon;
            }
            catch { }
        }

        /// <summary>Ruta sugerida por el grafo para una pista, desde donde está el avión ahora.</summary>
        internal string SuggestTaxiRoute(string airport, string runway) =>
            SuggestTaxiRoute(airport, runway, _flightManager?.CurrentLat ?? 0.0,
                                              _flightManager?.CurrentLon ?? 0.0);

        /// <summary>Ruta sugerida por el grafo para una pista, desde un punto concreto.</summary>
        internal string SuggestTaxiRoute(string airport, string runway, double lat, double lon)
            => SuggestTaxiRoutePlan(airport, runway, lat, lon).Text;

        /// <summary>
        /// La sugerencia **entera**, no solo su texto: además de la secuencia de calles trae la
        /// **polilínea ordenada** del camino, que es lo que hay que conservar para poder publicar la
        /// propuesta a NavData (su `planned`). El popup sigue usando el texto; el transporte usa la
        /// geometría.
        /// </summary>
        internal TaxiGraph.RouteSuggestion SuggestTaxiRoutePlan(
            string airport, string runway, double lat, double lon)
        {
            try
            {
                var rwy = NavDataClient.GetRunways(airport)
                    .FirstOrDefault(r => string.Equals(r.Name, runway,
                                                       StringComparison.OrdinalIgnoreCase));
                if (rwy == null) return new TaxiGraph.RouteSuggestion();
                // El destino es el **punto de espera** de esa pista, no su umbral: el umbral de
                // `/runways/` es de Navigraph y la red de calles del escenario de MSFS, y mezclarlos
                // metía 75 m de error en SKBO 14L (la ruta acababa en la calle `E`, que no existe en
                // las cartas). Si la pista no tiene punto publicado se mantiene el umbral: degradar
                // sin dato, no quedarse sin ruta.
                var access = HoldShortSelector.AccessPointFor(NavDataClient.GetHoldShorts(airport),
                                                              runway, rwy.ThresholdLat, rwy.ThresholdLon);
                double toLat = access?.Lat ?? rwy.ThresholdLat;
                double toLon = access?.Lon ?? rwy.ThresholdLon;
                return TaxiGraph.Suggest(TaxiSegments(airport),
                                         lat, lon, toLat, toLon);
            }
            catch { return new TaxiGraph.RouteSuggestion(); }
        }

        /// <summary>
        /// Publica en NavData la ruta **PROPUESTA** por el grafo como observación `planned`: es la
        /// **línea base** contra la que ellos quieren medir que su ruta propuesta «no empeora».
        ///
        /// **No es lo que el piloto escribe.** La ruta que el piloto teclea o edita en el popup sigue
        /// enviándose como hasta ahora al campo `Taxi Route` del PIREP
        /// (<see cref="FlightManager.SendTaxiRouteFields"/>, `source: typed` en su flujo); esto de
        /// aquí es lo que el cliente **ofreció**, con su geometría. Tampoco es la traza rodada, ni
        /// una observación de uso real: por eso el cuerpo **no lleva `source`** —ni `typed` ni
        /// `traced`—, solo el objeto `planned`.
        ///
        /// Va en segundo plano y **no puede tumbar el vuelo**: si falla, queda una línea en el log y
        /// no se reintenta (el envío es uno por vuelo). El `dataset_version` es el `version` (hash de
        /// nodos) que NavData publica en `/taxiway-joins/`; si la caché no lo tiene todavía viaja
        /// `null` —no se fabrica—. Los `node_ids` no se mandan: el grafo todavía funde nodos por
        /// proximidad (`useNodeIds = false`), así que no podemos afirmar una identidad de nodo que no
        /// estamos usando para enrutar.
        ///
        /// **Apagado por defecto** (`taxi_planned_observation_enabled`): su validador de ingesta
        /// rechaza hoy este cuerpo (`missing_stand`, `route_too_short`), así que no se publica
        /// hasta que exista su almacén `TaxiRoutePlanned`. Ver
        /// <see cref="TaxiPlannedObservationPolicy"/>.
        /// </summary>
        private void PublishPlannedRoute(string airport, string runway,
                                         TaxiGraph.RouteSuggestion proposal)
        {
            // ── POR QUÉ ESTO PUEDE QUEDARSE EN NADA ───────────────────────────────────────────
            // NavData (01/10/2026) nos dijo que su validador de ingesta **rechaza hoy** este
            // cuerpo por dos motivos exactos: **`missing_stand`** —el `planned` no lleva
            // `stand`— y **`route_too_short`** —`route` es obligatorio con **≥2 calles**, y la
            // propuesta **no** puede ir en `route`, va en `planned`—. Hasta que publiquen su
            // almacén propio (`TaxiRoutePlanned`, con su migración de MariaDB) y nos digan la
            // forma exacta, cada vuelo guiado mandaba una petición condenada: no rompía nada
            // (va en segundo plano y se registra una vez), pero era ruido en su log y en el
            // nuestro. `taxi_planned_observation_enabled` (apagado por defecto) la enciende
            // **sin recompilar** el día que el almacén exista. La salida es **antes** de
            // construir el cuerpo y de tocar `NavDataClient`: apagado, no se sale a la red.
            if (!TaxiPlannedObservationPolicy.ShouldPublish(
                    AppConfig.TaxiPlannedObservationEnabled,
                    proposal?.Found == true,
                    proposal?.Polyline?.Count ?? 0))
                return;

            string body;
            try
            {
                body = TaxiRouteObservation.Build(
                    airport,
                    runway,
                    proposal.Text,
                    proposal.Polyline,
                    NavDataClient.GetTaxiwayJoinsVersion(airport),
                    null,
                    DateTime.UtcNow);
            }
            catch { return; }

            Task.Run(async () =>
            {
                try
                {
                    bool ok = await NavDataClient.PostTaxiRouteObservationAsync(body);
                    _cb.Log?.Invoke(ok
                            ? $"📡 RUTA PROPUESTA ENVIADA A NavData: {airport} {runway}"
                            : $"⚠️ No se pudo enviar la ruta propuesta a NavData ({airport} {runway})",
                        ok ? Theme.Taxi : Theme.Warning);
                }
                catch { /* una observación no puede tumbar un vuelo que ya está rodando */ }
            });
        }

        /// <summary>
        /// Los segmentos de calle de NavData como grafo puro. Se mapea aquí, y no en el servicio,
        /// porque `TaxiGraph` es `internal` y `INavDataService` es público: exponer el tipo en la
        /// interfaz obligaría a hacerlo público solo por eso.
        /// </summary>
        /// <summary>
        /// El empalme publicado como arista del grafo, **con su confianza**. Sin copiarla quedaba en el
        /// valor por defecto (1,0) y el umbral de dos niveles (`TaxiGraph.ConfidenceFloor`) quedaba
        /// inerte: `A1|B` (0,30) y `G|D` (0,27) —los dos que **cruzan pista**— entraban como aristas
        /// firmes de la primera pasada. Es puro, para poder probarlo sin red: `TaxiConfidenceTests`.
        /// </summary>
        internal static TaxiGraph.Segment JoinToSegment(string taxiway, double confidence,
            double latA, double lonA, double latB, double lonB,
            long? nodeA = null, long? nodeB = null) => new TaxiGraph.Segment
        {
            Confidence = confidence,
            Name       = taxiway.Trim(),
            Lat1 = latA, Lon1 = lonA,
            Lat2 = latB, Lon2 = lonB,
            NodeA = nodeA, NodeB = nodeB,
        };

        private static List<TaxiGraph.Segment> TaxiSegments(string airport)
        {
            var result = new List<TaxiGraph.Segment>();
            try
            {
                foreach (var t in NavDataClient.GetTaxiways(airport))
                {
                    if (t == null || string.IsNullOrWhiteSpace(t.Name)) continue;
                    result.Add(new TaxiGraph.Segment
                    {
                        Name = t.Name.Trim(),
                        Lat1 = t.StartLat, Lon1 = t.StartLon,
                        Lat2 = t.EndLat,   Lon2 = t.EndLon,
                        NodeA = t.StartNodeId, NodeB = t.EndNodeId
                    });
                }

                // Y los empalmes curados como aristas: un empalme **ya es** una arista entre dos
                // nodos con una calle, que es exactamente lo que el grafo necesita. Es lo que puentea
                // los huecos que el escenario no modela (el `K2`→`K1` de SKBO, 76,0 m) sin devolver
                // al grafo la heurística de proximidad que se acaba de quitar.
                foreach (var j in NavDataClient.GetTaxiwayJoins(airport))
                {
                    if (j == null || string.IsNullOrWhiteSpace(j.Taxiway)) continue;
                    if (j.NodeA == 0L || j.NodeB == 0L) continue;
                    result.Add(JoinToSegment(j.Taxiway, j.Confidence, j.LatA, j.LonA, j.LatB, j.LonB, j.NodeA, j.NodeB));
                }
            }
            catch { }
            return result;
        }

        /// <summary>
        /// **El piloto pide cambiar la ruta de rodaje.** Es el caso real del ATC: se hace el pushback, se
        /// pone el freno, **se prepara el avión** y solo entonces se llama para pedir la autorización —así
        /// que la ruta que ATC da puede llegar minutos después del fin del empuje, y la que el piloto
        /// aceptó entonces ya no vale—. Aquí **manda el piloto**: se salta el «una vez por vuelo», se salta
        /// el filtro de «la ruta no cambió» (que existe para no repetir un aviso idéntico, no para bloquear
        /// un cambio deliberado) y se recalcula desde la posición actual. Lo que teclee es lo que guía y lo
        /// que viaja al PIREP, y en la base de rutas de NavData cuenta con **peso doble** (`typed`).
        /// </summary>
        internal void RequestTaxiRouteChange()
        {
            if (!AppConfig.RaasEnabled || _flightManager == null) return;
            RequestTaxiRoutePrompt("manual");
        }

        private void RequestTaxiRoutePrompt(string reason)
        {
            if (!AppConfig.RaasEnabled || _flightManager == null) return;

            // El popup sale al encender la luz de taxi o al entrar en TaxiOut. Después del
            // pushback puede salir **una segunda vez**: el avión ya no está en el puesto, y el
            // punto de inicio del rodaje decide qué calle se toma primero. Se pide desde el fin
            // del pushback (freno de parqueo puesto, avión parado: buen momento) o, si no hubo
            // pushback —puesto remoto—, al entrar en TaxiOut.
            bool manual = string.Equals(reason, "manual", StringComparison.Ordinal);
            bool first  = !_raasPromptShown;
            if (!manual)
            {
                if (!first && (_raasRepromptShown || !_raasGuidanceActive)) return;
                if (!first) _raasRepromptShown = true;
            }

            var plan = _flightManager.ActivePlan;
            string airport = plan?.Origin ?? _flightManager.CurrentAirport;
            if (string.IsNullOrEmpty(airport) || !_navDataService.IsAvailable) return;

            _raasPromptShown = true;

            double lat = _flightManager.CurrentLat;
            double lon = _flightManager.CurrentLon;
            string defaultRunway = plan?.OriginRunway ?? "";

            Task.Run(() =>
            {
                var runways = NavDataClient.GetRunways(airport)
                                          .Select(r => r.Name)
                                          .Where(n => !string.IsNullOrEmpty(n))
                                          .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                                          .ToList();
                if (runways.Count == 0) return;

                // La propuesta se calcula para la pista que el popup va a enseñar seleccionada, que
                // no siempre es la del OFP: si esa pista no está en el aeropuerto, cae a la primera.
                string shownRunway = runways.Contains(defaultRunway) ? defaultRunway : runways[0];
                var proposal = SuggestTaxiRoutePlan(airport, shownRunway, lat, lon);
                string suggested = proposal.Text;

                // Un segundo aviso que propone exactamente lo mismo es ruido: si el grafo no
                // cambia de idea con el punto de inicio nuevo, no hay nada que contar. Medido:
                // desde el puesto G49 y desde el fin de su pushback la propuesta es la misma.
                if (!first && !manual && TaxiRoutePlan.SameRoute(_raasSuggestedText, suggested)) return;

                if (first) _raasSuggestedText = suggested;
                else _cb.Log?.Invoke("🎙️ Nuevo punto de rodaje: ruta recalculada desde la posición actual",
                                     Theme.Taxi);

                var prompt = new TaxiRoutePrompt
                {
                    Icao          = airport,
                    DefaultRunway = shownRunway,
                    Reason        = reason,
                    Recalculated  = !first,
                    SuggestedRoute = suggested,
                    // La posición se lee al pulsar RECALCULAR, no al abrir el popup: si el piloto
                    // cambia de pista, la ruta se propone desde donde está en ese momento.
                    SuggestRoute   = rwy => SuggestTaxiRoute(airport, rwy)
                };
                prompt.Runways.AddRange(runways);

                // La ruta PROPUESTA se persiste **aquí**, al mostrarse el popup, y no cuando el
                // piloto confirma: lo que NavData quiere medir es su línea base —lo que el cliente
                // ofreció— contra la ruta buena, no lo que el piloto acabó tecleando. Si cambia de
                // pista dentro del popup, la propuesta publicada sigue siendo la que se le enseñó al
                // abrirlo. Una sola observación por vuelo: la primera propuesta que llega a
                // enseñarse (el flag también cubre que el primer intento se quedara sin pistas).
                if (!_plannedRouteSent)
                {
                    _plannedRouteSent = true;
                    PublishPlannedRoute(airport, shownRunway, proposal);
                }

                OnTaxiRoutePromptRequested?.Invoke(prompt);
            });
        }

        private void OnTaxiLightChanged(bool on)
        {
            // La luz de taxi es el gesto con el que el piloto dice «voy a rodar», pero **no es el
            // momento**: se enciende antes o durante el pushback, y ahí el avión todavía lo lleva el
            // remolque y el punto de inicio del rodaje no existe —el popup salía con el avión en el
            // puesto y la ruta se calculaba desde ahí—. Así que la luz **no abre** el popup mientras la
            // fase sea `Pushback`; si se enciende con el empuje ya terminado, sí.
            //
            // Con esto los tres caminos dejan el popup **después del pushback**: el propio fin del
            // empuje (freno de parqueo puesto en `Pushback`), esta luz ya con el avión libre, y —para un
            // puesto remoto, donde no hay pushback— entrar en `TaxiOut`, que la máquina de fases solo da
            // con movimiento sostenido confirmado.
            if (!on) return;

            var phase = _flightManager?.CurrentPhase ?? FlightPhase.Idle;
            if (phase == FlightPhase.Pushback) return;

            RequestTaxiRoutePrompt("taxi light");
        }

        private void EvaluateRaas(RawTelemetryData e)
        {
            // El interruptor del piloto (`taxi_guidance_enabled`) entra por `IsTaxiGuidanceActive`:
            // sin guía no se evalúa la ruta, no se dispara ningún aviso y no se pide voz. Se
            // consulta en cada sondeo de 1 Hz, así que apagarlo en Settings corta los avisos en el
            // acto aunque el avión ya esté rodando.
            if (!IsTaxiGuidanceActive || string.IsNullOrEmpty(_raasAirport)) return;

            var phase = _flightManager?.CurrentPhase ?? FlightPhase.Idle;
            bool taxiPhase = phase == FlightPhase.Pushback || phase == FlightPhase.TaxiOut
                          || phase == FlightPhase.TakeoffRoll || phase == FlightPhase.TaxiIn
                          || phase == FlightPhase.AfterLanding || phase == FlightPhase.Boarding;
            if (!taxiPhase) return;
            if (e.GroundSpeedKt > 60) return;      // despegue/aterrizaje: aquí no opinamos

            if ((DateTime.UtcNow - _lastRaasEval) < RaasInterval) return;
            _lastRaasEval = DateTime.UtcNow;

            try
            {
                string active  = _navDataService.FindNearestTaxiway(_raasAirport, e.Latitude,
                                                                    e.Longitude, e.HeadingDeg);
                bool   onRwy   = _navDataService.FindRunwayEntry(_raasAirport, e.Latitude,
                                                                 e.Longitude, e.HeadingDeg) != null;
                var    hs      = _navDataService.FindHoldingPoint(_raasAirport, e.Latitude,
                                                                  e.Longitude, e.HeadingDeg, _raasRunway);
                var guidance = _raasPlan != null && _raasPlan.Names.Count > 0
                    ? RaasAdvisor.ResolveGuidance(TaxiSegments(_raasAirport),
                                                  _raasPlan, e.Latitude, e.Longitude, active,
                                                  _raasLastRouteIndex)
                    : null;
                if (guidance != null && guidance.OnRoute)
                    _raasLastRouteIndex = guidance.IndexOnRoute;

                var callout = _raas.Evaluate(new RaasAdvisor.Inputs
                {
                    OnRunway               = onRwy,
                    GroundSpeedKt          = e.GroundSpeedKt,
                    HoldShortRunway        = hs?.RunwayName,
                    HoldShortDistanceM     = hs != null ? hs.DistanceM : double.NaN,
                    HeadingTowardHoldShort = hs?.HeadingToward ?? false,
                    HoldShortKey           = hs?.Key,
                    ActiveTaxiway          = active,
                    Guidance               = guidance,
                    DistanceToRunwayM      = double.IsNaN(_raasThresholdLat)
                        ? double.NaN
                        : GeoMath.DistanceNm(e.Latitude, e.Longitude,
                                             _raasThresholdLat, _raasThresholdLon)
                          * GeoMath.MetersPerNm
                }, DateTime.UtcNow);

                if (callout.Type == RaasCalloutType.None) return;

                string text = FormatCallout(callout);
                // El prefijo `🎙️ RAAS:` es el que `Helpers/AcarsLogMirror` reconoce para **no**
                // espejar esta línea al PIREP: el aviso ya viaja por `LogRaasCallout`, y espejarlo
                // otra vez lo registraba dos veces (PIREP `D0Wy9Pa7GNB5pYEo`: `RAAS: APPROACHING
                // RUNWAY 26` y `🛫 APPROACHING RUNWAY 26` en el mismo segundo, y lo mismo con los
                // otros tres avisos).
                _cb.Log?.Invoke("🎙️ RAAS: " + text, Theme.Taxi);
                _cb.OsdMessage?.Invoke(text.ToUpperInvariant(), OsdSeverity.Info);
                RaasVoice.Speak(text);
                // Y queda en el PIREP, con el prefijo `RAAS:`: hasta v0.9.16 los avisos solo existían
                // en el log local del piloto, así que no se podían auditar desde fuera.
                _flightManager.LogRaasCallout(text, e.Latitude, e.Longitude,
                                              (int)Math.Round(e.HeadingDeg));
            }
            catch { /* la guía nunca debe tumbar el hilo de telemetría */ }
        }

        private static string FormatCallout(RaasCallout c)
        {
            int m = (int)Math.Round(c.DistanceM / 10.0) * 10;   // «en 120 m», no «en 117 m»
            switch (c.Type)
            {
                case RaasCalloutType.HoldShortApproaching:
                    return string.Format(_("Raas_HoldShortApproaching"), c.Runway);
                case RaasCalloutType.HoldShortStop:
                    return string.Format(_("Raas_HoldShortStop"), c.Runway);
                case RaasCalloutType.OffRoute:
                    return string.Format(_("Raas_OffRoute"), c.Taxiway);
                case RaasCalloutType.RouteComplete:
                    return _("Raas_RouteComplete");
                case RaasCalloutType.TurnNow:
                    if (c.Side == TurnSide.Right)  return string.Format(_("Raas_TurnNowRight"), c.Taxiway);
                    if (c.Side == TurnSide.Left)   return string.Format(_("Raas_TurnNowLeft"), c.Taxiway);
                    return string.Format(_("Raas_TurnNowStraight"), c.Taxiway);
                case RaasCalloutType.TurnAhead:
                    if (c.Side == TurnSide.Right)  return string.Format(_("Raas_TurnAheadRight"), c.Taxiway, m);
                    if (c.Side == TurnSide.Left)   return string.Format(_("Raas_TurnAheadLeft"), c.Taxiway, m);
                    return string.Format(_("Raas_TurnAheadStraight"), c.Taxiway, m);
                default:
                    return "";
            }
        }

        private void LookupRunwayData(TouchdownData data)
        {
            string plannedDest = _flightManager.ActivePlan?.Destination;
            string airport     = _approachDestination ?? plannedDest;
            if (string.IsNullOrEmpty(airport)) return;

            string resolvedAirport = airport;

            var result = _navDataService.FindTouchdownRunway(
                airport, data.LatitudeDeg, data.LongitudeDeg, data.HeadingDeg);

            if (result == null)
            {
                // The airport the approach phase resolved (the planned destination, or an
                // alternate it committed to) doesn't match the touchdown position/heading.
                // The touchdown footprint is physical evidence, so try every other airport
                // that could plausibly be the real one before giving up.
                foreach (string candidate in TouchdownFallbacks(plannedDest, resolvedAirport))
                {
                    result = _navDataService.FindTouchdownRunway(
                        candidate, data.LatitudeDeg, data.LongitudeDeg, data.HeadingDeg);
                    if (result == null) continue;

                    airport = candidate;
                    break;
                }

                if (result == null)
                {
                    // **Esta línea SÍ es el camino vivo, no el NavMap retirado.** El prefijo `Lnm_`
                    // viene del flujo LittleNavMap (`lnm_db_path`, deprecated desde la 0.9.24),
                    // pero quien la emite es este método: cuando `FindTouchdownRunway` no resuelve
                    // la pista, la Capa 2 del payload sale `null` y phpVMS no puede situar el
                    // umbral ni el toque.
                    //
                    // Durante la 0.9.79–1.0.17 se leyó como «ruido de un flujo muerto» y por eso
                    // se dejó en depuración con el argumento de que el `heading 0°` delataba una
                    // llamada sin rumbo del NavMap. **El `heading 0°` era el defecto**: salía en
                    // los tres vuelos medidos (`JQZxdGR0vNamkZ9p`, `x4bm4zvZLN45jOPL`,
                    // `aXe8zaopRMv5x6bn`) porque el evento de toque llega antes de que exista la
                    // captura; está corregido en `OnTouchdownDetectedEvent`. Se mantiene en
                    // depuración: cuando vuelva a salir, será un vuelo sin pista resoluble, y el
                    // piloto no puede hacer nada con ello.
                    // **v0.9.80: además el texto perdió el `⚠️`.** `DebugLogPolicy` protege ese
                    // prefijo («nunca ocultar») y la marca explícita no puede saltárselo, así que
                    // la 0.9.79 seguía pintando la línea y no la prefijaba en el PIREP; con el
                    // texto sin icono, la depuración hace su trabajo.
                    _cb.LogDebug?.Invoke(
                        string.Format(_("Lnm_RunwayNotFound"), resolvedAirport, (int)data.HeadingDeg),
                        Theme.SecondaryText);
                    CheckFlownDistance(plannedDest);
                    return;
                }

                // Redirect the effective destination so QNH checks, the arrival parking
                // lookup and the filed PIREP all use the airport we just found on the
                // ground instead of the one the approach phase had resolved.
                _approachDestination = airport;
                _flightManager.SetEffectiveDestination(airport);
                _lastAlternateCandidateIcao = null;

                if (!airport.Equals(plannedDest, StringComparison.OrdinalIgnoreCase))
                {
                    _flightManager.SetDivertedAirport(airport);

                    double? divertedElevFt = _navDataService.GetAirportElevationFt(airport);
                    if (divertedElevFt.HasValue)
                        _flightManager.SetArrivalAirportElevation(divertedElevFt.Value);

                    _cb.Log?.Invoke(
                        string.Format(_("Lnm_ArrivalAirportMismatch"), plannedDest, airport),
                        Theme.Danger);
                    _cb.OsdMessage?.Invoke($"LANDED AT {airport} — NOT {plannedDest}", OsdSeverity.Critical);
                }
                else
                {
                    // Landed at the planned destination after all: drop any diversion flag
                    // still pointing at an alternate (and its elevation override) so the
                    // PIREP and the reference AGL come from the planned airport.
                    _flightManager.ClearDivertedAirport();
                }
            }

            _flightManager.SetRunwayTouchdownData(
                result.ThresholdDistanceFt, result.CenterlineDeviationFt, result.RunwayName,
                result.RunwayLengthFt, result.TrueHeadingDeg, result.OffsetThresholdFt,
                result.ThresholdElevationFt, result.EndElevationFt,
                result.TchFt, result.TchSource, result.TchUnavailable, result.GlideSlopeDeg);

            _cb.Log?.Invoke(
                string.Format(_("Lnm_TouchdownInfo"),
                    result.RunwayName,
                    (int)result.ThresholdDistanceFt,
                    (int)result.CenterlineDeviationFt,
                    TouchdownZoneText(result.ThresholdDistanceFt, result.RunwayLengthFt)),
                Theme.Success);

            CheckFlownDistance(plannedDest);
        }

        /// <summary>
        /// Airports to test against the touchdown footprint when the airport the approach
        /// phase resolved doesn't match, in order:
        /// <list type="number">
        /// <item>the departure airport — its NavData is always pre-loaded at flight start,
        /// and an aborted flight or short diversion lands back there;</item>
        /// <item>the last alternate the approach matcher proposed, which covers a genuine
        /// diversion whose approach was never a straight-in final (circling approach, short
        /// final) and therefore never passed the established-on-final gate;</item>
        /// <item>the planned destination, which the approach phase may have replaced with a
        /// diversion that turned out to be wrong.</item>
        /// </list>
        /// Duplicates (including the already-tried resolved airport) are skipped.
        /// </summary>
        private IEnumerable<string> TouchdownFallbacks(string plannedDest, string resolved)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(resolved)) seen.Add(resolved);

            string[] order =
            {
                _flightManager.ActivePlan?.Origin,
                _lastAlternateCandidateIcao,
                plannedDest,
            };

            foreach (string icao in order)
            {
                if (string.IsNullOrEmpty(icao)) continue;
                if (!seen.Add(icao)) continue;
                yield return icao;
            }
        }

        // Secondary heuristic: even when the runway matched the planned destination,
        // a flight that covered well under the planned distance likely never actually
        // reached it (e.g. it matched by coincidental heading alignment). Flag it for
        // manual review rather than silently filing a PIREP that looks legitimate.
        private void CheckFlownDistance(string plannedDest)
        {
            double plannedNm = _flightManager.PlannedDistanceNm;
            if (plannedNm <= 0) return;

            double actualNm = _flightManager.TotalDistanceKm * 0.539957;
            if (actualNm < plannedNm * 0.6)
            {
                _cb.Log?.Invoke(
                    string.Format(_("Lnm_DistanceMismatch"), actualNm.ToString("F0"), plannedNm.ToString("F0")),
                    Theme.Warning);
            }
        }

        private void LookupTakeoffRunwayData(string airport, double lat, double lon, double heading)
        {
            if (string.IsNullOrEmpty(airport)) return;
            var result = _navDataService.FindTakeoffRunway(airport, lat, lon, heading);
            if (result == null)
            {
                // **El mismo camino de depuración que el toque (v0.9.79).** Esta es la que hubiera
                // salido en el vuelo siguiente al `YxzZxO92Qnbxlqla`: la pista de salida del flujo
                // LittleNavMap no se encuentra y el piloto no puede hacer nada con la línea.
                // **La clave NO puede empezar por `⚠️`**: `DebugLogPolicy` protege ese prefijo y
                // una marca explícita sobre él no oculta nada — por eso los dos textos de «pista no
                // encontrada» lo perdieron en la 0.9.80. Sigue en el PIREP con `[DBG] `.
                _cb.LogDebug?.Invoke(
                    string.Format(_("Lnm_TakeoffRunwayNotFound"), airport, (int)heading),
                    Theme.SecondaryText);
                return;
            }
            _cb.Log?.Invoke(
                string.Format(_("Lnm_TakeoffInfo"),
                    result.RunwayName,
                    (int)result.ThresholdDistanceFt,
                    (int)result.CenterlineDeviationFt),
                Theme.Success);
        }

        internal void LoadApproachData(string airport, string runwayName)
        {
            if (string.IsNullOrEmpty(airport)) return;
            var ils      = _navDataService.GetIlsForRunway(airport, runwayName);
            var approach = _navDataService.GetApproachType(airport, runwayName);
            var fixes    = approach != null ? _navDataService.GetApproachFixes(airport, runwayName) : null;
            _flightManager?.SetApproachData(ils, approach, fixes);

            // Punto de mira durante la aproximación: 1 000 ft del umbral es donde debe tocar el
            // avión, y es la mitad de la regla del criterio «Touchdown Zone» (la otra mitad la pone
            // la longitud de la pista). Se dice al resolver la pista de llegada, que es el primer
            // momento en que se sabe cuál es. **Sin dato de longitud no se pinta nada**: el aviso no
            // puede inventarse una zona de toma.
            double runwayLengthFt = _navDataService.GetRunwayLengthFt(airport, runwayName);
            if (runwayLengthFt > 0 && !string.IsNullOrEmpty(runwayName))
            {
                _cb.OsdMessage?.Invoke(
                    string.Format(_("Osd_AimingPoint"),
                        (int)TouchdownZonePolicy.AimingPointFt, runwayName),
                    OsdSeverity.Info);
            }
        }

        private void LookupDepartureParking(string airport, double lat, double lon)
        {
            var spot = _navDataService.FindNearestParking(airport, lat, lon);
            if (spot != null)
                _cb.Log?.Invoke(string.Format(_("Lnm_DepartureParking"), spot.DisplayName), Theme.Taxi);
        }

        private void LookupArrivalParking(string airport, double lat, double lon)
        {
            var spot = _navDataService.FindNearestParking(airport, lat, lon);
            if (spot != null)
                _cb.Log?.Invoke(string.Format(_("Lnm_ArrivalParking"), spot.DisplayName), Theme.Success);
        }

        // ── Helpers ───────────────────────────────────────────────────────────────

        private string AglSuffix()
        {
            int agl = (int)(_flightManager?.CurrentAGL ?? 0);
            return agl > 50 ? $" ({agl} ft AGL)" : "";
        }

        /// <summary>
        /// **Por qué le puntúan lo que le puntúan.** La línea del aterrizaje dice dónde tocó; esto
        /// añade hasta dónde llegaba su zona de 0 puntos y **qué tramo le toca**, con las mismas
        /// constantes que usará `ScoringService` al filear (`TouchdownZonePolicy`), de modo que el
        /// piloto no descubre la penalización en el PIREP.
        ///
        /// Sin dato de longitud de pista se enseña el tramo de la regla de siempre **diciendo que no
        /// hay dato**: el número no se inventa y el piloto sabe que ese día el criterio no miró la
        /// pista.
        /// </summary>
        private static string TouchdownZoneText(double touchdownDistanceFt, double runwayLengthFt)
        {
            bool hasLength = TouchdownZonePolicy.HasRunwayLength(runwayLengthFt);
            return string.Format(
                _(hasLength ? "Lnm_TouchdownZone" : "Lnm_TouchdownZoneNoLength"),
                (int)TouchdownZonePolicy.ZeroBandFt(runwayLengthFt),
                TouchdownZonePolicy.PointsFor(touchdownDistanceFt, runwayLengthFt));
        }

        private static string GetPhaseName(FlightPhase phase)
        {
            switch (phase)
            {
                case FlightPhase.Boarding:     return "Boarding";
                case FlightPhase.TaxiOut:      return "TaxiOut";
                case FlightPhase.TakeoffRoll:  return "Takeoff";
                case FlightPhase.Climb:        return "Climbing";
                case FlightPhase.Enroute:      return "Cruise";
                case FlightPhase.Descent:      return "Descent";
                case FlightPhase.Approach:     return "Approach";
                case FlightPhase.AfterLanding: return "Landing";
                case FlightPhase.TaxiIn:       return "TaxiIn";
                case FlightPhase.OnBlock:      return "OnBlock";
                default:                       return "Other";
            }
        }

        }
}

