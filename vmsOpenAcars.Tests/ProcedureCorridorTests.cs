using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models;
using vmsOpenAcars.Models.NavData;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// <c>ProcedureCorridor</c> — el corredor del procedimiento planificado (SID/STAR del OFP):
    /// la entrada en una zona restringida mientras el avión va donde su procedimiento manda no
    /// marca el PIREP.
    ///
    /// Los datos son reales:
    ///  * La STAR <c>DIMI2F</c> de SKCC tal como la sirve NavData (AIRAC 2612): DIMIL, CC805,
    ///    CC804, CC803, CC422, CC808, CC801 y CC415, con las coordenadas de <c>/waypoints/</c>.
    ///  * El fix anterior a DIMIL en la ruta del OFP <c>… ELB W19 DIMIL DIMI2F</c>: <b>ELB</b>,
    ///    62,1 NM antes y en la misma línea — la pierna donde el avión cruzó los 18.000 ft de
    ///    SKR50.
    ///  * Las posiciones del ACARS del PIREP <c>NnBoVyqDoQrenRwO</c> (VHR5555, SKCG→SKCC del
    ///    26/12/2026): la que disparó la marca <c>RESTRICTED SKR50</c> (16:10:16 UTC,
    ///    8.50504,-73.25915, 17.702 ft) y las de la salida del polígono (16:13:46).
    ///  * VULNO y CC423, fixes reales dentro de SKR50 pero fuera del corredor (11,77 y 6,83 NM).
    ///
    /// Lo que decide cada test: que la traza es la del navlog (STAR + pierna de entrada); que los
    /// puntos de la llegada real caen dentro; que un punto de SKR50 que no sigue la STAR sigue
    /// marcando; que sin procedimiento no se suprime nada; y que el SID se recorta igual.
    /// </summary>
    [TestClass]
    public class ProcedureCorridorTests
    {
        private static SimbriefWaypoint Wp(string ident, double lat, double lon,
                                           string stage = "DSC", string type = "wpt", string via = null)
            => new SimbriefWaypoint
            {
                Ident = ident, Lat = lat, Lon = lon, Stage = stage, Type = type, Airway = via,
            };

        private static readonly string[] Dimil2fFixes =
        {
            "DIMIL", "CC805", "CC804", "CC803", "CC422", "CC808", "CC801", "CC415",
        };

        /// <summary>El navlog real de la llegada: ELB (W19), los fixes de DIMI2F y el aeródromo.</summary>
        private static List<SimbriefWaypoint> Dimil2fNavlog() => new List<SimbriefWaypoint>
        {
            Wp("ELB",   9.045278, -73.967222, "CRZ", "wpt", "W19"),
            Wp("DIMIL", 8.412778, -73.138611, "DSC", "wpt", "W19"),
            Wp("CC805", 8.353183, -72.905892, "DSC", "wpt", "DIMI2F"),
            Wp("CC804", 8.313369, -72.750767, "DSC", "wpt", "DIMI2F"),
            Wp("CC803", 8.273017, -72.593794, "DSC", "wpt", "DIMI2F"),
            Wp("CC422", 8.166517, -72.557861, "DSC", "wpt", "DIMI2F"),
            Wp("CC808", 8.110150, -72.573050, "DSC", "wpt", "DIMI2F"),
            Wp("CC801", 8.053444, -72.588325, "DSC", "wpt", "DIMI2F"),
            Wp("CC415", 8.034833, -72.576997, "DSC", "wpt", "DIMI2F"),
            Wp("SKCC",  7.927389, -72.511589, "DSC", "apt", "DIMI2F"),
        };

        // ── La traza ─────────────────────────────────────────────────────────────

        /// <summary>
        /// La traza arranca en **ELB**, el fix anterior al procedimiento —la pierna que entra a la
        /// STAR—, sigue por los fixes de DIMI2F en orden y se corta en CC415: el aeródromo que va
        /// después ya no es el procedimiento.
        /// </summary>
        [TestMethod]
        public void Trail_OfTheRealNavlog_IsTheStarPlusTheFeedLeg()
        {
            List<SimbriefWaypoint> trail = ProcedureCorridor.Trail(Dimil2fNavlog(), Dimil2fFixes);

            CollectionAssert.AreEqual(
                new[] { "ELB", "DIMIL", "CC805", "CC804", "CC803", "CC422", "CC808", "CC801", "CC415" },
                trail.ConvertAll(w => w.Ident).ToArray());
        }

        /// <summary>
        /// Sin aeródromo de salida delante del primer fix del SID (el navlog real de SKRG→SKBQ
        /// que usa `RouteCorridorTests` empieza en KOXEV), la traza empieza en el primer fix del
        /// SID y termina en el último: TOC y la aerovía quedan fuera.
        /// </summary>
        [TestMethod]
        public void Trail_OfTheRealSid_IsOnlyTheSidFixes()
        {
            List<SimbriefWaypoint> navlog = new List<SimbriefWaypoint>
            {
                Wp("KOXEV",  6.205367, -75.423225, "CLB", "wpt", "BIVI1B"),
                Wp("SIREV",  6.293042, -75.243467, "CLB", "wpt", "BIVI1B"),
                Wp("XONUD",  6.459708, -75.243467, "CLB", "wpt", "BIVI1B"),
                Wp("BIVIG",  7.020833, -75.195000, "CLB", "wpt", "BIVI1B"),
                Wp("TOC",    7.679651, -75.095171, "CLB", "wpt", "UW3"),
                Wp("SERVO",  7.715556, -75.089722, "CRZ", "wpt", "UW3"),
            };

            List<SimbriefWaypoint> trail = ProcedureCorridor.Trail(
                navlog, new[] { "KOXEV", "SIREV", "XONUD", "BIVIG" });

            CollectionAssert.AreEqual(
                new[] { "KOXEV", "SIREV", "XONUD", "BIVIG" },
                trail.ConvertAll(w => w.Ident).ToArray());
            Assert.IsTrue(ProcedureCorridor.IsInsideTrail(trail, 6.2492045, -75.333346));  // mitad KOXEV→SIREV
            Assert.IsFalse(ProcedureCorridor.IsInsideTrail(trail, 7.715556, -75.089722));  // SERVO, 42 NM después
        }

        // ── Lo que está dentro ───────────────────────────────────────────────────

        /// <summary>
        /// Las posiciones reales del vuelo dentro de SKR50 por debajo de los 18.000 ft —desde la
        /// marca de las 16:10:16 hasta la salida del polígono a las 16:13:46— caen a menos de
        /// 0,1 NM de la traza de la STAR: es exactamente lo que la regla excusa.
        /// </summary>
        [TestMethod]
        public void RealFlightInsideSKR50_IsInsideTheCorridor()
        {
            List<SimbriefWaypoint> trail = ProcedureCorridor.Trail(Dimil2fNavlog(), Dimil2fFixes);

            double[,] positions =
            {
                { 8.50504, -73.25915 },  // 16:10:16 — 17.702 ft, la entrada que marcó el PIREP
                { 8.45495, -73.19373 },  // 16:11:01 — 16.252 ft
                { 8.41032, -73.12684 },  // 16:11:46 — 14.786 ft, sobre DIMIL
                { 8.39015, -73.05020 },  // 16:12:31 — 13.330 ft
                { 8.37724, -72.99984 },  // 16:13:01 — 12.330 ft
                { 8.35823, -72.92559 },  // 16:13:46 — 10.829 ft, sale del polígono
            };

            for (int i = 0; i < positions.GetLength(0); i++)
            {
                double? d = ProcedureCorridor.DistanceNm(trail, positions[i, 0], positions[i, 1]);
                Assert.IsTrue(d.HasValue && d.Value <= 0.1,
                    "posición " + i + ": " + d + " NM de la traza");
                Assert.IsTrue(ProcedureCorridor.IsInsideTrail(trail, positions[i, 0], positions[i, 1]));
            }
        }

        // ── Lo que está fuera ────────────────────────────────────────────────────

        /// <summary>
        /// Dentro de SKR50 pero fuera del corredor se sigue marcando: VULNO (11,77 NM de la
        /// traza), CC423 (6,83) y el aeródromo de SKCC (7,54). Salirse de la STAR sí es noticia.
        /// </summary>
        [TestMethod]
        public void RealFixesInSKR50OutsideTheStar_AreNotExcused()
        {
            List<SimbriefWaypoint> trail = ProcedureCorridor.Trail(Dimil2fNavlog(), Dimil2fFixes);

            Assert.IsFalse(ProcedureCorridor.IsInsideTrail(trail, 8.321944, -73.343889));   // VULNO
            Assert.IsFalse(ProcedureCorridor.IsInsideTrail(trail, 8.132819, -72.448089));   // CC423
            Assert.IsFalse(ProcedureCorridor.IsInsideTrail(trail, 7.927389, -72.511589));   // SKCC
            Assert.AreEqual(11.77, ProcedureCorridor.DistanceNm(trail, 8.321944, -73.343889).Value, 0.05);
        }

        // ── Degradar sin datos ───────────────────────────────────────────────────

        /// <summary>Sin fixes de procedimiento (o si no coinciden con el navlog) no hay traza:
        /// no se suprime nada. Y `IsInsidePlannedProcedure` sin plan responde `false`.</summary>
        [TestMethod]
        public void WithoutProcedure_ThereIsNoTrail_AndNothingIsSuppressed()
        {
            Assert.AreEqual(0, ProcedureCorridor.Trail(Dimil2fNavlog(), new string[0]).Count);
            Assert.AreEqual(0, ProcedureCorridor.Trail(Dimil2fNavlog(), new[] { "NOPE", "TAMPOCO" }).Count);
            Assert.IsFalse(ProcedureCorridor.IsInsideTrail(new List<SimbriefWaypoint>(), 8.5, -73.2));
            Assert.IsFalse(ProcedureCorridor.IsInsidePlannedProcedure(null, 8.5, -73.2));
            Assert.IsFalse(ProcedureCorridor.IsInsidePlannedProcedure(
                new SimbriefPlan { Origin = "", Destination = "", Waypoints = null }, 8.5, -73.2));
        }

        // ── El aviso de ruta del prefile (respuesta 33 de phpVMS, §3) ─────────────

        /// <summary>
        /// El polígono real de SKR50 tal como lo sirve NavData (idéntico al AIP ENR 6.2): once
        /// puntos, [lon, lat]. Es lo que usa el aviso de ruta para decir dónde cruza la ruta.
        /// </summary>
        private static NavAirspace Skr50() => new NavAirspace
        {
            Id = "aip-skr50", Name = "SKR50 / CUCUTA", Type = "Restricted",
            Geometry = new NavAirspaceGeometry
            {
                Type = "Polygon",
                Coordinates = new List<List<double[]>>
                {
                    new List<double[]>
                    {
                        new[] { -73.53611111111111, 8.613055555555555 },
                        new[] { -73.03611111111111, 9.226111111111111 },
                        new[] { -72.9888888888889,  9.065555555555557 },
                        new[] { -72.82777777777777, 9.067222222222222 },
                        new[] { -72.70472222222223, 8.601111111111111 },
                        new[] { -72.45944444444444, 8.360555555555555 },
                        new[] { -72.38444444444445, 8.108888888888888 },
                        new[] { -72.43416666666667, 8.056666666666667 },
                        new[] { -72.74055555555556, 8.465555555555556 },
                        new[] { -73.48944444444444, 8.097777777777779 },
                        new[] { -73.44388888888889, 8.399444444444445 },
                        new[] { -73.53611111111111, 8.613055555555555 },
                    },
                },
            },
        };

        /// <summary>
        /// El aviso real del prefile —`SKR50 / CUCUTA`, tramo `CC804–CC803`— cae dentro del
        /// corredor de DIMI2F: es informativo (no se pide «RUTA REVISADA» ni `route_ack`).
        /// </summary>
        [TestMethod]
        public void Warning_InsideTheStarCorridor_IsInformational()
        {
            List<SimbriefWaypoint> navlog = Dimil2fNavlog();
            List<SimbriefWaypoint> trail = ProcedureCorridor.Trail(navlog, Dimil2fFixes);
            RouteWarning warning = new RouteWarning
            {
                Area = "SKR50 / CUCUTA", Limits = "GND–18000ft AGL", Leg = "CC804–CC803",
                Type = "Restricted", Action = "revisar_ruta",
            };

            Assert.IsTrue(ProcedureCorridor.IsWarningInTrails(
                navlog, trail, null, warning, new[] { Skr50() }));
        }

        /// <summary>
        /// Un tramo real que cruza SKR50 lejos de la STAR —UBMUN→IROTI, dos fixes de NavData al
        /// suroeste que solo rozan la esquina del polígono, a más de 26 NM de la traza— no es
        /// informativo: la ventana bloqueante de siempre.
        /// </summary>
        [TestMethod]
        public void Warning_OutsideTheCorridor_IsNotInformational()
        {
            List<SimbriefWaypoint> navlog = Dimil2fNavlog();
            navlog.Add(Wp("UBMUN", 7.388014, -73.293978, "CRZ", "wpt", "W19"));
            navlog.Add(Wp("IROTI", 8.234167, -73.511944, "CRZ", "wpt", "W19"));
            List<SimbriefWaypoint> trail = ProcedureCorridor.Trail(Dimil2fNavlog(), Dimil2fFixes);
            RouteWarning warning = new RouteWarning
            {
                Area = "SKR50 / CUCUTA", Limits = "GND–18000ft AGL", Leg = "UBMUN–IROTI",
                Type = "Restricted", Action = "revisar_ruta",
            };

            Assert.IsFalse(ProcedureCorridor.IsWarningInTrails(
                navlog, trail, null, warning, new[] { Skr50() }));
        }

        /// <summary>
        /// Sin plan, sin trazas, con otra zona (SKR11) o con un tramo que no está en el navlog, no
        /// se puede juzgar: `false` y decide el comportamiento de siempre. No se suprime por una
        /// suposición.
        /// </summary>
        [TestMethod]
        public void Warning_WithoutData_DegradesToFalse()
        {
            List<SimbriefWaypoint> navlog = Dimil2fNavlog();
            List<SimbriefWaypoint> trail = ProcedureCorridor.Trail(navlog, Dimil2fFixes);

            Assert.IsFalse(ProcedureCorridor.IsWarningInProcedure(null, null, null));
            Assert.IsFalse(ProcedureCorridor.IsWarningInProcedure(
                new SimbriefPlan { Origin = "", Destination = "", Waypoints = null },
                new RouteWarning { Area = "SKR50 / CUCUTA", Leg = "CC804–CC803" },
                new[] { Skr50() }));

            RouteWarning otherZone = new RouteWarning { Area = "SKR11 / BARRANQUILLA", Leg = "CC804–CC803" };
            Assert.IsFalse(ProcedureCorridor.IsWarningInTrails(
                navlog, trail, null, otherZone, new[] { Skr50() }));

            RouteWarning unknownLeg = new RouteWarning { Area = "SKR50 / CUCUTA", Leg = "GIKPU–PADUD" };
            Assert.IsFalse(ProcedureCorridor.IsWarningInTrails(
                navlog, trail, null, unknownLeg, new[] { Skr50() }));

            Assert.IsFalse(ProcedureCorridor.IsWarningInTrails(
                navlog, null, null, new RouteWarning { Area = "SKR50 / CUCUTA", Leg = "CC804–CC803" },
                new[] { Skr50() }));
        }

        // ── Resolución del procedimiento (la compartida con ProcedureRestrictionTracker) ──

        /// <summary>
        /// `ResolveProcedure` (la que comparte con `ProcedureRestrictionTracker`) exige la pista
        /// (o `ALL`) y elige el procedimiento cuyos fixes coinciden con más idents del navlog:
        /// con pista 16 gana la de la 16 aunque la 34 venga primero en la lista; con pista 21
        /// ninguna vale; sin pista manda el que más fixes del navlog tiene.
        /// </summary>
        [TestMethod]
        public void ResolveProcedure_PrefersTheRunwayAndTheMostMatchingFixes()
        {
            NavProcedure p16 = new NavProcedure
            {
                Name = "DIMI2F", Runway = "16",
                Legs = new List<NavProcedureLeg> { new NavProcedureLeg { Fix = "DIMIL" } },
            };
            NavProcedure p34 = new NavProcedure
            {
                Name = "DIMI2F", Runway = "34",
                Legs = new List<NavProcedureLeg> { new NavProcedureLeg { Fix = "CC805" } },
            };

            Assert.AreSame(p16, ProcedureCorridor.ResolveProcedure(
                new[] { "DIMIL", "CC805" }, new[] { p34, p16 }, "16"));
            Assert.AreSame(p34, ProcedureCorridor.ResolveProcedure(
                new[] { "DIMIL", "CC805" }, new[] { p16, p34 }, "34"));
            Assert.AreSame(p34, ProcedureCorridor.ResolveProcedure(
                new[] { "CC805" }, new[] { p16, p34 }, null));
            Assert.IsNull(ProcedureCorridor.ResolveProcedure(
                new[] { "DIMIL", "CC805" }, new[] { p16, p34 }, "21"));
        }
    }
}
