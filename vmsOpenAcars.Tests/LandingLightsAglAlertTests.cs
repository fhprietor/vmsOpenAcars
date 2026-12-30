using System.Drawing;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Controls;
using vmsOpenAcars.Helpers;
using vmsOpenAcars.UI;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// **El resaltado del AGL del panel Flight Information cuando faltan las landing lights.**
    /// Las cifras son las del OSD y del scoring, no otras: recordatorio en descenso a ≤ 10.500 ft AGL
    /// sin luces (ámbar), penalización por debajo de 9.500 ft sin luces (rojo), vuelta al verde normal
    /// al encenderlas, y en crucero por encima de 10.000 ft con las luces todavía puestas (ámbar hasta
    /// apagarlas). En tierra o sin dato el AGL es 0 y no debe pintar nada.
    /// </summary>
    [TestClass]
    public class LandingLightsAglAlertTests
    {
        private static LandingLightsAglAlertLevel Eval(double agl, bool lights, bool ground = false,
            bool descent = false, bool cruise = false)
            => LandingLightsAglAlert.Evaluate(agl, lights, ground, descent, cruise);

        [TestMethod]
        public void EnDescenso_AmbarAlNotificarElOsd()
        {
            // El recordatorio del OSD salta a ≤ 10.500 ft en descenso.
            Assert.AreEqual(LandingLightsAglAlertLevel.Caution, Eval(10500.0, false, descent: true));
            Assert.AreEqual(LandingLightsAglAlertLevel.Caution, Eval(10000.0, false, descent: true));
            Assert.AreEqual(LandingLightsAglAlertLevel.Caution, Eval(9500.0, false, descent: true));
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(10501.0, false, descent: true));
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(20000.0, false, descent: true));
        }

        [TestMethod]
        public void PorDebajoDe9500SinLuces_EsRojoLaPenalizacion()
        {
            Assert.AreEqual(LandingLightsAglAlertLevel.Warning, Eval(9499.0, false, descent: true));
            Assert.AreEqual(LandingLightsAglAlertLevel.Warning, Eval(3000.0, false, descent: true));
            Assert.AreEqual(LandingLightsAglAlertLevel.Warning, Eval(500.0, false, descent: true));
        }

        [TestMethod]
        public void LaPenalizacionNoDependeDeLaFase()
        {
            // `CheckViolations` cobra las luces por debajo de 9.500 en cualquier fase.
            Assert.AreEqual(LandingLightsAglAlertLevel.Warning, Eval(9000.0, false));
            Assert.AreEqual(LandingLightsAglAlertLevel.Warning, Eval(9000.0, false, cruise: true));
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(10000.0, false) );
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(10000.0, false, cruise: true));
        }

        [TestMethod]
        public void AlEncenderLasLuces_VuelveAlNormal()
        {
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(10500.0, true, descent: true));
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(4000.0, true, descent: true));
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(900.0, true, descent: true));
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(15000.0, true));
        }

        [TestMethod]
        public void EnCruceroPorEncimaDe10000_AmbarMientrasLasApaga()
        {
            Assert.AreEqual(LandingLightsAglAlertLevel.Caution, Eval(35000.0, true, cruise: true));
            Assert.AreEqual(LandingLightsAglAlertLevel.Caution, Eval(10001.0, true, cruise: true));
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(10000.0, true, cruise: true));
            // Ya apagadas en crucero: normal.
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(35000.0, false, cruise: true));
            // Y en ascenso no se pide apagarlas.
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(35000.0, true));
        }

        [TestMethod]
        public void EnTierraY_SinDato_NoPintaNada()
        {
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(500.0, false, ground: true, descent: true));
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(0.0, false));
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(-5.0, false));
            Assert.AreEqual(LandingLightsAglAlertLevel.None, Eval(double.NaN, false));
        }

        // ── Pintado real del panel (la fila AGL del bloque FLIGHT) ──────────────

        /// <summary>
        /// El resaltado no es solo un enum: se vuelca el panel de verdad a un bitmap con
        /// `DrawToBitmap` (la misma ruta que pintaba el panel en la 1.1.5) y se mira el píxel de la
        /// fila AGL. Sin aviso es el fondo del panel; con aviso es el ámbar o el rojo de la paleta.
        /// </summary>
        [TestMethod]
        public void LaFilaAgl_SePintaDelColorDelNivel()
        {
            Color sinAviso = PixelFilaAgl(12000, landingLightOn: true, alert: LandingLightsAglAlertLevel.None);
            Color ambar = PixelFilaAgl(10000, landingLightOn: false, alert: LandingLightsAglAlertLevel.Caution);
            Color rojo = PixelFilaAgl(9000, landingLightOn: false, alert: LandingLightsAglAlertLevel.Warning);

            Assert.AreEqual(Color.FromArgb(24, 26, 29).ToArgb(), sinAviso.ToArgb(), "sin aviso, fondo del panel");
            Assert.AreEqual(McduPalette.LcdAmber.ToArgb(), ambar.ToArgb(), "ámbar: recordatorio en descenso");
            Assert.AreEqual(McduPalette.LcdRed.ToArgb(), rojo.ToArgb(), "rojo: penalización");
        }

        private static Color PixelFilaAgl(double aglFt, bool landingLightOn, LandingLightsAglAlertLevel alert)
        {
            using (var panel = new FlightInfoPanel { Size = new Size(800, 220) })
            using (var bmp = new Bitmap(800, 220))
            {
                panel.Update(new FlightInfoSnapshot
                {
                    AglFt = aglFt,
                    AglAlert = alert,
                    Landing = landingLightOn,
                    OnGround = false,
                    Ias = 140, Gs = 140, Vs = -700, AltFt = 1500,
                    FuelInit = 8000, FuelNow = 5000, HasEngines = true
                });
                panel.DrawToBitmap(bmp, new Rectangle(0, 0, 800, 220));
                // La fila AGL (i = 2) arranca en tx = 432 px, ry + 2·rowH ≈ 54 px y el resaltado llega
                // hasta r.Right - 2 = 569; el punto (545, 60) cae dentro del relleno y a la derecha
                // de los textos («AGL» en x = 432 y el valor en x = 458, ambos < 510).
                return bmp.GetPixel(545, 60);
            }
        }
    }
}
