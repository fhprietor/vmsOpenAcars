using System;
using System.Collections.Generic;
using System.Linq;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// Grafo de calles de rodaje y ruta más razonable entre dos puntos.
    ///
    /// Los segmentos de NavData ya traen nombre y extremos, así que el aeropuerto es un grafo:
    /// los extremos que coinciden (o casi) son un nodo y cada segmento es una arista. Sobre eso,
    /// un Dijkstra da la secuencia de calles más corta para ir de donde está el avión al umbral
    /// de la pista elegida. Es lo que alimenta la ruta que el piloto ve en el popup y puede
    /// editar, y el «gira a la derecha en M en 120 m» de los avisos.
    ///
    /// Puro a propósito: no toca red ni WinForms, para poder probarlo con los segmentos reales
    /// de un aeropuerto (ver <c>RaasTests</c>, que usa 106 segmentos de SKBO).
    /// </summary>
    internal static class TaxiGraph
    {
        /// <summary>Un tramo de calle con nombre y extremos (espejo de `NavTaxiway`).</summary>
        internal sealed class Segment
        {
            public string Name { get; set; }
            public double Lat1   { get; set; }
            public double Lon1   { get; set; }
            public double Lat2   { get; set; }
            public double Lon2   { get; set; }

            /// <summary>
            /// Id de nodo de cada extremo (`start_node_id`/`end_node_id`, 52 bits). **Dos extremos
            /// con el mismo id son el mismo nodo**, sin mirar la distancia; ver `NodeOf`. Nulo en un
            /// dataset viejo o en un empalme curado que no los traiga, y entonces el grafo cae a la
            /// fusión por proximidad de siempre.
            /// </summary>
            public long? NodeA { get; set; }
            public long? NodeB { get; set; }

            /// <summary>
            /// Confianza del empalme (0–1) tal como la publica NavData; **1 = arista firme** (un
            /// segmento de calle, o un empalme sin dato de confianza). Es lo que permite el umbral por
            /// confianza y no por distancia: en CYUL el **único** empalme viene con **0,14** y un giro
            /// de 68°, y en SKBO el puente de componentes con **0,88** y 0,6°.
            /// </summary>
            public double Confidence { get; set; } = 1.0;
        }

        internal sealed class RouteSuggestion
        {
            public bool          Found;
            public double        DistanceM;
            public List<string>  Names = new List<string>();

            /// <summary>
            /// El destino pedido **no estaba en la parte alcanzable de la red** y se enrutó al nodo
            /// alcanzable más cercano a él —el borde de plataforma—, a <see cref="GoalMovedM"/> de
            /// distancia del punto pedido. Pasa donde el punto de entrada de la pista vive en **otro
            /// componente**: en KMIA los 16 nodos que NavData mide aparte son **muñones del eje de
            /// pista** modelados como caminos (lateral 1–4 m del eje, con el par más cercano a 2,8 m
            /// y giro de 179,6°), y el escenario no los une a la plataforma a propósito. Sin esto la
            /// ruta **no se encuentra** y el piloto se queda sin guía; con esto se le guía hasta donde
            /// la plataforma llega. Se dice, no se esconde: el llamante lo registra.
            /// </summary>
            public bool          GoalMoved;
            public double        GoalMovedM;

            /// <summary>
            /// La ruta **necesitó** un empalme por debajo de <see cref="ConfidenceFloor"/>: el primer
            /// intento (sin ellos) no llegaba y se repitió con todos. Si es <c>false</c>, la ruta salió
            /// de aristas firmes y los empalmes dudosos no la han tocado.
            /// </summary>
            public bool          UsedLowConfidence;

            /// <summary>Ruta tal como se escribe y se edita: nombres separados por espacios.</summary>
            public string Text => string.Join(" ", Names);

            /// <summary>
            /// **Vértices del camino encontrado**, en orden de marcha y **sin repetir el punto de
            /// unión**: cada nodo por el que pasa la ruta aparece una sola vez. Es la geometría que
            /// NavData necesita para su `planned` —la línea base de la regla «no empeora»— y que
            /// hasta ahora se perdía: la sugerencia solo exponía <see cref="Text"/> y
            /// <see cref="DistanceM"/>, así que en cuanto se pintaba el popup ya no había forma de
            /// reconstruir por dónde iba la propuesta. Vacía si no hay ruta.
            /// </summary>
            public List<(double Lat, double Lon)> Polyline = new List<(double Lat, double Lon)>();
        }

        // Los extremos que distan menos que esto se consideran el mismo nodo. 45 m es del orden
        // del ancho de una calle de rodaje: más ajustado y un aeropuerto real queda desconectado
        // (los datasets no comparten exactamente el punto de unión), más holgado y se fusionan
        // calles paralelas distintas.
        internal const double SnapM = 45.0;

        /// <summary>
        /// Confianza mínima para que un empalme entre en el **primer** intento. Por debajo no se tira:
        /// se prueba otra vez con él si sin él no hay ruta. **CYUL lo justifica**: su **único** empalme
        /// tiene confianza **0,14** y giro de 68° —descartarlo a secas dejaría el aeropuerto partido—,
        /// mientras que el puente de SKBO viene con **0,88** y 0,6° y no hay razón para dudar de él.
        /// </summary>
        internal const double ConfidenceFloor = 0.5;

        /// <summary>
        /// Secuencia de calles más corta de (<paramref name="fromLat"/>,<paramref name="fromLon"/>)
        /// al punto de destino. Devuelve <c>Found = false</c> si no hay segmentos, si no hay ruta
        /// o si el destino no está a una distancia razonable de la red.
        /// </summary>
        internal static RouteSuggestion Suggest(
            IEnumerable<Segment> segments,
            double fromLat, double fromLon, double toLat, double toLon,
            bool useNodeIds = false,
            bool includeLowConfidence = false)
        {
            // ── El umbral de confianza, en DOS niveles ────────────────────────────────────────────
            // Primero se intenta **sin** los empalmes dudosos: si la ruta sale con aristas firmes, un
            // empalme flojo no la ha ensuciado. Y **solo si con eso no hay ruta** se repite con todos:
            // así el umbral **nunca puede perder una ruta**, que es lo que pasaría al descartarlos sin
            // más. `UsedLowConfidence` deja dicho cuál de los dos niveles la encontró.
            if (!includeLowConfidence && segments != null)
            {
                var strong  = new List<Segment>();
                bool anyWeak = false;
                foreach (var s in segments)
                {
                    if (s == null) continue;
                    if (s.Confidence >= ConfidenceFloor) strong.Add(s);
                    else anyWeak = true;
                }

                if (anyWeak)
                {
                    var tier1 = Suggest(strong, fromLat, fromLon, toLat, toLon, useNodeIds, true);
                    if (tier1.Found) return tier1;

                    var tier2 = Suggest(segments, fromLat, fromLon, toLat, toLon, useNodeIds, true);
                    tier2.UsedLowConfidence = true;
                    return tier2;
                }
            }

            var result = new RouteSuggestion();
            if (segments == null) return result;

            var segs = segments.Where(s => s != null
                                        && !string.IsNullOrWhiteSpace(s.Name)).ToList();
            if (segs.Count == 0) return result;

            // ── Nodos: por `node_id` si se pide, con la proximidad como respaldo ───
            // El escenario publica el id de cada extremo desde el 29/09/2026, así que dos nodos a
            // menos de `SnapM` **y con id distinto** son distintos y no deberían fundirse: la fusión
            // por proximidad **inventaba** uniones que el escenario no tiene —medido en SKBO, **567
            // pares de nodos con id distinto a menos de 45 m**—.
            //
            // **Pero está DESACTIVADO por defecto, y a propósito**: medido sobre el caso real
            // `G74 → A3` de la 14L, con ids la ruta sale **`E F E X A B5 A A3`** y con proximidad
            // `F E X A B5 A A3` — es decir, **añade una calle** en vez de acortarla, y el prefijo `E`
            // no está explicado todavía (¿el nodo de arranque del puesto se resuelve en `E`, o la
            // identidad deja al descubierto una vuelta que la fusión escondía?). Sin entender eso,
            // activarlo sería cambiar una heurística por otra peor a ojos del piloto. El grafo lleva
            // los ids, los usa el test que mide ambas variantes, y el interruptor se decide con la
            // medición sobre las 39 trazas reales: `WithNodeIdsTheRouteIsMeasuredAgainstTheProximityOne`.
            var nodeLat  = new List<double>();
            var nodeLon  = new List<double>();
            var nodeById = new Dictionary<long, int>();

            int NewNode(double lat, double lon)
            {
                nodeLat.Add(lat);
                nodeLon.Add(lon);
                return nodeLat.Count - 1;
            }

            int NodeOf(double lat, double lon, long? id)
            {
                if (useNodeIds && id.HasValue && id.Value != 0L)
                {
                    int known;
                    if (nodeById.TryGetValue(id.Value, out known)) return known;
                    int fresh = NewNode(lat, lon);
                    nodeById[id.Value] = fresh;
                    return fresh;
                }

                for (int i = 0; i < nodeLat.Count; i++)
                {
                    if (GeoMath.DistanceNm(lat, lon, nodeLat[i], nodeLon[i]) * GeoMath.MetersPerNm
                        <= SnapM)
                        return i;
                }
                return NewNode(lat, lon);
            }

            var edgeA    = new int[segs.Count];
            var edgeB    = new int[segs.Count];
            var edgeCost = new double[segs.Count];
            for (int i = 0; i < segs.Count; i++)
            {
                edgeA[i]    = NodeOf(segs[i].Lat1, segs[i].Lon1, segs[i].NodeA);
                edgeB[i]    = NodeOf(segs[i].Lat2, segs[i].Lon2, segs[i].NodeB);
                edgeCost[i] = GeoMath.DistanceNm(segs[i].Lat1, segs[i].Lon1,
                                                 segs[i].Lat2, segs[i].Lon2) * GeoMath.MetersPerNm;
            }

            // ── Adyacencia ────────────────────────────────────────────────────────
            var adjacency = new List<int>[nodeLat.Count];
            for (int i = 0; i < adjacency.Length; i++) adjacency[i] = new List<int>();
            for (int i = 0; i < segs.Count; i++)
            {
                if (edgeA[i] == edgeB[i]) continue;      // segmento degenerado
                adjacency[edgeA[i]].Add(i);
                adjacency[edgeB[i]].Add(i);
            }

            int NearestNode(double lat, double lon)
            {
                int best = -1; double bestM = double.MaxValue;
                for (int i = 0; i < nodeLat.Count; i++)
                {
                    double d = GeoMath.DistanceNm(lat, lon, nodeLat[i], nodeLon[i])
                               * GeoMath.MetersPerNm;
                    if (d < bestM) { bestM = d; best = i; }
                }
                return best;
            }

            int start = NearestNode(fromLat, fromLon);
            int goal  = NearestNode(toLat, toLon);
            if (start < 0 || goal < 0 || start == goal) return result;
            if (GeoMath.DistanceNm(fromLat, fromLon, nodeLat[start], nodeLon[start])
                * GeoMath.MetersPerNm > 300.0) return result;   // el avión no está en la red

            // ── Dijkstra ─────────────────────────────────────────────────────────
            var dist     = new double[nodeLat.Count];
            var previous = new int[nodeLat.Count];      // arista por la que se llegó
            var visited  = new bool[nodeLat.Count];
            for (int i = 0; i < dist.Length; i++) { dist[i] = double.MaxValue; previous[i] = -1; }
            dist[start] = 0.0;

            for (int step = 0; step < nodeLat.Count; step++)
            {
                int u = -1; double best = double.MaxValue;
                for (int i = 0; i < dist.Length; i++)
                    if (!visited[i] && dist[i] < best) { best = dist[i]; u = i; }
                if (u < 0) break;
                visited[u] = true;
                if (u == goal) break;

                foreach (int e in adjacency[u])
                {
                    int v = edgeA[e] == u ? edgeB[e] : edgeA[e];
                    if (visited[v]) continue;
                    double nd = dist[u] + edgeCost[e];
                    if (nd < dist[v]) { dist[v] = nd; previous[v] = e; }
                }
            }

            if (dist[goal] == double.MaxValue)
            {
                // ── El destino no es alcanzable: se enruta al borde de plataforma más cercano ──
                // El Dijkstra ya recorrió **todo** el componente del avión, así que `dist` dice qué es
                // alcanzable sin necesidad de calcular componentes. Se elige el nodo alcanzable más
                // cercano a lo pedido. Con un tope: si el borde alcanzable queda a más de 500 m de
                // donde se pidió, el destino está mal, no desconectado, y no se inventa una ruta.
                int    fallback = -1;
                double bestM    = double.MaxValue;
                for (int i = 0; i < nodeLat.Count; i++)
                {
                    if (dist[i] == double.MaxValue) continue;
                    double d = GeoMath.DistanceNm(toLat, toLon, nodeLat[i], nodeLon[i])
                               * GeoMath.MetersPerNm;
                    if (d < bestM) { bestM = d; fallback = i; }
                }

                if (fallback < 0 || fallback == start || bestM > 500.0) return result;

                result.GoalMoved  = true;
                result.GoalMovedM = bestM;
                goal = fallback;
            }

            // ── Reconstrucción, colapsando tramos consecutivos de la misma calle ──
            var names = new List<string>();
            var edgePath = new List<int>();       // aristas recorridas, de goal hacia start
            int cursor = goal;
            while (cursor != start && previous[cursor] >= 0)
            {
                int e = previous[cursor];
                edgePath.Add(e);
                string name = segs[e].Name.Trim();
                if (names.Count == 0
                    || !string.Equals(names[0], name, StringComparison.OrdinalIgnoreCase))
                    names.Insert(0, name);
                cursor = edgeA[e] == cursor ? edgeB[e] : edgeA[e];
            }

            result.Found     = names.Count > 0;
            result.Names     = names;
            result.DistanceM = dist[goal];

            // ── La polilínea, en orden de marcha ──────────────────────────────────
            // Se añaden los dos extremos de cada arista recorrida, en el sentido del recorrido, y se
            // omite un vértice solo si **ya es** el anterior: eso es «sin repetir el punto de unión».
            // Las coordenadas son las del **propio segmento**, no las del nodo fusionado —la fusión
            // por proximidad guarda la primera coordenada que vio, y dos extremos a menos de `SnapM`
            // (45 m) son el mismo nodo sin ser el mismo punto—: con la del nodo, la geometría se
            // desviaba hasta 45 m por vértice. Con la del segmento, la polilínea es la unión exacta
            // de los tramos recorridos: su longitud es `DistanceM` **más los saltos de unión**, que
            // son los huecos que el grafo no cobra porque la fusión los hace gratis (medido en el
            // caso real G74 → A3 de SKBO: 2 126 m de polilínea contra 1 869 m de `DistanceM`, o sea
            // 257 m repartidos entre 19 uniones).
            //
            // Si la cadena no fuera contigua no se publica nada: una polilínea a medias no cuadra con
            // `text` y NavData la auditaría como si fuera el camino entero.
            if (result.Found)
            {
                void AddVertex(double lat, double lon)
                {
                    if (result.Polyline.Count > 0)
                    {
                        var prev = result.Polyline[result.Polyline.Count - 1];
                        if (Math.Abs(prev.Lat - lat) < 1e-9 && Math.Abs(prev.Lon - lon) < 1e-9)
                            return;
                    }
                    result.Polyline.Add((lat, lon));
                }

                edgePath.Reverse();
                int node = start;
                foreach (int e in edgePath)
                {
                    int a = edgeA[e], b = edgeB[e];
                    int entry = a == node ? a : (b == node ? b : -1);
                    if (entry < 0) { result.Polyline.Clear(); break; }
                    bool fromA = entry == a;

                    AddVertex(fromA ? segs[e].Lat1 : segs[e].Lat2,
                              fromA ? segs[e].Lon1 : segs[e].Lon2);
                    AddVertex(fromA ? segs[e].Lat2 : segs[e].Lat1,
                              fromA ? segs[e].Lon2 : segs[e].Lon1);
                    node = fromA ? b : a;
                }
            }
            return result;
        }

        /// <summary>
        /// Punto de unión entre dos calles: el par de extremos (uno de cada nombre) más cercano
        /// entre sí. Devuelve false si las dos calles no se tocan.
        /// </summary>
        internal static bool TryFindJunction(
            IEnumerable<Segment> segments, string nameA, string nameB,
            out double junctionLat, out double junctionLon)
        {
            junctionLat = 0.0; junctionLon = 0.0;
            if (segments == null || string.IsNullOrWhiteSpace(nameA)
                || string.IsNullOrWhiteSpace(nameB)) return false;
            if (string.Equals(nameA, nameB, StringComparison.OrdinalIgnoreCase)) return false;

            var list = segments.Where(s => s != null && !string.IsNullOrWhiteSpace(s.Name)).ToList();
            double bestM = double.MaxValue;
            bool found = false;

            foreach (var a in list)
            {
                if (!string.Equals(a.Name, nameA, StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var b in list)
                {
                    if (!string.Equals(b.Name, nameB, StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (var pa in new[] { (a.Lat1, a.Lon1), (a.Lat2, a.Lon2) })
                    foreach (var pb in new[] { (b.Lat1, b.Lon1), (b.Lat2, b.Lon2) })
                    {
                        double d = GeoMath.DistanceNm(pa.Item1, pa.Item2, pb.Item1, pb.Item2)
                                   * GeoMath.MetersPerNm;
                        if (d < bestM)
                        {
                            bestM      = d;
                            junctionLat = (pa.Item1 + pb.Item1) / 2.0;
                            junctionLon = (pa.Item2 + pb.Item2) / 2.0;
                            found       = true;
                        }
                    }
                }
            }

            // Si las calles no llegan a tocarse (hueco mayor que un nodo), el "cruce" no es real:
            // devolver un punto a 200 m de distancia solo produciría un aviso de giro falso.
            return found && bestM <= SnapM * 2.0;
        }

        /// <summary>Rumbo del tramo de esa calle más cercano al punto dado.</summary>
        internal static double SegmentBearing(
            IEnumerable<Segment> segments, string name, double lat, double lon)
        {
            if (segments == null || string.IsNullOrWhiteSpace(name)) return double.NaN;
            double bestM = double.MaxValue, bearing = double.NaN;
            foreach (var s in segments)
            {
                if (s == null || !string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))
                    continue;
                double d = GeoMath.DistanceToSegmentNm(lat, lon, s.Lat1, s.Lon1, s.Lat2, s.Lon2)
                           * GeoMath.MetersPerNm;
                if (d < bestM)
                {
                    bestM   = d;
                    bearing = GeoMath.BearingDeg(s.Lat1, s.Lon1, s.Lat2, s.Lon2);
                }
            }
            return bearing;
        }

        /// <summary>
        /// Rumbo con el que se **entra** en el cruce `(junctionLat, junctionLon)`: el del tramo de
        /// esa calle que el avión está recorriendo, orientado hacia el cruce. `SegmentBearing`
        /// devuelve la orientación en la que NavData guardó el tramo, y esa puede ser la contraria
        /// a la marcha: en SKBO el tramo de `A` que llega al cruce con `A3` está guardado hacia el
        /// sureste (127,5°) y el avión sube hacia el noroeste (306,8°). Con el rumbo sin orientar,
        /// el giro a la derecha del PIREP **`MYbdxdJ5NGnWNbOQ`** (VHR4908, SKBO, 20/12/2026) se
        /// anunció como «gire a la izquierda» —y A3 está a la derecha—.
        /// </summary>
        internal static double SegmentBearingToward(
            IEnumerable<Segment> segments, string name,
            double aircraftLat, double aircraftLon,
            double junctionLat, double junctionLon)
        {
            if (segments == null || string.IsNullOrWhiteSpace(name)) return double.NaN;
            Segment best = null;
            double bestM = double.MaxValue;
            foreach (var s in segments)
            {
                if (s == null || !string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))
                    continue;
                double d = GeoMath.DistanceToSegmentNm(aircraftLat, aircraftLon,
                                                        s.Lat1, s.Lon1, s.Lat2, s.Lon2)
                           * GeoMath.MetersPerNm;
                if (d < bestM) { bestM = d; best = s; }
            }
            if (best == null) return double.NaN;

            double d1 = GeoMath.DistanceNm(junctionLat, junctionLon, best.Lat1, best.Lon1);
            double d2 = GeoMath.DistanceNm(junctionLat, junctionLon, best.Lat2, best.Lon2);
            if (d1 == d2)   // el cruce cae en mitad del tramo: no hay dirección que deducir
                return GeoMath.BearingDeg(best.Lat1, best.Lon1, best.Lat2, best.Lon2);
            // Hacia el cruce = del extremo lejano al que toca el cruce.
            return d1 < d2
                ? GeoMath.BearingDeg(best.Lat2, best.Lon2, best.Lat1, best.Lon1)
                : GeoMath.BearingDeg(best.Lat1, best.Lon1, best.Lat2, best.Lon2);
        }

        /// <summary>
        /// Rumbo con el que se **sale** del cruce `(junctionLat, junctionLon)` por esa calle: el
        /// del tramo que toca el cruce, orientado desde el extremo del cruce hacia el otro.
        /// `A3` está guardado hacia el cruce (158,3°) y hacia el umbral (338,3°); usando el rumbo
        /// «hacia» para la calle que se toma, el giro de VHR4908 salía invertido otra vez.
        /// </summary>
        internal static double SegmentBearingAway(
            IEnumerable<Segment> segments, string name,
            double junctionLat, double junctionLon)
        {
            if (segments == null || string.IsNullOrWhiteSpace(name)) return double.NaN;
            Segment best = null;
            double bestM = double.MaxValue;
            foreach (var s in segments)
            {
                if (s == null || !string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))
                    continue;
                double d = GeoMath.DistanceToSegmentNm(junctionLat, junctionLon,
                                                        s.Lat1, s.Lon1, s.Lat2, s.Lon2)
                           * GeoMath.MetersPerNm;
                if (d < bestM) { bestM = d; best = s; }
            }
            if (best == null) return double.NaN;

            double d1 = GeoMath.DistanceNm(junctionLat, junctionLon, best.Lat1, best.Lon1);
            double d2 = GeoMath.DistanceNm(junctionLat, junctionLon, best.Lat2, best.Lon2);
            if (d1 == d2)
                return GeoMath.BearingDeg(best.Lat1, best.Lon1, best.Lat2, best.Lon2);
            // Al salir: del extremo que toca el cruce al lejano.
            return d1 < d2
                ? GeoMath.BearingDeg(best.Lat1, best.Lon1, best.Lat2, best.Lon2)
                : GeoMath.BearingDeg(best.Lat2, best.Lon2, best.Lat1, best.Lon1);
        }

        /// <summary>
        /// Radio dentro del cual se considera que el avión está sobre una calle (m).
        /// </summary>
        internal const double TaxiwayRadiusM = 300.0;

        // Radio de PAVIMENTO: hasta aqui el avion esta *sobre* una calle. Un puesto no lo esta
        // (en LMML la muestra del puesto de V15MObj3MxOdAZab esta a 64,2 m de F y a 262 m de T, su
        // primera calle), y con el radio de 300 m el resolutor devolvia F: una calle por la que el
        // avion no rodaba, leida como «fuera de ruta» quince veces. Mismo orden que SnapM.
        internal const double OnTaxiwayM = 45.0;

        /// <summary>
        /// Calle más cercana, con el criterio que ya usaba `NavDataService.NearestTaxiway`: si se
        /// pasa un rumbo, un segmento que va claramente en contra (más de 50° del rumbo o de su
        /// recíproco) se penaliza ×2.5, para no elegir la calle paralela equivocada en una
        /// intersección. Vive aquí —y no en el servicio— para que la repetición de una traza real
        /// en los tests use **esta misma** regla y no una copia.
        /// </summary>
        internal static string NearestName(
            IEnumerable<Segment> segments, double lat, double lon, double heading = double.NaN,
            double maxM = TaxiwayRadiusM)
        {
            if (segments == null) return null;
            string bestName  = null;
            double bestScore = double.MaxValue;
            bool   useHdg    = !double.IsNaN(heading);

            foreach (var s in segments)
            {
                if (s == null || string.IsNullOrWhiteSpace(s.Name)) continue;

                double d = GeoMath.DistanceToSegmentNm(lat, lon, s.Lat1, s.Lon1, s.Lat2, s.Lon2)
                           * GeoMath.MetersPerNm;
                if (d >= maxM) continue;

                double score = d;
                if (useHdg && d > 1.0)
                {
                    double brg   = GeoMath.BearingDeg(s.Lat1, s.Lon1, s.Lat2, s.Lon2);
                    double delta = Math.Min(GeoMath.BearingDiffDeg(heading, brg),
                                            GeoMath.BearingDiffDeg(heading, (brg + 180.0) % 360.0));
                    if (delta > 50.0) score *= 2.5;
                }

                if (score < bestScore) { bestScore = score; bestName = s.Name; }
            }
            return bestName;
        }
    }
}
