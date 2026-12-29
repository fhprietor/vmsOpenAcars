using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.Models;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **Las reglas puras de la tarjeta OFP / FLIGHT STATUS** (v1.1.5): cómo se compone cada línea,
    /// la desviación ISA y la cuenta atrás de salida — con el mismo formato y los mismos umbrales de
    /// color que tenía la 1.1.4.
    /// </summary>
    [TestClass]
    public class FlightStatusCardTests
    {
        private static SimbriefPlan Plan()
            => new SimbriefPlan
            {
                Airline = "VHR", FlightNumber = "9247",
                AircraftIcao = "A20N", Registration = "HK-5002", CostIndex = 20,
                Origin = "SKBO", OriginRunway = "09",
                Destination = "SKRG", DestinationRunway = "27",
                SidName = "ARSK2B", StarName = "MQU3A", Alternate = "SKAR",
                Units = "KGS", BlockFuel = 6800, TripFuel = 5100, ZeroFuelWeight = 61000,
                VrefKt = 138, AvgWindDir = 270, AvgWindSpd = 45
            };

        [TestMethod]
        public void Identidad_Vuelo_Tipo_Matricula_Ci()
        {
            SimbriefPlan p = Plan();
            Assert.AreEqual("VHR9247", FlightStatusCard.FlightLabel(p));
            Assert.AreEqual("A20N  \u00b7  HK-5002  \u00b7  CI 20", FlightStatusCard.IdentityTail(p));
            Assert.AreEqual("----", FlightStatusCard.FlightLabel(null));
            Assert.AreEqual(string.Empty, FlightStatusCard.IdentityTail(null));
        }

        [TestMethod]
        public void Identidad_OmiteCamposVacios()
        {
            var p = new SimbriefPlan { Airline = "VHR", FlightNumber = "1" };   // SIN CI: no se pinta CI 0
            Assert.AreEqual("VHR1", FlightStatusCard.FlightLabel(p));
            Assert.AreEqual(string.Empty, FlightStatusCard.IdentityTail(p));
        }

        [TestMethod]
        public void Ruta_ConPistas_Y_SinPistas()
        {
            SimbriefPlan p = Plan();
            Assert.AreEqual("SKBO 09 \u2192 SKRG 27", FlightStatusCard.OriginDest(p));

            p.OriginRunway = null;
            p.DestinationRunway = "";
            Assert.AreEqual("SKBO \u2192 SKRG", FlightStatusCard.OriginDest(p));
            Assert.AreEqual("---- \u2192 ----", FlightStatusCard.OriginDest(null));
        }

        [TestMethod]
        public void Procedimientos_SidStarAltn()
        {
            SimbriefPlan p = Plan();
            Assert.AreEqual("SID ARSK2B   STAR MQU3A   ALTN SKAR", FlightStatusCard.Procedures(p));

            p.Alternate = null;
            Assert.AreEqual("SID ARSK2B   STAR MQU3A", FlightStatusCard.Procedures(p));
        }

        [TestMethod]
        public void OfpLine_ConTodo_LasCifrasDeLaMaqueta()
        {
            Assert.AreEqual(
                "BLOCK 6800 kg   TRIP 5100 kg   ZFW 61.0 t   Vref 138 kt   AVG WIND 270/045",
                FlightStatusCard.OfpLine(Plan()));
        }

        [TestMethod]
        public void OfpLine_EnLibras_RespetaLaUnidadDelPlan()
        {
            var p = Plan();
            p.Units = "LBS";
            p.BlockFuel = 15000;
            p.TripFuel = 11000;
            p.ZeroFuelWeight = 134481.6;   // 61.000 kg
            string line = FlightStatusCard.OfpLine(p);
            StringAssert.Contains(line, "BLOCK 15000 lb");
            StringAssert.Contains(line, "TRIP 11000 lb");
            StringAssert.Contains(line, "ZFW 61.0 t");   // se normaliza a toneladas métricas
        }

        [TestMethod]
        public void Unidades_Y_Zfw()
        {
            Assert.AreEqual("kg", FlightStatusCard.UnitLabel(null));
            Assert.AreEqual("kg", FlightStatusCard.UnitLabel("KGS"));
            Assert.AreEqual("lb", FlightStatusCard.UnitLabel("LBS"));
            Assert.AreEqual("lb", FlightStatusCard.UnitLabel("LB"));
            Assert.AreEqual(61.0, FlightStatusCard.ZfwTonnes(61000, "KGS").Value, 0.001);
            Assert.AreEqual(61.0, FlightStatusCard.ZfwTonnes(134481.6, "LBS").Value, 0.01);
            Assert.IsNull(FlightStatusCard.ZfwTonnes(0, "KGS"));
        }

        [TestMethod]
        public void Isa_3200Pies_Son8Coma7Grados()
        {
            Assert.AreEqual(15.0, FlightStatusCard.IsaTempC(0), 0.001);
            Assert.AreEqual(8.661, FlightStatusCard.IsaTempC(3200), 0.001);
            Assert.AreEqual(-56.5, FlightStatusCard.IsaTempC(36089), 0.1);
            // Por encima de la tropopausa la temperatura estándar ya no baja.
            Assert.AreEqual(FlightStatusCard.IsaTempC(36089), FlightStatusCard.IsaTempC(45000), 0.001);
        }

        [TestMethod]
        public void Isa_Desviacion_12GradosA3200Pies_EsMas3()
        {
            double dev = FlightStatusCard.IsaDeviation(12, 3200);   // 12 - 8.661 = +3.339
            Assert.AreEqual(3.339, dev, 0.001);
            Assert.AreEqual("+3", FlightStatusCard.FormatIsaDev(dev));
            Assert.AreEqual("-5", FlightStatusCard.FormatIsaDev(-5.4));
            Assert.AreEqual("0", FlightStatusCard.FormatIsaDev(0.0));
        }

        [TestMethod]
        public void CuentaAtras_MismoFormatoQueLa114()
        {
            Assert.AreEqual("00:00", FlightStatusCard.FormatCountdown(0));
            Assert.AreEqual("05:20", FlightStatusCard.FormatCountdown(320));
            Assert.AreEqual("59:59", FlightStatusCard.FormatCountdown(3599));
            Assert.AreEqual("1:00", FlightStatusCard.FormatCountdown(3600));
            Assert.AreEqual("1:30", FlightStatusCard.FormatCountdown(5400));
            Assert.AreEqual("+01:35", FlightStatusCard.FormatCountdown(-95));
        }

        [TestMethod]
        public void CuentaAtras_Semaforo_5Y10Minutos()
        {
            Assert.AreEqual(FlightStatusCard.CountdownSeverity.Normal, FlightStatusCard.CountdownSeverityFor(300));
            Assert.AreEqual(FlightStatusCard.CountdownSeverity.Caution, FlightStatusCard.CountdownSeverityFor(301));
            Assert.AreEqual(FlightStatusCard.CountdownSeverity.Caution, FlightStatusCard.CountdownSeverityFor(600));
            Assert.AreEqual(FlightStatusCard.CountdownSeverity.Warning, FlightStatusCard.CountdownSeverityFor(601));
            Assert.AreEqual(FlightStatusCard.CountdownSeverity.Normal, FlightStatusCard.CountdownSeverityFor(-300));
            Assert.AreEqual(FlightStatusCard.CountdownSeverity.Warning, FlightStatusCard.CountdownSeverityFor(-601));
        }
    }
}
