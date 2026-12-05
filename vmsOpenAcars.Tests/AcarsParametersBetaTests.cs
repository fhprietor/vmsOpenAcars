using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **La beta de los parámetros del servidor se enciende por id de piloto**, sin tocar el `.config`.
    /// Lo pidió el mantenedor el 05/12/2026: el piloto 41 se ofreció a probar y no tiene por qué editar un
    /// fichero de configuración.
    ///
    /// Sin `acars_parameters_enabled` en el `.config`, solo el 41 lo tiene encendido. Si alguien enciende
    /// el interruptor global, lo tienen todos —eso lo cubre el propio `.config`, no este test—.
    /// </summary>
    [TestClass]
    public class AcarsParametersBetaTests
    {
        [TestMethod]
        public void ElPilotoDePruebas_LoTieneEncendido_SinTocarElConfig()
        {
            if (AppConfig.AcarsParametersEnabled) return;   // con el interruptor global no aplica
            Assert.IsTrue(AppConfig.AcarsParametersEnabledFor(41), "el 41 es el piloto de la prueba");
        }

        [TestMethod]
        public void CualquierOtroPiloto_NoLoTiene()
        {
            if (AppConfig.AcarsParametersEnabled) return;
            Assert.IsFalse(AppConfig.AcarsParametersEnabledFor(1));
            Assert.IsFalse(AppConfig.AcarsParametersEnabledFor(42));
            Assert.IsFalse(AppConfig.AcarsParametersEnabledFor(0), "sin piloto no hay beta");
            Assert.IsFalse(AppConfig.AcarsParametersEnabledFor(-7));
        }
    }
}