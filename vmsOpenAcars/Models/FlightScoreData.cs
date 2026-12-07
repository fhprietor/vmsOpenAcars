using System.Collections.Generic;

namespace vmsOpenAcars.Models
{
    /// <summary>
    /// Engine propulsion type — determines single-engine taxi bonus eligibility rules.
    /// Piston: never eligible. Turboprop: always eligible (no lifecycle requirement).
    /// Jet: eligible only when warmup and cool-down requirements were met.
    /// </summary>
    public enum ScoredEngineType { Jet, Turboprop, Piston }

    /// <summary>
    /// Holds all performance data collected during a flight that feeds into score calculation.
    /// Populate this object progressively throughout the flight via the state machine and
    /// FSUIPC telemetry. Pass the completed instance to <see cref="Services.ScoringService.Calculate"/>.
    /// </summary>
    public class FlightScoreData
    {
        // ─── Landing Data Availability ────────────────────────────────────────────

        /// <summary>
        /// True when a touchdown was actually captured this flight. When false, the
        /// landing-dependent criteria (Landing Rate, and the rating label) are omitted
        /// instead of being scored as a perfect 0 fpm landing. Without this flag, a
        /// flight whose touchdown was never detected was scored as "Butter" and sent
        /// to phpVMS with <c>landing_rate = 0</c>.
        /// </summary>
        public bool LandingDataCaptured { get; set; }

        // ─── Touchdown Data ───────────────────────────────────────────────────────

        /// <summary>
        /// Vertical speed at the moment of touchdown, in ft/min.
        /// Typically negative (descending). Captured by the touchdown event in the state machine.
        /// Source: FSUIPC offset 0x030C or vertical speed at gear-contact detection.
        /// Ignored when <see cref="LandingDataCaptured"/> is false, or when it equals
        /// <see cref="NoLandingData"/>.
        /// </summary>
        public int LandingRate { get; set; }

        /// <summary>
        /// Pitch angle at touchdown in degrees. Positive = nose up, negative = nose down.
        /// Ideal range: +1° to +5° (slight nose-up attitude).
        /// Source: FSUIPC offset 0x0366 scaled (x / 65536.0 * (360.0 / 65536.0) * ... → degrees).
        /// </summary>
        public double LandingPitch { get; set; }

        /// <summary>
        /// Bank angle at touchdown in degrees. Positive = right bank, negative = left.
        /// Ideal: within ±2°. Use Math.Abs() for evaluation.
        /// Source: FSUIPC offset 0x02BC scaled to degrees.
        /// </summary>
        public double LandingBank { get; set; }

        /// <summary>
        /// G-force experienced at the moment of touchdown (1.0 = normal gravity).
        /// Values above 1.3g indicate a harder-than-ideal landing.
        /// Source: FSUIPC offset 0x11BA (int16, divide by 625 to get g).
        /// If not available from FSUIPC, leave at 0.0 to skip this criterion.
        /// </summary>
        public double LandingGForce { get; set; }

        // ─── In-Flight Violations ─────────────────────────────────────────────────

        /// <summary>
        /// Number of overspeed events detected during the flight.
        /// An overspeed event occurs when IAS exceeds Vmo/Mmo.
        /// Increment this counter in your overspeed detection logic.
        /// </summary>
        public int OverspeedCount { get; set; }

        /// <summary>
        /// Overspeed events that are actually penalized (COM1 not on an active IVAO ATC frequency).
        /// Always ≤ OverspeedCount. Used by ScoringService for point deduction.
        /// </summary>
        public int OverspeedPenaltyCount { get; set; }

        /// <summary>
        /// Number of lights compliance violations detected during the flight.
        /// Typical violations tracked:
        ///   - Landing lights off below 10,000 ft AGL during flight
        ///   - Beacon off during taxi/engine running
        /// Increment this counter in your lights monitoring logic.
        /// </summary>
        public int LightsViolations { get; set; }

        /// <summary>
        /// Total raw penalty points accrued at the 1000 ft AGL stabilized approach gate.
        /// Capped at MaxStabilizedApproachDeduction (15 pts) in ScoringService.
        /// </summary>
        public int StabilizedApproachDeductions { get; set; }

        /// <summary>
        /// Number of QNH compliance violations (incorrect altimeter setting at departure
        /// or arrival). Each violation = 5 pts, capped at 10 pts in ScoringService
        /// (departure + arrival). The climb standard-pressure check is tracked separately
        /// by <see cref="StdPressureViolation"/>.
        /// </summary>
        public int QnhViolations { get; set; }

        /// <summary>
        /// **La magnitud que mide el criterio `qnh` del servidor: el mayor Δ en hPa**, no el número de
        /// comprobaciones falladas. Sus bandas son `up_to: 2 → 0` y `up_to: null → 5`, o sea
        /// «dentro de tolerancia / fuera»; pasarle el contador (0, 1, 2) hacía que 1 y 2
        /// infracciones cayeran en la banda de cero y **no costaran nada**.
        ///
        /// `0` = no hubo desviación (o no se pudo comprobar). Un vuelo **retomado** no trae la
        /// magnitud en el checkpoint, solo el contador: `ApproachValidator` la deja en la tolerancia
        /// + un pelo cuando el contador dice que hubo infracción, para no perdonar lo ya cobrado.
        /// </summary>
        public double QnhMaxDeltaHpa { get; set; }

        /// <summary>
        /// True if the standard-pressure (QNH 1013) setting was not applied when crossing
        /// the transition altitude in the climb. Independent of the departure/arrival QNH
        /// checks and scored as its own criterion.
        /// </summary>
        public bool StdPressureViolation { get; set; }

        /// <summary>
        /// True if the pilot was not connected to IVAO when the flight was started.
        /// Results in a fixed -5 pt deduction.
        /// </summary>
        public bool WasOfflineFlight { get; set; }

        /// <summary>
        /// True if blocks-off occurred more than 10 minutes before or after the scheduled
        /// departure time (sched_out from SimBrief). Results in a fixed -5 pt deduction.
        /// </summary>
        public bool DepartedLate { get; set; }

        /// <summary>
        /// **Minutos de desvío respecto a la salida programada, en valor absoluto.** Es la magnitud
        /// del criterio `on_time` del servidor, cuyas bandas son `up_to: 10 → 0` y
        /// `up_to: null → 5`: la tolerancia y los puntos los decide la aerolínea, no una constante
        /// del cliente. `0` = sin dato (plan sin `sched_out`) o salida puntual.
        /// </summary>
        public double DepartureDelayMinutes { get; set; }

        // ─── NavMap runway data (optional — populated when LNM DB is configured) ──

        /// <summary>
        /// Distance from the runway threshold to the touchdown point, in feet.
        /// Positive = past threshold (normal). 0 = data not available.
        /// </summary>
        public double TouchdownDistanceFt { get; set; }

        /// <summary>
        /// Perpendicular deviation from the runway centreline at touchdown, in feet.
        /// Always non-negative. 0 = data not available or perfect centreline.
        /// </summary>
        public double CenterlineDeviationFt { get; set; }

        /// <summary>Runway designator used at landing (e.g. "13L"). Null if not available.</summary>
        public string RunwayName { get; set; }

        /// <summary>
        /// Length of the landing runway in feet (`length_ft` from NavData).
        /// **0 = data not available**, and the Touchdown Zone criterion then falls back to the
        /// house rule (1 500 / 2 500 ft). It is needed because the touchdown zone is marked up to
        /// 3 000 ft **or half the runway, whichever is shorter** — see
        /// <see cref="vmsOpenAcars.Helpers.TouchdownZonePolicy"/>.
        /// </summary>
        public double RunwayLengthFt { get; set; }

        // ─── ILS / Approach compliance (optional — populated when LNM DB configured) ─

        /// <summary>
        /// False when an ILS approach was expected but NAV1 was not tuned to the correct
        /// frequency at the 1000 ft AGL gate. Treated as a localizer violation.
        /// Defaults to true (no penalty when ILS data is unavailable).
        /// </summary>
        public bool IlsTunedCorrectly { get; set; } = true;

        /// <summary>
        /// Number of localizer heading alignment violations while below 500 ft AGL.
        /// Only counted when ILS data is available (ILS approach detected).
        /// </summary>
        public int LocalizerViolations { get; set; }

        /// <summary>
        /// True if the aircraft descended below the Decision Altitude (DA = threshold
        /// elevation + 200 ft) without touching down — indicates a go-around was not
        /// executed when it should have been.
        /// Only evaluated when ILS data is available.
        /// </summary>
public bool BelowMinimums { get; set; }

        /// <summary>
        /// True if the aircraft performed single-engine taxi (TaxiOut or TaxiIn) on a
        /// multi-engine aircraft. Grants a +5 pt bonus (capped at 100).
        /// </summary>
        public bool SingleEngineTaxi { get; set; }

        /// <summary>
        /// **Porcentaje del tiempo en movimiento con un solo motor** (el mayor de salida y llegada).
        /// Lo calcula `Helpers/SingleEngineTaxiPolicy` y lo publica el veredicto del rodaje; el scoring
        /// lo compara con el umbral del servidor (`bonus.single_engine_taxi.threshold_pct`).
        /// </summary>
        public double SingleEngineTaxiPercent { get; set; }

        /// <summary>Propulsion type — controls bonus eligibility rules.</summary>
        public ScoredEngineType EngineType { get; set; }

        /// <summary>True if idle-time before TakeoffRoll was below the required minimum.</summary>
        public bool EngineWarmupViolation { get; set; }

        /// <summary>True if engines were shut down before reverser cool-down elapsed in TaxiIn.</summary>
        public bool EngineCooldownViolation { get; set; }

        /// <summary>True if any running engine was not stabilized (oil temp/press/N2) at TakeoffRoll entry.</summary>
        public bool EngineStabilizationViolation { get; set; }

        /// <summary>
        /// Number of SID/STAR speed restriction violations (IAS exceeded the published
        /// limit when passing the fix). Each violation: -3 pts, capped at -10 pts.
        /// </summary>
        public int ProcedureSpdViolations { get; set; }

        /// <summary>
        /// Resets all fields to their default (zero) values.
        /// Call this when a new flight begins (e.g., on prefile).
        /// </summary>
        public void Reset()
        {
            LandingDataCaptured = false;
            LandingRate = 0;
            LandingPitch = 0.0;
            LandingBank = 0.0;
            LandingGForce = 0.0;
            OverspeedCount = 0;
            OverspeedPenaltyCount = 0;
            LightsViolations = 0;
            StabilizedApproachDeductions = 0;
            QnhViolations = 0;
            QnhMaxDeltaHpa = 0;
            StdPressureViolation = false;
            WasOfflineFlight = false;
            DepartedLate = false;
            DepartureDelayMinutes = 0;
            TouchdownDistanceFt = 0;
            CenterlineDeviationFt = 0;
            RunwayName = null;
            RunwayLengthFt = 0;
            IlsTunedCorrectly = true;
            LocalizerViolations = 0;
            BelowMinimums = false;
            SingleEngineTaxi        = false;
            EngineType              = ScoredEngineType.Jet;
            EngineWarmupViolation        = false;
            EngineCooldownViolation      = false;
            EngineStabilizationViolation = false;
            ProcedureSpdViolations  = 0;
        }
    }
}
