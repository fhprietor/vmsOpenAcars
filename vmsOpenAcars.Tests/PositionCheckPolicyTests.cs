using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using vmsOpenAcars.Helpers;

namespace vmsOpenAcars.Tests
{
    /// <summary>
    /// Contra qué aeropuerto se valida la posición del simulador. El caso real es el PIREP
    /// `nROPdk4GxYY5AOy1` (AT76, **SKBO→SKPE**): `03:04:58 PIREP filed` → `03:05:00 ⚠️ YOU
    /// SHOULD BE AT SKBO (95.4 NM)` → `03:05:03 VALID POSITION SKPE (0.2 NM)` → `03:05:03 Home
    /// base updated: SKPE`. La comprobación miraba la **base** del piloto (SKBO) con el avión ya
    /// aparcado en el **destino** (SKPE) y el vuelo ya fileado.
    /// </summary>
    [TestClass]
    public class PositionCheckPolicyTests
    {
        // Coordenadas reales de los dos campos del vuelo.
        private const double SkboLat = 4.70159, SkboLon = -74.14695;
        private const double SkpeLat = 4.81267, SkpeLon = -75.73952;

        // Caso SVTM (piloto id 17, X-Plane 12, 15/12/2026): la posición real del avión y las dos
        // referencias que devolvieron los servicios. NavData coincide con OurAirports y Wikipedia;
        // la longitud de phpVMS (-61.43333) está desfasada 0.0956° respecto a la de NavData.
        private const double SvTmAircraftLat = 7.252886295, SvTmAircraftLon = -61.523136139;
        private const double SvTmNavLat      = 7.248888969421387, SvTmNavLon = -61.52888870239258;
        private const double SvTmPhpVmsLat   = 7.25, SvTmPhpVmsLon = -61.43333;

        [TestMethod]
        public void DespuesDeFilear_NoHayNadaQueComprobar()
        {
            // 03:04:58 fileado, 03:05:00 el aviso falso. Con el vuelo cerrado la política no
            // devuelve referencia: ni base ni llegada, ninguna.
            var reference = PositionCheckPolicy.Resolve(
                flightClosed: true,
                arrivalAirport: "SKPE", arrivalLat: SkpeLat, arrivalLon: SkpeLon,
                baseAirport:    "SKBO", baseLat:    SkboLat, baseLon:    SkboLon);

            Assert.IsNull(reference, "fileado el vuelo, no se avisa de nada");
        }

        [TestMethod]
        public void YaAterrizado_LaReferenciaEsLaLlegada_YNoLaBase()
        {
            // El avión está en SKPE (0,2 NM de su punto de toque) y la base sigue siendo SKBO a
            // 95,4 NM. La comparación tiene que ser con SKPE, o vuelve el aviso falso.
            var reference = PositionCheckPolicy.Resolve(
                flightClosed: false,
                arrivalAirport: "SKPE", arrivalLat: SkpeLat, arrivalLon: SkpeLon,
                baseAirport:    "SKBO", baseLat:    SkboLat, baseLon:    SkboLon);

            Assert.IsNotNull(reference);
            Assert.AreEqual("SKPE", reference.Airport, "la llegada manda sobre la base");

            double desdeLlegada = UnitConverter.CalculateDistanceNm(
                SkpeLat, SkpeLon, reference.Lat, reference.Lon);
            double desdeBase = UnitConverter.CalculateDistanceNm(
                SkpeLat, SkpeLon, SkboLat, SkboLon);

            Assert.IsTrue(desdeLlegada <= Constants.MaxValidationDistanceNM,
                $"con la llegada la posición es válida ({desdeLlegada:F1} NM)");
            Assert.IsTrue(desdeBase > Constants.MaxValidationDistanceNM,
                $"con la base seguiría avisando ({desdeBase:F1} NM; el log midió 95,4)");
        }

        [TestMethod]
        public void AntesDeAterrizar_LaReferenciaSigueSiendoLaBase()
        {
            // Sin ancla de llegada (todavía no ha tocado), la base es el campo asignado y lo que
            // habilita el START: la comprobación previa no cambia.
            var reference = PositionCheckPolicy.Resolve(
                flightClosed: false,
                arrivalAirport: null, arrivalLat: null, arrivalLon: null,
                baseAirport:    "SKBO", baseLat: SkboLat, baseLon: SkboLon);

            Assert.IsNotNull(reference);
            Assert.AreEqual("SKBO", reference.Airport);
        }

        [TestMethod]
        public void SinCoordenadas_NoSeInventaUnAviso()
        {
            // Degradar sin datos: si no hay ni ancla de llegada ni coordenadas de la base, no hay
            // contra qué comparar y no se avisa.
            Assert.IsNull(PositionCheckPolicy.Resolve(
                flightClosed: false,
                arrivalAirport: "SKPE", arrivalLat: null, arrivalLon: null,
                baseAirport:    "SKBO", baseLat: null, baseLon: null));
        }

        // ── De dónde salen las coordenadas de la base (SVTM, piloto id 17) ──────────────

        [TestMethod]
        public void NavDataMandaSobrePhpVms_ElCasoSvTm()
        {
            // Decide qué fuente da las coordenadas de la base: con las dos disponibles gana NavData
            // (0.42 NM) y NO se usa phpVMS (5.35 NM). Es la errata de longitud de phpVMS
            // (-61.43333 frente a -61.528889) la que obligaba a elegir fuente.
            var chosen = PositionCheckPolicy.PreferBaseCoordinates(
                SvTmNavLat, SvTmNavLon, SvTmPhpVmsLat, SvTmPhpVmsLon);

            Assert.IsNotNull(chosen);
            Assert.AreEqual(SvTmNavLat, chosen.Value.Lat, "la latitud tiene que ser la de NavData");
            Assert.AreEqual(SvTmNavLon, chosen.Value.Lon, "la longitud tiene que ser la de NavData");
            Assert.AreNotEqual(SvTmPhpVmsLon, chosen.Value.Lon, "no se cuela la longitud errónea de phpVMS");
        }

        [TestMethod]
        public void ConLasCoordenadasElegidas_LaPosicionEsValida_YConLasDePhpVmsSeAvisa()
        {
            // Decide si el piloto ve el aviso: con la base elegida (NavData) la posición está a
            // 0.42 NM ≤ 2.7 y es válida; con la de phpVMS estaría a 5.35 NM > 2.7, que es el
            // `YOU SHOULD BE AT SVTM (5.4 NM)` que reportó el piloto con el avión en el campo.
            var chosen = PositionCheckPolicy.PreferBaseCoordinates(
                SvTmNavLat, SvTmNavLon, SvTmPhpVmsLat, SvTmPhpVmsLon);
            Assert.IsNotNull(chosen);

            var reference = PositionCheckPolicy.Resolve(
                flightClosed: false,
                arrivalAirport: null, arrivalLat: null, arrivalLon: null,
                baseAirport: "SVTM", baseLat: chosen.Value.Lat, baseLon: chosen.Value.Lon);
            Assert.IsNotNull(reference);

            double conNavData = UnitConverter.CalculateDistanceNm(
                SvTmAircraftLat, SvTmAircraftLon, reference.Lat, reference.Lon);
            double conPhpVms = UnitConverter.CalculateDistanceNm(
                SvTmAircraftLat, SvTmAircraftLon, SvTmPhpVmsLat, SvTmPhpVmsLon);

            Assert.IsTrue(conNavData <= Constants.MaxValidationDistanceNM,
                $"con NavData la posición es válida ({conNavData:F2} NM, el caso midió 0.42)");
            Assert.IsTrue(Math.Abs(conNavData - 0.42) < 0.02,
                $"la distancia con NavData tiene que ser ~0.42 NM (midió {conNavData:F2})");
            Assert.IsTrue(conPhpVms > Constants.MaxValidationDistanceNM,
                $"con phpVMS seguiría avisando ({conPhpVms:F2} NM; el log midió 5.4)");
            Assert.IsTrue(Math.Abs(conPhpVms - 5.35) < 0.05,
                $"la distancia con phpVMS tiene que ser ~5.35 NM (midió {conPhpVms:F2})");
        }

        [TestMethod]
        public void NavDataAusente_UsaPhpVmsComoRespaldo()
        {
            // Decide el respaldo: sin ficha de NavData (null) se usan las de phpVMS, que es el
            // comportamiento anterior a este cambio.
            var chosen = PositionCheckPolicy.PreferBaseCoordinates(
                null, null, SvTmPhpVmsLat, SvTmPhpVmsLon);

            Assert.IsNotNull(chosen);
            Assert.AreEqual(SvTmPhpVmsLat, chosen.Value.Lat);
            Assert.AreEqual(SvTmPhpVmsLon, chosen.Value.Lon);
        }

        [TestMethod]
        public void NavDataEnCeroCero_UsaPhpVmsComoRespaldo()
        {
            // (0, 0) es el default de un JSON que no vino, no un aeropuerto. Decide que una ficha
            // de NavData así no es usable y phpVMS respalda.
            var chosen = PositionCheckPolicy.PreferBaseCoordinates(
                0, 0, SvTmPhpVmsLat, SvTmPhpVmsLon);

            Assert.IsNotNull(chosen);
            Assert.AreEqual(SvTmPhpVmsLat, chosen.Value.Lat);
            Assert.AreEqual(SvTmPhpVmsLon, chosen.Value.Lon);
        }

        [TestMethod]
        public void NavDataFueraDeRango_UsaPhpVmsComoRespaldo()
        {
            // Latitud > 90 o longitud > 180 no son coordenadas de la Tierra: NavData no es usable y
            // respalda phpVMS. Decide que el rango se comprueba antes de preferir NavData.
            var latFuera = PositionCheckPolicy.PreferBaseCoordinates(
                91, 0, SvTmPhpVmsLat, SvTmPhpVmsLon);
            var lonFuera = PositionCheckPolicy.PreferBaseCoordinates(
                7.25, 181, SvTmPhpVmsLat, SvTmPhpVmsLon);

            Assert.IsNotNull(latFuera);
            Assert.AreEqual(SvTmPhpVmsLat, latFuera.Value.Lat);
            Assert.AreEqual(SvTmPhpVmsLon, latFuera.Value.Lon);
            Assert.IsNotNull(lonFuera);
            Assert.AreEqual(SvTmPhpVmsLat, lonFuera.Value.Lat);
            Assert.AreEqual(SvTmPhpVmsLon, lonFuera.Value.Lon);
        }

        [TestMethod]
        public void SinCoordenadasDeNingunaFuente_DevuelveNull()
        {
            // Degradar sin datos: sin NavData ni phpVMS usables no hay base y no se inventa nada;
            // la validación se queda como estaba (sin referencia creíble).
            Assert.IsNull(PositionCheckPolicy.PreferBaseCoordinates(
                null, null, null, null));
            Assert.IsNull(PositionCheckPolicy.PreferBaseCoordinates(
                0, 0, 95, -200));
        }
    }
}
