using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using vmsOpenAcars.Core.Helpers;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models;
using vmsOpenAcars.Services;
using vmsOpenAcars.UI;
using static vmsOpenAcars.Helpers.L;

namespace vmsOpenAcars.Core.Flight
{
    public partial class FlightManager
    {
        private void ResetFlightState()
        {
            ActivePirepId = "";
            _activePlan = null;
            _phaseMachine.Reset();
            _totalDistanceKm  = 0;
            _lastAirborneTime = null;
            _lastPosition     = null;
            _lastPositionTime = null;
            _timer.Reset();
            _initialFuel = 0;
            _totalFuelUsed = 0;
            _fuelAtTakeoffRoll = 0;
            _fuelAtTaxiInStart = 0;
            CurrentFuel = 0;
            _effectiveDestination = null;
            _divertedAirport = null;
            _arrivalPosition = null;
            _approachRunwayName = null;
            _arrivalReferenceActive = false;
            Interlocked.Exchange(ref _arrivalAirportElevationBits, BitConverter.DoubleToInt64Bits(UnknownElevation));
            _td.Reset();
            _pen.Reset();
            _approachValidator.Reset();
            _engStartMonitor.Reset();
            _reverserMonitor.Reset();
            _engStabilizedOsdFired = false;
            // El aviso de ruta y su acuse son del vuelo que se cierra: si sobrevivieran, el siguiente
            // vuelo mandaría `route_ack = 1` sin que nadie hubiera sido advertido.
            RouteWarning      = null;
            RouteAcknowledged = false;
            OnPhaseChanged?.Invoke(CurrentPhase.ToString());
            PhaseChanged?.Invoke(CurrentPhase);
        }

        private async Task UpdatePirepStatus(string statusCode)
        {
            if (string.IsNullOrEmpty(ActivePirepId)) return;
            try
            {
                bool success = await _apiService.UpdatePirep(ActivePirepId, new { status = statusCode });
                if (success) OnLog?.Invoke(_("Log_PirepStatus", statusCode), Theme.MainText);
            }
            catch (Exception ex) { OnLog?.Invoke(_("Log_ErrorPirepStatus", ex.Message), Theme.Danger); }
        }

        private async Task UpdateBlockOffTime()
        {
            if (string.IsNullOrEmpty(ActivePirepId) || _timer.BlockOffRecorded) return;
            try
            {
                bool ok = await _apiService.UpdatePirep(ActivePirepId,
                    new { block_off_time = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss") });
                if (ok)
                {
                    _timer.RecordBlockOff(DateTime.UtcNow);
                    OnLog?.Invoke(_("Log_BlockOff", _timer.ServerBlockOffTime.ToString("HH:mm:ss")), Theme.MainText);

                    if (_activePlan?.ScheduledOutTime > 0)
                    {
                        var std = DateTimeOffset.FromUnixTimeSeconds(_activePlan.ScheduledOutTime).UtcDateTime;
                        double deltaMins = (_timer.ServerBlockOffTime - std).TotalMinutes;
                        // La **magnitud** del criterio `on_time` del servidor: los minutos de desvío,
                        // en valor absoluto. Se guarda siempre —también cuando está dentro de la
                        // tolerancia— porque la banda que decide es la suya, no el 10 del cliente.
                        _pen.DepartureDelayMinutes = Math.Abs(deltaMins);
                        if (Math.Abs(deltaMins) > 10)
                        {
                            _pen.DepartedLate = true;
                            string deptKey = deltaMins > 0 ? "Log_DepartedTooLate" : "Log_DepartedTooEarly";
                            OnLog?.Invoke(_( deptKey, (int)Math.Abs(deltaMins), std.ToString("HH:mm")), Theme.Warning);
                        }
                        else
                        {
                            OnLog?.Invoke(_("Log_DepartedOnTime", $"{deltaMins:+0;-0}", std.ToString("HH:mm")), Theme.Success);
                        }
                    }
                }
                else OnLog?.Invoke(_("Log_BlockOffError"), Theme.Warning);
            }
            catch (Exception ex) { OnLog?.Invoke(_("Log_BlockOffSaveError", ex.Message), Theme.Danger); }
        }

        public async Task<bool> CancelFlight()
        {
            if (string.IsNullOrEmpty(ActivePirepId)) return false;
            bool success = await _apiService.DeletePirep(ActivePirepId);
            if (success) { OnLog?.Invoke(_("Log_FlightCancelled"), Theme.Warning); ResetFlightState(); }
            return success;
        }

        public async Task<bool> StartFlight(SimbriefPlan plan, Pilot pilot, double actualFuel)
        {
            if (_apiService == null) { OnLog?.Invoke(string.Format("{0}: ApiService not configured.", _("Error")), Theme.Warning); return false; }
            if (actualFuel <= 0) { OnLog?.Invoke(string.Format("{0}: No fuel data from simulator.", _("Error")), Theme.Warning); return false; }

            // Reset all scoring state before the API call so stale data from a
            // previous flight never survives into a new one, even if prefileing fails.
            _apEngagedCounter = 0;
                   AirspaceViolations    = 0;
                   AirspaceViolationDetail = "";
            RouteWarning        = null;
            RouteAcknowledged   = false;
            _taxiStart.Reset();
            _apDisengagedCounter = 0;
            _td.Reset();
            _pen.Reset();
            _approachValidator.Reset();

            _activePlan = plan;
            _activePilot = pilot;

            // Vuelo nuevo: ni el cierre del anterior ni su ancla de llegada pueden sobrevivir.
            _pirepFiled         = false;
            _arrivalPosition    = null;
            _approachRunwayName = null;

            OnLog?.Invoke($"{_("SendingPrefile")}...", Theme.MainText);

            double plannedFuel = plan.BlockFuel;
            plan.BlockFuel = actualFuel;

            var result = await _apiService.PrefileFlight(plan, pilot);
            ActivePirepId = result.PirepId;

            // El aviso de ruta se guarda **aunque el vuelo no llegue a empezar**: es lo que la UI
            // enseña antes de conectar y lo que se convierte en `fields.route_ack` si el piloto
            // acepta. Un prefile sin aviso devuelve `null` y aquí no se inventa nada.
            RouteWarning = result.RouteWarning;
            if (!string.IsNullOrEmpty(ActivePirepId))
            {
                _initialFuel   = actualFuel;
                _totalFuelUsed = 0;
                _timer.Start(result.ServerCreatedAt);
                if (!string.IsNullOrEmpty(plan.BidId))
                    await _apiService.DeleteBid(plan.BidId);

                await Task.Run(() => UpdatePirepStatus("BST"));
                var perf = AircraftPerformanceTable.Get(_activePlan?.AircraftIcao);
                _approachValidator.VmoKts       = perf.VmoKts;
                _approachValidator.AircraftIcao = _activePlan?.AircraftIcao;
                _approachValidator.DestIcao     = _activePlan?.Destination;
                // El Vref del plan y el peso al que corresponde: con ellos la compuerta de 1.000 ft
                // usa una ventana dependiente del peso en vez de la de la categoría del tipo. Sin
                // TLR ambos quedan `null` y la compuerta sigue con la tabla (degradar sin datos).
                _approachValidator.VrefKt        = _activePlan?.VrefKt;
                _approachValidator.VrefWeightLbs = _activePlan?.PlannedLandingWeightLbs;
                _phaseMachine.Reset();
                _phaseMachine.SetPhase(FlightPhase.Boarding);
                FlightStartTime = DateTime.Now;
                PhaseChanged?.Invoke(FlightPhase.Boarding);
                return true;
            }
            // **Qué contestó el servidor, antes del genérico.** Sin esto, un cuerpo vacío y un JSON sin
            // `id` se veían igual en el registro, y el 07/12/2026 el piloto solo pudo reportar un
            // `JsonReaderException` desde `StartFlight`. El prefile no vuelve a lanzar por leer mal.
            if (!string.IsNullOrEmpty(result.Diagnostic))
                OnLog?.Invoke(result.Diagnostic, Theme.Danger);
            OnLog?.Invoke(string.Format("{0}: Server did not return a PIREP ID.", _("Error")), Theme.Danger);
            return false;
        }

        public void ResumeFlight(Models.Pirep pirep, Pilot pilot)
        {
            _activePilot = pilot;

            // Reconstruir el plan mínimo necesario para FilePirep y CheckViolations
            _activePlan = new SimbriefPlan
            {
                FlightNumber = pirep.FlightNumber,
                Origin = pirep.Origin,
                Destination = pirep.Destination,
                AircraftIcao = pirep.AircraftType,
                Aircraft = pirep.AircraftType,
                BlockFuel = pirep.BlockFuel,
                PlannedBlockFuel = pirep.BlockFuel,
                Distance = pirep.Distance,
            };

            // Restaurar estado de vuelo
            ActivePirepId = pirep.Id;
            _initialFuel   = pirep.BlockFuel;
            _totalFuelUsed = pirep.FuelUsed;

            DateTime serverCreatedAt = DateTime.TryParse(pirep.CreatedAt, null,
                DateTimeStyles.RoundtripKind, out var created)
                ? created
                : DateTime.UtcNow.AddMinutes(-pirep.FlightTime);
            _timer.StartResumed(serverCreatedAt);

            _phaseMachine.SetPhase(FlightPhaseHelper.FromPirepStatus(pirep.Status));
            FlightStartTime = DateTime.Now;

            var perf = AircraftPerformanceTable.Get(pirep.AircraftType);
            _approachValidator.VmoKts       = perf.VmoKts;
            _approachValidator.AircraftIcao = pirep.AircraftType;
            _approachValidator.DestIcao     = _activePlan?.Destination;
            // Un vuelo retomado no trae el OFP, así que no hay Vref del plan: `null` y la compuerta
            // cae en la tabla por tipo. **No se rellena** con el Vref de otra sesión ni con uno
            // deducido — un Vref inventado es peor que no tener ventana de peso.
            _approachValidator.VrefKt        = null;
            _approachValidator.VrefWeightLbs = null;

            // El scoring de esta sesión arranca limpio (no podemos recuperar
            // los datos de la sesión anterior)
            _effectiveDestination = null;
            _divertedAirport = null;
            _pirepFiled         = false;
            _arrivalPosition    = null;
            _approachRunwayName = null;
            Interlocked.Exchange(ref _arrivalAirportElevationBits, BitConverter.DoubleToInt64Bits(UnknownElevation));
            _td.Reset();
            _pen.Reset();
            _approachValidator.Reset();
        }

        public void SetResumedPenalties(int overspeed, int lights, int stabilized,
            int qnh, bool offline, bool late, int procSpd, int localizer, bool belowMins)
        {
            _approachValidator.SetResumedPenalties(overspeed, lights, stabilized, qnh, localizer, belowMins);
            _pen.IsOfflineFlight        = offline;
            _pen.DepartedLate           = late;
            // El checkpoint guarda el bool, no los minutos. Si la salida ya constaba como tardía se
            // deja un minuto por encima del umbral del cliente para que la banda del servidor siga
            // cobrando lo que ya estaba cobrado; con la magnitud real perdida, es lo mejor que se
            // puede afirmar sin inventar una cifra.
            _pen.DepartureDelayMinutes  = late ? 11.0 : 0.0;
            _pen.ProcedureSpdViolations = procSpd;
        }

        public async Task<bool> AbortFlight()
        {
            if (string.IsNullOrEmpty(ActivePirepId)) return false;
            bool success = await _apiService.DeletePirep(ActivePirepId);
            if (success) { OnLog?.Invoke(_("Log_FlightAborted"), Theme.Warning); ResetFlightState(); }
            return success;
        }

        /// <param name="landingWeatherLine">
        /// Línea compacta de la meteo del aterrizaje (`WX LANDING: METAR … | WIND … | HW … XW …`),
        /// compuesta en `AcarsReporter` desde el snapshot del touchdown. Va al `notes` del PIREP, que
        /// es texto libre: un campo personalizado nuevo exigiría que phpVMS lo cree antes. Null si no
        /// hay dato — entonces el `notes` es exactamente el de siempre.
        /// </param>
        public async Task<bool> FilePirep(string landingWeatherLine = null)
        {
            if (string.IsNullOrEmpty(ActivePirepId)) return false;

            int totalFlightTimeMinutes  = (int)(DateTime.UtcNow - _timer.ServerCreatedAt).TotalMinutes;            int actualFlightTimeMinutes = totalFlightTimeMinutes;
            if (_timer.ServerBlockOffTime != default(DateTime) && _timer.ServerBlockOnTime != default(DateTime))
                actualFlightTimeMinutes = (int)(_timer.ServerBlockOnTime - _timer.ServerBlockOffTime).TotalMinutes;
            else if (_timer.ServerBlockOffTime != default(DateTime))
                actualFlightTimeMinutes = (int)(DateTime.UtcNow - _timer.ServerBlockOffTime).TotalMinutes;

            double fuelUsed = _initialFuel - CurrentFuel;
            if (fuelUsed < 0) fuelUsed = 0;

            double totalDistanceNm          = _totalDistanceKm * 0.539957;
            double plannedDistance          = _activePlan?.Distance ?? 0;
            int    plannedFlightTimeMinutes = (_activePlan?.EstTimeEnroute ?? 0) / 60;
            double blockFuel                = _activePlan?.BlockFuel ?? 0;

            OnLog?.Invoke(_("Log_PlannedDistance", $"{plannedDistance:F1}"), Theme.MainText);
            OnLog?.Invoke(_("Log_PlannedTime", plannedFlightTimeMinutes), Theme.MainText);
            OnLog?.Invoke(_("Log_ActualDistance", $"{totalDistanceNm:F1}"), Theme.MainText);
            OnLog?.Invoke(_("Log_ActualTime", actualFlightTimeMinutes), Theme.MainText);
            if (_fuelAtTakeoffRoll > 0 && _fuelAtTaxiInStart > 0)
            {
                double taxiOutKg   = _initialFuel      - _fuelAtTakeoffRoll;
                double tripKg      = _fuelAtTakeoffRoll - _fuelAtTaxiInStart;
                double taxiInKg    = _fuelAtTaxiInStart - CurrentFuel;
                double taxiTotalKg = Math.Max(0, taxiOutKg) + Math.Max(0, taxiInKg);
                OnLog?.Invoke(_("Log_FuelSummary",
                    (int)Math.Round(Math.Max(0, taxiTotalKg)),
                    (int)Math.Round(Math.Max(0, tripKg)),
                    (int)Math.Round(fuelUsed)), Theme.MainText);
            }
            else
            {
                OnLog?.Invoke(_("Log_FuelUsed", $"{fuelUsed:F0}"), Theme.MainText);
            }

            // Resolve the final arrival airport BEFORE scoring — the QNH reconciliation
            // below and the arrival-airport-correction block after scoring both need it,
            // so it's computed once here and reused in both places.
            string plannedDestIcao = _activePlan?.Destination;
            string arrivalIcao     = _effectiveDestination ?? plannedDestIcao;

            // Authoritative arrival-QNH reconciliation — must be awaited and must run
            // before BuildScoreData(), since it may still increment QnhViolations.
            await _approachValidator.FinalizeArrivalQnhAsync(arrivalIcao, AircraftQnhMb);

            var scoreResult = PirepBuilder.ComputeScore(BuildScoreData());
            LastFlightScore = scoreResult.TotalScore;
            PirepBuilder.LogScore(scoreResult, OnLog);

            if (!string.IsNullOrEmpty(_effectiveDestination) &&
                !_effectiveDestination.Equals(plannedDestIcao, StringComparison.OrdinalIgnoreCase))
            {
                OnLog?.Invoke(_("Log_ArrivalAirportCorrected", plannedDestIcao, arrivalIcao), Theme.Danger);

                // Correct the record directly via the generic update endpoint — the
                // same mechanism already used for block_off_time/status — rather than
                // relying solely on the /file payload, which phpVMS may validate
                // against a fixed field set that ignores arr_airport_id.
                try { await _apiService.UpdatePirep(ActivePirepId, new { arr_airport_id = arrivalIcao }); }
                catch (Exception ex) { OnLog?.Invoke(_("Log_ErrorArrivalAirportUpdate", ex.Message), Theme.Danger); }

                // La reubicación del piloto NO se hace desde aquí: se intentó con
                // `MovePilotAsync` (PUT api/user) y está roto en producción (405 "The PUT
                // method is not supported for route api/user"), así que se retiró. phpVMS
                // reubica al piloto por su cuenta al procesar `diversion-airport` en el
                // payload de /file — confirmado en un vuelo real desviado.
            }

            // El registro lo dice ANTES de enviar: si el vuelo va a revisión, el piloto se entera
            // en el momento y no cuando el PIREP no aparece aceptado. La invasión se cuenta aunque
            // el piloto tenga apagados los avisos del OSD.
            if (AirspaceViolations > 0)
                OnLog?.Invoke(string.Format(_("Log_PirepToReview"), AirspaceViolationDetail), Theme.Warning);

            var finalData = PirepBuilder.BuildPayload(new PirepPayloadArgs
            {
                TotalFlightTimeMinutes   = totalFlightTimeMinutes,
                ActualFlightTimeMinutes  = actualFlightTimeMinutes,
                PlannedFlightTimeMinutes = plannedFlightTimeMinutes,
                TotalDistanceNm          = totalDistanceNm,
                PlannedDistanceNm        = plannedDistance,
                BlockFuel                = blockFuel,
                FuelUsed                 = fuelUsed,
                LandingRateFpm           = TouchdownForReport.Fpm,
                Score                    = scoreResult.TotalScore,
                BlockOnTime              = _timer.ServerBlockOnTime,
                ArrivalAirport           = arrivalIcao,
                DiversionAirport         = _divertedAirport,
                LandingWeatherLine       = landingWeatherLine,
                   AirspaceViolations       = AirspaceViolations,
                   AirspaceViolationDetail  = AirspaceViolationDetail,
                // El acuse de la revisión previa: si el piloto fue advertido y decidió volar, el
                // PIREP lo dice (`fields.route_ack = 1`). No es lo mismo volar a sabiendas que sin
                // aviso, y el revisor tiene que poder distinguirlo.
                RouteAcknowledged        = RouteAcknowledged,
            });

            bool success = await _apiService.FilePirep(ActivePirepId, finalData);
            if (!success)
            {
                // phpVMS puede procesar el PIREP y devolver un código no-2xx.
                // Verificamos el estado real antes de asumir fallo.
                //
                // Se decide con `state` (el campo numérico), NO con `status`: este último
                // es un código de fase ACARS y compararlo contra "1"/"6" daba siempre
                // distinto, así que cualquier respuesta no nula se tomaba como "PIREP
                // archivado" — un falso "PIREP FILED" con el vuelo sin registrar.
                try
                {
                    var pirepDetail = await _apiService.GetPirepDetail(ActivePirepId);
                    if (!Models.Pirep.IsActiveState(pirepDetail?.State))
                        success = true;
                }
                catch { }
            }

            if (success)
            {
                ActivePirepId = "";          // impide que CancelFlight borre el PIREP si falla algo después
                // El vuelo está cerrado: la comprobación de posición deja de tener sentido y no
                // puede avisar «deberías estar en la base» con el avión en el destino.
                _pirepFiled = true;
                OnLog?.Invoke(_("Log_PirepFiled"), Theme.Success);
                ResetFlightState();
                return true;
            }
            return false;
        }

        // Los cuatro datos del toque que puntúan salen de la lectura CONGELADA del informe
        // (`TouchdownForReport`), no del toque vivo: entre la copia del registro y este punto hay
        // `await`s en los que un rearme del detector puede sobrescribir el valor, y entonces la
        // puntuación y el payload hablarían de aterrizajes distintos. Ver `FrozenTouchdown`.
        private FlightScoreData BuildScoreData() => BuildScoreData(TouchdownForReport);

        private FlightScoreData BuildScoreData(TouchdownState.FrozenTouchdown td) => new FlightScoreData
        {
            LandingDataCaptured          = td.Captured && td.Fpm.HasValue,
            LandingRate                  = td.Captured && td.Fpm.HasValue
                                               ? td.Fpm.Value
                                               : Services.ScoringService.NoLandingData,
            LandingPitch                 = td.Pitch,
            LandingBank                  = td.Bank,
            LandingGForce                = td.GForce,
            OverspeedCount               = _approachValidator.OverspeedCount,
            OverspeedPenaltyCount        = _approachValidator.OverspeedPenaltyCount,
            LightsViolations             = _approachValidator.LightsViolationCount,
            StabilizedApproachDeductions = _approachValidator.StabilizedDeductions,
            QnhViolations                = _approachValidator.QnhViolations,
            // La magnitud que mide el criterio `qnh` del servidor (Δ hPa), no el contador.
            QnhMaxDeltaHpa               = _approachValidator.QnhMaxDeltaHpa,
            StdPressureViolation         = _approachValidator.StdPressureViolation,
            WasOfflineFlight             = _pen.IsOfflineFlight,
            DepartedLate                 = _pen.DepartedLate,
            // Y la de `on_time`: los minutos de desvío, que deciden la banda.
            DepartureDelayMinutes        = _pen.DepartureDelayMinutes,
            TouchdownDistanceFt          = _td.DistanceFt,
            CenterlineDeviationFt        = _td.CenterlineDeviationFt,
            RunwayName                   = _td.RunwayName,
            RunwayLengthFt               = _td.RunwayLengthFt,
            IlsTunedCorrectly            = _approachValidator.IlsTunedCorrectly,
            LocalizerViolations          = _approachValidator.LocalizerViolations,
            BelowMinimums                = _approachValidator.BelowMinimums,
            SingleEngineTaxi             = _pen.SingleEngineTaxiDetected && _pen.BothEnginesRunning,
            // **El porcentaje, no solo el bool**: el umbral del servidor se aplica sobre la cifra. Se toma
            // el mayor de las dos fases: el bonus se concede si cualquiera de los dos rodajes cumple.
            SingleEngineTaxiPercent      = Math.Max(TaxiOutSingleEngineVerdict().Percent, TaxiInSingleEngineVerdict().Percent),
            EngineType                   = LastRawData?.EngineCategory == FsuipcService.AircraftCategory.Piston    ? Models.ScoredEngineType.Piston
                                         : LastRawData?.EngineCategory == FsuipcService.AircraftCategory.Turboprop ? Models.ScoredEngineType.Turboprop
                                         : Models.ScoredEngineType.Jet,
            EngineWarmupViolation        = _pen.EngineWarmupViolation,
            EngineCooldownViolation      = _pen.EngineCooldownViolation,
            EngineStabilizationViolation = _pen.EngineStabilizationViolation,
            ProcedureSpdViolations       = _pen.ProcedureSpdViolations,
        };
    }
}
