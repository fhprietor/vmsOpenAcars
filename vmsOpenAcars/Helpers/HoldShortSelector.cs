using System;
using System.Collections.Generic;
using System.Linq;
using vmsOpenAcars.Models.NavData;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// Qué punto de espera está delante del avión y cómo se llama. Puro y con su test, para poder
    /// juzgarlo con los puntos reales de un aeropuerto.
    ///
    /// Existe por dos defectos que se ven en los datos de SKBO:
    ///
    /// · **El filtro por pista tiene que usar `runway_names`, no `runway_name`** (NavData, 29/09/2026).
    ///   Un punto de espera a mitad de pista no es «de 14L» ni «de 32R»: es de la pista **14L/32R**, y
    ///   eso es lo que trae la pareja. Filtrando por la etiqueta del extremo se descartarían los
    ///   puntos de la propia pista que se va a entrar.
    ///
    /// · **Hasta el 29/09/2026 la lista de puntos se deducía por geometría y sobre-generaba.** Para la
    ///   14L publicaba 14, y solo 2 caían a menos de 120 m del eje: los otros 12 eran nodos de las
    ///   paralelas `A`/`A1`/`A2`/`L`, a 139–254 m del eje. Como el avión rueda *sobre* esas calles, la
    ///   distancia avión→punto es de metros y va **hacia** ellos, así que ni el radio ni el filtro de
    ///   rumbo los descartaban: rodando hacia la 14R se avisaba «espera antes de pista **14L**». Ahora
    ///   la respuesta sale de los **tipos de nodo del escenario** (`HSND`/`IHSND`) y la 14L tiene 6
    ///   puntos, pero el filtro por pista sigue siendo la red de seguridad.
    ///
    /// Y el nombre: en un cruce de cuatro calles (`A1`, `A2`, `A3` y `E` en el nodo que el piloto
    /// llama «A3») los cuatro nombres son ciertos: NavData sugiere uno (`A1` hoy) y el piloto dice
    /// `A3`. El aviso útil es **la calle por la que llega el avión**, y solo si esa calle está entre
    /// las del nodo —si no, el nombre vendría de un vecino que no toca el punto de espera—.
    ///
    /// · **Y el punto tiene que estar en la calle del avión.** El 20/12/2026, rodando por `N` hacia
    ///   el cruce con `A` en SKBO (PIREP `MYbdxdJ5NGnWNbOQ`, VHR4908), el nodo `D` de la 14L
    ///   (4.704394,-74.143143) entró en el cono de morro a 147 m y anunció «aproximando pista
    ///   14L» con el umbral a **1,4 km**; el avión no iba a `D`, iba a girar a `A`. `Select` lo
    ///   resuelve pidiendo a la calle activa que llegue al nodo (ver `TouchesTaxiway`).
    /// </summary>
    internal static class HoldShortSelector
    {
        /// <summary>Distancia máxima para considerar que el punto de espera está delante.</summary>
        internal const double RadiusM = 200.0;

        /// <summary>
        /// **Cuánto puede desviarse el punto de espera del morro para contar como «voy hacia él».**
        ///
        /// Hasta v0.9.73 el filtro aceptaba hasta **90°**, que en la práctica es «no está detrás»: un
        /// punto de través entraba. Y `FindHoldingPoint` remataba el problema devolviendo
        /// `HeadingToward = true` **siempre**, así que el aviso que consume `RaasAdvisor` no tenía
        /// ninguna condición de rumbo real. El resultado está en el PIREP real
        /// **`ez9OqzRnYxbnGLR8`**: `APPROACHING RWY 14L` **tres veces** (01:47:45, 01:51:37,
        /// 01:54:02) y `HOLD SHORT RWY 14L` **dos** (01:48:04 y 01:54:18) rodando por la calle
        /// **A→P**, con la **A2 corriendo paralela a la 14L** en SKBO: los avisos salían al rozar
        /// nodos de espera de la pista que quedaban de través.
        ///
        /// **45°** es el cono de morro: para llegar al punto hay que torcer menos de 45°, así que el
        /// avión va hacia él y no en paralelo. Es más ancho que un hold-short real —donde el punto
        /// está casi de frente, <20°— porque absorbe la curva de entrada desde una calle que dobla.
        /// </summary>
        internal const double TowardToleranceDeg = 45.0;

        /// <summary>
        /// **El rumbo al punto de espera, comparado con el del avión**: `true` si está dentro del
        /// cono de morro (<see cref="TowardToleranceDeg"/>). Un rumbo desconocido (`NaN`) **no
        /// bloquea** —degrada sin datos y deciden las otras reglas—, que es la regla de la casa para
        /// los filtros de plausibilidad.
        /// </summary>
        internal static bool IsToward(double lat, double lon, double heading, NavHoldShort hs)
        {
            if (hs == null) return false;
            if (double.IsNaN(heading)) return true;

            double bearing = GeoMath.BearingDeg(lat, lon, hs.Lat, hs.Lon);
            return GeoMath.BearingDiffDeg(bearing, heading) <= TowardToleranceDeg;
        }

        /// <summary>El punto de espera más cercano que el avión tiene por delante, o <c>null</c>.
        /// <paramref name="runway"/> puede ser <c>null</c> o vacío: entonces no se filtra por pista
        /// (comportamiento anterior), que es lo que queremos cuando aún no sabemos a cuál vamos.
        ///
        /// <paramref name="activeTaxiway"/> + <paramref name="taxiways"/> (opcionales) filtran por
        /// **la calle por la que va el avión**: el punto de espera tiene que estar *sobre* esa
        /// calle o a ≤ 45 m de su eje. Sin ese
        /// filtro, el nodo `D` de la 14L de SKBO (4.704394,-74.143143, 204 m del eje de la 14L/32R)
        /// entra en el cono de morro del avión que va por `N` a cruzar `A` y a 147 m anuncia
        /// «aproximando pista 14L» con **1,4 km** por delante hasta el umbral: es el PIREP
        /// `MYbdxdJ5NGnWNbOQ` (VHR4908, 20/12/2026). Y no se puede exigir que el nombre de la
        /// calle esté en `taxiways` del nodo: el `K1` de la 14R lista `K1` y el avión llega por
        /// `V`, que toca el nodo (4.710662,-74.168892). Si falta la calle activa o las calles, no
        /// se filtra: degradar sin datos.</summary>
        internal static NavHoldShort Select(
            IEnumerable<NavHoldShort> holdShorts,
            double lat, double lon, double heading,
            string runway,
            double radiusM = RadiusM,
            string activeTaxiway = null,
            IEnumerable<NavTaxiway> taxiways = null)
        {
            if (holdShorts == null) return null;

            bool filterRunway = !string.IsNullOrWhiteSpace(runway);
            bool filterTouch  = !string.IsNullOrWhiteSpace(activeTaxiway) && taxiways != null;
            NavHoldShort best = null;
            double bestDist = double.MaxValue;

            foreach (var hs in holdShorts)
            {
                if (hs == null) continue;
                if (filterRunway && !ServesRunway(hs, runway)) continue;
                if (filterTouch && !TouchesTaxiway(hs, taxiways, activeTaxiway)) continue;

                double d = GeoMath.DistanceNm(lat, lon, hs.Lat, hs.Lon) * 1852.0;
                if (d >= radiusM) continue;
                if (d >= bestDist) continue;

                // El `heading` de un hold-short es el EJE DE LA PISTA, no la dirección con la que se
                // llega, así que no sirve para descartar. Lo que discrimina es ir HACIA el punto: si
                // queda de través (rodando en paralelo), no se avisa. La tolerancia es el **cono de
                // morro** de <see cref="TowardToleranceDeg"/>, no un «no está detrás».
                if (!IsToward(lat, lon, heading, hs)) continue;

                best = hs;
                bestDist = d;
            }

            return best;
        }

        /// <summary>
        /// ¿La calle <paramref name="activeTaxiway"/> llega al punto de espera? Se mide la
        /// distancia del punto a los tramos de esa calle: cero si el nodo está en su extremo (el
        /// caso normal) y pequeña si el eje pasa a su lado. Es la relación física, no el nombre que
        /// NavData ponga en `taxiways`.
        /// </summary>
        private static bool TouchesTaxiway(NavHoldShort hs, IEnumerable<NavTaxiway> taxiways,
                                           string activeTaxiway)
        {
            foreach (var t in taxiways)
            {
                if (t == null || string.IsNullOrWhiteSpace(t.Name)) continue;
                if (!string.Equals(t.Name, activeTaxiway, StringComparison.OrdinalIgnoreCase))
                    continue;
                double d = GeoMath.DistanceToSegmentNm(hs.Lat, hs.Lon,
                                                       t.StartLat, t.StartLon, t.EndLat, t.EndLon)
                           * GeoMath.MetersPerNm;
                if (d <= TaxiGraph.SnapM) return true;
            }
            return false;
        }

        /// <summary>¿Este punto de espera pertenece a la pista a la que vamos? Se pregunta a
        /// `runway_names` (la pareja física) y, si no viene, a `runway_name`.</summary>
        internal static bool ServesRunway(NavHoldShort hs, string runway)
        {
            if (hs == null || string.IsNullOrWhiteSpace(runway)) return false;

            var names = hs.RunwayNames?.Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
            if (names != null && names.Count > 0)
                return names.Any(n => string.Equals(n, runway, StringComparison.OrdinalIgnoreCase));

            return string.Equals(hs.RunwayName, runway, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// El punto de espera que sirve de **acceso** a esa pista: de los que la sirven, el más
        /// cercano a su umbral. Es el destino correcto del grafo, y **no** el umbral de `/runways/`:
        /// ese umbral es de **Navigraph** mientras que los puntos de espera y las calles son del
        /// **escenario de MSFS**. Medido en SKBO 14L: el umbral de Navigraph está a **75 m** del punto
        /// de espera y **los nodos MSFS más cercanos a él son de la calle `E`** — esa era la `E`
        /// fantasma del final de la ruta, que no es una calle que ATC diga. Enrutar al punto de espera
        /// termina la ruta donde el piloto realmente se detiene.
        /// Devuelve null si la pista no tiene ningún punto publicado: entonces el que llama decide.
        /// </summary>
        internal static NavHoldShort AccessPointFor(IEnumerable<NavHoldShort> holdShorts,
                                                    string runway,
                                                    double thresholdLat, double thresholdLon)
        {
            if (holdShorts == null) return null;

            NavHoldShort best  = null;
            double       bestM = double.MaxValue;
            foreach (var hs in holdShorts)
            {
                if (hs == null || !ServesRunway(hs, runway)) continue;
                double d = GeoMath.DistanceNm(thresholdLat, thresholdLon, hs.Lat, hs.Lon)
                           * GeoMath.MetersPerNm;
                if (d < bestM) { bestM = d; best = hs; }
            }
            return best;
        }

        /// <summary>Cómo se llama el punto de espera en el aviso: la calle por la que llega el avión
        /// si esa calle toca el nodo; si no, la sugerencia de NavData (que al menos se elige por ser
        /// un acceso); si no, la que traíamos.</summary>
        internal static string ForCallout(string currentTaxiway, NavHoldShort hs)
        {
            if (hs == null) return currentTaxiway;

            var names = hs.Taxiways?.Where(n => !string.IsNullOrWhiteSpace(n)).ToList() ?? new List<string>();
            if (names.Count > 0)
            {
                if (!string.IsNullOrWhiteSpace(currentTaxiway)
                    && names.Any(n => string.Equals(n, currentTaxiway, StringComparison.OrdinalIgnoreCase)))
                    return currentTaxiway;   // la calle del avión está en el nodo: es el nombre correcto
                if (!string.IsNullOrWhiteSpace(hs.Taxiway)
                    && names.Any(n => string.Equals(n, hs.Taxiway, StringComparison.OrdinalIgnoreCase)))
                    return hs.Taxiway;       // fuera de la calle del avión: la que NavData marca como acceso
                return names[0];             // último recurso: un nombre del nodo, nunca uno de un vecino
            }

            return !string.IsNullOrWhiteSpace(hs.Taxiway) ? hs.Taxiway : currentTaxiway;
        }
    }
}
