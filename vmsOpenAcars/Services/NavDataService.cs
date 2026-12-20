using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using vmsOpenAcars.Db;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models.NavData;
using vmsOpenAcars.Services.Interfaces;

namespace vmsOpenAcars.Services
{
    public class NavDataService : INavDataService
    {
        private const double MetersPerDegLat  = 111320.0;
        private const double MetersPerNm      = 1852.0;
        private const double FtPerMeter       = 3.28084;
        private const double RunwayBufferM    = 30.0;
        private const double RunwayWidthScale = 1.0;
        private const double HoldingRadiusM   = 200.0;
        private const double TaxiwayRadiusM   = 300.0;
        private const double ParkingRadiusM   = 200.0;

        // Always true — API credentials are hardcoded; graceful degradation via null returns.
        public bool IsAvailable => true;

        // ── Public API ────────────────────────────────────────────────────────────

        public RunwayTouchdownResult FindTouchdownRunway(
            string airport, double lat, double lon, double heading)
            => ProjectOnRunway(airport, lat, lon, heading);

        public RunwayTouchdownResult FindTakeoffRunway(
            string airport, double lat, double lon, double heading)
            => ProjectOnRunway(airport, lat, lon, heading);

        public RunwayTouchdownResult GetRunwayThreshold(
            string airport, double lat, double lon, double heading)
        {
            try { return SelectApproachThreshold(NavDataClient.GetRunways(airport), lat, lon, heading); }
            catch { return null; }
        }

        /// <summary>
        /// Pure "is this aircraft on a final for one of these runways?" test — the geometric
        /// definition of being established on an approach, and the discriminator between a
        /// genuine diversion and merely flying past an aligned airfield:
        /// <list type="bullet">
    /// <item>runway heading within 15° of the aircraft heading, con la pista convertida a
    /// VERDADERO con su mag_var porque el rumbo del avion lo es (FSUIPC 0x0580): antes se
    /// comparaban directamente y el sesgo era la variacion local entera — 13,7 de los 15 grados
    /// de tolerancia en Boston, 1,3 de margen —. Sin dato (mag_var = 0) no cambia nada.</item>
        /// <item>at most ~2 NM off the extended centerline,</item>
        /// <item><b>before</b> the threshold — <c>along &lt;= 0</c>. An aircraft north of
        /// SKTL's rwy 35 threshold, for instance, is past the runway it appears aligned
        /// with, so it can never be landing on it.</item>
        /// </list>
        /// Returns null when no runway qualifies.
        /// </summary>
        internal static RunwayTouchdownResult SelectApproachThreshold(
            IList<NavRunway> runways, double lat, double lon, double heading)
        {
            if (runways == null || runways.Count == 0) return null;

            const double HEADING_TOL_DEG = 15.0;
            const double CROSS_TOL_M     = 3704.0;  // ~2 NM

            NavRunway best      = null;
            double    bestCross = double.MaxValue;
            double    bestDelta = double.MaxValue;

            foreach (var rwy in runways)
            {
                // 
                // rwy.Heading es MAGNETICO y el rumbo del avion es VERDADERO (FSUIPC 0x0580), asi que
                // la pista se convierte a verdadero con su variacion: verdadero = magnetico + mag_var.
                // Medido en KBOS: 33,4 magnetico con mag_var -13,73 da 19,67 verdadero, el rumbo real
                // del eje que marcaba el avion. Sin convertir, el sesgo era la variacion local: 13,7 de
                // los 15 grados de tolerancia, dejando 1,3 de margen — y ese cono angular es justo el
                // filtro que para el falso desvio de KOWD.
                double d = HeadingDelta(rwy.Heading + rwy.MagVar, heading);
                if (d > HEADING_TOL_DEG) continue;

                // The projection axis must be the TRUE geographic bearing, not rwy.Heading.
                // Using the magnetic heading rotates the centerline by the local variation —
                // 8.3°E at SKTL/SKCG, i.e. 2.8 NM of apparent cross-track error at 19 NM.
                // That error is exactly what made the real diversion to SKCG (truly 0.70 NM
                // off) compute as 3.51 NM and get discarded, while the SKTL fly-by (2.99 NM)
                // computed as 5.70 NM and got discarded for the wrong reason.
                // ProjectOnRunway() already projects on the true bearing.
                Project(lat, lon, rwy.ThresholdLat, rwy.ThresholdLon, TrueRunwayBearing(rwy),
                        out double along, out double cross);
                double absCross = Math.Abs(cross);

                if (absCross > CROSS_TOL_M) continue;
                if (along > 0) continue;  // already past threshold

                if (best == null
                    || absCross < bestCross - 50.0
                    || (absCross < bestCross + 50.0 && d < bestDelta))
                {
                    best = rwy; bestCross = absCross; bestDelta = d;
                }
            }

            if (best == null) return null;
            var result = new RunwayTouchdownResult
            {
                RunwayName       = best.Name,
                ThresholdLat     = best.ThresholdLat,
                ThresholdLon     = best.ThresholdLon,
                // True bearing: ComputeApproachMetrics() projects on this value, so handing it
                // the magnetic heading reintroduces the same variation error in the landing-log
                // lateral/distance series (up to ~600 ft at variation ≥ 13°).
                ThresholdHeading = TrueRunwayBearing(best),
                // Misma longitud que publica `ProjectOnRunway`: el criterio «Touchdown Zone» la
                // necesita para saber hasta dónde llega la zona de toma en esa pista.
                RunwayLengthFt   = best.LengthFt,
                // El offset del umbral desplazado, para que la distancia de la traza del flare se
                // mida desde el umbral **legal** (como `ThresholdDistanceFt`), no desde el extremo
                // físico sobre el que proyectan `ThresholdLat/Lon`.
                OffsetThresholdFt = best.OffsetThresholdFt,
                // El rumbo verdadero con su propio nombre, para las componentes del viento del
                // aterrizaje: `ThresholdHeading` aquí ya es verdadero, pero en el camino de
                // `FindTouchdownRunway` es magnético y no se puede confiar en él.
                TrueHeadingDeg   = TrueRunwayBearing(best),
            };
            FillRunwayProfile(result, runways, best);
            return result;
        }

        /// <summary>
        /// Rellena los cinco campos de pista del contrato de phpVMS (18/11/2026) desde el
        /// `NavRunway` elegido: elevación del umbral, TCH derivado con su procedencia y motivo,
        /// ángulo de senda y elevación del extremo opuesto.
        ///
        /// **El extremo opuesto sale de la pista recíproca** (misma longitud, otro nombre): NavData
        /// no publica un `end_elevation_ft` resuelto. Su `elevation_ft` es la del umbral recíproco,
        /// que puede estar desplazado; para interpolar los últimos 500 ft de pista el error es de
        /// pocos pies y el toque no está ahí, pero se documenta como aproximación.
        ///
        /// Degrada sin datos: si no hay recíproca o no hay TCH, los campos quedan `null` — **no 0**.
        /// </summary>
        private static void FillRunwayProfile(RunwayTouchdownResult result,
                                               IList<NavRunway> runways, NavRunway best)
        {
            if (result == null || best == null) return;

            result.ThresholdElevationFt = best.ElevationFt;
            result.TchFt                = best.TchFt;
            result.TchSource            = best.TchSource;
            result.TchUnavailable       = best.TchUnavailable;
            result.GlideSlopeDeg        = best.IlsGlideslopeAngle;

            if (runways == null) return;
            foreach (var other in runways)
            {
                if (other == null || ReferenceEquals(other, best)) continue;
                if (string.Equals(other.Name, best.Name, StringComparison.OrdinalIgnoreCase)) continue;
                if (Math.Abs(other.LengthFt - best.LengthFt) > 1.0) continue;
                result.EndElevationFt = other.ElevationFt;
                break;
            }
        }

        /// <summary>Maximum angle off the extended centerline, at the threshold, for a match
        /// to count as an established final rather than a coincidental alignment.</summary>
        internal const double MaxFinalConeAngleDeg = 4.0;

        /// <summary>Minimum lateral allowance in NM, so the cone does not collapse to zero
        /// within a mile of the threshold (where the angle degenerates).</summary>
        internal const double FinalConeFloorNm = 0.25;

        /// <summary>
        /// Angular plausibility of an approach match: how far off the extended centerline the
        /// aircraft is, measured as an angle at the threshold rather than as a fixed lateral
        /// distance. A fixed cut-off cannot separate the two real cases, because both matched
        /// ~19 NM from the threshold:
        /// <list type="bullet">
        /// <item>genuine diversion to SKCG — 0.70 NM off = <b>2.1°</b>,</item>
        /// <item>false SKTL match (SKTL simply shares SKCG's coastal alignment, heading within
        /// 0.9°) — 2.99 NM off = <b>9.0°</b>, which squeezed past the old 3 NM cut-off by
        /// 0.007 NM in a single 5 s poll (5 s later it had drifted to 3.06 NM and would have
        /// been rejected).</item>
        /// </list>
        /// As a cone the two are a factor of four apart. Missing values are treated as
        /// acceptable here: this is an <i>extra</i> filter, and the fixed-tolerance and
        /// before-threshold tests still apply.
        /// </summary>
        internal static bool IsWithinFinalCone(double? crossTrackNm, double? distToThresholdNm)
        {
            if (!crossTrackNm.HasValue || !distToThresholdNm.HasValue) return true;

            double allowedNm = Math.Max(
                FinalConeFloorNm,
                distToThresholdNm.Value * Math.Tan(MaxFinalConeAngleDeg * Math.PI / 180.0));

            return Math.Abs(crossTrackNm.Value) <= allowedNm;
        }

        public double? GetAirportElevationFt(string airport)
        {
            try
            {
                var info = NavDataClient.GetAirportInfo(airport);
                return info?.ElevationFt;
            }
            catch { return null; }
        }

        /// <summary>
        /// Distance in NM from a position to an airport, or null when NavData has no record
        /// of that airport. Used to compare an alternate against the planned destination.
        /// </summary>
        public double? GetAirportDistanceNm(string airport, double lat, double lon)
        {
            try
            {
                var info = NavDataClient.GetAirportInfo(airport);
                if (info == null) return null;
                return DistM(lat, lon, info.Lat, info.Lon) / MetersPerNm;
            }
            catch { return null; }
        }

        /// <summary>
        /// A diversion has to be to somewhere <b>nearer</b> than where the flight was already
        /// going. Without this, an arrival can be declared a diversion to a small airfield
        /// that merely happens to be better aligned with the current heading while the real
        /// destination sits right there — the KBOS case, where the approach matcher named
        /// 28M (15.1 NM away) as the diversion while the aircraft was 6.5 NM from Logan.
        /// Missing data doesn't block: this is an extra filter.
        /// </summary>
        internal static bool IsPlausibleDiversionDistance(double alternateDistanceNm, double? plannedDistanceNm)
            => !plannedDistanceNm.HasValue || alternateDistanceNm <= plannedDistanceNm.Value;

        /// <summary>Steepest descent gradient, in ft per NM, that still counts as being on an
        /// approach to a field: 700 ft/NM is 6.6°, just above the steepest published
        /// approaches in the world (~5.5–6.5°). A standard glidepath is 318 ft/NM (3°).</summary>
        internal const double MaxDiversionGradientFtPerNm = 700.0;

        /// <summary>Below this distance the gradient degenerates (the aircraft is over the
        /// runway anyway) and the before-threshold / centreline tests take over.</summary>
        internal const double MinGradientDistanceNm = 0.5;

        /// <summary>
        /// Vertical plausibility: how much height the aircraft would have to lose to reach the
        /// matched airport's elevation, expressed per mile still to run. Landing somewhere
        /// means descending toward it on a usable gradient — you cannot be 17 000 ft above a
        /// field 19 NM away and be landing on it. Measured against the <b>matched airport's own
        /// elevation</b>, not the planned destination's, so a high plateau destination cannot
        /// mask a sea-level alternate (or the other way round).
        ///
        /// Real measured values: the false SKTL match ran 906–2 224 ft/NM (8.5°–20.1°, getting
        /// <i>worse</i> as the aircraft approached, because it was descending past the field),
        /// while the genuine diversion to SKCG held 260 ft/NM (2.4°) and the real Logan final
        /// 310–347 ft/NM (2.9°–3.3°) — textbook glidepaths.
        ///
        /// This catches the vertical class of false positive on its own; it does <i>not</i> catch
        /// the KBOS ones, whose descent profiles were perfectly normal (295–622 ft/NM) and are
        /// stopped by the angular cone and the "nearer than planned" rules instead. Missing data
        /// doesn't block: this is an extra filter.
        /// </summary>
        internal static bool IsPlausibleDiversionDescent(
            double? altitudeMslFt, double? airportElevationFt, double? distToThresholdNm)
        {
            if (!altitudeMslFt.HasValue || !airportElevationFt.HasValue || !distToThresholdNm.HasValue)
                return true;
            if (distToThresholdNm.Value < MinGradientDistanceNm) return true;

            double heightAboveFieldFt = altitudeMslFt.Value - airportElevationFt.Value;
            return heightAboveFieldFt / distToThresholdNm.Value <= MaxDiversionGradientFtPerNm;
        }

        public async Task<NearestApproachAirportResult> FindApproachAirport(
            double lat, double lon, double heading, double radiusNm = 20, double headingTolDeg = 15)
        {
            var resp = await NavDataClient.GetNearestApproachAirportAsync(lat, lon, heading, radiusNm, headingTolDeg)
                .ConfigureAwait(false);
            if (resp == null || string.IsNullOrEmpty(resp.Icao) || resp.Runway == null) return null;

            return new NearestApproachAirportResult
            {
                Icao              = resp.Icao,
                Name              = resp.Name,
                AirportDistanceNm = resp.AirportDistanceNm,
                RunwayName        = resp.Runway.Name,
                RunwayHeading     = resp.Runway.Heading,
                HasIls            = resp.Runway.HasIls,
                IlsIdent          = resp.Runway.IlsIdent,
                IlsFreqMhz        = resp.Runway.IlsFreqMhz,
                IlsCourse         = resp.Runway.IlsCourse,
                HeadingDiffDeg    = resp.HeadingDiffDeg,
                Score             = resp.Score,
                CrossTrackNm      = resp.CrossTrackNm,
                DistToThresholdNm = resp.DistToThresholdNm,
            };
        }

        public static (double DistNm, double LateralFt) ComputeApproachMetrics(
            double thLat, double thLon, double thHdg, double lat, double lon)
        {
            Project(lat, lon, thLat, thLon, thHdg, out double along, out double cross);
            return (-along / 1852.0, cross * FtPerMeter);
        }

        public RunwayEntry FindRunwayEntry(
            string airport, double lat, double lon, double heading)
        {
            try
            {
                var runways = NavDataClient.GetRunways(airport);
                foreach (var rwy in runways)
                {
                    double hdgDelta = HeadingDelta(rwy.Heading, heading);
                    // Skip pure transversal crossings; accept normal entries (≤45°) and backtracks (≥135°)
                    if (hdgDelta > 45.0 && hdgDelta < 135.0) continue;
                    if (!WithinFootprint(lat, lon, rwy)) continue;
                    string twy = NearestTaxiway(NavDataClient.GetTaxiways(airport), lat, lon);
                    return new RunwayEntry { RunwayName = rwy.Name, TaxiwayName = twy, IsBacktrack = hdgDelta >= 135.0 };
                }
                return null;
            }
            catch { return null; }
        }

        public string FindNearestTaxiway(string airport, double lat, double lon,
            double heading = double.NaN)
        {
            try
            {
                return NearestTaxiway(NavDataClient.GetTaxiways(airport), lat, lon, heading);
            }
            catch { return null; }
        }

        // Returns the geographic bearing of the nearest segment of the named taxiway,
        // or double.NaN if not found. Used to apply the angular transition criterion.
        public double FindTaxiwaySegmentBearing(string airport, string taxiwayName,
            double lat, double lon)
        {
            if (string.IsNullOrEmpty(taxiwayName)) return double.NaN;
            try
            {
                var taxiways = NavDataClient.GetTaxiways(airport);
                double bestDist = double.MaxValue;
                double result   = double.NaN;
                foreach (var twy in taxiways)
                {
                    if (!string.Equals(twy.Name, taxiwayName, StringComparison.OrdinalIgnoreCase))
                        continue;
                    double d = DistToSegM(lat, lon, twy.StartLat, twy.StartLon,
                                          twy.EndLat,   twy.EndLon);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        result   = BearingDeg(twy.StartLat, twy.StartLon,
                                              twy.EndLat,   twy.EndLon);
                    }
                }
                return result;
            }
            catch { return double.NaN; }
        }

        public string FindNextIntersection(
            string airport, double lat, double lon, double heading)
        {
            try
            {
                var taxiways = NavDataClient.GetTaxiways(airport);
                string current = NearestTaxiway(taxiways, lat, lon, heading);
                return string.IsNullOrEmpty(current) ? null
                     : NextIntersection(taxiways, lat, lon, heading, current);
            }
            catch { return null; }
        }

        /// <summary>El avión va hacia el punto de espera, no de través rodando en paralelo.
        /// <paramref name="runway"/> (la pista a la que se va, si se sabe) descarta los puntos de
        /// espera de otras pistas: NavData publica para la 14L de SKBO 14 puntos, y 12 son nodos de
        /// las paralelas `A`/`A1`/`A2`/`L` a 139–254 m del eje, que el avión roza al rodar. Sin el
        /// filtro, rodando hacia la 14R se avisaba «espera antes de pista 14L».</summary>
        public HoldingPoint FindHoldingPoint(
            string airport, double lat, double lon, double heading, string runway = null)
        {
            try
            {
                // La calle que el avión tiene debajo (con rumbo: la penalización ×2.5 de los
                // tramos >50° evita la paralela) sirve para no confundir un punto de espera de
                // otra calle con el de la que se va a tomar: ver `HoldShortSelector.Select`.
                var taxiways = NavDataClient.GetTaxiways(airport);
                string active = NearestTaxiway(taxiways, lat, lon, heading);
                var hs = HoldShortSelector.Select(NavDataClient.GetHoldShorts(airport),
                                                  lat, lon, heading, runway,
                                                  activeTaxiway: active, taxiways: taxiways);
                if (hs == null) return null;

                return new HoldingPoint
                {
                    RunwayName    = hs.RunwayName,
                    DistanceM     = GeoMath.DistanceNm(lat, lon, hs.Lat, hs.Lon) * 1852.0,
                    // **El rumbo de verdad, no un `true` de adorno.** Hasta v0.9.73 esto valía
                    // siempre `true`, así que la condición de rumbo que `RaasAdvisor` ya tenía
                    // (`HeadingTowardHoldShort`) no filtraba nada y el aviso saltaba por proximidad
                    // al eje de pista: `APPROACHING RWY 14L` tres veces en el PIREP
                    // `ez9OqzRnYxbnGLR8` rodando por `A→P`, con la `A2` paralela a la 14L.
                    HeadingToward = HoldShortSelector.IsToward(lat, lon, heading, hs),
                    // El nombre sale de las calles del propio nodo cuando NavData las publica; si
                    // no vienen, se cae al muestreo geométrico de siempre.
                    TaxiwayName   = HoldShortSelector.ForCallout(
                                        NearestTaxiway(taxiways, lat, lon), hs),
                    // Identidad del nodo para que la banda «aproximando» de un punto no silencie
                    // la de otro de la misma pista (ver `RaasAdvisor.Inputs.HoldShortKey`).
                    Key           = string.Format(CultureInfo.InvariantCulture, "{0:F5},{1:F5}",
                                                  hs.Lat, hs.Lon)
                };
            }
            catch { return null; }
        }

        public ParkingSpot FindNearestParking(string airport, double lat, double lon)
        {
            try
            {
                var parkings = NavDataClient.GetParkings(airport);
                NavParking best = null;
                double bestDist  = double.MaxValue;

                foreach (var p in parkings)
                {
                    double d = DistM(lat, lon, p.Lat, p.Lon);
                    if (d < ParkingRadiusM && d < bestDist) { bestDist = d; best = p; }
                }

                if (best == null) return null;
                return new ParkingSpot { DisplayName = BuildParkingName(best) };
            }
            catch { return null; }
        }

        // ── ILS / Approach API ────────────────────────────────────────────────────

        public IlsData GetIlsForRunway(string airport, string runwayName)
        {
            if (string.IsNullOrEmpty(airport)) return null;
            try
            {
                // Primary path: /ils/ endpoint provides loc_true_heading (true, not magnetic)
                // and glideslope.altitude_ft —que es el TCH (altura sobre el umbral), NO una DA—.
                // Fixes the same magnetic-variation error class as TrueRunwayBearing() fixed for
                // touchdown metrics. La DA no se toma de aquí: ver `Helpers/DecisionAltitude` y el
                // aviso falso del PIREP `l5QVxBEmJ4yOaY2O` (v0.9.79).
                var ilsList = NavDataClient.GetIls(airport);
                if (ilsList != null)
                {
                    foreach (var ils in ilsList)
                    {
                        if (!string.Equals(ils.Runway, runwayName, StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (ils.FrequencyMhz < 108.0 || !ils.LocTrueHeading.HasValue) continue;
                        if (ils.Glideslope == null || !(ils.Glideslope.PitchDeg > 0.1)) continue;

                        double thLat = 0, thLon = 0, thElev = 0;
                        foreach (var rwy in NavDataClient.GetRunways(airport))
                        {
                            if (!string.Equals(rwy.Name, runwayName, StringComparison.OrdinalIgnoreCase)) continue;
                            thLat  = rwy.ThresholdLat;
                            thLon  = rwy.ThresholdLon;
                            thElev = rwy.ElevationFt;
                            break;
                        }

                        return new IlsData
                        {
                            FrequencyMhz    = ils.FrequencyMhz,
                            Course          = ils.LocTrueHeading.Value,
                            GlideSlopePitch = ils.Glideslope.PitchDeg,
                            RunwayName      = ils.Runway,
                            ThresholdLat    = thLat,
                            ThresholdLon    = thLon,
                            ThresholdElevFt = thElev,
                            GlideslopeAltFt = ils.Glideslope.AltitudeFt,
                        };
                    }
                }

                // Fallback: derive from runway record (magnetic ils_course — less accurate)
                foreach (var rwy in NavDataClient.GetRunways(airport))
                {
                    if (!string.Equals(rwy.Name, runwayName, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!rwy.HasIls || !rwy.IlsFreqMhz.HasValue) continue;
                    if (!(rwy.IlsGlideslopeAngle > 0.1)) continue;

                    return new IlsData
                    {
                        FrequencyMhz    = rwy.IlsFreqMhz.Value,
                        Course          = rwy.IlsCourse ?? rwy.Heading,
                        GlideSlopePitch = rwy.IlsGlideslopeAngle ?? 3.0,
                        RunwayName      = rwy.Name,
                        ThresholdLat    = rwy.ThresholdLat,
                        ThresholdLon    = rwy.ThresholdLon,
                        ThresholdElevFt = rwy.ElevationFt,
                    };
                }
            }
            catch { }
            return null;
        }

        public ApproachInfo GetApproachType(string airport, string runwayName)
        {
            if (string.IsNullOrEmpty(airport)) return null;
            try
            {
                NavApproach best = null;
                int bestPriority = int.MaxValue;

                foreach (var ap in NavDataClient.GetApproaches(airport))
                {
                    if (!string.Equals(ap.Runway, runwayName, StringComparison.OrdinalIgnoreCase))
                        continue;
                    int priority = ap.Type == "ILS" ? 1 : ap.Type == "RNAV" ? 2 : 3;
                    if (priority < bestPriority) { bestPriority = priority; best = ap; }
                }

                if (best == null) return null;
                bool hasVert = best.Type == "ILS" || best.Type == "LPV" || best.Type == "GLS"
                            || best.HasVerticalAngle;
                return new ApproachInfo
                {
                    ApproachId          = 0,
                    Type                = best.Type,
                    RunwayName          = best.Runway,
                    HasVerticalGuidance = hasVert,
                };
            }
            catch { }
            return null;
        }

        // Signature changed from (int approachId) to (string airport, string runway).
        public IList<ApproachFix> GetApproachFixes(string airport, string runwayName)
        {
            var list = new List<ApproachFix>();
            if (string.IsNullOrEmpty(airport)) return list;
            try
            {
                NavApproach target = null;
                int bestPriority   = int.MaxValue;

                foreach (var ap in NavDataClient.GetApproaches(airport))
                {
                    if (!string.Equals(ap.Runway, runwayName, StringComparison.OrdinalIgnoreCase))
                        continue;
                    int priority = ap.Type == "ILS" ? 1 : ap.Type == "RNAV" ? 2 : 3;
                    if (priority < bestPriority) { bestPriority = priority; target = ap; }
                }

                if (target == null) return list;

                foreach (var leg in target.Legs)
                {
                    if (!leg.Lat.HasValue || !leg.Lon.HasValue) continue;
                    if (string.IsNullOrEmpty(leg.Fix)) continue;
                    list.Add(new ApproachFix
                    {
                        Name       = leg.Fix,
                        FixType    = leg.Type ?? "",
                        Lat        = leg.Lat.Value,
                        Lon        = leg.Lon.Value,
                        AltitudeFt = leg.AltitudeFt,
                        IsFlyover  = leg.IsFlyover,
                    });
                }
            }
            catch { }
            return list;
        }

        // ── Prefetch ──────────────────────────────────────────────────────────────

        public void PrefetchAirport(string icao) => NavDataClient.PrefetchAirport(icao);

        /// <summary>
        /// Longitud de la pista en pies (`length_ft` de NavData), o **0 si no hay dato** —pista
        /// desconocida, nombre que no cuadra, o caché sin aeropuerto—. La usa el aviso del punto de
        /// mira durante la aproximación, donde la pista se conoce por nombre (el que resuelve
        /// `/nearest/approach-airport/`) y no hay una proyección que traiga ya la longitud.
        /// Degrada sin datos: sin longitud no se pinta el aviso, no se inventa un valor.
        /// </summary>
        public double GetRunwayLengthFt(string airport, string runwayName)
        {
            if (string.IsNullOrEmpty(airport) || string.IsNullOrEmpty(runwayName)) return 0.0;
            try
            {
                foreach (var rwy in NavDataClient.GetRunways(airport))
                {
                    if (string.Equals(rwy.Name, runwayName, StringComparison.OrdinalIgnoreCase))
                        return rwy.LengthFt;
                }
            }
            catch { }
            return 0.0;
        }

        // ── Core projection ───────────────────────────────────────────────────────

        private static RunwayTouchdownResult ProjectOnRunway(
            string airport, double lat, double lon, double heading)
        {
            try
            {
                var runways = NavDataClient.GetRunways(airport);
                if (runways.Count == 0) return null;

                NavRunway best      = null;
                double    bestDelta = double.MaxValue;

                foreach (var rwy in runways)
                {
                    // 
                // rwy.Heading es MAGNETICO y el rumbo del avion es VERDADERO (FSUIPC 0x0580), asi que
                // la pista se convierte a verdadero con su variacion: verdadero = magnetico + mag_var.
                // Medido en KBOS: 33,4 magnetico con mag_var -13,73 da 19,67 verdadero, el rumbo real
                // del eje que marcaba el avion. Sin convertir, el sesgo era la variacion local: 13,7 de
                // los 15 grados de tolerancia, dejando 1,3 de margen — y ese cono angular es justo el
                // filtro que para el falso desvio de KOWD.
                double d = HeadingDelta(rwy.Heading + rwy.MagVar, heading);
                    if (d < 45.0 && d < bestDelta) { bestDelta = d; best = rwy; }
                }

                if (best == null) return null;

                // Parallel runway disambiguation
                if (!WithinFootprint(lat, lon, best))
                {
                    NavRunway alt      = null;
                    double    altDelta = double.MaxValue;
                    foreach (var rwy in runways)
                    {
                        // 
                // rwy.Heading es MAGNETICO y el rumbo del avion es VERDADERO (FSUIPC 0x0580), asi que
                // la pista se convierte a verdadero con su variacion: verdadero = magnetico + mag_var.
                // Medido en KBOS: 33,4 magnetico con mag_var -13,73 da 19,67 verdadero, el rumbo real
                // del eje que marcaba el avion. Sin convertir, el sesgo era la variacion local: 13,7 de
                // los 15 grados de tolerancia, dejando 1,3 de margen — y ese cono angular es justo el
                // filtro que para el falso desvio de KOWD.
                double d = HeadingDelta(rwy.Heading + rwy.MagVar, heading);
                        if (d < 45.0 && d < altDelta && WithinFootprint(lat, lon, rwy))
                        { altDelta = d; alt = rwy; }
                    }
                    if (alt != null) best = alt;
                    else return null;  // no runway's footprint contains this position — don't report an invalid match
                }

                // Project on the runway's TRUE geographic bearing (computed from endpoint
                // coordinates) rather than rwy.Heading (magnetic) or the aircraft heading.
                // rwy.Heading is magnetic and produces a projection-axis error of
                //   along × sin(magvar) — up to 600 ft at airports with variation ≥ 13°.
                // The aircraft heading at touchdown approximates the runway axis but includes
                // any crosswind crab angle, which is irrelevant to centreline deviation and
                // introduces errors proportional to sin(crab) × distance from threshold.
                // TrueRunwayBearing() derives the geographic bearing directly from the
                // NavData endpoint coordinates, which are WGS-84 and free of magnetic effects.
                double trueBrg = TrueRunwayBearing(best);
                Project(lat, lon, best.ThresholdLat, best.ThresholdLon, trueBrg,
                        out double along, out double cross);

                // Subtract the displaced-threshold offset so the distance is measured
                // from the legal landing threshold, not the physical runway start.
                // along < offset means the aircraft touched down before the threshold (clamp to 0).
                double distFt = along * FtPerMeter - best.OffsetThresholdFt;

                var result = new RunwayTouchdownResult
                {
                    RunwayName            = best.Name,
                    ThresholdDistanceFt   = Math.Max(0.0, distFt),
                    CenterlineDeviationFt = Math.Abs(cross) * FtPerMeter,
                    ThresholdLat          = best.ThresholdLat,
                    ThresholdLon          = best.ThresholdLon,
                    ThresholdHeading      = best.Heading,
                    // La longitud sale gratis: `best` ya es el `NavRunway` elegido. Se publica junto
                    // a la distancia porque el criterio «Touchdown Zone» la necesita para decidir
                    // el tramo (la zona de toma se marca hasta los 3 000 ft o la mitad de la pista,
                    // lo que sea menor). Si NavData no la trae vale 0 y la puntuación degrada a la
                    // regla de siempre.
                    RunwayLengthFt        = best.LengthFt,
                    // El offset del umbral desplazado, que **este camino no publicaba** y es el que
                    // alimenta la geometría de la toma. Sin él, `RunwayTouchdownResult` salía con el 0
                    // por defecto y el `offset_threshold_ft` que phpVMS pidió el 11/10/2026 habría
                    // viajado como «alineado» en **todos** los vuelos, corriendo la traza del flare
                    // 496 ft en la 17 de SKBG sin que nada fallara. Ver `RunwayTouchdownResult`.
                    OffsetThresholdFt     = best.OffsetThresholdFt,
                    // El eje en rumbo **verdadero** (el que se acaba de usar para proyectar): es el
                    // que necesitan las componentes del viento del aterrizaje. `ThresholdHeading` de
                    // este camino es el magnético y no sirve para eso.
                    TrueHeadingDeg        = trueBrg,
                };
                FillRunwayProfile(result, runways, best);
                return result;
            }
            catch { return null; }
        }

        // ── Geometry ─────────────────────────────────────────────────────────────

        private static void Project(
            double lat, double lon, double thLat, double thLon, double thHdg,
            out double along, out double cross)
        {
            double rad    = thHdg * Math.PI / 180.0;
            double cosLat = Math.Cos(thLat * Math.PI / 180.0);
            double dN = (lat - thLat) * MetersPerDegLat;
            double dE = (lon - thLon) * MetersPerDegLat * cosLat;
            along = dE * Math.Sin(rad) + dN * Math.Cos(rad);
            cross = dE * Math.Cos(rad) - dN * Math.Sin(rad);
        }

        private static bool WithinFootprint(double lat, double lon, NavRunway rwy)
        {
            // Use the geographic (true) bearing computed from the runway's endpoint
            // coordinates rather than rwy.Heading (which is magnetic). At airports with
            // significant magnetic variation (e.g. TJSJ ≈ −14°, KEWR ≈ −13°) using the
            // magnetic heading as a geographic axis produces hundreds of feet of spurious
            // cross-track offset, causing taxiways parallel to the runway to appear inside
            // the footprint.
            double trueBearing = TrueRunwayBearing(rwy);
            Project(lat, lon, rwy.ThresholdLat, rwy.ThresholdLon, trueBearing,
                    out double along, out double cross);
            double halfW = rwy.WidthFt / FtPerMeter / 2.0 * RunwayWidthScale;
            double lenM  = rwy.LengthFt / FtPerMeter;
            return along >= -RunwayBufferM
                && along <= lenM + RunwayBufferM
                && Math.Abs(cross) <= halfW;
        }

        private static double TrueRunwayBearing(NavRunway rwy)
        {
            double cosLat = Math.Cos(rwy.ThresholdLat * Math.PI / 180.0);
            double dN = (rwy.EndLat - rwy.ThresholdLat) * MetersPerDegLat;
            double dE = (rwy.EndLon - rwy.ThresholdLon) * MetersPerDegLat * cosLat;
            return (Math.Atan2(dE, dN) * 180.0 / Math.PI + 360.0) % 360.0;
        }

        private static double DistM(double lat1, double lon1, double lat2, double lon2)
        {
            double cosLat = Math.Cos((lat1 + lat2) * 0.5 * Math.PI / 180.0);
            double dN = (lat2 - lat1) * MetersPerDegLat;
            double dE = (lon2 - lon1) * MetersPerDegLat * cosLat;
            return Math.Sqrt(dN * dN + dE * dE);
        }

        private static double DistToSegM(
            double lat, double lon,
            double sLat, double sLon, double eLat, double eLon)
        {
            double cosLat = Math.Cos((sLat + eLat) * 0.5 * Math.PI / 180.0);
            double px = (lon - sLon) * MetersPerDegLat * cosLat;
            double py = (lat - sLat) * MetersPerDegLat;
            double dx = (eLon - sLon) * MetersPerDegLat * cosLat;
            double dy = (eLat - sLat) * MetersPerDegLat;
            double lenSq = dx * dx + dy * dy;
            double t = lenSq < 1e-10
                ? 0.0
                : Math.Max(0.0, Math.Min(1.0, (px * dx + py * dy) / lenSq));
            double ex = px - t * dx;
            double ey = py - t * dy;
            return Math.Sqrt(ex * ex + ey * ey);
        }

        private static double HeadingDelta(double a, double b)
        {
            double d = Math.Abs(a - b) % 360.0;
            return d > 180.0 ? 360.0 - d : d;
        }

        private static double BearingDeg(double lat1, double lon1, double lat2, double lon2)
        {
            double cosLat = Math.Cos(lat1 * Math.PI / 180.0);
            double dE = (lon2 - lon1) * MetersPerDegLat * cosLat;
            double dN = (lat2 - lat1) * MetersPerDegLat;
            return (Math.Atan2(dE, dN) * 180.0 / Math.PI + 360.0) % 360.0;
        }

        private static double ProjectOnSeg(
            double lat, double lon, double sLat, double sLon, double eLat, double eLon)
        {
            double cosLat = Math.Cos((sLat + eLat) * 0.5 * Math.PI / 180.0);
            double px = (lon - sLon) * MetersPerDegLat * cosLat;
            double py = (lat - sLat) * MetersPerDegLat;
            double dx = (eLon - sLon) * MetersPerDegLat * cosLat;
            double dy = (eLat - sLat) * MetersPerDegLat;
            double lenSq = dx * dx + dy * dy;
            return lenSq < 1e-10 ? 0.0 : Math.Max(0.0, Math.Min(1.0, (px * dx + py * dy) / lenSq));
        }

        private static string NearestTaxiway(
            List<NavTaxiway> taxiways, double lat, double lon, double heading = double.NaN,
            double maxM = TaxiGraph.OnTaxiwayM)
        {
            // La regla pura (radio, penalización ×2.5 de los segmentos >50° del rumbo) vive en
            // TaxiGraph desde v0.9.14, para que la repetición de una traza real en los tests use
            // exactamente este criterio y no una copia que se desincronice.
            var segments = new List<TaxiGraph.Segment>(taxiways.Count);
            foreach (var t in taxiways)
            {
                if (t == null || string.IsNullOrEmpty(t.Name)) continue;
                segments.Add(new TaxiGraph.Segment
                {
                    Name = t.Name, Lat1 = t.StartLat, Lon1 = t.StartLon,
                    Lat2 = t.EndLat, Lon2 = t.EndLon
                });
            }
            return TaxiGraph.NearestName(segments, lat, lon, heading, maxM);
        }

        private static string NextIntersection(
            List<NavTaxiway> taxiways, double lat, double lon, double heading,
            string currentTaxiway)
        {
            string bestName = null;
            double bestDist = double.MaxValue;

            foreach (var twy in taxiways)
            {
                if (string.IsNullOrEmpty(twy.Name)) continue;
                if (twy.Name == currentTaxiway) continue;

                double t    = ProjectOnSeg(lat, lon, twy.StartLat, twy.StartLon, twy.EndLat, twy.EndLon);
                double cLat = twy.StartLat + t * (twy.EndLat - twy.StartLat);
                double cLon = twy.StartLon + t * (twy.EndLon - twy.StartLon);
                double dist = DistM(lat, lon, cLat, cLon);

                if (dist > 2000.0) continue;
                if (HeadingDelta(BearingDeg(lat, lon, cLat, cLon), heading) > 60.0) continue;

                if (dist < bestDist) { bestDist = dist; bestName = twy.Name; }
            }
            return bestName;
        }

        private static string BuildParkingName(NavParking p)
        {
            string n      = p.Number.HasValue && p.Number > 0 ? p.Number.ToString() : "";
            string result = ((p.Name ?? "") + n + (p.Suffix ?? "")).Trim();
            return string.IsNullOrEmpty(result) ? "RAMP" : result;
        }
    }
}
