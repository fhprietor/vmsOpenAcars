using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using vmsOpenAcars.Core.Helpers;
using vmsOpenAcars.Db;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models;
using vmsOpenAcars.Models.NavData;
using vmsOpenAcars.Services;
using vmsOpenAcars.Services.Interfaces;
using vmsOpenAcars.UI;
using vmsOpenAcars.UI.Forms;
using static vmsOpenAcars.Helpers.L;

namespace vmsOpenAcars.Core.Flight
{
    public partial class FlightManager
    {
        private readonly IApiService _apiService;
        private readonly IWeatherService _weatherService;
        private readonly PositionValidator _positionValidator;
        private readonly FlightPhaseStateMachine _phaseMachine = new FlightPhaseStateMachine();
        private readonly ApproachValidator _approachValidator;
        private readonly TouchdownState        _td               = new TouchdownState();
        private readonly PenaltyState          _pen              = new PenaltyState();
        private readonly EngineStartMonitor    _engStartMonitor  = new EngineStartMonitor();
        private readonly ThrustReverserMonitor _reverserMonitor  = new ThrustReverserMonitor();
        private readonly FlightTimer      _timer = new FlightTimer();
        private string _currentAirport = "";
        private Pilot _activePilot;
        private SimbriefPlan _activePlan;
        private int _destinationElevation = 0;
        private double _totalDistanceKm = 0;
        private DateTime? _lastAirborneTime = null;
        private DateTime? _lastPositionTime = null;
        private (double lat, double lon)? _lastPosition = null;
        private double _currentPitch = 0;
        private double _currentBank = 0;
        private bool _isParkingBrakeSet;
        private bool _areEnginesOn;
        private bool _engStabilizedOsdFired;

        private double _initialFuel = 0;
        private double _totalFuelUsed = 0;
        private double _fuelAtTakeoffRoll = 0;
        private double _fuelAtTaxiInStart = 0;
        private double _groundAltitudeFeet = 0;

        /// <summary>
        /// **La referencia de llegada ya se activó y no se vuelve al origen.** Se enciende al entrar
        /// en `Descent`/`Approach` y no se apaga hasta el reset del vuelo: un `Approach → Climb` es
        /// un go-around sobre el **destino**, no un regreso al origen. Sin esto, el PIREP
        /// `0aNnVLMo8pxpbNPq` saltó de 395 a −1.076 ft en una muestra al pasar a `Climb` (la
        /// referencia pasó de VIAR 756 a UAAA 2.238) y el AGL viajó con el signo cambiado.
        /// </summary>
        private bool _arrivalReferenceActive;
        public int LastFlightScore { get; private set; } = 0;
        private int _apEngagedCounter = 0;
        private const int ApEngageDebounce = 6;
        // Simétrico al de enganche: cuántas muestras seguidas con la bandera a 0 antes de dar el AP
        // por desconectado (v0.9.51). Antes bastaba un frame.
        private int _apDisengagedCounter;
        // El umbral del motor único vive en `Helpers/SingleEngineTaxiPolicy.MinPercent`: estaba aquí
        // y duplicado en la comparación del rodaje de llegada, y ahora la regla está en un solo sitio.
        // Escritos desde Task.Run (TelemetryCoordinator.ReconfirmApproachRunway /
        // LookupRunwayData) y leídos desde el hilo de polling (BuildPhaseInput,
        // BuildScoreData) y desde el de UI (FilePirep). volatile garantiza que el hilo
        // lector vea el valor publicado y no una copia en caché de registro.
        private volatile string _effectiveDestination = null;
        private volatile string _divertedAirport = null;

        /// <summary>
        /// **El campo de llegada, con la posición del toque**, para lo que se comprueba después de
        /// aterrizar. Se publica como una referencia inmutable y `volatile` porque la escribe el
        /// hilo de telemetría (`RegisterTouchdown`) y la puede leer la UI al refrescar la base.
        /// Es la única coordenada de llegada que tenemos: el plan de SimBrief trae elevación pero
        /// no lat/lon, y la base del piloto todavía dice SKBO hasta que phpVMS la actualiza.
        /// Ver <see cref="PositionCheckPolicy"/>.
        /// </summary>
        private sealed class ArrivalPosition
        {
            internal readonly string Icao;
            internal readonly double Lat;
            internal readonly double Lon;

            internal ArrivalPosition(string icao, double lat, double lon)
            {
                Icao = icao; Lat = lat; Lon = lon;
            }
        }

        private volatile ArrivalPosition _arrivalPosition;

        /// <summary>
        /// **El vuelo ya se fileó.** Cierra la comprobación de posición: en el PIREP real
        /// `nROPdk4GxYY5AOy1` el aviso «DEBERÍAS ESTAR EN SKBO (95,4 NM)» salió **dos segundos
        /// después** de `PIREP filed`, con el avión en SKPE. Se limpia al empezar un vuelo.
        /// </summary>
        private volatile bool _pirepFiled;

        /// <summary>La pista de llegada resuelta por la aproximación, para no perderla al guardar.</summary>
        private volatile string _approachRunwayName;

        private const double UnknownElevation = double.NaN;

        // Elevación real del aeropuerto de llegada una vez confirmado un desvío.
        // Se guarda como su patrón de bits y se accede con Interlocked (double.NaN =
        // "sin dato") porque C# no permite `volatile` sobre double ni sobre long —solo
        // tipos de hasta 32 bits— y este campo se publica desde Task.Run mientras el hilo
        // de polling lo lee en cada ciclo de telemetría. Interlocked da escritura y
        // lectura atómicas de 64 bits más la barrera de memoria necesaria.
        private long _arrivalAirportElevationBits = BitConverter.DoubleToInt64Bits(UnknownElevation);

        private double ArrivalAirportElevationRaw
            => BitConverter.Int64BitsToDouble(Interlocked.Read(ref _arrivalAirportElevationBits));
        private bool _isNavOn, _isStrobeOn, _isTaxiLightOn, _isLandingLightOn, _isBeaconOn, _isSpoilersOn;
        private bool _pendingNavOn, _pendingBeaconOn, _pendingLandingOn, _pendingTaxiOn, _pendingStrobeOn, _pendingSpoilers;
        private DateTime _navPending, _beaconPending, _landingPending, _taxiPending, _strobePending, _spoilersPending;
        private bool _hotelModeActive;
        // Aeronaves con switch único beacon/strobe: encender strobes apaga beacon (DH8D Q400)
        private static readonly HashSet<string> BeaconStrobeSharedAircraft = new HashSet<string> { "DH8D" };

        // Debounce de las luces de cumplimiento. Convive con el hold de 2.5 s de
        // FsuipcService, pero NO son redundantes ni se suman: son dos cadenas paralelas
        // sobre el mismo dato crudo.
        //   · FsuipcService (2.5 s) debouncea solo la EMISIÓN de sus eventos
        //     *LightChanged, que se usan para log y anuncios de cabina.
        //   · Este (2.0 s) debouncea el ESTADO que consumen las penalizaciones
        //     (CheckPhaseEntryLights, beacon en CheckViolations, ApproachContext).
        // Los flags de RawTelemetryData son crudos: FsuipcService nunca los filtra, así
        // que sin esta capa el scoring se evaluaría contra el bitfield sin debouncear y
        // un parpadeo del sim (~1.6 s) penalizaría. Al revertir el valor antes de
        // cumplirse el plazo, el contador se descarta, que es justo el comportamiento
        // buscado. Mismo umbral que la capa de hardware para que ambas absorban el mismo
        // flicker.
        private const double LightDebounceSeconds = 2.5;
        private const double SpoilersDebounceSeconds = 1.5;
        private int _lastFlightTimeMinutesLogged = -1;
        private double _lastDistanceLogged = -1;

        #region Properties
        public double AircraftQnhMb { get; private set; }
        public string ApNavMode { get; private set; } = "HDG";
        public string ApVertMode { get; private set; } = "ALT";

        public string CurrentAirport
        {
            get => _currentAirport;
            private set { _currentAirport = value; OnAirportChanged?.Invoke(value); }
        }
        public double PlannedDistanceNm => _activePlan?.Distance ?? 0;
        /// <summary>
        /// **¿Se ha capturado algún toque en este vuelo?** Es la marca de «este avión ya está en el campo
        /// de llegada», y tiene dos propiedades que la hacen la buena: **sobrevive al touch-and-go** —que
        /// sólo rearma la geometría de pista y deja el `Fpm` para la puntuación— y se limpia con el
        /// vuelo.
        ///
        /// Hace falta porque la fase sí puede mentir: en el PIREP real `RBmrBApLOjWlYmO2` se quedó en
        /// `Climb` con el avión aparcado en el destino, y con la referencia colgada de la fase el AGL
        /// publicado salió de **264 ft** con el avión en el suelo.
        /// </summary>
        public bool HasTouchedDownThisFlight => _td.Fpm.HasValue;

        /// <summary>Elevación del campo de llegada: la real si el desvío ya se confirmó, si no la planeada.</summary>
        private double ArrivalElevationOrPlanned
            => double.IsNaN(ArrivalAirportElevationRaw) ? _activePlan.DestinationElevation
                                                        : ArrivalAirportElevationRaw;

        public double ReferenceAirportElevation
        {
            get
            {
                if (_activePlan == null) return 0;

                // **Ya aterrizó: el campo de debajo es el de llegada, diga lo que diga la fase.** Sin
                // esto, una fase equivocada (el `Climb` del PIREP `RBmrBApLOjWlYmO2`) devolvía la
                // elevación del **origen** y fabricaba un AGL de 264 ft con el avión aparcado.
                if (HasTouchedDownThisFlight) return ArrivalElevationOrPlanned;

                // **Go-around: se sigue sobre el destino.** Una vez que el vuelo entró en la
                // llegada, la referencia no vuelve al origen; el `Climb` es la maniobra, no otro
                // campo. Sin esto, el AGL del go-around se calcula contra el aeródromo de salida.
                if (_arrivalReferenceActive) return ArrivalElevationOrPlanned;

                switch (CurrentPhase)
                {
                    case FlightPhase.Descent:
                    case FlightPhase.Approach:
                    case FlightPhase.Landing:
                    case FlightPhase.AfterLanding:
                    case FlightPhase.TaxiIn:
                    case FlightPhase.OnBlock:
                    case FlightPhase.Arrived:
                    case FlightPhase.Completed:
                        // Elevación real del aeropuerto de llegada si el desvío ya se
                        // confirmó; si no, la planeada del destino.
                        return ArrivalElevationOrPlanned;
                    default:
                        return _activePlan.OriginElevation;
                }
            }
        }
        /// <summary>
        /// **El AGL que va a la traza**, o `null` si no hay datum conocido. Es distinto de
        /// <see cref="CurrentAGL"/> a propósito: `CurrentAGL` tiene que devolver un número para las
        /// transiciones de fase y fuerza 0 en tierra; la traza no puede forzar 0 (el 0 del toque es
        /// un cierre, no una medida) ni inventar un datum. Si el plan es de una licitación o se
        /// retomó, `HasDestinationElevation`/`HasOriginElevation` son falsos y aquí sale `null`.
        /// </summary>
        public double? TraceAglFt
        {
            get
            {
                double? reference = ReferenceElevationForTrace;
                return reference.HasValue ? CurrentAltitude - reference.Value : (double?)null;
            }
        }

        /// <summary>
        /// La referencia del AGL de la traza, o `null` si el plan no la trae. Un desvío confirmado
        /// manda sobre el plan; una llegada ya activada usa el destino aunque la fase sea `Climb`
        /// (go-around); fuera de la llegada, el origen.
        /// </summary>
        private double? ReferenceElevationForTrace
        {
            get
            {
                if (_activePlan == null) return null;
                if (ArrivalAirportElevationFt.HasValue) return ArrivalAirportElevationFt.Value;

                bool arrival = HasTouchedDownThisFlight || _arrivalReferenceActive ||
                               CurrentPhase == FlightPhase.Descent ||
                               CurrentPhase == FlightPhase.Approach ||
                               CurrentPhase == FlightPhase.Landing ||
                               CurrentPhase == FlightPhase.AfterLanding ||
                               CurrentPhase == FlightPhase.TaxiIn ||
                               CurrentPhase == FlightPhase.OnBlock ||
                               CurrentPhase == FlightPhase.Arrived ||
                               CurrentPhase == FlightPhase.Completed;

                return arrival
                    ? (_activePlan.HasDestinationElevation ? _activePlan.DestinationElevation : (double?)null)
                    : (_activePlan.HasOriginElevation      ? _activePlan.OriginElevation      : (double?)null);
            }
        }

        public bool IsApproachStabilized
        {
            get
            {
                if (CurrentPhase != FlightPhase.Approach &&
                    CurrentPhase != FlightPhase.Landing) return false;

                double agl = CurrentAltitude - ReferenceAirportElevation;
                if (agl > 1000) return true;   // por encima del gate — aún no aplica

                // Misma ventana que el gate de scoring, y **de la misma fuente**: antes estaba fijada
                // a 100–160 kt y el indicador STABLE/UNSTABLE de la UI podía marcar estable un avión
                // que el gate habría penalizado (y al revés en una aeronave ligera). Desde v0.9.71 el
                // gate usa el Vref del plan cuando lo hay ([Vref − 5, Vref + 15]) y la tabla por tipo
                // cuando no; leerlas de sitios distintos volvería a separar el indicador del −5.
                var (vappMin, vappMax) = ApproachSpeedWindow.For(
                    _approachValidator.VrefKt, _approachValidator.AircraftIcao);
                bool speedOk = CurrentIndicatedAirspeed >= vappMin &&
                               CurrentIndicatedAirspeed <= vappMax;
                bool vsOk = CurrentVerticalSpeed >= -1000 &&
                            CurrentVerticalSpeed <= -100;
                bool bankOk = Math.Abs(_currentBank) <= 7.0;
                bool pitchOk = _currentPitch >= -2.5 && _currentPitch <= 10.0;
                bool gearOk = IsGearDown;
                // El mismo umbral que el gate de scoring, en la escala única (`Helpers/FlapsScale`):
                // el 50 % no se mueve —sigue siendo «medio recorrido de flaps»— y en el ATR el detente
                // de 30 vale el 100 % de ese recorrido.
                bool configOk = CurrentFlapsPosition >= FlapsScale.StabilizedMinPercent;

                return speedOk && vsOk && bankOk && pitchOk && gearOk && configOk;
            }
        }
        public double TotalDistanceKm => _totalDistanceKm;
        public double CurrentLat { get; private set; }
        public double CurrentLon { get; private set; }
        public double CurrentHeading { get; private set; }
        public double TouchdownLat        => _td.Lat;
        public double TouchdownLon        => _td.Lon;
        /// <summary>
        /// **La posición y el rumbo del primer contacto**, los que captura `RegisterTouchdown` en el
        /// instante del toque. La necesita `LookupRunwayData`: el evento de FSUIPC puede llegar
        /// **después de la rodadura** (en `nELjXrV8mvZg2PZK`, 02:41:26 frente al toque de las
        /// 02:40:53: 33 s), y su posición ya no está en el footprint de la pista, así que
        /// `FindTouchdownRunway` devolvía null y los cinco campos de la Capa 2 se quedaban sin
        /// umbral, TCH ni senda.
        /// </summary>
        public double TouchdownHeadingDeg => _td.HeadingDeg;
        public int CurrentIndicatedAirspeed { get; private set; }
        public int CurrentAltitude { get; private set; }
        public int CurrentVerticalSpeed { get; private set; }
        public int?   TouchdownFpm          => _td.Fpm;
        /// <summary>True when a touchdown was actually captured this flight.</summary>
        public bool   TouchdownDataCaptured => _td.Captured && _td.Fpm.HasValue;
        public double TouchdownDistanceFt   => _td.DistanceFt;
        public double TouchdownCenterlineFt => _td.CenterlineDeviationFt;
        public string TouchdownRunwayName   => _td.RunwayName;

        /// <summary>
        /// **La pista de llegada que ya se conocía antes del toque**, aunque la geometría de la
        /// toma no se haya podido resolver. En el PIREP real `nROPdk4GxYY5AOy1` el log sabía la
        /// pista desde `02:56:46 APPROACH CAPTURE: RWY 08` y `02:58:27 FLARE TRACK START: RWY 08`,
        /// pero al guardar el vuelo salió `RWY ` **vacía** porque `LookupRunwayData` no rellenó la
        /// geometría. La pista no se pierde cuando ya se tenía: ver `Helpers/LandingRunway`.
        /// </summary>
        public string ApproachRunwayName    => _approachRunwayName;

        /// <summary>
        /// Publica la pista de llegada resuelta por la aproximación (la que usan el log de captura
        /// y el hold-short). Vive en `FlightManager` y no solo en `TelemetryCoordinator` porque el
        /// registro del vuelo se guarda después de `FilePirep`, cuando ese coordinador ya soltó su
        /// umbral al salir de la aproximación.
        /// </summary>
        public void SetApproachRunway(string runwayName)
            => _approachRunwayName = string.IsNullOrWhiteSpace(runwayName) ? null : runwayName.Trim();
        /// <summary>Longitud de la pista de la toma, en pies; **0 = sin dato** (la puntuación
        /// «Touchdown Zone» degrada entonces a la regla de siempre).</summary>
        public double TouchdownRunwayLengthFt => _td.RunwayLengthFt;

        /// <summary>Rumbo **VERDADERO** del eje de la pista de la toma; **null = sin dato**. Es el
        /// eje contra el que se descomponen las componentes del viento del aterrizaje.</summary>
        public double? TouchdownRunwayTrueHeadingDeg => _td.RunwayTrueHeadingDeg;

        /// <summary>
        /// Umbral desplazado de la pista de la toma, en pies: **`0` es un valor** (alineado) y
        /// **`null` es «no se resolvió la pista»**. Va al payload como `offset_threshold_ft` para
        /// que phpVMS alinee la traza del flare con una **resta** en vez de deduciéndolo.
        /// </summary>
        public double? TouchdownOffsetThresholdFt => _td.OffsetThresholdFt;

        /// <summary>Elevación del umbral legal de la pista de la toma; `null` sin pista resuelta.</summary>
        public double? TouchdownThresholdElevationFt => _td.ThresholdElevationFt;

        /// <summary>Elevación del extremo opuesto (pista recíproca); `null` sin dato.</summary>
        public double? TouchdownEndElevationFt => _td.EndElevationFt;

        /// <summary>TCH derivado por NavData; `null` cuando <see cref="TouchdownTchUnavailable"/> lo explica.</summary>
        public double? TouchdownTchFt => _td.TchFt;

        /// <summary>`derived` cuando hay TCH; `null` cuando no.</summary>
        public string TouchdownTchSource => _td.TchSource;

        /// <summary>El motivo por el que no hay TCH; `null` cuando lo hay.</summary>
        public string TouchdownTchUnavailable => _td.TchUnavailable;

        /// <summary>Ángulo de la senda publicada (ILS); `null` si no hay ILS.</summary>
        public double? TouchdownGlideSlopeDeg => _td.GlideSlopeDeg;
        public double TouchdownGForce       => _td.GForce;

        /// <summary>
        /// **Congela el toque para el informe del vuelo.** Lo llama
        /// `AcarsReporter.SnapshotLandingRecord` al copiar el registro —después del último
        /// aterrizaje y antes de `FilePirep`—, y a partir de ahí la puntuación y el payload leen
        /// esa misma lectura en vez del toque vivo, que un rearme del detector puede sobrescribir.
        /// Motivo y medidas: `TouchdownState.FrozenTouchdown`.
        /// </summary>
        public void FreezeTouchdownForReport() => _td.FreezeIfNeeded();

        /// <summary>
        /// El toque que se **publica** (payload) y el que se **puntúa**: la lectura congelada del
        /// informe, o el toque vivo si nadie la congeló (el registro por pantalla, que no filea).
        /// </summary>
        private TouchdownState.FrozenTouchdown TouchdownForReport => _td.Frozen ?? _td.FreezeIfNeeded();

        public int  OverspeedCount               => _approachValidator.OverspeedCount;
        public int  OverspeedPenaltyCount        => _approachValidator.OverspeedPenaltyCount;
        public int  LightsViolationCount         => _approachValidator.LightsViolationCount;
        public int  StabilizedApproachDeductions => _approachValidator.StabilizedDeductions;
        public int  QnhViolationCount            => _approachValidator.QnhViolations;
        public bool IsOfflineFlight              => _pen.IsOfflineFlight;
        public bool DepartedLate                 => _pen.DepartedLate;
        public int  ProcedureSpdViolations       => _pen.ProcedureSpdViolations;
        public int  LocalizerViolations          => _approachValidator.LocalizerViolations;
        public bool BelowMinimums                => _approachValidator.BelowMinimums;
        public Func<bool> IsOnAtcFrequency
        {
            get => _approachValidator.IsOnAtcFrequency;
            set => _approachValidator.IsOnAtcFrequency = value;
        }
        public FlightPhase CurrentPhase => _phaseMachine.CurrentPhase;
        public int CurrentGroundSpeed { get; private set; }
        public double CurrentFuel { get; private set; }
        public bool IsOnGround { get; private set; }
        public string ActivePirepId { get; private set; } = "";
        public RawTelemetryData LastRawData { get; private set; }
        public DateTime FlightStartTime { get; private set; }
        public Pilot ActivePilot => _activePilot;
        public SimbriefPlan ActivePlan => _activePlan;
        public bool IsSimulatorConnected { get; private set; }
        public ValidationStatus PositionValidationStatus { get; private set; }
        public int CurrentTransponder { get; private set; }
        public bool AutopilotEngaged { get; private set; }
        public DateTime SimTime { get; private set; }
        public double RadarAltitude { get; private set; }
        public int PositionOrder { get; private set; }
        public double InitialFuel => _initialFuel;
        public double TotalFuelUsed => _totalFuelUsed;
        public bool IsBlockOffRecorded => _timer.BlockOffRecorded;
        public bool IsTimerStarted     => _timer.IsTimerStarted;
        public bool IsParkingBrakeSet => _isParkingBrakeSet;
        public bool AreEnginesOn => _areEnginesOn;

        /// <summary>
        /// **El aviso de ruta del prefile**, o `null` si no hay nada que avisar. Llega en la respuesta
        /// de `POST /api/pireps/prefile` (`route_warning`) y significa que la ruta planificada cruza
        /// un espacio aéreo **restringido o prohibido**. Es el aviso que llega **antes de despegar**,
        /// que es cuando el piloto todavía puede corregir el plan: el caso que lo motiva es el vuelo
        /// 863 (SKBO–KATL), que se metió en SKR11 / BARRANQUILLA y solo se detectó en vuelo.
        ///
        /// El prefile **nunca falla por esto** y el servidor no bloquea la conexión: bloquear, si se
        /// bloquea, es decisión de la UI (<see cref="ViewModels.MainViewModel"/>).
        /// </summary>
        public RouteWarning RouteWarning { get; private set; }

        /// <summary>
        /// El piloto **vio el aviso y decidió volar**. Es lo que se manda al PIREP como
        /// `fields.route_ack = 1`: deja constancia de que fue advertido, y cambia por completo la
        /// revisión posterior del vuelo. Sin aviso no se pone nunca, así que un `1` sin
        /// <see cref="RouteWarning"/> no puede existir.
        /// </summary>
        public bool RouteAcknowledged { get; private set; }

        /// <summary>
        /// Anota el acuse del aviso de ruta. Lo llama la UI cuando el piloto elige «he revisado la
        /// ruta»; el registro de la decisión y el texto que lee el piloto son de la UI.
        ///
        /// <paramref name="warning"/> es el aviso que se le enseñó. Se pasa porque puede ser el de la
        /// comprobación **local** del cliente aunque el servidor no haya avisado (sin `simbrief_id`,
        /// o sin poder bajar el OFP): el piloto lo vio igual, así que el acuse del PIREP también
        /// cubre ese caso. Sin ningún aviso no se apunta nada.
        /// </summary>
        public void AcknowledgeRouteWarning(RouteWarning warning = null)
        {
            if (warning != null) RouteWarning = warning;
            if (RouteWarning == null) return;

            RouteAcknowledged = true;
        }

        /// <summary>
        /// Zonas **acotadas** (prohibida, restringida, peligrosa) dentro de cuyas límites verticales
        /// entró el avión en este vuelo. Cada entrada es una invasión y, si hay alguna, el PIREP se
        /// filea como `PENDING` para que pase por revisión (`Helpers/PirepStatePolicy`).
        ///
        /// **No depende de los avisos del OSD**: el piloto puede apagar los avisos de espacio aéreo en
        /// pantalla y la invasión se registra igual. El registro del vuelo y el mapa tampoco cambian.
        ///
        /// **`Danger` no cuenta** desde v0.9.73 (`Helpers/AirspaceViolationPolicy`): es una
        /// advertencia, no una prohibición. En la auditoría de los 10 PIREPs que el cliente marcó, 2
        /// eran `Danger`.
        /// </summary>
        public int AirspaceViolations { get; private set; }

        /// <summary>Última invasión registrada, como `RESTRICTED SKP35`, para el registro y el PIREP.</summary>
        public string AirspaceViolationDetail { get; private set; } = "";

        /// <summary>
        /// Anota una invasión. Se llama desde el handler de `OnAirspaceAlert`, que es el que dispara
        /// el servicio **solo** cuando el avión está dentro del polígono Y por debajo del techo:
        /// sobrevolar por encima no es invadir.
        ///
        /// **`Danger` no entra aquí** (`AirspaceViolationPolicy`): su aviso se pinta y se locuta, pero
        /// no manda el PIREP a revisión. La comprobación se hace también aquí, no solo en el
        /// llamante, para que cualquier camino nuevo que registre una alerta herede la regla.
        /// </summary>
        public void RegisterAirspaceViolation(string type, string icao)
        {
            if (!AirspaceViolationPolicy.IsViolation(type)) return;

            AirspaceViolations++;
            AirspaceViolationDetail = $"{(type ?? "").ToUpperInvariant()} {icao}".Trim();
        }

        /// <summary>
        /// El veredicto del rodaje **de salida**, con sus cifras. Lo consume el registro del
        /// aterrizaje (`AcarsReporter.SnapshotLandingRecord`) para que la base local guarde lo mismo
        /// que decidió la bonificación: la regla se evalúa en un solo sitio
        /// (<see cref="SingleEngineTaxiPolicy"/>) y aquí no se recalcula nada.
        /// </summary>
        internal SingleEngineTaxiVerdict TaxiOutSingleEngineVerdict()
            => SingleEngineTaxiPolicy.Evaluate(
                _pen.TaxiOutMovingSeconds, _pen.TaxiOutSingleEngineSeconds, _pen.BothEnginesRunning);

        /// <summary>El veredicto del rodaje **de llegada**, con sus cifras. Ver el de salida.</summary>
        internal SingleEngineTaxiVerdict TaxiInSingleEngineVerdict()
            => SingleEngineTaxiPolicy.Evaluate(
                _pen.TaxiInMovingSeconds, _pen.TaxiInSingleEngineSeconds, _pen.BothEnginesRunning);

        public bool HasSimulatorData { get; private set; }

        public double CurrentAGL
        {
            get
            {
                if (IsOnGround) return 0;
                switch (CurrentPhase)
                {
                    case FlightPhase.Enroute:
                        return Math.Max(0, CurrentAltitude - _groundAltitudeFeet);
                    default:
                        return CurrentAltitude - ReferenceAirportElevation;
                }
            }
        }

        public bool IsGearDown { get; private set; }
        public double CurrentFlapsPosition { get; private set; }
        public string FlapsLabel { get; private set; } = "UP";
        public bool AreSpoilersDeployed { get; private set; }
        public string AutobrakeSetting { get; private set; } = "RTO";
        public bool IsNavLightOn { get; private set; }
        public bool IsBeaconLightOn { get; private set; }
        public bool IsLandingLightOn { get; private set; }
        public bool IsTaxiLightOn { get; private set; }
        public bool IsStrobeLightOn { get; private set; }
        public float N1_1 { get; private set; }
        public float N1_2 { get; private set; }
        #endregion

        #region Events

        public event Action<string> OnPhaseChanged;
        public event Action<FlightPhase> PhaseChanged;
        public event Action<string> OnAirportChanged;
        public event Action<string, Color> OnLog;
        public event Action<string, OsdSeverity> OnOsdMessage;
        public event Action<ValidationStatus> OnPositionValidated;
        public event Action<int, double, double, double> OnLandingDetected;
        public event Action OnBlockDetected;
        public event Action<int, int, int> OnTakeoffDetected;
        public event Action<double, double, double, string, bool> OnTaxiPositionUpdate;

        #endregion

        public FlightManager(IApiService apiService, IWeatherService weatherService)
        {
            _apiService = apiService;
            _weatherService = weatherService;
            _positionValidator = new PositionValidator();
            PositionValidationStatus = new ValidationStatus();
            _approachValidator = new ApproachValidator(BeaconStrobeSharedAircraft);
            _approachValidator.SetWeatherService(weatherService);
            WirePhaseMachine();
            WireApproachValidator();
        }

        /// <summary>
        /// Una linea con el estado **crudo** del panel del avion: banderas del piloto automatico,
        /// carteles de cabina y selector de autobrake. Se escribe al entrar en crucero y en aproximacion,
        /// y su unico fin es saber que publica cada addon antes de afinar umbrales (`AutopilotPanel`,
        /// `AutobrakeSelector`, `SignalAvailability`).
        /// </summary>
        private void LogPanelDiagnostics(FlightPhase phase)
        {
            var d = LastRawData;
            if (d == null) return;

            string cabin = string.IsNullOrEmpty(d.CabinPanel)
                ? $"CAB cint={(d.SeatbeltSignOn ? 1 : 0)} nofum={(d.NoSmokingSignOn ? 1 : 0)}"
                  + $" publicado={(d.CabinSignsAvailable ? "si" : "no")}"
                : d.CabinPanel;
            string abrk  = $"ABRK {d.AutobrakeSetting} act={(d.AutobrakeActuating ? 1 : 0)}"
                         + $" publicado={(d.AutobrakeAvailable ? "si" : "no")}";

            OnLog?.Invoke($"🛠 {phase}: {d.ApPanel} hdgBug={d.ApHeadingBugDeg}° · {cabin} · {abrk}",
                          Theme.SecondaryText);
        }

        private void WirePhaseMachine()
        {
            _phaseMachine.OnTransitioned += (from, to) =>
            {
                if (to != FlightPhase.Idle)
                    OnLog?.Invoke(_("Log_Phase" + to), Theme.MainText);
                PhaseChanged?.Invoke(to);
                OnPhaseChanged?.Invoke(to.ToString());

                // La llegada se activa una vez y no se desactiva hasta el reset: un go-around
                // (`Approach → Climb`) sigue siendo el mismo destino, no el origen.
                if (to == FlightPhase.Descent || to == FlightPhase.Approach ||
                    to == FlightPhase.Landing || to == FlightPhase.AfterLanding ||
                    to == FlightPhase.TaxiIn || to == FlightPhase.OnBlock ||
                    to == FlightPhase.Arrived || to == FlightPhase.Completed)
                {
                    _arrivalReferenceActive = true;
                }

                CheckProcedureAtPhaseEntry(to);

                // Diagnóstico del panel (vuelo de afinamiento): **una** línea al entrar en subida y otra
                // en aproximación con lo que el addon publica de verdad —banderas del AP, carteles de
                // cabina y selector de autobrake—. Es lo que decide si los offsets responden o si hay
                // que degradar a «sin dato» en vez de seguir suponiendo.
                if (to == FlightPhase.Enroute || to == FlightPhase.Approach)
                    LogPanelDiagnostics(to);

                // AfterLanding→TaxiIn: log trip fuel, record taxi-in start fuel
                if (to == FlightPhase.TaxiIn)
                {
                    if (_fuelAtTakeoffRoll > 0)
                    {
                        double tripFuel = _fuelAtTakeoffRoll - CurrentFuel;
                        if (tripFuel > 0)
                            OnLog?.Invoke(_("Log_FuelTrip", (int)Math.Round(tripFuel)), Theme.MainText);
                    }
                    _fuelAtTaxiInStart = CurrentFuel;
                }

                // phpVMS status update — AfterLanding uses "LAN" (touchdown); others via helper
                if (to != FlightPhase.OnBlock && to != FlightPhase.Completed)
                {
                    string code = to == FlightPhase.AfterLanding
                        ? "LAN"
                        : FlightPhaseHelper.GetStatusCode(to);
                    Task.Run(() => UpdatePirepStatus(code));
                }
            };

            _phaseMachine.OnTakeoffDetected  += (gs, alt, vs) => OnTakeoffDetected?.Invoke(gs, alt, vs);
            _phaseMachine.OnTaxiPositionUpdate += (lat, lon, hdg, ap, isTaxiIn) =>
                OnTaxiPositionUpdate?.Invoke(lat, lon, hdg, ap, isTaxiIn);

            _phaseMachine.OnTouchdownDetected += vs => RegisterTouchdown(vs);

            _phaseMachine.OnBlockOffNeeded += () => Task.Run(() => UpdateBlockOffTime());

            // El cierre del vuelo vive en un método y no en la lambda porque **hay dos caminos** que
            // tienen que hacer exactamente lo mismo: la detección (parado 90 s con los motores
            // apagados) y el cierre manual del piloto (`ForceOnBlock`, ver la Ola 0 y el PIREP
            // `RBmrBApLOjWlYmO2`).
            _phaseMachine.OnBlockOnDetected += CompleteBlockOn;

            _phaseMachine.OnApproachGateReset += () => _approachValidator.ResetGate();

            _phaseMachine.OnTouchAndGo += () =>
            {
                _td.ResetRunwayData();
                _approachValidator.ResetApproachData();
            };

            _phaseMachine.OnLog       += (msg, color) => OnLog?.Invoke(msg, color);
            _phaseMachine.OnOsdMessage += (msg, sev)  => OnOsdMessage?.Invoke(msg, sev);
        }

        private void WireApproachValidator()
        {
            _approachValidator.OnLog        += (msg, color) => OnLog?.Invoke(msg, color);
            _approachValidator.OnOsdMessage += (msg, sev)   => OnOsdMessage?.Invoke(msg, sev);
        }

        #region Private Methods

        /// <summary>
        /// Aplica debounce a un estado booleano: solo acepta un cambio de estado
        /// después de que haya sido estable durante el tiempo especificado.
        /// </summary>
        private static void DebounceState(bool raw, ref bool stable, ref bool pending, ref DateTime pendingSince, double debounceSeconds)
        {
            if (raw == stable) { pending = stable; return; }
            if (raw != pending) { pending = raw; pendingSince = DateTime.UtcNow; return; }
            if ((DateTime.UtcNow - pendingSince).TotalSeconds >= debounceSeconds)
                stable = pending;
        }

        /// <summary>
        /// Verifica compliance de procedimientos al entrar en una nueva fase.
        /// Penaliza y logea cada violación encontrada.
        /// Se llama una sola vez por transición de fase.
        /// </summary>
        private void CheckProcedureAtPhaseEntry(FlightPhase newPhase)
        {
            _approachValidator.CheckPhaseEntryLights(newPhase, _isNavOn, _isTaxiLightOn, _isStrobeOn, _isLandingLightOn);

            // 1.0.11: si la fase vuelve a TAXI OUT habiendo cobrado luces de un `TakeoffRoll`, ese
            // despegue no existio: el avion solo rodo rapido por una calle. Se devuelve lo cobrado y
            // se re-arma la comprobacion para el despegue de verdad. Caso real: el 777F de SKBO del
            // 03/12/2026, con +-10 pts falsos por rodar a 32 kt por la K.
            if (newPhase == FlightPhase.TaxiOut)
                _approachValidator.RevokeTakeoffLights();

            if (newPhase == FlightPhase.TakeoffRoll)
            {
                _apEngagedCounter  = 0;
                _fuelAtTakeoffRoll = CurrentFuel;

                // Engine idle-time check: warn if any engine started during taxi-out
                // without meeting the minimum warm-up period.
                double oat     = LastRawData?.OatCelsius ?? 15.0;
                bool eng1      = LastRawData?.Eng1Running ?? false;
                bool eng2      = LastRawData?.Eng2Running ?? false;
                var readiness  = _engStartMonitor.CheckPreTakeoff(oat, eng1, eng2);

                // La traza del criterio sale **siempre**, con los tres valores que deciden y no solo
                // con «sin estabilizar». El PIREP `Lqp1y7MRjlnnEWZb` (MD-11F, 01/12/2026) se llevó
                // −5 pts con la línea «[sin estabilizar]» y ni un número: sin el N2, la presión y la
                // temperatura no hay forma de distinguir un motor frío de un offset mal leído —que es
                // exactamente lo que pasaba—. Ver `EngineStartMonitor.DescribeState`.
                string e1 = _engStartMonitor.Eng1IdleTime > TimeSpan.Zero
                    ? $"ENG1 idle {(int)_engStartMonitor.Eng1IdleTime.TotalSeconds}s"
                    : $"ENG1 pre-arrancado";
                string e2 = _engStartMonitor.Eng2IdleTime > TimeSpan.Zero
                    ? $"ENG2 idle {(int)_engStartMonitor.Eng2IdleTime.TotalSeconds}s"
                    : $"ENG2 pre-arrancado";
                OnLog?.Invoke(
                    $"Motor: {e1} [{EngineStartMonitor.DescribeEngine(_engStartMonitor.Eng1State)}]  " +
                    $"{e2} [{EngineStartMonitor.DescribeEngine(_engStartMonitor.Eng2State)}]  OAT {oat:F0}°C",
                    Theme.MainText);

                if (!readiness.Ready)
                {
                    _pen.EngineWarmupViolation = true;
                    OnLog?.Invoke($"⚠️ IDLE MOTOR INSUFICIENTE: {readiness.Reason}", Theme.Warning);
                    OnOsdMessage?.Invoke("ENGINE IDLE TIME  ⚠️", OsdSeverity.Warning);
                }
                // Stabilization gate — oil temp + pressure + N2 must be in range for all running engines.
                bool eng1Stab = !eng1 || _engStartMonitor.Eng1Stabilized;
                bool eng2Stab = !eng2 || _engStartMonitor.Eng2Stabilized;
                if (!eng1Stab || !eng2Stab)
                {
                    _pen.EngineStabilizationViolation = true;
                    var failing = new List<string>();
                    if (!eng1Stab)
                        failing.Add("ENG1 " + (EngineStartMonitor.DescribeFailure(_engStartMonitor.Eng1State) ?? "sin dato"));
                    if (!eng2Stab)
                        failing.Add("ENG2 " + (EngineStartMonitor.DescribeFailure(_engStartMonitor.Eng2State) ?? "sin dato"));
                    OnLog?.Invoke($"⚠️ MOTORES NO ESTABILIZADOS al entrar en pista ({string.Join(" · ", failing)}) — −5 pts", Theme.Warning);
                    OnOsdMessage?.Invoke("ENGINES NOT STABLE  −5 PTS", OsdSeverity.Warning);
                }

                double taxiOutFuel = _initialFuel - CurrentFuel;
                if (taxiOutFuel > 0)
                    OnLog?.Invoke(_("Log_FuelTaxiOut", (int)Math.Round(taxiOutFuel)), Theme.MainText);
                // Veredicto del criterio de motor único, **se otorgue o no**. Hasta v0.9.42 el piloto
                // que rodaba con un motor y no llegaba al 50 % no veía ni una línea: el PIREP real
                // `lA4ZVAzgxYzlG4vD` hizo 290 s de 630 (46 %) en la salida y el log quedó mudo. Ver
                // `Helpers/SingleEngineTaxiPolicy.cs`.
                var singleEngineOut = EvaluateAndPublishSingleEngineTaxi(
                    "TaxiPhaseOut", _pen.TaxiOutMovingSeconds, _pen.TaxiOutSingleEngineSeconds,
                    _pen.TaxiOutNoEngineSeconds, _pen.TaxiOutMetres);
                if (!_pen.SingleEngineTaxiDetected && singleEngineOut.Awarded)
                {
                    _pen.SingleEngineTaxiDetected = true;
                    OnOsdMessage?.Invoke("SINGLE ENGINE TAXI  +5 PTS", OsdSeverity.Success);
                }
                if (!string.IsNullOrEmpty(_activePlan?.Origin))
                    _approachValidator.CheckQnhAsync(_activePlan.Origin, AircraftQnhMb).ConfigureAwait(false);
            }

            if (newPhase == FlightPhase.TaxiIn)
            {
                if (_reverserMonitor.ReversersUsed)
                    OnLog?.Invoke($"Reversa: máximo del rodaje  ENG1 {_reverserMonitor.MaxEng1RevPct:F1}%  ENG2 {_reverserMonitor.MaxEng2RevPct:F1}%  — cool-down {ThrustReverserMonitor.COOLDOWN_REQUIRED_SECONDS}s requeridos", Theme.MainText);
                else
                    OnLog?.Invoke("Reversa: no detectada" + (_reverserMonitor.ReverserDataAvailable ? "" : " (offset 0x207C sin datos — addon puede no soportarlo)"), Theme.MainText);
            }
        }


        /// <summary>
        /// Publica el veredicto del criterio de motor único y lo devuelve, para que el llamante decida
        /// con él la bonificación y el OSD.
        ///
        /// **Se publica se otorgue o no, y ahí está el cambio**: hasta v0.9.42 sólo se escribía algo
        /// cuando la bonificación se concedía, así que un rodaje con un motor por debajo del umbral era
        /// indistinguible de no haber rodado nunca con uno. El caso real `lA4ZVAzgxYzlG4vD` —**290 s
        /// de 630 (46 %)** en la salida— se quedó sin una sola línea en el log.
        ///
        /// Las cifras que salen son las mismas que deciden (`SingleEngineTaxiPolicy.Evaluate`), no una
        /// segunda cuenta que pudiera decir otra cosa.
        /// </summary>
        private SingleEngineTaxiVerdict EvaluateAndPublishSingleEngineTaxi(
            string phaseLabelKey, double movingSeconds, double singleEngineSeconds,
            double noEngineSeconds, double metres)
        {
            var verdict = SingleEngineTaxiPolicy.Evaluate(
                movingSeconds, singleEngineSeconds, _pen.BothEnginesRunning);
            PublishSingleEngineTaxiVerdict(phaseLabelKey, verdict, noEngineSeconds, metres);
            return verdict;
        }

        /// <summary>
        /// Publica el veredicto del **rodaje completo** —las dos fases sumadas en un solo porcentaje— y lo
        /// devuelve. Va aparte de <see cref="EvaluateAndPublishSingleEngineTaxi"/> porque el porcentaje
        /// total no es un camino a la bonificación, sino la cifra que la explica: ver el comentario del
        /// llamante y `SingleEngineTaxiPolicy.EvaluateWholeTaxi`.
        /// </summary>
        private SingleEngineTaxiVerdict EvaluateAndPublishWholeTaxi()
        {
            var verdict = SingleEngineTaxiPolicy.EvaluateWholeTaxi(
                _pen.TaxiOutMovingSeconds, _pen.TaxiOutSingleEngineSeconds,
                _pen.TaxiInMovingSeconds,  _pen.TaxiInSingleEngineSeconds,
                _pen.BothEnginesRunning);
            PublishSingleEngineTaxiVerdict("TaxiPhaseTotal", verdict,
                _pen.TaxiOutNoEngineSeconds + _pen.TaxiInNoEngineSeconds,
                _pen.TaxiOutMetres + _pen.TaxiInMetres);
            return verdict;
        }

        /// <summary>
        /// Escribe la línea del veredicto, **se otorgue o no**: las cifras que salen son las mismas que
        /// deciden, no una segunda cuenta que pudiera decir otra cosa.
        ///
        /// Lleva también los segundos que se **descartaron** por no tener ningún motor en marcha
        /// (`noEngineSeconds`) y los **metros realmente recorridos** (`metres`): lo primero son el
        /// remolque del pushback o ruido de GS, no rodaje; lo segundo es lo que el piloto puede
        /// comprobar por su cuenta. Sin esos dos números, el piloto del PIREP `29Z3A8r748rGPnzq` leyó un
        /// 33 % que en realidad era un 49 %.
        /// </summary>
        private void PublishSingleEngineTaxiVerdict(
            string phaseLabelKey, SingleEngineTaxiVerdict verdict, double noEngineSeconds, double metres)
        {
            OnLog?.Invoke(_("Log_SingleEngineTaxiVerdict",
                _(phaseLabelKey),
                (int)Math.Round(verdict.SingleEngineSeconds),
                (int)Math.Round(verdict.MovingSeconds),
                verdict.Percent,
                (int)Math.Round(noEngineSeconds),
                (int)Math.Round(metres),
                SingleEngineTaxiPolicy.MinPercent,
                _(SingleEngineTaxiPolicy.OutcomeKey(verdict.Outcome))), Theme.MainText);
        }

        private void ValidateAirportMatch()
        {
            if (_activePilot == null || _activePlan == null) return;
            bool match = _positionValidator.CompareIcaoCodes(_activePilot.CurrentAirport, _activePlan.Origin);
            PositionValidationStatus.IcaoMatch = match;
            PositionValidationStatus.PhpVmsAirport = _activePilot.CurrentAirport;
            PositionValidationStatus.SimbriefAirport = _activePlan.Origin;
            if (match) OnLog?.Invoke($"{_("DepartureAirportOk")} {_activePlan.Origin}", Theme.MainText);
            else OnLog?.Invoke($"{_("Warning")}: {_("YouAreAssigned")} {_activePilot.CurrentAirport}, {_("ButFlightDepartureIs")} {_activePlan.Origin}", Theme.Warning);
            OnPositionValidated?.Invoke(PositionValidationStatus);
        }

        private void ValidateSimulatorPosition(double currentLat, double currentLon)
        {
            if (_activePilot == null) return;

            // Cerrado el vuelo (fileado o en bloque) no hay nada que comprobar; y si ya aterrizó,
            // la referencia es el campo de llegada —no la base, que phpVMS aún no ha movido—.
            // Ver `PositionCheckPolicy` y el log del PIREP `nROPdk4GxYY5AOy1`.
            bool             flightClosed = _pirepFiled
                || CurrentPhase == FlightPhase.OnBlock
                || CurrentPhase == FlightPhase.Completed;
            ArrivalPosition  anchor       = _arrivalPosition;

            // La base sale de NavData si su ficha ya está cargada; phpVMS es el respaldo. El caso
            // SVTM (piloto id 17, 15/12/2026): phpVMS publicaba -61.43333 y NavData -61.528889, así
            // que validaba a 5.35 NM en vez de 0.42 y avisaba `YOU SHOULD BE AT SVTM (5.4 NM)` con el
            // avión en el campo. `TryGetAirportInfo` no bloquea: esto corre a 20 Hz y `GetAirportInfo`
            // se quedaría esperando la descarga. Sin ficha cargada se comporta como antes (phpVMS).
            NavAirportInfo navInfo = NavDataClient.TryGetAirportInfo(_activePilot.CurrentAirport);
            var baseCoordinates = PositionCheckPolicy.PreferBaseCoordinates(
                navInfo != null ? (double?)navInfo.Lat : null,
                navInfo != null ? (double?)navInfo.Lon : null,
                _activePilot.CurrentAirportLat,
                _activePilot.CurrentAirportLon);

            PositionReference reference   = PositionCheckPolicy.Resolve(
                flightClosed,
                anchor != null ? anchor.Icao : null,
                anchor != null ? (double?)anchor.Lat : null,
                anchor != null ? (double?)anchor.Lon : null,
                _activePilot.CurrentAirport,
                baseCoordinates?.Lat,
                baseCoordinates?.Lon);

            if (reference == null) return;   // sin referencia creíble no se inventa un aviso

            var (isValid, distance, message, color) = _positionValidator.ValidatePosition(
                reference.Airport, reference.Lat, reference.Lon, currentLat, currentLon);
            bool changed = (PositionValidationStatus.GpsValid != isValid) || (Math.Abs(PositionValidationStatus.DistanceFromAirport - distance) > 0.01);
            PositionValidationStatus.GpsValid = isValid;
            PositionValidationStatus.DistanceFromAirport = distance;
            if (changed) OnLog?.Invoke(message, color);
            OnPositionValidated?.Invoke(PositionValidationStatus);
        }

        #endregion

        #region Public Methods

        public double CalculateDistanceKm(double lat1, double lon1, double lat2, double lon2)
            => UnitConverter.CalculateDistanceKm(lat1, lon1, lat2, lon2);

        /// <summary>Returns a snapshot of engine lifecycle state for UI display.</summary>
        public EngineLifecycleSnapshot GetEngineLifecycleSnapshot()
        {
            double oat = LastRawData?.OatCelsius ?? 20.0;
            return new EngineLifecycleSnapshot
            {
                Eng1Running             = LastRawData?.Eng1Running ?? false,
                Eng2Running             = LastRawData?.Eng2Running ?? false,
                Eng1Stabilized          = _engStartMonitor.Eng1Stabilized,
                Eng2Stabilized          = _engStartMonitor.Eng2Stabilized,
                Eng1IdleTime            = _engStartMonitor.Eng1IdleTime,
                Eng2IdleTime            = _engStartMonitor.Eng2IdleTime,
                OilTemp1                = LastRawData?.OilTemp_1 ?? 0f,
                OilTemp2                = LastRawData?.OilTemp_2 ?? 0f,
                OilPress1               = LastRawData?.OilPress_1 ?? 0f,
                OilPress2               = LastRawData?.OilPress_2 ?? 0f,
                OatCelsius              = oat,
                RequiredIdleSeconds     = oat < EngineStartMonitor.COLD_OAT_THRESHOLD
                                            ? EngineStartMonitor.COLD_IDLE_SECONDS
                                            : EngineStartMonitor.WARM_IDLE_SECONDS,
                ReversersUsed           = _reverserMonitor.ReversersUsed,
                MaxEng1RevPct           = _reverserMonitor.MaxEng1RevPct,
                MaxEng2RevPct           = _reverserMonitor.MaxEng2RevPct,
                CooldownSecondsElapsed  = _reverserMonitor.SecondsSinceTouchdown,
                CooldownSecondsRequired = _reverserMonitor.ReversersUsed
                                            ? ThrustReverserMonitor.COOLDOWN_REQUIRED_SECONDS : 0,
                ReverserDataAvailable   = _reverserMonitor.ReverserDataAvailable,
            };
        }



        public string   CurrentTimerDisplay => _timer.CurrentTimerDisplay;
        public TimeSpan CurrentFlightTime   => _timer.CurrentFlightTime;

        public void SetActivePilot(Pilot pilot)
        {
            _activePilot = pilot;
            CurrentAirport = pilot?.CurrentAirport ?? "";
            if (_activePlan != null) ValidateAirportMatch();
        }

        public void SetActivePlan(SimbriefPlan plan)
        {
            _activePlan = plan;
            // Un plan nuevo es un vuelo nuevo: la llegada anterior no puede dejar la referencia
            // pegada al destino de otro vuelo.
            _arrivalReferenceActive = false;
            if (plan != null)
            {
                // Un plan nuevo se acepta en tierra: el cierre y el ancla de llegada del vuelo
                // anterior ya no valen y la comprobación de posición vuelve a mirar la base.
                if (string.IsNullOrEmpty(ActivePirepId))
                {
                    _pirepFiled      = false;
                    _arrivalPosition = null;
                }
                _destinationElevation = plan.DestinationElevation;
                OnLog?.Invoke(_("Log_PlanDestination", plan.Destination, _destinationElevation), Theme.MainText);
            }
            ValidateAirportMatch();
            if (CurrentLat != 0 && CurrentLon != 0) UpdatePositionValidation(CurrentLat, CurrentLon);
        }

        public void SetSimulatorConnected(bool connected, double? latitude = null, double? longitude = null)
        {
            IsSimulatorConnected = connected;
            if (connected && latitude.HasValue && longitude.HasValue && _activePilot != null)
            {
                // La referencia (base o llegada) y la decisión de comprobar o no las pone
                // `PositionCheckPolicy`: aquí no se filtra por las coordenadas de la base, porque
                // ya aterrizado la referencia es el campo de llegada.
                ValidateSimulatorPosition(latitude.Value, longitude.Value);
            }
            else
            {
                PositionValidationStatus.GpsValid = false;
                OnPositionValidated?.Invoke(PositionValidationStatus);
            }
        }

        public void UpdatePositionValidation(double lat, double lon)
        {
            if (_activePilot != null && IsSimulatorConnected) ValidateSimulatorPosition(lat, lon);
        }

        public bool IsPilotAtDepartureAirport(string requiredAirport) => CurrentAirport?.Equals(requiredAirport, StringComparison.OrdinalIgnoreCase) ?? false;

        public void MarkOfflineFlight() => _pen.IsOfflineFlight = true;

        public void SetRunwayTouchdownData(double thresholdDistFt, double centerlineDeviationFt,
                                           string runwayName, double runwayLengthFt,
                                           double? runwayTrueHeadingDeg, double? offsetThresholdFt,
                                           double? thresholdElevationFt = null,
                                           double? endElevationFt = null,
                                           double? tchFt = null,
                                           string tchSource = null,
                                           string tchUnavailable = null,
                                           double? glideSlopeDeg = null)
            => _td.SetRunwayData(thresholdDistFt, centerlineDeviationFt, runwayName, runwayLengthFt,
                                 runwayTrueHeadingDeg, offsetThresholdFt,
                                 thresholdElevationFt, endElevationFt,
                                 tchFt, tchSource, tchUnavailable, glideSlopeDeg);

        public void SetProcedureSpdViolations(int count)
            => _pen.ProcedureSpdViolations = count;

        public void SetApproachData(IlsData ils, ApproachInfo approach, IList<ApproachFix> fixes)
            => _approachValidator.SetApproachData(ils, approach, fixes);

        /// <summary>
        /// Cablea la condición del METAR del destino (`VMC`/`MVMC`/`IMC`/`Unknown`) que consume la
        /// detección de circular. `MainViewModel` lo llena con `MetarService.CurrentMetars`: es el
        /// mismo METAR que pinta la UI y no se vuelve a pedir a la red.
        /// </summary>
        public void SetDestinationMetarConditionProvider(Func<string, MetarCondition> provider)
            => _approachValidator.DestinationConditionProvider = provider;

        /// <summary>
        /// Mantiene sincronizada la **pista de aterrizaje del OFP** y su eje verdadero. Sin pista
        /// en el plan no hay referencia y no se detecta circular. La geometría se resuelve en
        /// cuanto NavData la tiene cargada (la carga ya la dispara el prefetch del plan); nunca
        /// bloquea el hilo de telemetría porque <see cref="NavDataClient.TryGetRunways"/> solo lee
        /// lo ya descargado.
        /// </summary>
        private void SyncPlannedLandingRunway()
        {
            string name = _activePlan?.DestinationRunway;
            name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();

            if (!string.Equals(name, _approachValidator.PlannedLandingRunway, StringComparison.OrdinalIgnoreCase))
            {
                _approachValidator.PlannedLandingRunway = name;
                _approachValidator.PlannedLandingRunwayTrueBearing = null;
            }

            if (string.IsNullOrEmpty(name) || _approachValidator.PlannedLandingRunwayTrueBearing.HasValue)
                return;

            List<NavRunway> runways = NavDataClient.TryGetRunways(_activePlan?.Destination);
            if (runways == null) return;

            foreach (NavRunway rwy in runways)
            {
                if (rwy == null) continue;
                if (!string.Equals((rwy.Name ?? string.Empty).Trim(), name, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (rwy.ThresholdLat == 0 && rwy.ThresholdLon == 0) return;
                if (rwy.EndLat == 0 && rwy.EndLon == 0) return;
                _approachValidator.PlannedLandingRunwayTrueBearing =
                    GeoMath.BearingDeg(rwy.ThresholdLat, rwy.ThresholdLon, rwy.EndLat, rwy.EndLon);
                return;
            }
        }

        public void SetOriginTransitionAlt(double ft)
        {
            if (ft > 0) _approachValidator.OriginTransitionAltFt = ft;
        }
        public void SetDestTransitionLevel(double ft)
        {
            if (ft > 0) _approachValidator.DestTransitionLevelFt = ft;
        }
        public void SetEffectiveDestination(string icao)
        {
            _effectiveDestination = icao;
            _approachValidator.EffectiveDestination = icao;

            // Si el aeropuerto de llegada se confirma después del toque (el fallback de
            // `LookupRunwayData` corre en `Task.Run`), el ancla ya es de llegada: solo cambia el
            // nombre con el que se compara, no la posición.
            ArrivalPosition anchor = _arrivalPosition;
            if (anchor != null && !string.IsNullOrEmpty(icao))
                _arrivalPosition = new ArrivalPosition(icao, anchor.Lat, anchor.Lon);
        }

        /// <summary>
        /// Aeropuerto de llegada real confirmado (desvío detectado), o null si el vuelo
        /// sigue apuntando al destino planeado. Solo lectura: se fija desde
        /// <see cref="SetEffectiveDestination"/>.
        /// </summary>
        public string EffectiveDestination => _effectiveDestination;

        // Confirmed by NavData's nearest/approach-airport match (icao != planned
        // destination) — drives the `diversion-airport` field sent at file time.
        // Distinct from _effectiveDestination: that one also gets set from the
        // touchdown-time fallback chain, which is a lower-confidence guess.
        public void SetDivertedAirport(string icao) => _divertedAirport = icao;
        public string DivertedAirport => _divertedAirport;

        // Real elevation of the confirmed arrival airport (from NavData), once known —
        // overrides the originally-planned destination's elevation in
        // ReferenceAirportElevation and BuildPhaseInput()'s DestinationElevation. Set
        // alongside SetDivertedAirport at the same two call sites in TelemetryCoordinator.
        public void SetArrivalAirportElevation(double elevationFt)
            => Interlocked.Exchange(ref _arrivalAirportElevationBits, BitConverter.DoubleToInt64Bits(elevationFt));
        /// <summary>Elevación real del aeropuerto de llegada, o null si aún no se conoce.</summary>
        public double? ArrivalAirportElevationFt
        {
            get
            {
                double raw = ArrivalAirportElevationRaw;
                return double.IsNaN(raw) ? (double?)null : raw;
            }
        }

        // Revierte un desvío marcado por error (falso positivo geométrico transitorio) cuando
        // el tracking local vuelve a confirmar el destino planeado. No se llama en touchdown —
        // ahí el desvío, si lo hay, ya es definitivo.
        public void ClearDivertedAirport()
        {
            if (_divertedAirport == null) return;
            _divertedAirport = null;
            _effectiveDestination = null;
            _approachValidator.EffectiveDestination = null;
            Interlocked.Exchange(ref _arrivalAirportElevationBits, BitConverter.DoubleToInt64Bits(UnknownElevation));
        }

        /// <summary>
        /// ¿Tiene sentido ofrecerle al piloto el cierre manual? Hay vuelo abierto y la fase todavía no
        /// es `OnBlock`: exactamente la situación en la que `SEND PIREP` no está disponible y
        /// **cancelar es la única salida que ofrece la aplicación** — y borra el PIREP.
        /// </summary>
        public bool CanForceOnBlock
            => !string.IsNullOrEmpty(ActivePirepId)
            && CurrentPhase != FlightPhase.OnBlock
            && CurrentPhase != FlightPhase.Completed;

        /// <summary>
        /// **Cierra el vuelo a mano**, por si la detección no llegó. Hace lo mismo que el camino
        /// automático —el mismo <see cref="CompleteBlockOn"/>, no una copia— y mueve la fase a
        /// `OnBlock`, que es lo que habilita `SEND PIREP` en `MainViewModel`.
        ///
        /// Nace del PIREP real **`RBmrBApLOjWlYmO2`**: su BE58 se quedó clasificado en `Climb` desde el
        /// falso touch-and-go de las 03:36:02, `OnBlock` fue inalcanzable y al piloto **sólo le quedaba
        /// cancelar**, que borra el PIREP. Aquel vuelo lo tuvo que cerrar un administrador desde
        /// phpVMS.
        /// </summary>
        /// <returns><c>true</c> si cerró el vuelo; <c>false</c> si no había nada que cerrar.</returns>
        public bool ForceOnBlock()
        {
            if (!CanForceOnBlock) return false;

            OnLog?.Invoke(_("Log_ManualOnBlock"), Theme.Warning);
            _phaseMachine.ForceOnBlock();
            CompleteBlockOn();
            return true;
        }

        /// <summary>
        /// El cierre del vuelo, **idéntico por los dos caminos**: lo llama `HandleTaxiIn` a través de
        /// `OnBlockOnDetected` cuando se cumple la condición (parado 90 s con los motores apagados), o
        /// <see cref="ForceOnBlock"/> cuando el piloto lo pide desde la interfaz. Que sea el mismo
        /// método es el contrato: el cierre manual no puede cerrar «a medias».
        /// </summary>
        private void CompleteBlockOn()
        {
            // Taxi-in fuel log
            if (_fuelAtTaxiInStart > 0)
            {
                double taxiInFuel = _fuelAtTaxiInStart - CurrentFuel;
                if (taxiInFuel > 0)
                    OnLog?.Invoke(_("Log_FuelTaxiIn", (int)Math.Round(taxiInFuel)), Theme.MainText);
            }
            // Mismo veredicto para el rodaje de llegada, con sus propias cifras.
            var singleEngineIn = EvaluateAndPublishSingleEngineTaxi(
                "TaxiPhaseIn", _pen.TaxiInMovingSeconds, _pen.TaxiInSingleEngineSeconds,
                _pen.TaxiInNoEngineSeconds, _pen.TaxiInMetres);
            if (!_pen.SingleEngineTaxiDetected && singleEngineIn.Awarded)
            {
                _pen.SingleEngineTaxiDetected = true;
                OnOsdMessage?.Invoke("SINGLE ENGINE TAXI  +5 PTS", OsdSeverity.Success);
            }

            // Y el **rodaje completo**, con las dos fases sumadas en un solo porcentaje (Ola 4). Se
            // publica como **información**, no como un tercer camino a la bonificación, y no por
            // prudencia: es **matemáticamente imposible** que la suma apruebe lo que las fases no
            // aprueben. Con `a/w1 < 0,5` y `b/w2 < 0,5` se tiene `a + b < 0,5·(w1 + w2)`, así que
            // `(a+b)/(w1+w2) ≥ 0,5` obliga a que **alguna** fase llegue sola al umbral — y ésa ya habría
            // premiado arriba. Lo que sí aporta el número es el diagnóstico: el vuelo real
            // `lA4ZVAzgxYzlG4vD` hizo **290 s de 630** en la salida (46 %) y **26 %** en el rodaje
            // completo, que es la cifra que explica por qué no cobró. Ver `SingleEngineTaxiPolicyTests`.
            if (!_pen.SingleEngineTaxiDetected)
                EvaluateAndPublishWholeTaxi();

            _timer.RecordBlockOn(DateTime.UtcNow);
            OnLog?.Invoke(_("Log_BlockOn", _timer.ServerBlockOnTime.ToString("HH:mm:ss")), Theme.MainText);
            OnBlockDetected?.Invoke();
        }

        public bool CanStartFlight()
        {
            if (_activePilot == null) return false;
            if (_activePlan == null) return false;
            if (!PositionValidationStatus.IcaoMatch) return false;
            return true;
        }

        /// <summary>
        /// Marca del ciclo de telemetría anterior. **Un solo reloj para todos los contadores de tiempo
        /// del vuelo** —el rodaje con un motor y la fase atascada—: si cada regla llevara el suyo, dos
        /// reglas distintas podrían estar midiendo huecos distintos del mismo ciclo.
        /// </summary>
        private DateTime _lastTelemetrySampleUtc = DateTime.MinValue;

        /// <summary>
        /// Segundos creíbles desde el ciclo anterior. Un hueco negativo (reloj movido hacia atrás) o
        /// mayor que <see cref="SampleClock.MaxGapSeconds"/> —equipo suspendido a mitad de vuelo— vale
        /// cero: contar ese salto regalaría minutos de rodaje que no se volaron.
        /// </summary>
        private double ConsumeTelemetryDeltaSeconds()
        {
            double dt = SampleClock.CountableSeconds(
                _lastTelemetrySampleUtc == DateTime.MinValue
                    ? 0.0
                    : (DateTime.UtcNow - _lastTelemetrySampleUtc).TotalSeconds);
            _lastTelemetrySampleUtc = DateTime.UtcNow;
            return dt;
        }

        public void UpdateTelemetry(RawTelemetryData data)
        {
            if (data == null) return;
            ApplyRawData(data);
            CheckEngineEvents(data);

            // Los dos contadores de tiempo del vuelo comparten el mismo delta creíble.
            double dt = ConsumeTelemetryDeltaSeconds();
            UpdateSingleEngineTaxi(data, dt);
            UpdateStuckAirPhase(dt);

            UpdateFlightTracking(data);

            // Gracia del check de luces de `TaxiOut` (v0.9.40): la entrada en la fase **armó** el
            // check, y es este ciclo —que ve la fase viva— el que lo evalúa 5 s después, o lo
            // cancela si el rodaje no se sostuvo. Va fuera de `UpdateFlightTracking` a propósito:
            // aquel sale antes de tiempo cuando no hay PIREP activo.
            _approachValidator.TickDeferredTaxiOutLights(CurrentPhase, _isNavOn, _isTaxiLightOn);
        }

        public async Task UpdateFlightProgress()
        {
            if (string.IsNullOrEmpty(ActivePirepId) || !_timer.IsTimerStarted) return;
            DateTime reference = _timer.ServerBlockOffTime != default ? _timer.ServerBlockOffTime : _timer.ServerCreatedAt;
            int flightTimeMinutes = (int)(DateTime.UtcNow - reference).TotalMinutes;
            double currentDistance = _totalDistanceKm * 0.539957;

            bool timeChanged = Math.Abs(flightTimeMinutes - _lastFlightTimeMinutesLogged) >= 1;
            bool distanceChanged = Math.Abs(currentDistance - _lastDistanceLogged) >= 1;
            if (!timeChanged && !distanceChanged) return;

            try
            {
                bool success = await _apiService.UpdatePirep(ActivePirepId, new { flight_time = flightTimeMinutes, distance = currentDistance });
                if (success)
                {
                    _lastFlightTimeMinutesLogged = flightTimeMinutes;
                    _lastDistanceLogged = currentDistance;
                }
            }
            catch (Exception ex) { OnLog?.Invoke(_("Log_ErrorFlightProgress", ex.Message), Theme.Danger); }
        }

        /// <summary>
        /// Manda a phpVMS la ruta de rodaje que eligió el piloto, **tal cual la tecleó**, al campo
        /// personalizado `Taxi Route` (ver Helpers/PirepFields.cs). Es la autorización de ATC tal
        /// como la entendió él, y es la fuente buena de la observación de rutas: la traza tiene ruido
        /// de GPS y desvíos, el texto no. Se manda en segundo plano para no bloquear al que llama
        /// (el popup de rodaje, o el hilo de telemetría si algún día se reenvía desde ahí).
        /// </summary>
        public void SendTaxiRouteFields(string departureRunway, string taxiRoute)
        {
            string pirepId = ActivePirepId;              // capturado: el vuelo puede resetearse antes
            if (string.IsNullOrEmpty(pirepId)) return;

            var fields = PirepFields.Build(departureRunway, null, taxiRoute);
            if (fields.Count == 0) return;

            Task.Run(async () =>
            {
                try { await _apiService.UpdatePirep(pirepId, new { fields }); }
                catch { /* que el PIREP no lleve la ruta no puede tumbar el vuelo */ }
            });
        }

        /// <summary>
        /// Manda la meteo del aterrizaje al campo personalizado `Landing Weather`
        /// (<see cref="PirepFields.LandingWeatherName"/>), el **camino estructurado** que solo se puede
        /// usar cuando phpVMS ha creado ese campo: una clave desconocida no da error, se ignora en
        /// silencio, y por eso el llamante lo gatea con
        /// <see cref="AppConfig.PirepLandingWeatherFieldEnabled"/> (apagado por defecto).
        ///
        /// El camino que funciona hoy es el `notes` del PIREP, que lleva la misma línea y no depende
        /// de que nadie cree nada.
        /// </summary>
        public void SendLandingWeatherField(string landingWeatherLine)
        {
            string pirepId = ActivePirepId;              // capturado: el vuelo puede resetearse antes
            if (string.IsNullOrEmpty(pirepId) || string.IsNullOrEmpty(landingWeatherLine)) return;

            var fields = PirepFields.Build(null, null, null, landingWeatherLine);
            if (fields.Count == 0) return;

            Task.Run(async () =>
            {
                try { await _apiService.UpdatePirep(pirepId, new { fields }); }
                catch { /* que el PIREP no lleve la meteo estructurada no puede tumbar el vuelo */ }
            });
        }

        /// <summary>
        /// Deja constancia en el PIREP de un aviso del RAAS, con el prefijo `RAAS:` para que phpVMS
        /// pueda distinguirlo de las filas `CHK` (que llevan el desglose del score). Hasta ahora los
        /// avisos solo vivían en el fichero de log local del piloto, así que no eran auditables desde
        /// el PIREP. Va con la posición y en segundo plano, para no bloquear el hilo de telemetría, y
        /// se lee con `GET /api/pireps/{id}/acars/logs` —el que sirve los `type = 2`—, no con
        /// `/acars/position`: phpVMS añadió ese GET el 29/09/2026 al comprobar que nuestros avisos se
        /// guardaban sin que nadie pudiera leerlos.
        /// </summary>
        public void LogRaasCallout(string text, double lat, double lon, int heading)
        {
            string pirepId = ActivePirepId;
            if (string.IsNullOrEmpty(pirepId) || string.IsNullOrEmpty(text)) return;

            var entry = AcarsLogEntry.At("RAAS: " + text, lat, lon);

            Task.Run(async () =>
            {
                try
                {
                    await _apiService.SendAcarsLogs(pirepId, new[] { entry });
                }
                catch { /* idem: el aviso ya se dijo y se oyó, esto es solo el registro */ }
            });
        }

        #endregion
    }

    public class ValidationStatus
    {
        public bool IcaoMatch { get; set; }
        public bool GpsValid { get; set; }
        public double DistanceFromAirport { get; set; }
        public string PhpVmsAirport { get; set; }
        public string SimbriefAirport { get; set; }
        public bool CanStart => IcaoMatch;
        public override string ToString() => $"ICAO: {(IcaoMatch ? "✅" : "❌")} GPS: {(GpsValid ? "✅" : "⏳")} Dist: {DistanceFromAirport:F1}km";
    }
}
