using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models.NavData;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// La guía de rodaje del PIREP **`MYbdxdJ5NGnWNbOQ`** (VHR4908, SKBO→SKCG, 20/12/2026): lo que
    /// el piloto oyó rodando por `N` hasta la 14L. Datos reales de los dos lados: los **segmentos
    /// de calles y los puntos de espera de SKBO** de la caché NavData (AIRAC 2612) y las
    /// **posiciones y rumbos del ACARS** del vuelo (117 muestras de `TXI`, 00:22:28–00:33:53Z).
    ///
    /// Los cuatro defectos, en el orden en que ocurrieron:
    ///
    /// · **00:27:36, por `N` antes de cruzar `A`:** el nodo `D` de la 14L (4.704394,-74.143143,
    ///   204 m del eje de la 14L/32R y **1,4 km** del umbral) entra en el cono de morro a 147 m →
    ///   «aproximando pista 14L» con el umbral lejísimos y el cruce `N`/`A` pendiente.
    /// · **00:31:20, por `A` hacia `A3`:** el giro a la derecha se anunciaba «a la izquierda»
    ///   porque el tramo de `A` está guardado hacia el sureste (127,5°) y el avión sube al
    ///   noroeste (306,8°).
    /// · **00:31:36–00:32:58, ya en `A3`:** la banda «aproximando» que gastó el nodo `D` —misma
    ///   pista 14L— silenciaba la del nodo del umbral; con la clave por punto de espera vuelve a
    ///   sonar, y el «alto» salta a 40 m. El avión se paró a **87 m** del nodo: por eso no oyó el
    ///   «espera» parado.
    /// · **00:26:53, desviado a `N` por ATC con plan `K P A A3`:** «vuelve a K» (la calle de la que
    ///   había salido y a más de 600 m) en vez de «vuelve a A», la siguiente del plan (el cruce
    ///   N/A está a 340 m; su tramo más cercano, a 98 m).
    /// </summary>
    [TestClass]
    public class TaxiGuidanceVhr4908Tests
    {
        private static TaxiGraph.Segment S(string name, double lat1, double lon1, double lat2, double lon2)
            => new TaxiGraph.Segment { Name = name, Lat1 = lat1, Lon1 = lon1, Lat2 = lat2, Lon2 = lon2 };

        /// <summary>
        /// SKBO, AIRAC 2612: los tramos de `N`, `A`, `A3`, `D`, `K` y `P` por los que pasó (o que
        /// rodean) la traza, más `V` y `K1` para el punto de espera de la 14R que sí se avisaba con
        /// el avión llegando por una calle con otro nombre.
        /// </summary>
        private static List<TaxiGraph.Segment> Skbo() => new List<TaxiGraph.Segment>
        {
            // N
            S("N", 4.697303, -74.149574, 4.697240, -74.149742),
            S("N", 4.697209, -74.149918, 4.697199, -74.150101),
            S("N", 4.697476, -74.149315, 4.697369, -74.149452),
            S("N", 4.697954, -74.148926, 4.698602, -74.148422),
            S("N", 4.698602, -74.148422, 4.699156, -74.147995),
            S("N", 4.700740, -74.146790, 4.701200, -74.146431),
            S("N", 4.701698, -74.146057, 4.702831, -74.145195),
            S("N", 4.702831, -74.145195, 4.704093, -74.144234),
            S("N", 4.704093, -74.144234, 4.704646, -74.143806),
            S("N", 4.699156, -74.147995, 4.700740, -74.146790),
            S("N", 4.701200, -74.146431, 4.701698, -74.146057),
            S("N", 4.697240, -74.149742, 4.697209, -74.149918),
            S("N", 4.697369, -74.149452, 4.697303, -74.149574),
            S("N", 4.697954, -74.148926, 4.697652, -74.149155),
            S("N", 4.697652, -74.149155, 4.697476, -74.149315),
            // A
            S("A", 4.703270, -74.147316, 4.702896, -74.146828),
            S("A", 4.703016, -74.147507, 4.702645, -74.147011),
            S("A", 4.704014, -74.146774, 4.703558, -74.147102),
            S("A", 4.703558, -74.147102, 4.703270, -74.147316),
            S("A", 4.703270, -74.147316, 4.703016, -74.147507),
            S("A", 4.703545, -74.146141, 4.703326, -74.145844),
            S("A", 4.705314, -74.148376, 4.704517, -74.147301),
            S("A", 4.705692, -74.148193, 4.705574, -74.148293),
            S("A", 4.705154, -74.144478, 4.704646, -74.143806),
            S("A", 4.711644, -74.152977, 4.711461, -74.152878),
            S("A", 4.711461, -74.152878, 4.710883, -74.152122),
            S("A", 4.710675, -74.151840, 4.709941, -74.150856),
            S("A", 4.704014, -74.146774, 4.703545, -74.146141),
            S("A", 4.703016, -74.147507, 4.702508, -74.147888),
            S("A", 4.709941, -74.150856, 4.709291, -74.150002),
            S("A", 4.710883, -74.152122, 4.710675, -74.151840),
            S("A", 4.704646, -74.143806, 4.704185, -74.143196),
            S("A", 4.704185, -74.143196, 4.701514, -74.139641),
            S("A", 4.701514, -74.139641, 4.698927, -74.136208),
            S("A", 4.709291, -74.150002, 4.707110, -74.147095),
            S("A", 4.711644, -74.152977, 4.711987, -74.153442),
            S("A", 4.711987, -74.153442, 4.712014, -74.153625),
            S("A", 4.712069, -74.153748, 4.712049, -74.153908),
            S("A", 4.712014, -74.153625, 4.712069, -74.153748),
            S("A", 4.705574, -74.148293, 4.705314, -74.148376),
            S("A", 4.704276, -74.147003, 4.704014, -74.146774),
            S("A", 4.704517, -74.147301, 4.704276, -74.147003),
            S("A", 4.712014, -74.153625, 4.712398, -74.153687),
            // A3
            S("A3", 4.712221, -74.152306, 4.712803, -74.152382),
            S("A3", 4.711115, -74.152191, 4.712221, -74.152306),
            S("A3", 4.710883, -74.152122, 4.710998, -74.152168),
            S("A3", 4.710998, -74.152168, 4.711115, -74.152191),
            // D
            S("D", 4.704394, -74.143143, 4.704185, -74.143196),
            S("D", 4.705553, -74.143280, 4.704656, -74.143173),
            S("D", 4.704656, -74.143173, 4.704394, -74.143143),
            // K
            S("K", 4.697954, -74.148926, 4.698438, -74.149574),
            S("K", 4.697954, -74.148926, 4.697452, -74.148262),
            S("K", 4.697452, -74.148262, 4.696675, -74.147232),
            S("K", 4.696675, -74.147232, 4.695133, -74.145164),
            S("K", 4.695133, -74.145164, 4.693436, -74.142921),
            // P
            S("P", 4.698994, -74.146622, 4.698814, -74.146332),
            S("P", 4.699691, -74.146088, 4.699452, -74.145966),
            S("P", 4.700079, -74.146278, 4.699691, -74.146088),
            S("P", 4.699205, -74.146935, 4.698994, -74.146622),
            S("P", 4.703057, -74.144012, 4.702675, -74.144302),
            S("P", 4.701893, -74.144897, 4.701623, -74.145103),
            S("P", 4.700468, -74.145981, 4.700249, -74.146149),
            S("P", 4.701521, -74.145187, 4.701236, -74.145401),
            S("P", 4.699085, -74.147034, 4.698937, -74.147141),
            S("P", 4.697772, -74.148018, 4.697452, -74.148262),
            S("P", 4.698937, -74.147141, 4.698675, -74.147331),
            S("P", 4.702675, -74.144302, 4.702351, -74.144554),
            S("P", 4.700877, -74.145676, 4.700722, -74.145790),
            S("P", 4.699521, -74.146698, 4.699205, -74.146935),
            S("P", 4.700249, -74.146149, 4.700079, -74.146278),
            S("P", 4.702351, -74.144554, 4.702048, -74.144783),
            S("P", 4.701236, -74.145401, 4.700877, -74.145676),
            S("P", 4.700722, -74.145790, 4.700468, -74.145981),
            S("P", 4.702048, -74.144783, 4.701893, -74.144897),
            S("P", 4.703614, -74.143593, 4.703057, -74.144012),
            S("P", 4.700079, -74.146278, 4.699938, -74.146378),
            S("P", 4.699938, -74.146378, 4.699521, -74.146698),
            S("P", 4.699205, -74.146935, 4.699085, -74.147034),
            S("P", 4.698675, -74.147331, 4.698166, -74.147720),
            S("P", 4.698166, -74.147720, 4.697772, -74.148018),
            // V y K1: la llegada a la 14R de los PIREP `MNjR664PBAr25RbD` / `ez9OqzRnYxbnGLR8`
            // (el avión entra por V y el punto de espera se llama K1).
            S("V", 4.710191, -74.168777, 4.710662, -74.168892),
            S("K1", 4.710662, -74.168892, 4.711710, -74.169029),
        };

        private static List<NavTaxiway> Taxiways()
            => Skbo().Select(s => new NavTaxiway
            {
                Name = s.Name, StartLat = s.Lat1, StartLon = s.Lon1, EndLat = s.Lat2, EndLon = s.Lon2
            }).ToList();

        private static NavHoldShort Hs(string runwayName, double lat, double lon, string taxiway,
                                       string type, string runwayNames, params string[] taxiways)
            => new NavHoldShort
            {
                RunwayName  = runwayName,
                Lat         = lat,
                Lon         = lon,
                Taxiway     = taxiway,
                Type        = type,
                RunwayNames = new List<string>(runwayNames.Split(',')),
                Taxiways    = new List<string>(taxiways),
            };

        /// <summary>Los seis nodos de la 14L que publica NavData (29/09/2026) y el K1 de la 14R.</summary>
        private static List<NavHoldShort> Holds() => new List<NavHoldShort>
        {
            Hs("14L", 4.701035, -74.154930, "K4", "hold_short", "14L,32R", "K4"),
            Hs("14L", 4.704394, -74.143143, "D",  "hold_short", "14L,32R", "D"),
            Hs("14L", 4.704467, -74.159454, "K3", "hold_short", "14L,32R", "K3"),
            Hs("14L", 4.704656, -74.143173, "D",  "hold_short", "14L,32R", "D"),
            Hs("14L", 4.705553, -74.143280, "D",  "hold_short", "14L,32R", "D"),
            Hs("14L", 4.712803, -74.152382, "A1", "hold_short", "14L,32R", "A1", "A2", "A3", "E"),
            Hs("14R", 4.710662, -74.168892, "K1", "hold_short", "14R,32L", "K1"),
        };

        // ── 1) El «aproximando pista 14L» falso rodando por N antes de A ───────────────────────

        [TestMethod]
        public void OnN_BeforeCrossingA_TheDNodeOf14L_IsNotSelected()
        {
            // 00:27:36 según el ACARS: 4.70391,-74.14438, rumbo 38°, 8 kt, sobre N. El nodo D de la
            // 14L está a 147 m en el cono de morro (el filtro de pista, el radio y el rumbo lo
            // aceptaban) pero ni siquiera toca N: el avión va a girar a A.
            var segs = Skbo();
            string active = TaxiGraph.NearestName(segs, 4.70391, -74.14438, 38.0);
            Assert.AreEqual("N", active, "el avión va por N");

            // Con el filtro de calle activa (lo que ahora usa `NavDataService.FindHoldingPoint`).
            Assert.IsNull(HoldShortSelector.Select(Holds(), 4.70391, -74.14438, 38.0, "14L",
                                                   activeTaxiway: active, taxiways: Taxiways()),
                          "el nodo D (1,4 km del umbral) no está en la calle del avión");

            // Sin él —el comportamiento que causó el aviso— el nodo D sí salía: este es el defecto.
            var old = HoldShortSelector.Select(Holds(), 4.70391, -74.14438, 38.0, "14L");
            Assert.IsNotNull(old);
            Assert.AreEqual("D", old.Taxiway);
            double dist = GeoMath.DistanceNm(4.70391, -74.14438, old.Lat, old.Lon) * GeoMath.MetersPerNm;
            Assert.IsTrue(dist > 140 && dist < 150, $"a {dist:F0} m del avión");
        }

        [TestMethod]
        public void OnD_TheDNodeOf14L_IsStillSelected()
        {
            // El mismo nodo con el avión sobre D (4.704250,-74.143160, rumbo 010°) sí es suyo: el
            // filtro nuevo no lo tapa cuando la calle activa es la que toca el punto de espera.
            var segs = Skbo();
            string active = TaxiGraph.NearestName(segs, 4.704250, -74.143160, 10.0);
            Assert.AreEqual("D", active);

            var hs = HoldShortSelector.Select(Holds(), 4.704250, -74.143160, 10.0, "14L",
                                              activeTaxiway: active, taxiways: Taxiways());
            Assert.IsNotNull(hs);
            Assert.AreEqual(4.704394, hs.Lat, 1e-6);
        }

        [TestMethod]
        public void OnV_ArrivingTo14R_TheK1HoldShort_IsNotLost()
        {
            // La llegada real a la 14R: el avión va por V (4.710191,-74.168777 → 4.710662,-74.168892)
            // y el punto de espera se llama K1. El nombre no coincide con la calle activa, pero V
            // toca el nodo: el filtro de «toca la calle activa» tiene que seguir aceptándolo.
            var segs = Skbo();
            string active = TaxiGraph.NearestName(segs, 4.710191, -74.168777, 346.0);
            Assert.AreEqual("V", active);

            var hs = HoldShortSelector.Select(Holds(), 4.710191, -74.168777, 346.0, "14R",
                                              activeTaxiway: active, taxiways: Taxiways());
            Assert.IsNotNull(hs, "el K1 de la 14R se avisa llegando por V");
            Assert.AreEqual("K1", hs.Taxiway);
        }

        // ── 2) El giro a A3 es a la derecha ─────────────────────────────────────────────────────

        [TestMethod]
        public void TurnFromA_ToA3_IsRight()
        {
            // 00:31:20: 4.71070,-74.15171, rumbo 312°, sobre A a 50 m del cruce con A3. El tramo de
            // A que llega al cruce está guardado en 127,5° (sureste) y el avión sube en 306,8°.
            var g = RaasAdvisor.ResolveGuidance(Skbo(), TaxiRoutePlan.Parse("K P A A3"),
                                                4.71070, -74.15171, "A");

            Assert.IsTrue(g.OnRoute);
            Assert.AreEqual("A3", g.NextTaxiway);
            Assert.AreEqual(TurnSide.Right, g.Side, "A3 está a la derecha del avión que sube por A");
            Assert.IsTrue(g.DistanceToTurnM > 20 && g.DistanceToTurnM < 90,
                          $"el cruce A/A3 está a ~50 m (dio {g.DistanceToTurnM:F0} m)");
        }

        // ── 3) El hold-short de A3 vuelve a avisar: la banda es por nodo, no por pista ──────────

        [TestMethod]
        public void HoldShort_AnotherNodeOf14L_DoesNotConsumeTheApproachBand()
        {
            var advisor = new RaasAdvisor();
            var t = new DateTime(2026, 12, 20, 0, 27, 36, DateTimeKind.Utc);

            // El nodo D (misma pista 14L, 1,4 km del umbral) dice «aproximando»...
            var d = advisor.Evaluate(new RaasAdvisor.Inputs
            {
                GroundSpeedKt = 8, HoldShortRunway = "14L", HoldShortDistanceM = 147,
                HeadingTowardHoldShort = true, HoldShortKey = "4.70439,-74.14314"
            }, t);
            Assert.AreEqual(RaasCalloutType.HoldShortApproaching, d.Type);

            // ...y cuatro minutos después, ya en A3 a 147 m del nodo del umbral, tiene que volver a
            // sonar: con la clave por pista («hs:14L») el segundo aviso quedaba silenciado y el
            // piloto solo oía el «alto» a 40 m, casi encima del punto de espera.
            var a3 = advisor.Evaluate(new RaasAdvisor.Inputs
            {
                GroundSpeedKt = 14, HoldShortRunway = "14L", HoldShortDistanceM = 147,
                HeadingTowardHoldShort = true, HoldShortKey = "4.71280,-74.15238"
            }, t.AddMinutes(4));
            Assert.AreEqual(RaasCalloutType.HoldShortApproaching, a3.Type,
                            "el nodo del umbral no hereda la banda del nodo D");
            Assert.AreEqual("14L", a3.Runway);
        }

        [TestMethod]
        public void AtA3_TheHoldShortIsSelectedAndSaysApproaching_ThenStop()
        {
            var segs = Skbo();
            var advisor = new RaasAdvisor();
            var t = new DateTime(2026, 12, 20, 0, 31, 36, DateTimeKind.Utc);

            // 00:31:36: sobre A3, 147 m del nodo A1/A2/A3/E, rumbo 352°, 14 kt.
            double lat = 4.71149, lon = -74.15221, hdg = 352.0;
            string active = TaxiGraph.NearestName(segs, lat, lon, hdg);
            Assert.AreEqual("A3", active);

            var hs = HoldShortSelector.Select(Holds(), lat, lon, hdg, "14L",
                                              activeTaxiway: active, taxiways: Taxiways());
            Assert.IsNotNull(hs);
            Assert.AreEqual(4.712803, hs.Lat, 1e-6, "es el nodo del cruce junto al umbral");

            double d1 = GeoMath.DistanceNm(lat, lon, hs.Lat, hs.Lon) * GeoMath.MetersPerNm;
            Assert.IsTrue(d1 > 140 && d1 < 150, $"a {d1:F0} m");

            var approaching = advisor.Evaluate(new RaasAdvisor.Inputs
            {
                GroundSpeedKt = 14, HoldShortRunway = hs.RunwayName, HoldShortDistanceM = d1,
                HeadingTowardHoldShort = HoldShortSelector.IsToward(lat, lon, hdg, hs),
                HoldShortKey = "4.71280,-74.15238"
            }, t);
            Assert.AreEqual(RaasCalloutType.HoldShortApproaching, approaching.Type);
            Assert.AreEqual("14L", approaching.Runway);

            // 00:32:58: 29 m antes del nodo, rodando a 10 kt → «alto».
            double lat2 = 4.71255, lon2 = -74.15234, hdg2 = 356.0;
            double d2 = GeoMath.DistanceNm(lat2, lon2, hs.Lat, hs.Lon) * GeoMath.MetersPerNm;
            Assert.IsTrue(d2 > 25 && d2 < 35, $"a {d2:F0} m");
            var stop = advisor.Evaluate(new RaasAdvisor.Inputs
            {
                GroundSpeedKt = 10, HoldShortRunway = hs.RunwayName, HoldShortDistanceM = d2,
                HeadingTowardHoldShort = HoldShortSelector.IsToward(lat2, lon2, hdg2, hs),
                HoldShortKey = "4.71280,-74.15238"
            }, t.AddSeconds(82));
            Assert.AreEqual(RaasCalloutType.HoldShortStop, stop.Type);
        }

        // ── 4) Fuera de ruta: la calle que toca es A, no K ──────────────────────────────────────

        [TestMethod]
        public void OffRouteOnN_WithPlanKPA_A3_NamesA_NotK()
        {
            // 00:26:53: 4.70255,-74.14543, rumbo 36°, sobre N. El plan era `K P A A3`: el avión
            // venía de P (última calle del plan en la que estuvo) y el ATC lo mandó a N. Decirle
            // «vuelve a K» —la calle de la salida, a más de 600 m— no le sirve: le sirve «vuelve a
            // A», que es la siguiente del plan y está a 340 m.
            var plan = TaxiRoutePlan.Parse("K P A A3");
            var g = RaasAdvisor.ResolveGuidance(Skbo(), plan, 4.70255, -74.14543, "N",
                                                lastOnRouteIndex: 1);

            Assert.IsTrue(g.HasRoute);
            Assert.IsFalse(g.OnRoute, "N no está en el plan");
            Assert.AreEqual("A", g.NextTaxiway, "la calle siguiente a P en el plan");
            Assert.IsTrue(g.DistanceToTurnM > 60 && g.DistanceToTurnM < 140,
                          $"el tramo de A más cercano está a ~100 m (dio {g.DistanceToTurnM:F0} m)");

            // Sin progreso conocido (llamada anterior) se mantiene la primera del plan: es lo que
            // fija el caso LMML de `Advisor_OffRoute_NamesTheTaxiwayToReturnTo`.
            var old = RaasAdvisor.ResolveGuidance(Skbo(), plan, 4.70255, -74.14543, "N");
            Assert.AreEqual("K", old.NextTaxiway);
        }
    }
}
