using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Core.Flight;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// El criterio de estabilización de motores al entrar en pista y —sobre todo— **lo que publica**.
    ///
    /// El caso que lo obliga es el PIREP **`Lqp1y7MRjlnnEWZb`** (TFDi MD-11F, EIDW→BGSF,
    /// 01/12/2026, `vmsOpenACars/1.0.9`): −5 pts con la línea `Motor: ENG1 idle 1174s [sin
    /// estabilizar]  ENG2 idle 1099s [sin estabilizar]`, **sin un solo número**. El logbook del piloto
    /// (`landing_log.sqlite`, vuelo 19) enseñó de dónde salía: `eng1_n2_pct` entre **65.515,95 % y
    /// 13.025.521 %** —los bits bajos de un `double` de fuel flow leídos como DWORD— y `eng2_n2_pct`
    /// **NULL en las 89 muestras**.
    ///
    /// De ahí salen las dos reglas que fijan estos tests: la guarda de «hay dato» es **por motor**
    /// (una global dejaba al motor que no publica sancionado para siempre), y la traza **dice la cifra
    /// y el umbral** de lo que falla.
    /// </summary>
    [TestClass]
    public class EngineStartMonitorTests
    {
        /// <summary>Ralenti real de un jet: N2 en verde y aceite en temperatura.</summary>
        [TestMethod]
        public void RalentiRealConN2YAceiteEnVerde_SeEstabilizaYLaTrazaLlevaLasCifras()
        {
            var m = new EngineStartMonitor();

            m.Update(eng1Running: true, eng2Running: true,
                     n2_1Pct: 59.0, n2_2Pct: 60.0,
                     oilPress1Psi: 45.0, oilPress2Psi: 46.0,
                     oilTemp1Deg: 62.0, oilTemp2Deg: 63.0);

            Assert.IsTrue(m.Eng1Stabilized);
            Assert.IsTrue(m.Eng2Stabilized);
            StringAssert.Contains(EngineStartMonitor.DescribeEngine(m.Eng1State), "STAB ✓");
            StringAssert.Contains(EngineStartMonitor.DescribeEngine(m.Eng1State), "N2 59%");
            StringAssert.Contains(EngineStartMonitor.DescribeEngine(m.Eng1State), "62°C");
        }

        /// <summary>
        /// El motor que **no publica** N2 no se sanciona: la guarda es suya. Es la mitad del caso del
        /// MD-11F, donde `0x2420` devolvía 0 para siempre y la guarda global —enganchada con el motor
        /// 1— convertía ese 0 en un «no estabilizado» permanente.
        /// </summary>
        [TestMethod]
        public void UnMotorSinDatoDeN2_NoSeLeSanciona()
        {
            var m = new EngineStartMonitor();

            m.Update(true, true, 59.0, 0.0, 45.0, 45.0, 62.0, 62.0);

            Assert.IsTrue(m.Eng1Stabilized);
            Assert.IsTrue(m.Eng2Stabilized, "el motor 2 no publica N2: el criterio se omite, no se falla");
            StringAssert.Contains(EngineStartMonitor.DescribeEngine(m.Eng2State), "N2 s/d");
        }

        /// <summary>Lo mismo con el aceite: sin dato para ese motor, el criterio no se evalúa.</summary>
        [TestMethod]
        public void UnMotorSinDatoDeAceite_NoSeLeSanciona()
        {
            var m = new EngineStartMonitor();

            m.Update(true, true, 59.0, 59.0, 45.0, 0.0, 62.0, 0.0);

            Assert.IsTrue(m.Eng1Stabilized);
            Assert.IsTrue(m.Eng2Stabilized, "el motor 2 no publica aceite: el criterio se omite");
            StringAssert.Contains(EngineStartMonitor.DescribeEngine(m.Eng2State), "OIL s/d");
        }

        /// <summary>
        /// Con dato, el N2 por debajo del umbral **sí** falla, y el motivo publicado lleva la cifra y
        /// el umbral —lo que el PIREP de 1.0.9 no decía—.
        /// </summary>
        [TestMethod]
        public void N2BajoConDato_FallaYElMotivoLlevaCifraYUmbral()
        {
            var m = new EngineStartMonitor();

            m.Update(true, true, 57.0, 59.0, 45.0, 45.0, 62.0, 62.0);

            Assert.IsFalse(m.Eng1Stabilized);
            Assert.IsTrue(m.Eng2Stabilized, "el motor 2 va bien: el fallo no se contagia");
            StringAssert.Contains(EngineStartMonitor.DescribeFailure(m.Eng1State), "N2 57% < 58%");
            Assert.IsNull(EngineStartMonitor.DescribeFailure(m.Eng2State));
        }

        /// <summary>Aceite frío y presión baja se publican juntos, cada uno con su umbral.</summary>
        [TestMethod]
        public void AceiteFrioYPresionBaja_SePublicanLosDosMotivos()
        {
            var m = new EngineStartMonitor();

            m.Update(true, true, 59.0, 59.0, 8.0, 45.0, 35.0, 62.0);

            Assert.IsFalse(m.Eng1Stabilized);
            string motivo = EngineStartMonitor.DescribeFailure(m.Eng1State);
            StringAssert.Contains(motivo, "aceite 35°C < 40°C");
            StringAssert.Contains(motivo, "presión 8PSI < 15PSI");
        }

        /// <summary>Un motor parado no se juzga: ni falla ni se publica como si tuviera valores.</summary>
        [TestMethod]
        public void MotorParado_NoSeJuzgaNiSePublica()
        {
            var m = new EngineStartMonitor();

            m.Update(false, true, 0.0, 59.0, 0.0, 45.0, 0.0, 62.0);

            Assert.IsFalse(m.Eng1Stabilized);
            Assert.AreEqual("—", EngineStartMonitor.DescribeEngine(m.Eng1State));
            Assert.IsNull(EngineStartMonitor.DescribeFailure(m.Eng1State));
        }

        /// <summary>
        /// Una vez visto el dato, un 0 deja de ser «no lo publica» y pasa a ser una medida: el motor
        /// está por debajo. La guarda no se suelta a mitad de vuelo.
        /// </summary>
        [TestMethod]
        public void LaGuardaSeEnganchaConElPrimerDatoYNoSeSuelta()
        {
            var m = new EngineStartMonitor();

            m.Update(true, true, 59.0, 59.0, 45.0, 45.0, 62.0, 62.0);   // se ve el dato
            Assert.IsTrue(m.Eng1Stabilized);

            m.Update(true, true, 0.0, 59.0, 45.0, 45.0, 62.0, 62.0);    // ahora publica 0
            Assert.IsFalse(m.Eng1Stabilized);
            StringAssert.Contains(EngineStartMonitor.DescribeFailure(m.Eng1State), "N2 0% < 58%");
        }

        /// <summary>`Reset()` borra las guardas: el vuelo siguiente empieza sin dato, como el primero.</summary>
        [TestMethod]
        public void Reset_BorraLasGuardasPorMotor()
        {
            var m = new EngineStartMonitor();

            m.Update(true, true, 59.0, 59.0, 45.0, 45.0, 62.0, 62.0);   // engancha las guardas
            m.Reset();
            m.Update(true, true, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0);          // sin datos

            Assert.IsTrue(m.Eng1Stabilized, "tras Reset() no hay dato: el criterio se omite, no se falla");
            Assert.IsTrue(m.Eng2Stabilized);
        }
    }
}
