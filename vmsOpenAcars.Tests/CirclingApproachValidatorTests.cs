using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Core.Flight;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **El enganche de la compuerta circular** en `ApproachValidator`, no solo la aritmética pura
    /// (`CirclingApproachGateTests`). Recorre el mismo camino que el vuelo: `CheckStabilizedApproachGate`
    /// con una pista real (04R de KBOS), una desviación de 40° sostenida y la confirmación en la
    /// compuerta de recta de 1.000 ft (jet). A 400 ft se comprueba que **no** se cobran ni la
    /// velocidad ni el descenso —que en la recta sí costarían— y que el alabeo se evalúa con el
    /// límite de circular (30°), no con el de la clase (15°).
    ///
    /// El reloj es inyectable (el constructor de `ApproachValidator` ya lo recibía para la gracia
    /// de luces): avanzar 11 s entre la banda de 1.500 ft y la compuerta no cuesta una espera real.
    /// </summary>
    [TestClass]
    public class CirclingApproachValidatorTests
    {
        private const double Kbos04RThresholdLat = 42.35105895996094;
        private const double Kbos04RThresholdLon = -71.01179504394531;
        private const double Kbos04REndLat       = 42.3768857171165;
        private const double Kbos04REndLon       = -70.99929814791402;

        private static readonly double Kbos04RTrueBearing =
            GeoMath.BearingDeg(Kbos04RThresholdLat, Kbos04RThresholdLon, Kbos04REndLat, Kbos04REndLon);

        [TestInitialize]
        public void Reset() => ScoringParameters.Clear();

        [TestCleanup]
        public void Cleanup() => ScoringParameters.Clear();

        private static ApproachContext Ctx(double agl, double headingDeg, double bank = 0.0)
        {
            return new ApproachContext
            {
                Phase          = FlightPhase.Approach,
                AGL            = agl,
                AltitudeMsl    = (int)agl + 20,
                IAS            = 500,        // fuera de cualquier ventana de recta
                VS             = -3000,      // excesivo en recta
                Bank           = bank,
                Pitch          = 3.0,
                Heading        = headingDeg,
                GearDown       = true,
                FlapsPosition  = 100,
                IsOnGround     = false,
                ActivePirepPresent = true,
                Category       = AircraftClass.Jet,
                QnhMb          = 1013,
            };
        }

        private static (ApproachValidator Validator, Action<DateTime> SetNow, DateTime Now) NewValidator(
            MetarCondition weather = MetarCondition.VMC)
        {
            DateTime now = new DateTime(2026, 12, 19, 14, 0, 0, DateTimeKind.Utc);
            var validator = new ApproachValidator(new HashSet<string>(), () => now)
            {
                DestIcao = "KBOS",
                AircraftIcao = "B738",
                PlannedLandingRunway = "04R",
                PlannedLandingRunwayTrueBearing = Kbos04RTrueBearing,
                DestinationConditionProvider = _ => weather,
            };
            return (validator, t => now = t, now);
        }

        private static double OffAxisHeading() => Kbos04RTrueBearing + 40.0;

        [TestMethod]
        public void LaCircularSeConfirmaEnLaCompuertaYNoCobraVelocidadNiDescenso()
        {
            var (validator, setNow, now) = NewValidator();

            // 1.500 ft: dentro de la banda de detección, 40° fuera del eje. Arranca el contador.
            validator.CheckStabilizedApproachGate(Ctx(1500, OffAxisHeading()));

            // La condición debe sostenerse 10 s; se avanza el reloj inyectado 11 s.
            setNow(now.AddSeconds(11));

            // 1.000 ft: se cruza la compuerta de recta todavía 40° fuera → modo circular.
            validator.CheckStabilizedApproachGate(Ctx(1000, OffAxisHeading()));
            Assert.AreEqual(0, validator.StabilizedDeductions, "aún sin evaluar: la compuerta circular es 400 ft");

            // 400 ft: alabeo 35° > 30° de circular (la clase jet habría usado 15°). Velocidad 500 kt
            // y −3.000 fpm no se evalúan. Solo el alabeo: 3 puntos.
            validator.CheckStabilizedApproachGate(Ctx(400, OffAxisHeading(), bank: 35.0));

            Assert.AreEqual(3, validator.StabilizedDeductions,
                "en circular: alabeo 35 > 30 (−3); velocidad y descenso no se evalúan");
        }

        [TestMethod]
        public void ConImcExplicitoNoSeConcedeLaCircular()
        {
            var (validator, setNow, now) = NewValidator(MetarCondition.IMC);

            validator.CheckStabilizedApproachGate(Ctx(1500, OffAxisHeading()));
            setNow(now.AddSeconds(11));
            validator.CheckStabilizedApproachGate(Ctx(1000, OffAxisHeading()));

            // Sin modo circular, la compuerta de recta (1.000 ft) se evalúa con el criterio de
            // siempre: velocidad 500 kt (−5) y −3.000 fpm (−5). El alabeo no aplica: no hay ILS.
            Assert.AreEqual(10, validator.StabilizedDeductions);
        }

        [TestMethod]
        public void SinPistaEnElOfpNoSeDetectaCircular()
        {
            var (validator, setNow, now) = NewValidator();
            validator.PlannedLandingRunway = null;
            validator.PlannedLandingRunwayTrueBearing = null;

            validator.CheckStabilizedApproachGate(Ctx(1500, OffAxisHeading()));
            setNow(now.AddSeconds(11));
            validator.CheckStabilizedApproachGate(Ctx(1000, OffAxisHeading()));

            // La compuerta de recta se evalúa igual que siempre: velocidad y descenso (−10).
            Assert.AreEqual(10, validator.StabilizedDeductions);
        }

        [TestMethod]
        public void UnProcedureTurnQueAlineaEnLaCompuertaNoEsCircular()
        {
            var (validator, setNow, now) = NewValidator();

            // Fuera del eje a 1.500 ft (procedure turn), pero ya alineado al cruzar la compuerta.
            validator.CheckStabilizedApproachGate(Ctx(1500, OffAxisHeading()));
            setNow(now.AddSeconds(11));
            validator.CheckStabilizedApproachGate(Ctx(1000, Kbos04RTrueBearing));

            Assert.AreEqual(10, validator.StabilizedDeductions,
                "alineado en la compuerta: sigue siendo recta (velocidad y descenso)");
        }
    }
}
