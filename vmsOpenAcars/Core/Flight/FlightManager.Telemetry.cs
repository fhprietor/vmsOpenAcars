using System;
using System.Threading.Tasks;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models;
using vmsOpenAcars.Services;
using vmsOpenAcars.UI;
using vmsOpenAcars.UI.Forms;
using static vmsOpenAcars.Helpers.L;

namespace vmsOpenAcars.Core.Flight
{
    public partial class FlightManager
    {
        private void RegisterTouchdown(int verticalSpeed)
        {
            if (_td.Captured) return;

            // **El G que se puntúa es el que se mide**, no uno deducido del descenso. Hasta v0.9.69
            // aquí había una tabla —`vs <= 350 → 1.85 g`— que en el PIREP `D0Wy9Pa7GNB5pYEo` penalizó
            // 15 puntos un toque de **−346 fpm** cuyo acelerómetro decía **1,32 g** (escalón `≤1.5 g`:
            // 0 puntos). La lectura llega en el mismo ciclo: `FsuipcService` publica la ventana de 1 s
            // del contacto en `RawTelemetryData.TouchdownGForce`. **0 = no medido**, y el scoring lo
            // omite en vez de inventar.
            double gforce = LastRawData?.TouchdownGForce ?? 0.0;
            // El evento de FSUIPC puede llegar **después de la rodadura** (en `nELjXrV8mvZg2PZK`
            // llegó 33 s tarde), y entonces su ventana de 1 s ya no contiene el contacto y deja
            // `TouchdownGForce = 0`: el registro publicaba «— G» y el scoring omitía el criterio.
            // El G **del frame del toque** (el que captura la máquina de fases) es el fallback
            // honesto: 0 sigue siendo «no medido» y el scoring lo omite.
            if (gforce <= 0.0) gforce = LastRawData?.GForce ?? 0.0;

            _td.Capture(verticalSpeed, _currentPitch, _currentBank, gforce, CurrentLat, CurrentLon, CurrentHeading);

            // El campo de llegada, con la posición del toque: es la referencia de la comprobación
            // de posición desde aquí en adelante (nunca la base del piloto, que phpVMS tarda en
            // actualizar). Ver `PositionCheckPolicy`.
            string arrivalIcao = _effectiveDestination ?? _activePlan?.Destination ?? _currentAirport;
            if (!string.IsNullOrEmpty(arrivalIcao))
                _arrivalPosition = new ArrivalPosition(arrivalIcao, CurrentLat, CurrentLon);

            _approachValidator.ClearBelowMinimumsIfLanded();
            _reverserMonitor.OnTouchdown();
            OnLog?.Invoke("Reversa: monitoreando despliegue post-aterrizaje (offset 0x207C/0x217C)", Theme.MainText);
            OnLandingDetected?.Invoke(verticalSpeed, gforce, _currentPitch, _currentBank);
        }

        private void ApplyRawData(RawTelemetryData data)
        {
            LastRawData = data;
            HasSimulatorData = true;

            CurrentAltitude          = (int)data.AltitudeFeet;
            CurrentGroundSpeed       = (int)data.GroundSpeedKt;
            CurrentVerticalSpeed     = (int)data.VerticalSpeedFpm;
            IsOnGround               = data.IsOnGround;
            if (data.GroundAltitudeFeet > 0)
                _groundAltitudeFeet  = data.GroundAltitudeFeet;
            CurrentLat               = data.Latitude;
            CurrentLon               = data.Longitude;
            CurrentHeading           = data.HeadingDeg;
            _currentPitch            = data.PitchDeg;
            _currentBank             = data.BankDeg;
            CurrentIndicatedAirspeed = data.IndicatedAirspeedKt > 0
                                           ? (int)data.IndicatedAirspeedKt
                                           : (int)data.GroundSpeedKt;
            CurrentFuel              = data.FuelLbs * 0.453592;
            CurrentTransponder       = data.Transponder;

            if (data.AutopilotEngaged)
            {
                _apDisengagedCounter = 0;
                _apEngagedCounter = Math.Min(_apEngagedCounter + 1, ApEngageDebounce);
                if (_apEngagedCounter >= ApEngageDebounce && !AutopilotEngaged)
                {
                    bool isAirbornePhase = CurrentPhase == FlightPhase.Takeoff  ||
                                          CurrentPhase == FlightPhase.Climb     ||
                                          CurrentPhase == FlightPhase.Enroute   ||
                                          CurrentPhase == FlightPhase.Descent   ||
                                          CurrentPhase == FlightPhase.Approach;
                    if (isAirbornePhase)
                    {
                        AutopilotEngaged = true;
                        OnLog?.Invoke(_("Log_AutopilotEngaged", data.ApNavMode, data.ApVertMode, (int)CurrentAGL), Theme.MainText);
                    }
                }
            }
            else
            {
                // **Soltar también exige sostenido** (v0.9.51). Antes bastaba **un frame** con la
                // bandera a 0 para anunciar «AP DISENGAGED» —a 200 ft, justo en la final—; ahora hacen
                // falta las mismas seis muestras que para enganchar.
                _apEngagedCounter = 0;
                if (AutopilotEngaged)
                {
                    _apDisengagedCounter = Math.Min(_apDisengagedCounter + 1, ApEngageDebounce);
                    if (_apDisengagedCounter >= ApEngageDebounce)
                    {
                        AutopilotEngaged     = false;
                        _apDisengagedCounter = 0;
                        OnLog?.Invoke(_("Log_AutopilotDisengaged", (int)CurrentAGL), Theme.Warning);
                    }
                }
                else
                {
                    _apDisengagedCounter = 0;
                }
            }

            SimTime            = DateTime.UtcNow;
            RadarAltitude      = data.RadarAltitudeFeet;
            PositionOrder      = data.Order;
            _isParkingBrakeSet = data.ParkingBrakeOn;

            IsGearDown           = data.GearDown;
            CurrentFlapsPosition = data.FlapsPercent;
            FlapsLabel           = data.FlapsLabel;

            DebounceState(data.SpoilersDeployed, ref _isSpoilersOn,      ref _pendingSpoilers, ref _spoilersPending, SpoilersDebounceSeconds);
            AreSpoilersDeployed  = _isSpoilersOn;
            AutobrakeSetting     = data.AutobrakeSetting;

            DebounceState(data.NavLightOn,     ref _isNavOn,          ref _pendingNavOn,    ref _navPending,     LightDebounceSeconds);
            DebounceState(data.BeaconLightOn,  ref _isBeaconOn,       ref _pendingBeaconOn, ref _beaconPending,  LightDebounceSeconds);
            DebounceState(data.LandingLightOn, ref _isLandingLightOn, ref _pendingLandingOn, ref _landingPending, LightDebounceSeconds);
            DebounceState(data.TaxiLightOn,    ref _isTaxiLightOn,    ref _pendingTaxiOn,   ref _taxiPending,    LightDebounceSeconds);
            DebounceState(data.StrobeLightOn,  ref _isStrobeOn,       ref _pendingStrobeOn, ref _strobePending,  LightDebounceSeconds);
            IsNavLightOn     = _isNavOn;
            IsBeaconLightOn  = _isBeaconOn;
            IsLandingLightOn = _isLandingLightOn;
            IsTaxiLightOn    = _isTaxiLightOn;
            IsStrobeLightOn  = _isStrobeOn;

            ApNavMode     = data.ApNavMode;
            ApVertMode    = data.ApVertMode;
            AircraftQnhMb = data.AircraftQnhMb;
            N1_1 = data.N1_1; N1_2 = data.N1_2;
        }

        private void CheckEngineEvents(RawTelemetryData data)
        {
            if (data.EnginesRunning && !_areEnginesOn && !string.IsNullOrEmpty(ActivePirepId))
            {
                // El beacon no se comprueba aqui: la transicion se perdia cuando los motores ya estaban
                  // en marcha al activarse el PIREP ("ENG1 pre-arrancado"), que es el caso del piloto
                  // del BE58 del 30/11/2026. Lo cubre CheckGroundBeacon, que es de estado y corre
                  // en cada ciclo, con la misma penalizacion y el mismo log.

                if (CurrentPhase == FlightPhase.Boarding && !_timer.BlockOffRecorded && !data.HotelModeActive)
                {
                    OnLog?.Invoke(_("Log_BlockOffEngines"), Theme.MainText);
                    Task.Run(() => UpdateBlockOffTime());
                }
            }

            if (!data.EnginesRunning && _areEnginesOn && CurrentPhase == FlightPhase.TaxiIn)
            {
                string shutdownWarning = _reverserMonitor.CheckShutdown();
                if (shutdownWarning != null)
                {
                    _pen.EngineCooldownViolation = true;
                    OnLog?.Invoke($"⚠️ {shutdownWarning}", Theme.Warning);
                }

                string addonWarning = _reverserMonitor.CheckAddonSupport();
                if (addonWarning != null)
                    OnLog?.Invoke($"ℹ️ {addonWarning}", Theme.MainText);
            }

            _engStartMonitor.Update(data.Eng1Running, data.Eng2Running,
                data.N2_1, data.N2_2,
                data.OilPress_1, data.OilPress_2,
                data.OilTemp_1, data.OilTemp_2);

            if (!_engStabilizedOsdFired && !string.IsNullOrEmpty(ActivePirepId))
            {
                // Jets/turboprops in this fleet are always twins — require BOTH engines
                // running and stabilized, not just whichever one currently is. Using the
                // old "any running engine is stable" check, a not-yet-started engine 2
                // (Eng2Running still false — "running" is gated on N1>15%, which lags N2
                // during a real start) counted as vacuously fine, so the OSD fired off
                // engine 1 alone while engine 2 was mid-spool-up (e.g. N2 ~40%, N1 still
                // below threshold). Piston aircraft in this app's fleet can genuinely be
                // single-engine (C172/C182/C208 — Eng2Running never becomes true), so they
                // keep the original per-engine check.
                bool isMultiEngineType = data.EngineCategory == FsuipcService.AircraftCategory.Jet
                                       || data.EngineCategory == FsuipcService.AircraftCategory.Turboprop;

                bool engineReady;
                if (isMultiEngineType)
                {
                    engineReady = data.Eng1Running && data.Eng2Running
                               && _engStartMonitor.Eng1Stabilized && _engStartMonitor.Eng2Stabilized;
                }
                else
                {
                    bool anyRunning = data.Eng1Running || data.Eng2Running;
                    bool allStab    = (!data.Eng1Running || _engStartMonitor.Eng1Stabilized)
                                   && (!data.Eng2Running || _engStartMonitor.Eng2Stabilized);
                    engineReady = anyRunning && allStab;
                }

                if (engineReady &&
                    (CurrentPhase == FlightPhase.Boarding ||
                     CurrentPhase == FlightPhase.Pushback ||
                     CurrentPhase == FlightPhase.TaxiOut))
                {
                    _engStabilizedOsdFired = true;
                    OnOsdMessage?.Invoke("ENGINES STABLE  ✓", OsdSeverity.Info);
                    OnLog?.Invoke("✅ Motores estabilizados — aceite en temperatura", Theme.Success);
                }
            }

            _areEnginesOn    = data.EnginesRunning;
            _hotelModeActive = data.HotelModeActive;
        }

        /// <summary>
        /// Contador del rodaje con un solo motor. Acumula **tiempo**, no ciclos de sondeo: el ciclo es
        /// una unidad interna que no se le puede enseñar al piloto ni comparar entre versiones, y
        /// cambiar la frecuencia de sondeo habría movido el veredicto sin tocar la regla.
        /// </summary>
        /// <param name="dtSeconds">
        /// Segundos creíbles desde el ciclo anterior, ya filtrados por
        /// <see cref="SampleClock.CountableSeconds"/> en el llamante.
        /// </param>
        private void UpdateSingleEngineTaxi(RawTelemetryData data, double dtSeconds)
        {
            if (data.Eng1Running && data.Eng2Running)
                _pen.BothEnginesRunning = true;

            if (string.IsNullOrEmpty(ActivePirepId)) return;

            bool oneEngineOnly = data.Eng1Running ^ data.Eng2Running;

            // El movimiento se mide por **desplazamiento**, no por la velocidad de tierra: con el avión
            // aparcado el simulador publica 4-7 kt (PIREP `29Z3A8r748rGPnzq`: 60 m en ocho minutos con
            // IAS 0), y eso falseaba el criterio en los dos sentidos a la vez —243 s de más en el
            // denominador y ~90 s de regalo en el numerador—.
            _groundMotion.Observe(data.Latitude, data.Longitude, dtSeconds);

            bool anyEngine      = data.Eng1Running || data.Eng2Running;
            bool moved          = _groundMotion.WindowMetres >= SingleEngineTaxiPolicy.MinMovingMetres;
            bool moving         = SingleEngineTaxiPolicy.CountsAsMoving(
                                      _groundMotion.WindowMetres, data.Eng1Running, data.Eng2Running);
            bool noEngineMoving = moved && !anyEngine;

            if (CurrentPhase == FlightPhase.Pushback)
            {
                // Rodando **antes** de que la fase cambie: se guarda desde la última parada y se vuelca
                // a `TaxiOut` cuando la fase se declare (`Helpers/TaxiStartAccrual`). En el PIREP
                // `rMBVEKj5PZzx0pX9` eran 110 s de rodaje real que se perdían porque `TAXI OUT` llegó
                // 299 s tarde (sin evento de freno de parqueo, disparó el rescate de 300 s).
                _taxiStart.Feed(dtSeconds, moving ? _groundMotion.StepMetres : 0.0, moving, oneEngineOnly);
            }
            else if (CurrentPhase == FlightPhase.TaxiOut)
            {
                // El tramo que se rodó antes de la transición entra aquí una sola vez, y entra con el
                // tiempo y los metros que de verdad se hicieron, no con una estimación.
                if (!_taxiStart.Consumed &&
                    _taxiStart.Take(out double preMoving, out double preSingle, out double preMetres))
                {
                    _pen.TaxiOutMovingSeconds       += preMoving;
                    _pen.TaxiOutSingleEngineSeconds += preSingle;
                    _pen.TaxiOutMetres              += preMetres;
                }

                if (moving)
                {
                    _pen.TaxiOutMovingSeconds += dtSeconds;
                    _pen.TaxiOutMetres        += _groundMotion.StepMetres;
                    if (oneEngineOnly) _pen.TaxiOutSingleEngineSeconds += dtSeconds;
                }
                else if (noEngineMoving) _pen.TaxiOutNoEngineSeconds += dtSeconds;
            }
            else if (CurrentPhase == FlightPhase.TaxiIn)
            {
                if (moving)
                {
                    _pen.TaxiInMovingSeconds += dtSeconds;
                    _pen.TaxiInMetres        += _groundMotion.StepMetres;
                    if (oneEngineOnly) _pen.TaxiInSingleEngineSeconds += dtSeconds;
                }
                else if (noEngineMoving) _pen.TaxiInNoEngineSeconds += dtSeconds;
            }
        }

        /// <summary>El movimiento medido por **desplazamiento**, compartido con la gracia de las luces.</summary>
        private readonly GroundMotion _groundMotion = new GroundMotion();

        /// <summary>El rodaje anterior a TaxiOut, guardado desde la última parada.</summary>
        private readonly TaxiStartAccrual _taxiStart = new TaxiStartAccrual();

        /// <summary>Segundos que el avión lleva parado en tierra con una fase de vuelo.</summary>
        private double _stuckAirPhaseSeconds;
        /// <summary>Ya se avisó de esta racha, para no repetir la línea en cada ciclo.</summary>
        private bool _stuckAirPhaseWarned;

        /// <summary>
        /// **Dice en voz alta que la fase no se corresponde con el avión**, cuando lleva un rato así.
        ///
        /// El caso que lo obliga es el PIREP real `RBmrBApLOjWlYmO2`: su BE58 se quedó clasificado en
        /// `Climb` desde el falso touch-and-go de las 03:36:02 y **nunca volvió al suelo**, así que
        /// `OnBlock` —al que sólo se llega desde `TaxiIn`— fue inalcanzable y el piloto se quedó **sin
        /// poder enviar el PIREP**: lo único que le ofrecía la aplicación era cancelar, que lo borra.
        /// La traza del vuelo lo enseña en crudo: de **03:36:06 a 03:39:19**, `ICL` con **GS 6–21 kt** y
        /// el **MSL clavado en 873–880 ft**.
        ///
        /// De momento esto **sólo lo dice**; el rescate de la fase es el paso siguiente de esta misma
        /// lista y reutiliza <see cref="StuckAirPhasePolicy.ShouldWarn"/>, que es por lo que la regla
        /// vive en un helper puro y no aquí dentro.
        /// </summary>
        private void UpdateStuckAirPhase(double dtSeconds)
        {
            if (string.IsNullOrEmpty(ActivePirepId) ||
                !StuckAirPhasePolicy.IsStuck(CurrentPhase, CurrentGroundSpeed, CurrentVerticalSpeed))
            {
                // Se rearma sola: si vuelve a pasar, vuelve a avisar.
                _stuckAirPhaseSeconds = 0.0;
                _stuckAirPhaseWarned  = false;
                return;
            }

            _stuckAirPhaseSeconds += dtSeconds;
            if (_stuckAirPhaseWarned || !StuckAirPhasePolicy.ShouldWarn(_stuckAirPhaseSeconds)) return;

            _stuckAirPhaseWarned = true;
            OnLog?.Invoke(_("Log_AirPhaseOnGround", CurrentGroundSpeed, CurrentVerticalSpeed), Theme.Warning);
        }

        private void UpdateFlightTracking(RawTelemetryData data)
        {
            if (string.IsNullOrEmpty(ActivePirepId)) return;

            // La pista del OFP y su eje verdadero para el modo circular: barato cuando ya está
            // resuelto, y no bloquea si NavData aún no ha terminado su descarga.
            SyncPlannedLandingRunway();

            if (_lastPosition.HasValue)
            {
                double distKm = CalculateDistanceKm(
                    _lastPosition.Value.lat, _lastPosition.Value.lon,
                    data.Latitude, data.Longitude);
                if (distKm > 0 && distKm < 10)
                    _totalDistanceKm += distKm;
            }
            _lastPosition    = (data.Latitude, data.Longitude);
            _lastPositionTime = DateTime.UtcNow;

            if (!data.IsOnGround && !_lastAirborneTime.HasValue)
                _lastAirborneTime = DateTime.UtcNow;

            if (data.IsOnGround && _td.Captured)
            {
                // **La lectura de reversa pasa antes por plausibilidad** (`Helpers/ReverserPlausibility`):
                // en el PIREP `ez9OqzRnYxbnGLR8` el PMDG publicó **100 % / 100 %** a las 02:26:37,
                // ya rodando, después del despliegue real de las 02:26:15 (`11 % / 2 %`). Fuera de
                // la carrera de frenada la lectura se **ignora** —no cuenta como usada, no sube el
                // máximo y no arrastra el cool-down—.
                double sinceTouchdown = _td.Timestamp != DateTime.MinValue
                    ? (DateTime.UtcNow - _td.Timestamp).TotalSeconds
                    : double.MaxValue;
                if (ReverserPlausibility.IsPlausibleDeployment(data.GroundSpeedKt, sinceTouchdown))
                    _reverserMonitor.Update(data.Rev1Pct, data.Rev2Pct);

                // Se publica **cuando ocurre**. Hasta v0.9.49 el único aviso llegaba al entrar en
                // TaxiIn —44 s después del toque en `5ow69vzDNW5ZMayB`—, así que el bloque de datos de
                // aterrizaje decía «Reversas: 0% / 0%» (leído en el mismo tick del toque, antes de que
                // se desplegaran) y el piloto no veía la reversa por ningún lado hasta el rodaje.
                if (_reverserMonitor.FirstDetection)
                    OnLog?.Invoke(
                        $"Reversa: desplegada  ENG1 {_reverserMonitor.MaxEng1RevPct:F0}%  ENG2 {_reverserMonitor.MaxEng2RevPct:F0}%",
                        Theme.MainText);
            }

            _phaseMachine.Update(BuildPhaseInput());

            // El beacon **en tierra** se comprueba siempre (1.0.7). Antes todo esto vivía dentro del
            // `if (!IsOnGround)`, así que arrancar motores sin beacon no costaba nada: el piloto del
            // BE58 del 30/11/2026 lo reportó y tenía razón.
            {
                var groundCtx = BuildApproachContext(data);
                _approachValidator.CheckGroundBeacon(groundCtx);
            }

            if (!data.IsOnGround)
            {
                var ctx = BuildApproachContext(data);
                _approachValidator.CheckViolations(ctx);
                if (CurrentPhase == FlightPhase.Approach)
                {
                    _approachValidator.CheckStabilizedApproachGate(ctx);
                    _approachValidator.CheckApproachBelowGate(ctx);
                }
            }
        }

        private PhaseInput BuildPhaseInput() => new PhaseInput
        {
            Altitude                = CurrentAltitude,
            GroundSpeed             = CurrentGroundSpeed,
            VerticalSpeed           = CurrentVerticalSpeed,
            IsOnGround              = IsOnGround,
            Pitch                   = _currentPitch,
            Lat                     = CurrentLat,
            Lon                     = CurrentLon,
            Heading                 = CurrentHeading,
            CruiseAltitude          = _activePlan?.CruiseAltitude ?? 10000,
            TotalDistanceNm         = _activePlan?.Distance ?? 100,
            DestinationElevation    = double.IsNaN(ArrivalAirportElevationRaw)
                                          ? _destinationElevation
                                          : ArrivalAirportElevationRaw,
            DistanceToDestinationNm = -1,
            Origin                  = _activePlan?.Origin ?? _currentAirport,
            Destination             = _activePlan?.Destination ?? _currentAirport,
            AreEnginesOn            = _areEnginesOn,
            HotelModeActive         = _hotelModeActive,
            // El freno de parqueo es la señal de fin del empuje estando en `Pushback` (v0.9.40).
            ParkingBrakeSet         = _isParkingBrakeSet,
            SecondsSinceTouchdown   = _td.Timestamp != DateTime.MinValue
                                        ? (DateTime.UtcNow - _td.Timestamp).TotalSeconds
                                        : double.MaxValue,
        };

        /// <summary>
        /// Traduce la categoría del simulador a la del helper puro. Vive aquí y no en el helper para
        /// que `Helpers/` no dependa de la capa de servicios.
        /// </summary>
        private static AircraftClass StabilizedApproachGateClass(FsuipcService.AircraftCategory category)
        {
            switch (category)
            {
                case FsuipcService.AircraftCategory.Jet:        return AircraftClass.Jet;
                case FsuipcService.AircraftCategory.Turboprop:  return AircraftClass.Turboprop;
                case FsuipcService.AircraftCategory.Piston:     return AircraftClass.Piston;
                case FsuipcService.AircraftCategory.Helicopter: return AircraftClass.Helicopter;
                default:                                        return AircraftClass.Unknown;
            }
        }

        private ApproachContext BuildApproachContext(RawTelemetryData data) => new ApproachContext
        {
            Category         = StabilizedApproachGateClass(data.EngineCategory),
            Phase            = CurrentPhase,
            AGL              = CurrentAGL,
            AltitudeMsl      = CurrentAltitude,
            IAS              = CurrentIndicatedAirspeed,
            VS               = CurrentVerticalSpeed,
            Bank             = _currentBank,
            Pitch            = _currentPitch,
            Heading          = CurrentHeading,
            Lat              = CurrentLat,
            Lon              = CurrentLon,
            LandingLightOn   = data.LandingLightOn,
            BeaconLightOn    = _isBeaconOn,
            StrobeOn         = _isStrobeOn,
            HotelMode        = data.HotelModeActive,
            GearDown         = data.GearDown,
            IsOnGround       = data.IsOnGround,
            // Para el beacon en tierra (1.0.7): arrancar motores sin beacon es la maniobra que el
            // beacon existe para señalar.
            EnginesRunning   = _areEnginesOn,
            FlapsPosition    = data.FlapsPercent,
            QnhMb            = AircraftQnhMb,
            StdPressureApplied = data.StdPressureApplied,
            Nav1FreqMhz      = data.Nav1FrequencyMhz,
            // Viento del simulador, solo para la Vapp informativa del registro de la compuerta.
            WindDirDeg       = data.WindDirDeg,
            WindSpeedKt      = data.WindSpeedKt,
            ActivePirepPresent = !string.IsNullOrEmpty(ActivePirepId),
        };
    }
}
