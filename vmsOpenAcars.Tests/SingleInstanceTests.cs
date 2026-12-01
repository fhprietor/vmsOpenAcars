using System;
using System.Diagnostics;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenACars.Tests
{
    /// <summary>
    /// **Una sola instancia del ACARS por sesión de Windows** (1.0.8). Los tres daños que evita:
    /// dos vuelos activos y dos PIREP del mismo toque, el registro del aterrizaje que se pierde al
    /// chocar con la base (ver `SqlitePragmaTests`) y la configuración que otra instancia pisa en el
    /// hueco entre `Delete` y `Move` (ver `AtomicFileTests`), además de los dos OSD y las dos voces.
    ///
    /// Se prueban mutex **de verdad** y en **dos hilos**: el mutex de Windows es propiedad del hilo,
    /// así que un doble en memoria no demostraría nada. Los plazos del test son de milisegundos: la
    /// suite no puede esperar los 1,5 s / 15 s reales.
    /// </summary>
    [TestClass]
    public class SingleInstanceTests
    {
        /// <summary>
        /// Nombre único por prueba, derivado del constante de producción: si el desarrollador tiene
        /// el ACARS abierto mientras corre la suite, su mutex real no falsea el test. El prefijo
        /// `Local\` sí se comprueba aparte, porque es lo que permite dos pilotos en el mismo PC.
        /// </summary>
        private static string NombreDePrueba()
        {
            return SingleInstance.MutexName + ".test." + Guid.NewGuid().ToString("N");
        }

        [TestMethod]
        public void ElNombreEsLocal_ParaQueDosCuentasDelMismoPcPuedanVolar()
        {
            Assert.AreEqual(@"Local\vmsOpenACars.instance", SingleInstance.MutexName);
            StringAssert.StartsWith(SingleInstance.MutexName, @"Local\",
                "sin Local\\ el mutex sería de la máquina y bloquearía a otro piloto con otra cuenta");
        }

        [TestMethod]
        public void ElSegundoHiloNoAdquiereMientrasElPrimeroLoTiene_YSiAlLiberar()
        {
            string nombre = NombreDePrueba();

            using (var primero = new SingleInstance(nombre))
            using (var segundo = new SingleInstance(nombre))
            {
                bool adquirido;
                Assert.IsTrue(primero.TryAcquire(TimeSpan.Zero, out adquirido), "el primero debe adquirir");
                Assert.IsTrue(adquirido);

                bool segundoAdquirio = true;
                Exception error = null;
                var hilo = new Thread(() =>
                {
                    try
                    {
                        bool ok;
                        segundo.TryAcquire(TimeSpan.FromMilliseconds(80), out ok);
                        segundoAdquirio = ok;
                    }
                    catch (Exception ex) { error = ex; }
                });
                hilo.IsBackground = true;
                hilo.Start();

                Assert.IsTrue(hilo.Join(TimeSpan.FromSeconds(5)), "el segundo hilo se quedó colgado");
                Assert.IsNull(error);
                Assert.IsFalse(segundoAdquirio, "mientras el primero tiene el mutex, el segundo no puede adquirir");

                primero.Release();

                Assert.IsTrue(segundo.TryAcquire(TimeSpan.FromMilliseconds(500), out adquirido),
                    "al liberar el primero, el segundo debe poder adquirir");
                Assert.IsTrue(adquirido);
                segundo.Release();
            }
        }

        [TestMethod]
        public void LaEsperaDeReinicio_AdquiereSiElViejoLiberaDentroDelPlazo()
        {
            string nombre = NombreDePrueba();
            var viejoAdquirio = new ManualResetEventSlim(false);
            var liberar      = new ManualResetEventSlim(false);
            Exception errorViejo = null;

            var viejo = new Thread(() =>
            {
                try
                {
                    using (var instancia = new SingleInstance(nombre))
                    {
                        bool ok;
                        instancia.TryAcquire(TimeSpan.Zero, out ok);
                        viejoAdquirio.Set();
                        liberar.Wait(TimeSpan.FromSeconds(5));
                        instancia.Release();
                    }
                }
                catch (Exception ex)
                {
                    errorViejo = ex;
                    viejoAdquirio.Set();
                }
            });
            viejo.IsBackground = true;
            viejo.Start();

            Assert.IsTrue(viejoAdquirio.Wait(TimeSpan.FromSeconds(5)), "el viejo no arrancó");
            Assert.IsNull(errorViejo);

            // El proceso nuevo (`--restart`) espera; el viejo hace `Environment.Exit(0)` a los 100 ms.
            var nuevo = new SingleInstance(nombre);
            var disparador = new Thread(() => { Thread.Sleep(100); liberar.Set(); });
            disparador.IsBackground = true;
            disparador.Start();

            bool adquirido;
            bool okNuevo = nuevo.TryAcquire(TimeSpan.FromMilliseconds(3000), out adquirido);

            disparador.Join(TimeSpan.FromSeconds(2));
            viejo.Join(TimeSpan.FromSeconds(2));

            Assert.IsTrue(okNuevo, "con 3 s de margen y el viejo saliendo, el reinicio debe adquirir");
            Assert.IsTrue(adquirido);
            nuevo.Release();
        }

        [TestMethod]
        public void AlAgotarseElPlazo_NoAdquierePeroElReinicioArrancaIgual()
        {
            string nombre = NombreDePrueba();
            var viejoAdquirio = new ManualResetEventSlim(false);
            var liberar      = new ManualResetEventSlim(false);

            // El mutex es del HILO que lo adquiere: el primero tiene que vivir en otro hilo, o el
            // mismo hilo podría reentrar y el test daría «adquirido» sin probar nada.
            var viejo = new Thread(() =>
            {
                using (var instancia = new SingleInstance(nombre))
                {
                    bool ok;
                    instancia.TryAcquire(TimeSpan.Zero, out ok);
                    viejoAdquirio.Set();
                    liberar.Wait(TimeSpan.FromSeconds(5));
                    instancia.Release();
                }
            });
            viejo.IsBackground = true;
            viejo.Start();
            Assert.IsTrue(viejoAdquirio.Wait(TimeSpan.FromSeconds(5)), "el viejo no arrancó");

            using (var segundo = new SingleInstance(nombre))
            {
                bool adquirido;
                var reloj = Stopwatch.StartNew();
                bool ok = segundo.TryAcquire(TimeSpan.FromMilliseconds(80), out adquirido);
                reloj.Stop();

                Assert.IsFalse(ok, "el plazo se agotó: no se adquiere");
                Assert.IsFalse(adquirido);
                Assert.IsTrue(reloj.Elapsed < TimeSpan.FromSeconds(2),
                    "el plazo del test es de milisegundos, no debe esperar los 15 s reales");

                // *Fail-open*: el reinicio de Ajustes arranca aunque no haya mutex. Perder los
                // ajustes recién guardados es peor que quedarse sin el guard de instancia única.
                Assert.IsTrue(SingleInstancePolicy.ShouldStartAnyway(adquirido, restart: true));
                Assert.IsFalse(SingleInstancePolicy.ShouldActivateExisting(adquirido, restart: true));
                Assert.IsTrue(SingleInstancePolicy.ShouldActivateExisting(adquirido, restart: false),
                    "el doble clic normal activa la instancia existente y se va");

                // Los dos plazos de producción, sin esperarlos: 1,5 s y 15 s.
                Assert.AreEqual(1500, (int)SingleInstancePolicy.WaitFor(restart: false).TotalMilliseconds);
                Assert.AreEqual(15, (int)SingleInstancePolicy.WaitFor(restart: true).TotalSeconds);
            }

            liberar.Set();
            Assert.IsTrue(viejo.Join(TimeSpan.FromSeconds(2)), "el viejo no soltó el mutex");
        }

        [TestMethod]
        public void UnDuenioQueMurioSinLiberar_SeTrataComoAdquirido()
        {
            string nombre = NombreDePrueba();
            var adquirio = new ManualResetEventSlim(false);

            // El hilo adquiere y termina **sin** Release: Windows marca el mutex como abandonado.
            var muerto = new Thread(() =>
            {
                var instancia = new SingleInstance(nombre);
                bool ok;
                instancia.TryAcquire(TimeSpan.Zero, out ok);
                adquirio.Set();
            });
            muerto.IsBackground = true;
            muerto.Start();

            Assert.IsTrue(adquirio.Wait(TimeSpan.FromSeconds(5)));
            Assert.IsTrue(muerto.Join(TimeSpan.FromSeconds(5)));

            using (var siguiente = new SingleInstance(nombre))
            {
                bool adquirido;
                Assert.IsTrue(siguiente.TryAcquire(TimeSpan.FromMilliseconds(500), out adquirido),
                    "un cuelgue del proceso anterior no puede bloquear el arranque siguiente");
                Assert.IsTrue(adquirido);
                siguiente.Release();
            }
        }
    }
}
