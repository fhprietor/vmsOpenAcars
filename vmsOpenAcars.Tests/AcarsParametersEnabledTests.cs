using System.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **Los parámetros del servidor van para toda la flota desde la 1.0.18.** La beta por id de piloto
    /// (1.0.17) se retiró el 06/12/2026: el vuelo de prueba `JQZxdGR0vNamkZ9p` validó que la nota se
    /// calcula con la política del servidor y el mantenedor decidió que no se prueba más.
    ///
    /// Lo que hay que fijar por test es la regla que hace que llegue a todos sin tocar ningún `.config`:
    /// **ausente = encendido**, igual que `techlog_enabled`. El `.config` ya instalado del piloto no trae
    /// la clave, y el `Updater` no lo pisa, así que el valor por defecto del binario es lo único que
    /// decide.
    ///
    /// Si el equipo de pruebas llegara a tener `acars_parameters_enabled` en su `.config`, este test no
    /// aplica: el valor explícito manda y no es lo que aquí se comprueba.
    /// </summary>
    [TestClass]
    public class AcarsParametersEnabledTests
    {
        [TestMethod]
        public void SinLaClaveEnElConfig_LosParametrosVanParaTodos()
        {
            if (ConfigurationManager.AppSettings["acars_parameters_enabled"] != null)
                return;

            Assert.IsTrue(AppConfig.AcarsParametersEnabled,
                "sin la clave en el .config, la política del servidor se aplica a todos los pilotos");
        }
    }
}
