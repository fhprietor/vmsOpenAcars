using System.Drawing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **La ventana no puede quedar debajo de la barra de tareas.**
    ///
    /// Caso real (05/12/2026): pilotos con pantalla de **768 px de alto**. Descontando la barra de
    /// tareas (~40 px), el área de trabajo son **728 px**, y la ventana pedía 768: la fila de estado
    /// (26 px) quedaba tapada y el piloto solo veía hasta el borde inferior de los botones.
    ///
    /// `WindowFit.Fit` recorta el tamaño al área de trabajo y empuja la posición para que el borde
    /// inferior quede por encima de la barra.
    /// </summary>
    [TestClass]
    public class WindowFitTests
    {
        private static readonly Size Minimum = new Size(1024, 600);

        [TestMethod]
        public void PantallaDe768_ElAltoBajaA728_YLaFilaDeEstadoQuedaDentro()
        {
            // Pantalla de 1366x768 con 40 px de barra de tareas: área de trabajo 1366x728.
            var working = new Rectangle(0, 0, 1366, 728);
            Rectangle fitted = WindowFit.Fit(new Rectangle(0, 0, 1024, 768), working, Minimum);

            Assert.AreEqual(1024, fitted.Width);
            Assert.AreEqual(728, fitted.Height, "el alto no puede pasar del área de trabajo");
            Assert.AreEqual(728, fitted.Bottom, "el borde inferior toca justo el borde del área de trabajo");
            Assert.IsTrue(fitted.Bottom <= working.Bottom);
        }

        [TestMethod]
        public void VentanaGuardadaEnUnMonitorGrande_SeRecortaAlAbrirEnUnoPequeno()
        {
            // Guardó 1600x900 en el monitor de 1080 y ahora abre en el de 768.
            var working = new Rectangle(0, 0, 1366, 728);
            Rectangle fitted = WindowFit.Fit(new Rectangle(100, 100, 1600, 900), working, Minimum);

            Assert.AreEqual(1366, fitted.Width);
            Assert.AreEqual(728, fitted.Height);
            Assert.IsTrue(fitted.Left >= 0 && fitted.Top >= 0);
            Assert.IsTrue(fitted.Bottom <= working.Bottom);
        }

        [TestMethod]
        public void VentanaPorDebajoDelBorde_SeSube()
        {
            var working = new Rectangle(0, 0, 1366, 728);
            Rectangle fitted = WindowFit.Fit(new Rectangle(0, 600, 1024, 600), working, Minimum);

            Assert.AreEqual(128, fitted.Top, "600 + 600 se pasa: la ventana sube a 728 - 600");
            Assert.AreEqual(728, fitted.Bottom);
        }

        [TestMethod]
        public void VentanaQueYaCabe_NoSeMueve()
        {
            var working = new Rectangle(0, 0, 1920, 1040);
            var desired = new Rectangle(200, 100, 1024, 768);
            Rectangle fitted = WindowFit.Fit(desired, working, Minimum);
            Assert.AreEqual(desired, fitted);
        }

        [TestMethod]
        public void NoBajaDelMinimo_SiElEscritorioLoPermite()
        {
            var working = new Rectangle(0, 0, 1920, 1040);
            Rectangle fitted = WindowFit.Fit(new Rectangle(0, 0, 400, 300), working, Minimum);
            Assert.AreEqual(1024, fitted.Width);
            Assert.AreEqual(600, fitted.Height);
        }

        [TestMethod]
        public void SiElEscritorioEsMasPequenoQueElMinimo_MandaElEscritorio()
        {
            // Un mínimo que no cabe deja la fila de estado fuera otra vez.
            var working = new Rectangle(0, 0, 800, 560);
            Rectangle fitted = WindowFit.Fit(new Rectangle(0, 0, 1024, 768), working, Minimum);
            Assert.AreEqual(800, fitted.Width);
            Assert.AreEqual(560, fitted.Height);
            Assert.IsTrue(fitted.Bottom <= working.Bottom);
        }

        [TestMethod]
        public void MonitorALaIzquierda_CoordenadasNegativasSeRespetan()
        {
            var leftMonitor = new Rectangle(-1920, 0, 1920, 1040);
            Rectangle fitted = WindowFit.Fit(new Rectangle(-1800, 100, 1024, 768), leftMonitor, Minimum);
            Assert.AreEqual(-1800, fitted.Left);
            Assert.AreEqual(100, fitted.Top);
            Assert.AreEqual(1024, fitted.Width);
        }
    }
}