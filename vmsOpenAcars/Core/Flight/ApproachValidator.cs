using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using vmsOpenAcars.Core.Helpers;
using vmsOpenAcars.Db;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models;
using vmsOpenAcars.Services;
using vmsOpenAcars.Services.Interfaces;
using vmsOpenAcars.UI;
using vmsOpenAcars.UI.Forms;
using static vmsOpenAcars.Helpers.L;

namespace vmsOpenAcars.Core.Flight
{
    // Per-cycle snapshot passed to ApproachValidator.Check* methods.
    internal struct ApproachContext
    {
        public FlightPhase Phase;
        public double AGL;

        /// <summary>
        /// Clase operativa del avión (`Helpers/StabilizedApproachGate`, 1.0.6): decide **a qué altitud**
        /// se evalúa la compuerta y **cuánto alabeo** se admite. `Unknown` se comporta como la 1.0.5.
        /// </summary>
        public AircraftClass Category;

        public int    AltitudeMsl, IAS, VS;
        public double Bank, Pitch, Heading, Lat, Lon;
        public bool   LandingLightOn, BeaconLightOn, StrobeOn, HotelMode;
        public bool   GearDown, IsOnGround;

        /// <summary>
        /// Algún motor en marcha. Lo necesita la comprobación de beacon **en tierra** (1.0.7): hasta
        /// entonces las infracciones solo se evaluaban en el aire y arrancar sin beacon no costaba.
        /// </summary>
        public bool   EnginesRunning;
        public double FlapsPosition;
        public double QnhMb;
        /// <summary>El altímetro está en STD aunque el Kohlsman publicado siga en el QNH de salida.</summary>
        public bool   StdPressureApplied;
        public double Nav1FreqMhz;
        public bool   ActivePirepPresent;

        /// <summary>
        /// Viento del simulador en el ciclo de la compuerta: dirección **de donde viene** (grados) e
        /// intensidad (nudos). Se usa **solo** para publicar la **Vapp informativa** del registro
        /// (`Helpers/ApproachSpeedWindow.Vapp`); la **ventana** de velocidad no depende del viento.
        /// </summary>
        public double WindDirDeg, WindSpeedKt;
    }

    // Validates approach and in-flight compliance rules.
    // Owns all penalty counters and approach-state flags; side effects go out via events.
    internal sealed class ApproachValidator
    {
        // ── External dependencies ─────────────────────────────────────────────────
        private IWeatherService _weatherService;

        /// <summary>Reloj de la detección circular y de la gracia de luces; inyectable en tests.</summary>
        private readonly Func<DateTime> _clock;

        internal void SetWeatherService(IWeatherService ws) => _weatherService = ws;

        // ── Per-flight config ─────────────────────────────────────────────────────
        public int    VmoKts                = 320;
        public double OriginTransitionAltFt = 0;
        public double DestTransitionLevelFt = 0;
        public string AircraftIcao;
        public string DestIcao;
        public string EffectiveDestination;
        public Func<bool> IsOnAtcFrequency;

        /// <summary>
        /// **El Vref del plan** (SimBrief TLR, `tlr.landing.distance_dry.speeds_vref`), en nudos, al
        /// **peso de planeo**. `null` sin plan o sin TLR, y entonces la ventana sale de la tabla por
        /// tipo (`Helpers/ApproachSpeedWindow`).
        ///
        /// Se lee del plan al empezar el vuelo, no se deduce del tipo: un Vref derivado de la tabla
        /// de categorías sería un número inventado con la apariencia de una medida.
        /// </summary>
        public int? VrefKt;

        /// <summary>
        /// El peso al que corresponde <see cref="VrefKt"/>, en **libras**
        /// (`tlr.landing.conditions.planned_weight`, ya convertido de la unidad del plan). Va al
        /// renglón de la compuerta porque un «Vref 136» sin el peso al que pertenece no se puede
        /// auditar: el Vref de un avión de 400.000 lb no es el de 330.000.
        /// </summary>
        public double? VrefWeightLbs;

        /// <summary>
        /// **De dónde sale <see cref="VrefKt"/>. Hoy, del plan.** Cuando el Vref venga del propio
        /// avión (FMC, TLR del addon), se pone en `true`: ese manda, la línea no se marca como «del
        /// plan» y la exención por «el Vref del plan no es el del avión»
        /// (`ApproachSpeedWindow.PlanVrefExplainsSpeed`) **deja de aplicar**, porque ya no hay
        /// discrepancia que perdonar. Es la costura para el día que ese dato exista; hoy vale
        /// siempre `false`.
        /// </summary>
        public bool VrefFromAircraft;

        private readonly HashSet<string> _beaconStrobeSharedAircraft;

        // ── Scoring counters (public read, private write) ─────────────────────────
        public int  OverspeedCount          { get; private set; }
        public int  OverspeedPenaltyCount   { get; private set; }
        public int  LightsViolationCount    { get; private set; }
        public int  StabilizedDeductions    { get; private set; }
        public int  LocalizerViolations     { get; private set; }
        public int  QnhViolations           { get; private set; }

        /// <summary>
        /// **El mayor Δ en hPa de las comprobaciones de QNH** (salida y llegada). Es la magnitud que
        /// mide el criterio `qnh` del servidor —sus bandas son «dentro de 2 hPa / fuera», no un
        /// contador de infracciones—, y sin ella el cliente le pasaba el número de fallos y el
        /// documento perdonaba 1 y 2 infracciones. `0` = no hubo desviación o no se pudo comprobar.
        /// </summary>
        public double QnhMaxDeltaHpa       { get; private set; }
        public bool BelowMinimums           { get; private set; }
        public bool IlsTunedCorrectly       { get; private set; } = true;
        // Independiente de QnhViolations: el QNH de salida/llegada y la aplicación de
        // 1013 al cruzar la altitud de transición son checks distintos y se puntúan
        // como criterios separados.
        public bool StdPressureViolation    { get; private set; }

        // Called on touchdown: crossing the DA and landing normally is not a violation.
        // BelowMinimums is only scored if the aircraft went around or did not land.
        public void ClearBelowMinimumsIfLanded() => BelowMinimums = false;

        // ── Events ────────────────────────────────────────────────────────────────
        public event Action<string, Color>       OnLog;
        public event Action<string, OsdSeverity> OnOsdMessage;

        // ── Internal tracking state ───────────────────────────────────────────────
        private bool   _wasOverspeed;
        private bool   _lightsViolationActive;
        private bool   _beaconViolationActive;

        /// <summary>Enganche del beacon **en tierra** (1.0.7): una vez cobrada no se repite.</summary>
        private bool   _groundBeaconViolationActive;
        private bool   _landingLightReminderSent;
        private bool   _passing10kFtSent;
        private bool   _taOsdSent, _tlOsdSent;
        private bool   _originQnhChecked, _destQnhChecked;
        private bool   _departureQnhChecked, _takeoffLightsChecked;

        /// <summary>
        /// Cuántas infracciones de luces cobró la **falsa** entrada en `TakeoffRoll` (1.0.11). Si la
        /// fase vuelve a `TaxiOut` sin que el avión despegue, se devuelven: el despegue nunca ocurrió
        /// y el cobro era de un pico de velocidad en la calle de rodaje.
        /// </summary>
        private int    _takeoffLightsCharged;

        /// <summary>`true` si hay algo cobrado de una entrada en `TakeoffRoll` pendiente de confirmar.</summary>
        internal bool HasUnconfirmedTakeoffLights => _takeoffLightsChecked && _takeoffLightsCharged > 0;

        /// <summary>
        /// Devuelve las infracciones de la entrada en `TakeoffRoll` que resultó ser falsa (1.0.11) y
        /// re-arma la comprobación, para que el despegue de verdad vuelva a evaluarse. Se llama cuando
        /// la fase **revierte** a `TaxiOut`: el avión no despegó, solo rodó rápido por una calle.
        /// </summary>
        internal void RevokeTakeoffLights()
        {
            if (_takeoffLightsCharged > 0)
            {
                LightsViolationCount -= _takeoffLightsCharged;
                if (LightsViolationCount < 0) LightsViolationCount = 0;
                OnLog?.Invoke($"Luces de despegue devueltas: la fase revirtio a TAXI OUT ({_takeoffLightsCharged} infraccion(es) anulada(s))", Theme.MainText);
            }

            _takeoffLightsCharged = 0;
            _takeoffLightsChecked = false;
        }
        // Gracia del check de luces de `TaxiOut` (v0.9.40): al entrar en la fase **no** se evalúa,
        // se arma y se decide `TaxiOutLightsGraceSec` después desde el ciclo de telemetría. Si la
        // fase no se sostiene (era un falso `TaxiOut` y volvió a `Pushback`, o ya pasó a otra cosa)
        // el armado se cancela y **no se cobra nada**.
        private readonly PhaseEntryGrace _taxiOutLightsGrace;
        // Una desviación del localizador = un punto, no uno por ciclo (`Helpers/ExcursionCounter`).
        private readonly ExcursionCounter _localizerExcursion = new ExcursionCounter();
        private bool   _arrivalQnhFinalized;
        private bool?  _provisionalArrivalQnhViolation;  // null=indeterminate, true=flagged, false=OK
        private bool   _approachGateEvaluated;
        private double _prevApproachAgl = double.MaxValue;

        /// <summary>Modo circular ya confirmado en la compuerta de recta (revisión 2026-12-19.1).</summary>
        private bool   _circlingMode;
        private readonly CirclingOffAxisTracker _offAxisTracker = new CirclingOffAxisTracker();

        /// <summary>
        /// Pista de aterrizaje del OFP y su eje **verdadero**. `null` en cualquiera de los dos =
        /// sin referencia, no se detecta circular (degradar sin datos). Los fija `FlightManager`
        /// desde el plan activo y la geometría de NavData.
        /// </summary>
        public string  PlannedLandingRunway;
        public double? PlannedLandingRunwayTrueBearing;

        /// <summary>
        /// De dónde sale la condición del METAR del destino: `VMC`/`MVMC`/`IMC`/`Unknown`. Lo
        /// cablea `MainViewModel` con `MetarService` (el mismo METAR que pinta la UI); `null` u
        /// `Unknown` no vetan la circular, solo `IMC` explícito.
        /// </summary>
        public Func<string, MetarCondition> DestinationConditionProvider;

        // ── ILS / approach data ───────────────────────────────────────────────────
        private IlsData            _expectedIls;
        private ApproachInfo       _expectedApproach;
        private IList<ApproachFix> _approachFixes;
        private int    _nextFixIndex;
        private bool   _ilsGateChecked;
        /// <summary>
        /// DA en pies **MSL**, o `null` si no se puede calcular. Ojo: es una **altitud**, no una
        /// altura sobre el umbral. El TCH (`tch_ft`) y el `glideslope.altitude_ft` de NavData no
        /// son DA —ver `Helpers/DecisionAltitude`—; tomarlos por tal fue el `49 ft MSL < DA 50 ft`
        /// del PIREP `l5QVxBEmJ4yOaY2O`.
        /// </summary>
        private double? _daAltitudeFt;

        public ApproachValidator(HashSet<string> beaconStrobeSharedAircraft, Func<DateTime> clock = null)
        {
            _beaconStrobeSharedAircraft = beaconStrobeSharedAircraft;
            _clock                      = clock ?? (() => DateTime.UtcNow);
            _taxiOutLightsGrace         = new PhaseEntryGrace(TaxiOutLightsGraceSec, clock);
        }

        /// <summary>
        /// **Gracia del check de luces de `TaxiOut`**: 5 s. El −5 inmerecido del PIREP
        /// `XPNkY9jDneZ6ByGQ` se cobró en el mismo tick en que se declaró el (falso) rodaje de
        /// 01:58:56, con el avión aún remolcado y los motores apagados; el piloto enciende el taxi
        /// light justo al soltarse el remolque. Rodar con el taxi light apagado **más de 5 s** sigue
        /// costando su −5 — la gracia acota el daño del falso positivo, no perdona la regla.
        /// </summary>
        internal const int TaxiOutLightsGraceSec = 5;

        // ── Public setup ──────────────────────────────────────────────────────────

        public void SetApproachData(IlsData ils, ApproachInfo approach, IList<ApproachFix> fixes)
        {
            _expectedIls      = ils;
            _expectedApproach = approach;
            _approachFixes    = fixes ?? new List<ApproachFix>();
            _nextFixIndex     = 0;
            _ilsGateChecked   = false;
            _localizerExcursion.Reset();
            LocalizerViolations = 0;
            BelowMinimums     = false;
            IlsTunedCorrectly = true;
            // **La DA sale del umbral, nunca del TCH.** Hasta la 0.9.78 esta línea prefería
            // `ils.GlideslopeAltFt` —el `glideslope.altitude_ft` de NavData—, que en la 0.9.75
            // pasó a llevar el TCH derivado: 50 ft en MPTO, con el umbral a 134 ft. La comparación
            // acabó siendo 49 ft MSL contra 50 ft sobre el umbral y el aviso era imposible. NavData
            // no publica mínimos de carta (`NavIls`/`NavApproach` no tienen `da_ft` ni `dh_ft`), así
            // que queda la DA CAT I estándar del respaldo: umbral + 200 ft. Sin elevación de umbral
            // no hay DA y no se compara nada (`Helpers/DecisionAltitude`).
            _daAltitudeFt = ils != null
                ? DecisionAltitude.FromThresholdElevation(ils.ThresholdElevFt)
                : null;
        }

        public void AddLightsViolation() => LightsViolationCount++;

        /// <summary>Arma la gracia del check de luces de `TaxiOut` (v0.9.40).</summary>
        internal void ArmTaxiOutLightsCheck() => _taxiOutLightsGrace.Arm();

        /// <summary>
        /// Evalúa el check de luces de `TaxiOut` cuando la gracia ya transcurrió, **si la fase se
        /// sostuvo**. Lo llama el ciclo de telemetría (`FlightManager.UpdateTelemetry`), que es el
        /// que ve la fase viva: si el rodaje fue un falso positivo y ya no es `TaxiOut`, la gracia se
        /// cancela y no se cobra nada.
        /// </summary>
        /// <returns>`true` solo en el ciclo en que el check se evaluó de verdad.</returns>
        internal bool TickDeferredTaxiOutLights(FlightPhase phase, bool navOn, bool taxiOn)
        {
            if (!_taxiOutLightsGrace.IsArmed) return false;

            if (!PhaseEntryGrace.PhaseHeld(phase, FlightPhase.TaxiOut))
            {
                _taxiOutLightsGrace.Cancel();
                return false;
            }
            if (!_taxiOutLightsGrace.TryConsume()) return false;

            // Se evalúa con el estado **vivo**: el piloto enciende el taxi light al soltarse el
            // remolque, y ese encendido dentro de la gracia no debe costar puntos.
            if (!navOn)
            {
                LightsViolationCount++;
                OnLog?.Invoke(_("Log_PenaltyNavTaxi"), Theme.Warning);
                OnOsdMessage?.Invoke("PENALTY  NAV LIGHTS  −5 PTS", OsdSeverity.Warning);
            }
            if (!taxiOn)
            {
                LightsViolationCount++;
                OnLog?.Invoke(_("Log_PenaltyTaxi"), Theme.Warning);
                OnOsdMessage?.Invoke("PENALTY  TAXI LIGHTS  −5 PTS", OsdSeverity.Warning);
            }
            return true;
        }

        // Checks light compliance at phase transitions. Returns false if violation detected.
        internal void CheckPhaseEntryLights(
            FlightPhase phase, bool navOn, bool taxiOn, bool strobeOn, bool landingOn)
        {
            switch (phase)
            {
                case FlightPhase.Pushback:
                    if (!navOn)
                    {
                        LightsViolationCount++;
                        OnLog?.Invoke(_("Log_PenaltyNav"), Theme.Warning);
                        OnOsdMessage?.Invoke("PENALTY  NAV LIGHTS  −5 PTS", OsdSeverity.Warning);
                    }
                    break;

                case FlightPhase.TaxiOut:
                    // **No se evalúa aquí (v0.9.40)**: se arma y se decide 5 s después desde el ciclo
                    // de telemetría (`TickDeferredTaxiOutLights`). Evaluarlo en el tick de entrada es
                    // lo que cobró los −5 del PIREP `XPNkY9jDneZ6ByGQ` a las 01:58:56, con el avión
                    // todavía en el pushback: el check era irreversible y el punto no se revirtió
                    // aunque la fase lo hiciera.
                    ArmTaxiOutLightsCheck();
                    break;

                case FlightPhase.TakeoffRoll:
                    if (_takeoffLightsChecked) break;
                    _takeoffLightsChecked = true;

                    // Lo que se cobra aquí se **recuerda** para poder devolverlo (1.0.11). El caso real:
                    // PIREP del 777F en SKBO del 03/12/2026, rodando por la calle K. La máquina de
                    // fases declaró `TakeoffRoll` a 19 ft AGL y 32 kt, cobró landing y strobe **−10**,
                    // y **ocho segundos después volvió a `TaxiOut`** al ver que seguía rodando. La fase
                    // se corrigió; el dinero no. Su vuelo era un despegue por la 14R **cuatro minutos
                    // más tarde**, con las landing lights ya encendidas desde las 01:27:59.
                    _takeoffLightsCharged = 0;
                    if (!strobeOn)
                    {
                        LightsViolationCount++;
                        _takeoffLightsCharged++;
                        OnLog?.Invoke(_("Log_PenaltyStrobe"), Theme.Warning);
                        OnOsdMessage?.Invoke("PENALTY  STROBE  −5 PTS", OsdSeverity.Warning);
                    }
                    if (!landingOn)
                    {
                        LightsViolationCount++;
                        _takeoffLightsCharged++;
                        OnLog?.Invoke(_("Log_PenaltyLanding"), Theme.Warning);
                        OnOsdMessage?.Invoke("PENALTY  LANDING LT  −5 PTS", OsdSeverity.Warning);
                    }
                    break;
            }
        }

        // Reset the approach gate (called on go-around via OnApproachGateReset)
        public void ResetGate()
        {
            _approachGateEvaluated = false;
            _prevApproachAgl       = double.MaxValue;
            _circlingMode          = false;
            _offAxisTracker.Reset();
        }

        // Reset approach-specific data (called on touch-and-go)
        public void ResetApproachData()
        {
            _expectedIls      = null;
            _expectedApproach = null;
            _approachFixes    = null;
            _nextFixIndex     = 0;
            _localizerExcursion.Reset();
            LocalizerViolations = 0;
            BelowMinimums       = false;
            _daAltitudeFt       = null;
            _ilsGateChecked     = false;
            IlsTunedCorrectly   = true;
            _taOsdSent          = false;
            _tlOsdSent          = false;
            _destQnhChecked     = false;
            _originQnhChecked   = false;
            _provisionalArrivalQnhViolation = null;
            StdPressureViolation = false;
            ResetGate();
        }

        // Full reset — call in ResetFlightState and at the start of a new flight
        public void Reset()
        {
            OverspeedCount        = 0;
            OverspeedPenaltyCount = 0;
            LightsViolationCount  = 0;
            StabilizedDeductions  = 0;
            QnhViolations         = 0;
            QnhMaxDeltaHpa        = 0;
            StdPressureViolation  = false;
            _wasOverspeed               = false;
            _lightsViolationActive      = false;
            _beaconViolationActive      = false;
            _groundBeaconViolationActive = false;
            _landingLightReminderSent   = false;
            _passing10kFtSent           = false;
            VmoKts                = 320;
            OriginTransitionAltFt = 0;
            DestTransitionLevelFt = 0;
            AircraftIcao          = null;
            DestIcao              = null;
            EffectiveDestination  = null;
            PlannedLandingRunway  = null;
            PlannedLandingRunwayTrueBearing = null;
            _arrivalQnhFinalized  = false;
            _departureQnhChecked  = false;
            _takeoffLightsChecked = false;
            _taxiOutLightsGrace.Cancel();
            ResetApproachData();
        }

        // Restore penalties from a resumed flight checkpoint
        public void SetResumedPenalties(int overspeed, int lights, int stabilized,
            int qnh, int localizer, bool belowMins)
        {
            OverspeedCount        = overspeed;
            OverspeedPenaltyCount = overspeed;
            LightsViolationCount  = lights;
            StabilizedDeductions  = stabilized;
            QnhViolations         = qnh;
            // **El checkpoint de reanudación lleva el contador, no la magnitud.** Sin esto, un vuelo
            // retomado con una infracción de QNH ya cobrada llegaría al scoring con Δ = 0, caería en la
            // banda «dentro de tolerancia» del servidor y **se perdonaría lo que ya estaba cobrado**.
            // Se deja un pelo por encima de la tolerancia del cliente (2 hPa): la magnitud real se
            // perdió, pero el hecho de que hubo infracción no.
            QnhMaxDeltaHpa        = qnh > 0 ? 2.01 : 0;
            LocalizerViolations   = localizer;
            BelowMinimums         = belowMins;
        }

        // ── Check methods ─────────────────────────────────────────────────────────

        /// <summary>
        /// **Beacon en tierra con motor en marcha** (1.0.7). Se llama en **todos** los ciclos, también
        /// con el avión en el suelo: hasta la 1.0.6 las infracciones solo se evaluaban en el aire
        /// (`if (!data.IsOnGround)`), así que arrancar motores sin beacon no costaba nada —justo la
        /// luz que existe para señalar «algo va a girar»—. La regla y sus exenciones están en
        /// `Helpers/GroundBeaconPolicy`; aquí solo se lleva el enganche y se paga una vez.
        ///
        /// **El hotel mode no exime**: liberar hélices en un ATR con el beacon apagado también cuenta
        /// (decisión del mantenedor, 30/11/2026). Sí exime el switch compartido beacon/strobe (DH8D).
        /// </summary>
        public void CheckGroundBeacon(ApproachContext ctx)
        {
            bool sharedSwitchExempt = GroundBeaconPolicy.IsSharedSwitchExempt(
                _beaconStrobeSharedAircraft.Contains(AircraftIcao ?? ""), ctx.StrobeOn);

            if (GroundBeaconPolicy.IsViolation(ctx.ActivePirepPresent, ctx.IsOnGround,
                                               ctx.EnginesRunning, ctx.BeaconLightOn,
                                               sharedSwitchExempt, ctx.HotelMode))
            {
                if (!_groundBeaconViolationActive)
                {
                    _groundBeaconViolationActive = true;
                    AddLightsViolation();
                    OnLog?.Invoke(_("Log_PenaltyBeacon"), Theme.Warning);
                }
            }
            else if (ctx.BeaconLightOn || sharedSwitchExempt)
            {
                // Se re-arma al encenderlo: apagarlo otra vez es otra maniobra.
                _groundBeaconViolationActive = false;
            }
        }

        public void CheckViolations(ApproachContext ctx)
        {
            // ── Overspeed ─────────────────────────────────────────────────────────
            bool isNowOverspeed = ctx.IAS > VmoKts;
            if (isNowOverspeed && !_wasOverspeed)
            {
                OverspeedCount++;
                if (IsOnAtcFrequency?.Invoke() != true) OverspeedPenaltyCount++;
                OnLog?.Invoke(_("Log_Overspeed", ctx.IAS, VmoKts), Theme.Warning);
                OnOsdMessage?.Invoke($"OVERSPEED  {ctx.IAS} KTS", OsdSeverity.Critical);
            }
            _wasOverspeed = isNowOverspeed;

            // ── Landing lights below 10 000 ft AGL ───────────────────────────────
            // Las cifras viven en `LandingLightsAglAlert`: el mismo helper pinta el AGL del panel.
            bool lightsRequired  = ctx.AGL < LandingLightsAglAlert.PenaltyAglFt;
            bool lightsViolating = lightsRequired && !ctx.LandingLightOn;
            if (lightsViolating && !_lightsViolationActive)
            {
                _lightsViolationActive = true;
                LightsViolationCount++;
                OnLog?.Invoke(_("Log_LightsBelow10k", (int)ctx.AGL), Theme.Warning);
                OnOsdMessage?.Invoke("LANDING LT OFF  −5 PTS", OsdSeverity.Warning);
            }
            else if (!lightsViolating)
                _lightsViolationActive = false;

            // ── Reminder OSD at 10 500 ft AGL in Descent with lights off ─────────
            if (ctx.Phase == FlightPhase.Descent && ctx.AGL <= LandingLightsAglAlert.ReminderAglFt && !ctx.LandingLightOn && !_landingLightReminderSent)
            {
                _landingLightReminderSent = true;
                OnOsdMessage?.Invoke("LANDING LT OFF", OsdSeverity.Warning);
            }
            else if (ctx.AGL > LandingLightsAglAlert.ReminderAglFt)
                _landingLightReminderSent = false;

            // ── 10 000 ft callout (climb) ─────────────────────────────────────────
            if (ctx.Phase == FlightPhase.Climb && ctx.AGL >= 10_000 && !_passing10kFtSent)
            {
                _passing10kFtSent = true;
                OnOsdMessage?.Invoke("10 000 FT", OsdSeverity.Info);
            }

            // ── Beacon light ──────────────────────────────────────────────────────
            bool beaconExempt = (_beaconStrobeSharedAircraft.Contains(AircraftIcao ?? "") && ctx.StrobeOn)
                             || ctx.HotelMode;
            if (!ctx.BeaconLightOn && !_beaconViolationActive && !beaconExempt)
            {
                _beaconViolationActive = true;
                LightsViolationCount++;
            }
            else if (ctx.BeaconLightOn || beaconExempt)
                _beaconViolationActive = false;

            // ── Transition Altitude ───────────────────────────────────────────────
            if (OriginTransitionAltFt > 0 && ctx.Phase == FlightPhase.Climb
                && ctx.AltitudeMsl >= (int)OriginTransitionAltFt && !_taOsdSent)
            {
                _taOsdSent = true;
                OnLog?.Invoke(_("Log_TransitionAlt", (int)OriginTransitionAltFt), Theme.MainText);
                OnOsdMessage?.Invoke("TRANS ALT  SET STD 1013", OsdSeverity.Warning);
            }

            // ── STD pressure check ────────────────────────────────────────────────
            if (OriginTransitionAltFt > 0 && ctx.Phase == FlightPhase.Climb
                && ctx.AltitudeMsl >= (int)(OriginTransitionAltFt + 1000) && !_originQnhChecked)
            {
                _originQnhChecked = true;
                CheckStdPressure(ctx.QnhMb, ctx.StdPressureApplied);
            }

            // ── Transition Level ──────────────────────────────────────────────────
            if (DestTransitionLevelFt > 0
                && (ctx.Phase == FlightPhase.Descent || ctx.Phase == FlightPhase.Approach)
                && ctx.AltitudeMsl <= (int)DestTransitionLevelFt && !_tlOsdSent)
            {
                _tlOsdSent = true;
                int fl = (int)Math.Round(DestTransitionLevelFt / 100.0);
                OnLog?.Invoke(_("Log_TransitionLevel", $"{fl:D3}"), Theme.MainText);
                OnOsdMessage?.Invoke("TRANS LEVEL  SET QNH", OsdSeverity.Warning);
            }

            // ── QNH dest check (500 ft below TL) ─────────────────────────────────
            string destIcao = EffectiveDestination ?? DestIcao;
            if (DestTransitionLevelFt > 0
                && (ctx.Phase == FlightPhase.Descent || ctx.Phase == FlightPhase.Approach)
                && ctx.AltitudeMsl <= (int)(DestTransitionLevelFt - 1000) && !_destQnhChecked)
            {
                if (!string.IsNullOrEmpty(destIcao))
                {
                    _destQnhChecked = true;
                    CheckArrivalQnhProvisionalAsync(destIcao, ctx.QnhMb).ConfigureAwait(false);
                }
            }
        }

        public void CheckStabilizedApproachGate(ApproachContext ctx)
        {
            if (_approachGateEvaluated) return;
            if (!ctx.ActivePirepPresent) return;

            double agl = ctx.AGL;

            // La compuerta de recta sigue dependiendo de la clase del avión (1.0.6): 1.000 ft jets y
            // 500 ft ligeros. El modo circular (revisión 2026-12-19.1) se decide al **cruzar** esa
            // compuerta, no antes: así un procedure turn o un vector de interceptación que todavía
            // no está alineado no se confunde con una circular.
            double straightGateAgl = StabilizedApproachGate.GateAglFt(ctx.Category);
            AcarsParamsPolicy.Stabilized gate = ScoringParameters.Stabilized();

            if (!_circlingMode)
            {
                bool atStraightGate = _prevApproachAgl > straightGateAgl && agl <= straightGateAgl;

                if (!atStraightGate)
                {
                    TrackCirclingCandidate(ctx, agl, straightGateAgl, gate);
                    _prevApproachAgl = agl;
                    return;
                }

                // El ILS y el respaldo de QNH se resuelven en el mismo punto que hasta ahora (la
                // compuerta de recta), también cuando el modo acaba siendo circular: su momento no
                // cambia y los criterios de localizador/mínimos siguen viendo el mismo estado.
                RunIlsTuningCheck(ctx);
                CheckArrivalQnhFallback(ctx);

                double offAxisDeg;
                MetarCondition weather;
                if (TryConfirmCircling(ctx, gate, out offAxisDeg, out weather))
                {
                    _circlingMode = true;
                    _offAxisTracker.Reset();
                    OnLog?.Invoke(_("Log_ApproachGateCircling",
                        offAxisDeg.ToString("F0"), PlannedLandingRunway,
                        (int)straightGateAgl, weather.ToString(), (int)gate.GateAglCirclingFt),
                        Theme.MainText);

                    // Si el servidor publicara una compuerta circular por encima de la de recta,
                    // al confirmar ya estaríamos por debajo: se evalúa en este ciclo en vez de
                    // esperar un cruce que no va a ocurrir. (El default 400 < 1.000/500 no entra
                    // por aquí.)
                    if (agl <= gate.GateAglCirclingFt)
                    {
                        _approachGateEvaluated = true;
                        EvaluateCirclingGate(ctx, gate, agl);
                    }
                    _prevApproachAgl = agl;
                    return;
                }

                _approachGateEvaluated = true;
                EvaluateStraightInGate(ctx, gate, agl);
                _prevApproachAgl = agl;
                return;
            }

            // Modo circular ya enganchado: se espera a su compuerta (400 ft por defecto).
            double circlingGateAgl = gate.GateAglCirclingFt;
            if (_prevApproachAgl > circlingGateAgl && agl <= circlingGateAgl)
            {
                _approachGateEvaluated = true;
                EvaluateCirclingGate(ctx, gate, agl);
            }
            _prevApproachAgl = agl;
        }

        /// <summary>
        /// Rastrea la desviación respecto al eje de la **pista de aterrizaje del OFP** mientras el
        /// avión desciende dentro de la banda de detección. Fuera de la banda, sin pista, sin eje o
        /// en un aeropuerto distinto del planificado se reinicia: no se acumula tiempo de otra fase.
        /// </summary>
        private void TrackCirclingCandidate(ApproachContext ctx, double agl, double straightGateAgl,
                                            AcarsParamsPolicy.Stabilized gate)
        {
            bool inBand = agl <= gate.CirclingDetectAglFt && agl > straightGateAgl;
            bool usableRunway = !string.IsNullOrEmpty(PlannedLandingRunway)
                             && PlannedLandingRunwayTrueBearing.HasValue
                             && (string.IsNullOrEmpty(EffectiveDestination)
                                 || string.Equals(EffectiveDestination, DestIcao, StringComparison.OrdinalIgnoreCase));

            if (!inBand || !usableRunway)
            {
                _offAxisTracker.Reset();
                return;
            }

            bool offAxis = CirclingApproachGate.IsOffAxis(
                ctx.Heading, PlannedLandingRunwayTrueBearing.Value, gate.CirclingAxisDeg);
            _offAxisTracker.Observe(offAxis, _clock());
        }

        /// <summary>
        /// Confirma (o descarta) la circular en el instante de cruzar la compuerta de recta. Las
        /// cuatro condiciones —fuera de eje, sostenimiento, sin veto IMC y con eje de pista— las
        /// decide <see cref="CirclingApproachGate.ShouldEnterCircling"/>.
        /// </summary>
        private bool TryConfirmCircling(ApproachContext ctx, AcarsParamsPolicy.Stabilized gate,
                                        out double offAxisDeg, out MetarCondition weather)
        {
            offAxisDeg = 0;
            weather = MetarCondition.Unknown;

            if (string.IsNullOrEmpty(PlannedLandingRunway) || !PlannedLandingRunwayTrueBearing.HasValue)
                return false;

            // La pista de referencia es la del OFP de DestIcao. Si el avión está aterrizando en un
            // aeropuerto distinto (desvío), su eje no significa nada aquí: no se concede circular.
            if (!string.IsNullOrEmpty(EffectiveDestination)
                && !string.Equals(EffectiveDestination, DestIcao, StringComparison.OrdinalIgnoreCase))
                return false;

            weather = DestinationConditionProvider != null
                ? DestinationConditionProvider(EffectiveDestination ?? DestIcao)
                : MetarCondition.Unknown;

            offAxisDeg = CirclingApproachGate.OffAxisDeg(ctx.Heading, PlannedLandingRunwayTrueBearing.Value);
            bool offAxisAtGate = offAxisDeg > gate.CirclingAxisDeg;
            bool sustained = _offAxisTracker.IsSustained(offAxisAtGate, _clock(), gate.CirclingDetectDwellS);
            bool imcVeto = CirclingApproachGate.IsImcVeto(weather);

            return CirclingApproachGate.ShouldEnterCircling(offAxisAtGate, sustained, imcVeto, true);
        }

        /// <summary>Chequeo de sintonía del ILS en la compuerta (1.0.5): decide si localizador y mínimos aplican.</summary>
        private void RunIlsTuningCheck(ApproachContext ctx)
        {
            if (_expectedIls == null || _ilsGateChecked) return;
            _ilsGateChecked = true;
            double freqDelta = Math.Abs(ctx.Nav1FreqMhz - _expectedIls.FrequencyMhz);
            if (freqDelta > ScoringParameters.IlsToleranceMhz(0.05))
            {
                OnLog?.Invoke(_("Log_IlsApproachSkipped",
                    $"{ctx.Nav1FreqMhz:F2}", $"{_expectedIls.FrequencyMhz:F2}"), Theme.MainText);
                _expectedIls  = null;
                _daAltitudeFt = null;
            }
            else
            {
                OnLog?.Invoke(_("Log_IlsTunedOk",
                    $"{ctx.Nav1FreqMhz:F2}", $"{_expectedIls.Course:F0}"), Theme.Success);
            }
        }

        /// <summary>QNH de llegada provisional cuando no hay Transition Level (respaldo de siempre).</summary>
        private void CheckArrivalQnhFallback(ApproachContext ctx)
        {
            string destIcao = EffectiveDestination ?? DestIcao;
            if (DestTransitionLevelFt <= 0 && !_destQnhChecked && !string.IsNullOrEmpty(destIcao))
            {
                _destQnhChecked = true;
                CheckArrivalQnhProvisionalAsync(destIcao, ctx.QnhMb).ConfigureAwait(false);
            }
        }

        /// <summary>La compuerta de recta, con los criterios de siempre (sin cambios en su puntuación).</summary>
        private void EvaluateStraightInGate(ApproachContext ctx, AcarsParamsPolicy.Stabilized gate, double agl)
        {
            // La ventana de velocidad **del peso**, no la del tipo: con el Vref del plan delante,
            // [Vref − 5, Vref + 15]; sin él, la tabla por categoría de siempre. Ver
            // `Helpers/ApproachSpeedWindow` para por qué el margen de arriba es 15.
            var (vappMin, vappMax) = ApproachSpeedWindow.For(VrefKt, AircraftIcao);
            // La Vapp es **informativa**: se publica en el registro y no toca la ventana. Ver
            // `ApproachSpeedWindow.Vapp`.
            int? vappKt = ApproachSpeedWindow.Vapp(VrefKt, HeadwindKt(ctx));
            int deductions = 0;

            // 2. Speed
            // **Con el Vref del plan muy por debajo de la velocidad real, la velocidad no se
            // penaliza** (`ApproachSpeedWindow.PlanVrefExplainsSpeed`): la referencia sería otra.
            // En el PIREP `ez9OqzRnYxbnGLR8` el FMC del avión daba Vref 150 y el plan 139; ir a 157
            // no es «ir rápido» si el Vref de verdad es 150. El lado lento **no se relaja**.
            // Solo se omite cuando además la velocidad cae **fuera de la ventana**: un valor dentro
            // se evalúa (y no resta nada), para no marcar como «no evaluada» una velocidad correcta.
            bool outOfWindow = ctx.IAS < vappMin || ctx.IAS > vappMax;
            bool speedSkipped = !VrefFromAircraft
                             && outOfWindow
                             && ApproachSpeedWindow.PlanVrefExplainsSpeed(ctx.IAS, VrefKt);
            if (speedSkipped)
            {
                // El texto dice **la verdad**: los 172 kt del PIREP `YxzZxO92Qnbxlqla` son 24 por
                // encima del Vref del plan (148), lo que corresponde a otra configuración de flaps;
                // antes el mensaje afirmaba que el Vref del plan «no parece el del avión» y a
                // continuación imprimía el **mismo** 148. El criterio y la clave no cambian.
                OnLog?.Invoke(_("Log_ApproachGateSpeedPlanVref",
                    ctx.IAS, VrefKt.Value, SpeedBasisDetail(vappKt),
                    ctx.IAS - VrefKt.Value), Theme.MainText);
            }
            else if (outOfWindow)
            {
                if (IsOnAtcFrequency?.Invoke() != true) deductions += 5;
                OnLog?.Invoke(_("Log_ApproachGateSpeed", ctx.IAS, vappMin, vappMax, SpeedBasisDetail(vappKt)), Theme.Warning);
            }

            // 3. Descent rate
            // **El umbral efectivo es −1.050 fpm, no −1.000** (`Helpers/ExcessiveDescentTolerance`):
            // en el PIREP `YxzZxO92Qnbxlqla` un −1.007 fpm —7 sobre el nominal— costó 5 puntos, y
            // eso es resolución de la tasa vertical, no una maniobra inestable. El mensaje publica
            // el umbral efectivo para que el registro sea transparente. −1.200 sigue contando.
            //
            // **El nominal y el mínimo vienen del servidor** desde el 05/12/2026 (`stabilized`:
            // `sink_max_fpm` / `sink_min_fpm`); sin documento, los de siempre.
            if (ExcessiveDescentTolerance.IsExcessive(ctx.VS, gate.SinkMaxFpm))
            {
                deductions += 5;
                OnLog?.Invoke(_("Log_ApproachGateVs", ctx.VS,
                    ExcessiveDescentTolerance.EffectiveThresholdFor(gate.SinkMaxFpm)), Theme.Warning);
            }
            else if (ctx.VS > -gate.SinkMinFpm)
            {
                deductions += 5;
                OnLog?.Invoke(_("Log_ApproachGateVsLow", ctx.VS), Theme.Warning);
            }

            // 4. Bank angle — ILS approaches only
            // El límite es **7° para un jet** hasta la 1.0.6 y por clase desde entonces: 15° jet,
            // 20° turbohélice, 30° pistón (el máximo del criterio real, AC 120-71B). En un avión
            // ligero en circuito visual, 7° no es una maniobra inestable. El mensaje publica el
            // límite que realmente se aplicó (hasta aquí decía siempre 7°).
            double maxBank = StabilizedApproachGate.MaxBankDeg(ctx.Category);
            if (_expectedIls != null && Math.Abs(ctx.Bank) > maxBank)
            {
                deductions += 3;
                OnLog?.Invoke(_("Log_ApproachGateBank", ctx.Bank.ToString("F1"), maxBank.ToString("F0")), Theme.Warning);
            }

            // 5. Pitch angle
            // El documento publica `pitch_min_deg` / `pitch_max_deg` (-2 / 8) para la **compuerta**, que
            // es una ventana más estrecha que el criterio de toque. Se aplican tal cual.
            if (ctx.Pitch < gate.PitchMinDeg - 0.5 || ctx.Pitch > gate.PitchMaxDeg + 2.0)
            {
                deductions += 3;
                OnLog?.Invoke(_("Log_ApproachGatePitch", ctx.Pitch.ToString("F1")), Theme.Warning);
            }

            // 6. Gear
            if (gate.GearRequired && !ctx.GearDown)
            {
                deductions += 5;
                OnLog?.Invoke(_("Log_ApproachGateGear"), Theme.Warning);
            }

            // 7. Flaps — el 50 % es el histórico y **no se mueve**; lo que cambió en v0.9.70 es que
            // este número y el que se imprime en el log son ya el mismo (`Helpers/FlapsScale`).
            // **El 50 % viene del servidor** (`flaps_min_pct`); sin documento, `FlapsScale`.
            double flapsMin = ScoringParameters.HasDocument ? gate.FlapsMinPct : FlapsScale.StabilizedMinPercent;
            if (ctx.FlapsPosition < flapsMin)
            {
                deductions += 4;
                OnLog?.Invoke(_("Log_ApproachGateFlaps", ctx.FlapsPosition.ToString("F0")), Theme.Warning);
            }

            StabilizedDeductions = deductions;

            if (deductions == 0)
                OnLog?.Invoke(_("Log_ApproachGateOk", (int)agl, VerdictBasis(vappMin, vappMax, vappKt, speedSkipped)), Theme.Success);
            else
            {
                OnLog?.Invoke(_("Log_ApproachGateUnstable", (int)agl, deductions, VerdictBasis(vappMin, vappMax, vappKt, speedSkipped)), Theme.Warning);
                OnOsdMessage?.Invoke($"UNSTABILIZED  −{deductions} PTS", OsdSeverity.Critical);
            }
        }

        /// <summary>
        /// **La compuerta circular** (revisión 2026-12-19.1): a 400 ft AGL por defecto, **sin**
        /// velocidad ni tasa de descenso (dependen del fabricante, del peso, de la configuración,
        /// del viento y de la destreza, y no hay ventana de final que describa un círculo). Se
        /// evalúan alabeo —con el límite de **circular** y para todas las clases, **aunque no haya
        /// ILS**—, cabeceo, tren y flaps.
        /// </summary>
        private void EvaluateCirclingGate(ApproachContext ctx, AcarsParamsPolicy.Stabilized gate, double agl)
        {
            int deductions = 0;

            // Bank: la regla de recta solo lo evalúa con ILS; una circular no vuela una final de ILS
            // y el límite es el de circular (30° por defecto), no el de la clase.
            double bankMax = gate.CirclingBankMaxDeg;
            if (Math.Abs(ctx.Bank) > bankMax)
            {
                deductions += 3;
                OnLog?.Invoke(_("Log_ApproachGateBank", ctx.Bank.ToString("F1"), bankMax.ToString("F0")), Theme.Warning);
            }

            if (ctx.Pitch < gate.PitchMinDeg - 0.5 || ctx.Pitch > gate.PitchMaxDeg + 2.0)
            {
                deductions += 3;
                OnLog?.Invoke(_("Log_ApproachGatePitch", ctx.Pitch.ToString("F1")), Theme.Warning);
            }

            if (gate.GearRequired && !ctx.GearDown)
            {
                deductions += 5;
                OnLog?.Invoke(_("Log_ApproachGateGear"), Theme.Warning);
            }

            double flapsMin = ScoringParameters.HasDocument ? gate.FlapsMinPct : FlapsScale.StabilizedMinPercent;
            if (ctx.FlapsPosition < flapsMin)
            {
                deductions += 4;
                OnLog?.Invoke(_("Log_ApproachGateFlaps", ctx.FlapsPosition.ToString("F0")), Theme.Warning);
            }

            StabilizedDeductions = deductions;

            if (deductions == 0)
                OnLog?.Invoke(_("Log_ApproachGateCirclingOk", (int)agl), Theme.Success);
            else
            {
                OnLog?.Invoke(_("Log_ApproachGateCirclingUnstable", (int)agl, deductions), Theme.Warning);
                OnOsdMessage?.Invoke($"UNSTABILIZED  −{deductions} PTS", OsdSeverity.Critical);
            }
        }

        /// <summary>
        /// El detalle del **origen de la ventana** para el renglón del criterio: con Vref, de dónde
        /// salió, con qué Vapp se leyó y a qué peso. Vacío sin Vref, para que la línea quede
        /// exactamente como estaba.
        /// </summary>
        private string SpeedBasisDetail(int? vappKt)
        {
            if (!ApproachSpeedWindow.IsUsable(VrefKt)) return "";

            // Formato del **piloto**, no invariante: el separador de miles de la línea sale como el
            // del resto del log (`400.100 lb` en español, `400,100` en inglés).
            var parts = new List<string> { string.Format("Vref {0} kt", VrefKt.Value) };
            // La Vapp publicada **nunca baja del Vref** y dice de dónde salió el Vref
            // (`ApproachSpeedWindow.VappText`): un «Vapp 144» sobre un Vref del plan de 139 se leía
            // como el Vref del avión y en `ez9OqzRnYxbnGLR8` el del FMC era 150.
            string vapp = ApproachSpeedWindow.VappText(vappKt, VrefKt.Value, !VrefFromAircraft);
            if (vapp != null) parts.Add(vapp);
            if (VrefWeightLbs.HasValue)
                parts.Add(string.Format("peso de planeo {0:N0} lb", VrefWeightLbs.Value));
            return " (" + string.Join(", ", parts) + ")";
        }

        /// <summary>
        /// El mismo detalle en la línea del **veredicto**, con la ventana entera. Es lo que permite
        /// auditar el −5 desde el log sin reconstruir la tabla de categorías: phpVMS lo pidió el
        /// 11/10/2026 («hoy no se puede auditar el veredicto desde el log»).
        /// </summary>
        private string VerdictBasis(int min, int max, int? vappKt, bool speedSkipped)
        {
            if (!ApproachSpeedWindow.IsUsable(VrefKt)) return "";

            var parts = new List<string>
            {
                string.Format("Vref {0} kt", VrefKt.Value),
                string.Format("ventana {0}–{1} kt", min, max),
            };
            string vapp = ApproachSpeedWindow.VappText(vappKt, VrefKt.Value, !VrefFromAircraft);
            if (vapp != null) parts.Add(vapp);
            if (VrefWeightLbs.HasValue)
                parts.Add(string.Format("peso de planeo {0:N0} lb", VrefWeightLbs.Value));
            // El veredicto tiene que decir que la velocidad **no se evaluó** y por qué: si no, un
            // criterio omitido es indistinguible de uno cumplido.
            if (speedSkipped)
                parts.Add(_("Log_ApproachGateSpeedPlanVrefNote"));
            return " · " + string.Join(", ", parts);
        }

        /// <summary>
        /// Componente **en cara** del viento del ciclo, en nudos, contra el rumbo del avión: en final
        /// el morro está alineado con el eje, así que el ángulo de deriva solo escala el coseno.
        /// `null` sin dato de viento.
        ///
        /// **No entra en la ventana** —solo alimenta la Vapp informativa—: la ventana es
        /// `[Vref − 5, Vref + 15]` y no se mueve con la meteo. Hay un matiz de referencia que conviene
        /// tener escrito: la dirección del viento viene del simulador y el rumbo del avión es
        /// verdadero; si el simulador la diera magnética, el error de la variación local movería la
        /// componente como mucho ~1 kt en el aditivo —que además cae en un suelo de 5 kt—, así que en
        /// un dato **informativo** es irrelevante. En el criterio no entra.
        /// </summary>
        private static double? HeadwindKt(ApproachContext ctx)
        {
            var wind = WindComponents.Compute(ctx.WindDirDeg, ctx.WindSpeedKt, null, ctx.Heading);
            return wind.Available ? wind.HeadwindKt : (double?)null;
        }

        public void CheckApproachBelowGate(ApproachContext ctx)
        {
            double agl = ctx.AGL;

            // ── Localizer heading alignment (below 500 ft, above 50 ft) ──────────
            // **Una desviación, un punto** (`Helpers/ExcursionCounter`). Hasta v0.9.49 esto sumaba un
            // punto por ciclo de 20 Hz con tope 2, así que un solo apartamiento de −5,1° que duró 1,5 s
            // gastaba el tope entero: en el PIREP `5ow69vzDNW5ZMayB` salieron dos líneas idénticas a
            // las 20:25:12 y 20:25:13 y costaron −2 en un aterrizaje de −126 fpm. El contador se re-arma
            // cuando el avión vuelve dentro de la tolerancia, así que dos apartamientos siguen siendo dos.
            if (_expectedIls != null && agl < 500 && agl > 50)
            {
                double hdgDelta = ((ctx.Heading - _expectedIls.Course + 540) % 360) - 180;
                bool outOfTolerance = Math.Abs(hdgDelta) > ScoringParameters.LocalizerThresholdDeg(5.0);
                if (_localizerExcursion.Update(DateTime.UtcNow, outOfTolerance)
                    && LocalizerViolations < ScoringParameters.LocalizerCap(2))
                {
                    LocalizerViolations++;
                    OnLog?.Invoke(_("Log_LocalizerDeviation",
                        $"{ctx.Heading:F0}", $"{hdgDelta:+0.0;-0.0}", $"{_expectedIls.Course:F0}"), Theme.Warning);
                }
            }

            // ── Decision altitude check ───────────────────────────────────────────
            // `_daAltitudeFt` es una altitud MSL y puede faltar (sin elevación del umbral): sin
            // dato no se compara. Comparar contra el TCH produjo el «49 < 50» del PIREP
            // `l5QVxBEmJ4yOaY2O` en un campo con el umbral a 134 ft. Y una altitud **por debajo del
            // umbral** no es una bajada de mínimos en el aire: es el datum de un avión ya en tierra
            // (49 ft MSL en un campo de 134 ft está bajo el suelo), así que tampoco se compara.
            //
            // **La bajada se marca con 15 ft de banda** (`Helpers/MinimumsTolerance`): en el PIREP
            // `YxzZxO92Qnbxlqla` los 206 ft contra una DA de 207 ft (umbral 7 + 200) son **1 ft** de
            // diferencia, o sea el escalón de un altímetro de ~10 ft, y no una violación.
            double thresholdElevFt = _expectedIls != null ? _expectedIls.ThresholdElevFt : 0.0;
            if (_daAltitudeFt.HasValue && ctx.AltitudeMsl >= thresholdElevFt
                && MinimumsTolerance.IsBelowMinimums(ctx.AltitudeMsl, _daAltitudeFt.Value, ScoringParameters.MinimumsToleranceFt(MinimumsTolerance.Ft))
                && !ctx.IsOnGround && !BelowMinimums)
            {
                BelowMinimums = true;
                OnLog?.Invoke(_("Log_BelowMinimums", ctx.AltitudeMsl, $"{_daAltitudeFt.Value:F0}",
                    $"{MinimumsTolerance.Ft:F0}",
                    $"{MinimumsTolerance.EffectiveDaFt(_daAltitudeFt.Value):F0}",
                    $"{thresholdElevFt:F0}"), Theme.Warning);
            }

            // ── Waypoint sequencing ───────────────────────────────────────────────
            if (_approachFixes != null && _nextFixIndex < _approachFixes.Count)
            {
                var fix = _approachFixes[_nextFixIndex];
                double cosLat = Math.Cos(ctx.Lat * Math.PI / 180.0);
                double dN = (fix.Lat - ctx.Lat) * 111320.0;
                double dE = (fix.Lon - ctx.Lon) * 111320.0 * cosLat;
                double distM = Math.Sqrt(dN * dN + dE * dE);
                double thresholdM = fix.IsFlyover ? 556.0 : 926.0; // 0.3 NM / 0.5 NM
                if (distM < thresholdM)
                {
                    string fixLabel = string.IsNullOrEmpty(fix.FixType)
                        ? fix.Name
                        : $"{fix.Name} ({fix.FixType})";
                    OnLog?.Invoke(_("Log_ApproachFix", fixLabel, (int)agl), Theme.MainText);
                    _nextFixIndex++;
                }
            }
        }

        // ── QNH compliance ────────────────────────────────────────────────────────

        internal async Task CheckQnhAsync(string icao, double aircraftQnhMb)
        {
            if (_departureQnhChecked) return;
            if (string.IsNullOrWhiteSpace(icao) || aircraftQnhMb <= 0 || _weatherService == null) return;
            _departureQnhChecked = true;

            double? stationQnh = await _weatherService.GetQnhMbAsync(icao);
            if (stationQnh == null)
            {
                OnLog?.Invoke(_("Log_QnhUnavailable", icao), Theme.Warning);
                return;
            }

            double diff  = Math.Abs(aircraftQnhMb - stationQnh.Value);
            string label = $"QNH | Avión: {aircraftQnhMb:F0} hPa  {icao}: {stationQnh.Value:F0} hPa  Δ{diff:F0} hPa";

            if (diff <= 2.0)
            {
                OnLog?.Invoke(_("Log_QnhOk", label), Theme.Success);
            }
            else
            {
                if (diff > QnhMaxDeltaHpa) QnhMaxDeltaHpa = diff;
                QnhViolations++;
                OnLog?.Invoke(_("Log_QnhPenalty", label), Theme.Warning);
                OnOsdMessage?.Invoke("PENALTY  QNH  −5 PTS", OsdSeverity.Warning);
            }
        }

        // Real-time-only feedback for the arrival QNH check (TL−1000 ft gate / 1000 ft
        // AGL fallback). Does NOT touch QnhViolations — EffectiveDestination may still
        // be wrong at this point (diversion not yet confirmed, or the gate fired far
        // from any airport). The authoritative decision is made later by
        // FinalizeArrivalQnhAsync, using the FINAL known destination and the aircraft's
        // CURRENT QNH setting rather than this moment's snapshot.
        internal async Task CheckArrivalQnhProvisionalAsync(string icao, double aircraftQnhMb)
        {
            if (string.IsNullOrWhiteSpace(icao) || aircraftQnhMb <= 0 || _weatherService == null) return;

            double? stationQnh = await _weatherService.GetQnhMbAsync(icao);
            if (stationQnh == null)
            {
                OnLog?.Invoke(_("Log_QnhUnavailable", icao), Theme.Warning);
                _provisionalArrivalQnhViolation = null;
                return;
            }

            double diff  = Math.Abs(aircraftQnhMb - stationQnh.Value);
            string label = $"QNH | Avión: {aircraftQnhMb:F0} hPa  {icao}: {stationQnh.Value:F0} hPa  Δ{diff:F0} hPa";

            if (diff <= 2.0)
            {
                _provisionalArrivalQnhViolation = false;
                OnLog?.Invoke(_("Log_QnhOk", label), Theme.Success);
            }
            else
            {
                _provisionalArrivalQnhViolation = true;
                OnLog?.Invoke(_("Log_QnhPenaltyProvisional", label), Theme.Warning);
                OnOsdMessage?.Invoke("QNH MISMATCH  PENDING CONFIRMATION", OsdSeverity.Warning);
            }
        }

        // Authoritative, awaited, single-shot arrival-QNH reconciliation. Called once
        // from FlightManager.Lifecycle.FilePirep(), before BuildScoreData()/
        // ComputeScore(), using the FINAL known destination and the aircraft's CURRENT
        // QNH setting — not the possibly-stale snapshot captured by the provisional
        // check earlier in the flight. Only place that scores the arrival-QNH component.
        internal async Task FinalizeArrivalQnhAsync(string finalDestIcao, double currentAircraftQnhMb)
        {
            if (_arrivalQnhFinalized) return;
            _arrivalQnhFinalized = true;

            if (!_destQnhChecked) return;  // no provisional check ever ran — nothing to finalize

            if (string.IsNullOrWhiteSpace(finalDestIcao) || currentAircraftQnhMb <= 0 || _weatherService == null)
                return;

            double? stationQnh = await _weatherService.GetQnhMbAsync(finalDestIcao);
            if (stationQnh == null)
            {
                // No definitive answer — per the "F1 stewards" rule, an unconfirmed flag
                // is never scored. If a provisional violation was flagged earlier, it is
                // explicitly dropped here rather than silently kept.
                if (_provisionalArrivalQnhViolation == true)
                    OnLog?.Invoke(_("Log_QnhFinalIndeterminate", finalDestIcao), Theme.Warning);
                return;
            }

            double diff  = Math.Abs(currentAircraftQnhMb - stationQnh.Value);
            string label = $"QNH | Avión: {currentAircraftQnhMb:F0} hPa  {finalDestIcao}: {stationQnh.Value:F0} hPa  Δ{diff:F0} hPa";

            if (diff > 2.0)
            {
                if (diff > QnhMaxDeltaHpa) QnhMaxDeltaHpa = diff;
                QnhViolations++;
                OnLog?.Invoke(_("Log_QnhFinalPenalty", label), Theme.Warning);
                OnOsdMessage?.Invoke("PENALTY  QNH ARRIVAL  −5 PTS", OsdSeverity.Warning);
            }
            else if (_provisionalArrivalQnhViolation == true)
            {
                // The exact bug being fixed: an earlier provisional flag (against the
                // wrong, planned destination) is reversed now that the real arrival
                // airport is known.
                OnLog?.Invoke(_("Log_QnhPenaltyReversed", label), Theme.Success);
            }
            // else: was OK provisionally (or never determined) and is still OK — stay
            // silent, matches the single-log-line behavior of a normal, non-diverted flight.
        }

        internal void CheckStdPressure(double aircraftQnhMb, bool stdByPressure = false)
        {
            const double stdMb = 1013.25;
            double diff  = Math.Abs(aircraftQnhMb - stdMb);
            string label = $"STD | Avión: {aircraftQnhMb:F0} hPa  STD: 1013 hPa  Δ{diff:F0} hPa";
            bool qnhSaysStd = diff <= 2.0;

            // Segunda procedencia (VHR640): si `0x0330` se queda en el QNH de salida pero la
            // lectura del altímetro coincide con la altitud de presión, el avión sí está en STD.
            if (qnhSaysStd || stdByPressure)
            {
                if (!qnhSaysStd) label += "  (STD por altitud de presión)";
                OnLog?.Invoke(_("Log_QnhOk", label), Theme.Success);
            }
            else
            {
                // No incrementa QnhViolations: ese contador es exclusivamente para los
                // checks de salida y llegada. Mezclarlos permitía que un STD incorrecto
                // agotara el tope de QNH y enmascarara la penalización de llegada real.
                StdPressureViolation = true;
                OnLog?.Invoke(_("Log_QnhPenalty", label), Theme.Warning);
                OnOsdMessage?.Invoke("PENALTY  STD PRESSURE  −5 PTS", OsdSeverity.Warning);
            }
        }
    }
}
