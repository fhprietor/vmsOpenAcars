using System;
using System.Collections.Generic;
using System.Linq;
using vmsOpenAcars.Models;
using vmsOpenAcars.Models.NavData;
using vmsOpenAcars.Services;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// **El corredor del procedimiento planificado** (SID de salida y STAR de llegada del OFP):
    /// ¿cae este punto dentro de la traza del procedimiento que el piloto presentó?
    ///
    /// El caso que lo motiva —PIREP `NnBoVyqDoQrenRwO`, VHR5555 SKCG→SKCC del 26/12/2026—:
    /// la STAR `DIMI2F` empieza en DIMIL, **7,7 NM dentro** de SKR50 (restringida, GND–18.000 ft),
    /// y sus altitudes publicadas (`+` = en o por encima de) son 13.000 ft en DIMIL, 10.000 en
    /// CC805, 8.000 en CC804 y 6.000 en CC803. El borde de SKR50 cruza la pierna DIMIL→CC805 al
    /// 82 % (8.3639,-72.9476) y CC805 queda 1,68 NM fuera. Volar la STAR publicada obliga, por
    /// tanto, a estar por debajo de 18.000 ft dentro de la zona; el piloto pasó DIMIL a 14.993 ft
    /// y CC805 a 10.611 (en o por encima de los mínimos) y el ACARS le marcó `RESTRICTED SKR50`
    /// desde las 16:10:05 —18.000 ft en 8.5135,-73.2702, sobre la pierna de entrada ELB→DIMIL—
    /// hasta las 16:13:39, **3 min 35 s**. La autorización la da ATC y el ACARS no la ve; lo que sí
    /// puede ver es que el punto estaba donde su procedimiento planificado manda.
    ///
    /// La regla: si el punto cae a ≤ <see cref="CorridorNm"/> NM de la traza del SID o de la STAR
    /// planificados —el mismo ancho que el corredor de llegada que ya usa `RouteCorridor`—, la
    /// entrada en una zona `Restricted`/`Prohibited` **no marca el PIREP** (el aviso sigue en el
    /// registro). Fuera del corredor se marca igual: salirse del procedimiento sí es noticia.
    ///
    /// La traza es la del **navlog del OFP** (lo que el piloto presentó), no la de NavData; los
    /// fixes del procedimiento salen de los procedimientos que NavData ya tiene para el origen y
    /// el destino, con la misma resolución que `ProcedureRestrictionTracker`. De cada traza se
    /// guarda también el ancla de entrada: en la STAR el fix anterior al primero —en VHR5555,
    /// ELB→DIMIL, que es donde el avión cruzó los 18.000 ft— y en el SID el aeródromo de salida.
    ///
    /// Sin plan, sin navlog o sin procedimiento resuelto **no se suprime nada**: degradar sin
    /// datos, nunca callar una invasión por una suposición.
    /// </summary>
    internal static class ProcedureCorridor
    {
        /// <summary>Ancho lateral del corredor, en NM, a cada lado de la traza del procedimiento.
        /// Es el mismo que `RouteCorridor.ArrivalCorridorNm`.</summary>
        internal const double CorridorNm = 5.0;

        /// <summary>
        /// Traza de un procedimiento dentro del navlog: sus fixes en orden de vuelo más el ancla
        /// de entrada (el waypoint anterior al primero). Devuelve lista vacía si el navlog no
        /// contiene fijos del procedimiento o si no vino ningún fix.
        /// </summary>
        internal static List<SimbriefWaypoint> Trail(IList<SimbriefWaypoint> waypoints,
                                                     IList<string> procedureFixes)
        {
            var trail = new List<SimbriefWaypoint>();
            if (waypoints == null || waypoints.Count < 2
                || procedureFixes == null || procedureFixes.Count == 0)
                return trail;

            var set = new HashSet<string>(
                procedureFixes.Where(f => !string.IsNullOrEmpty(f)).Select(f => f.Trim()),
                StringComparer.OrdinalIgnoreCase);
            if (set.Count == 0) return trail;

            int first = -1;
            for (int i = 0; i < waypoints.Count; i++)
            {
                SimbriefWaypoint wp = waypoints[i];
                if (wp != null && !string.IsNullOrEmpty(wp.Ident) && set.Contains(wp.Ident.Trim()))
                {
                    first = i;
                    break;
                }
            }
            if (first < 0) return trail;

            // El ancla: la pierna que ENTRA al procedimiento. En la STAR es el fix anterior
            // (ELB→DIMIL en VHR5555, donde se cruzó el techo de SKR50); en el SID, el aeródromo
            // de salida. Sin ancla (el procedimiento empieza en el primer fix del navlog) la
            // traza empieza en su primer fix.
            if (first > 0 && waypoints[first - 1] != null) trail.Add(waypoints[first - 1]);

            // Tramo consecutivo del procedimiento: lo que sigue una vez terminado (aerovía o
            // aproximación) ya no es el procedimiento y no entra en el corredor.
            for (int i = first; i < waypoints.Count; i++)
            {
                SimbriefWaypoint wp = waypoints[i];
                if (wp == null || string.IsNullOrEmpty(wp.Ident) || !set.Contains(wp.Ident.Trim()))
                    break;
                trail.Add(wp);
            }
            return trail;
        }

        /// <summary>
        /// Distancia lateral mínima, en NM, del punto a la traza. Devuelve null cuando la traza
        /// no tiene al menos un tramo (dos puntos): quien llama lo trata como «no se puede
        /// juzgar», no como «está fuera».
        /// </summary>
        internal static double? DistanceNm(IList<SimbriefWaypoint> trail, double lat, double lon)
        {
            if (trail == null || trail.Count < 2) return null;

            double best = double.MaxValue;
            for (int i = 0; i < trail.Count - 1; i++)
            {
                SimbriefWaypoint a = trail[i], b = trail[i + 1];
                if (a == null || b == null) continue;
                double d = GeoMath.DistanceToSegmentNm(lat, lon, a.Lat, a.Lon, b.Lat, b.Lon);
                if (d < best) best = d;
            }
            return best == double.MaxValue ? (double?)null : best;
        }

        /// <summary>¿Cae el punto dentro del corredor de la traza? Sin traza no: degradar sin datos.</summary>
        internal static bool IsInsideTrail(IList<SimbriefWaypoint> trail, double lat, double lon,
                                            double corridorNm = CorridorNm)
        {
            double? distance = DistanceNm(trail, lat, lon);
            return distance.HasValue && distance.Value <= corridorNm;
        }

        /// <summary>
        /// ¿El punto cae dentro del corredor del SID o de la STAR planificados? Resuelve los
        /// procedimientos desde NavData como hace `ProcedureRestrictionTracker` (misma caché en
        /// sesión, así que a la hora del vuelo no sale a la red) y degrada a `false` si falta el
        /// plan, el navlog o el procedimiento.
        /// </summary>
        internal static bool IsInsidePlannedProcedure(SimbriefPlan plan, double lat, double lon,
                                                      double corridorNm = CorridorNm)
        {
            if (plan == null || double.IsNaN(lat) || double.IsNaN(lon)) return false;
            if (plan.Waypoints == null || plan.Waypoints.Count < 2) return false;

            try
            {
                List<SimbriefWaypoint> star = BuildTrail(plan, arrival: true);
                if (IsInsideTrail(star, lat, lon, corridorNm)) return true;

                List<SimbriefWaypoint> sid = BuildTrail(plan, arrival: false);
                if (IsInsideTrail(sid, lat, lon, corridorNm)) return true;
            }
            catch { /* sin datos no se suprime: degradar es no callar */ }
            return false;
        }

        /// <summary>
        /// **¿El cruce que denuncia el aviso de ruta cae dentro del corredor del procedimiento
        /// planificado?** Es lo que el servidor (respuesta 33, §3) pidió para el prefile: si el
        /// cruce está dentro del SID/STAR del navlog, el aviso se muestra como informativo —sin la
        /// ventana de «RUTA REVISADA» ni `route_ack`—; fuera del corredor, como siempre.
        ///
        /// El aviso trae el tramo (`Leg`, `CC804–CC803`): se localizan sus dos waypoints en el
        /// navlog y se mira si **algún punto del tramo que está dentro de la zona** cae a
        /// ≤ <paramref name="corridorNm"/> NM de la traza. Se muestrea el tramo a ≤0,15 NM: el
        /// aviso ya existe y lo que se busca es dónde cae el cruce; una muestra que no se vea deja
        /// el comportamiento como hoy (ventana bloqueante), nunca suprime de más.
        ///
        /// Degrada a `false` —comportamiento de siempre— si falta el plan, el aviso, el tramo, los
        /// waypoints, la zona (por nombre) o el procedimiento.
        /// </summary>
        internal static bool IsWarningInProcedure(SimbriefPlan plan, RouteWarning warning,
                                                  IEnumerable<NavAirspace> airspaces,
                                                  double corridorNm = CorridorNm)
        {
            if (plan == null || warning == null || airspaces == null) return false;
            if (plan.Waypoints == null || plan.Waypoints.Count < 2) return false;

            try
            {
                List<SimbriefWaypoint> star = BuildTrail(plan, arrival: true);
                List<SimbriefWaypoint> sid = BuildTrail(plan, arrival: false);
                return IsWarningInTrails(plan.Waypoints, star, sid, warning, airspaces, corridorNm);
            }
            catch { return false; }
        }

        /// <summary>
        /// La parte pura de <see cref="IsWarningInProcedure"/>: con las trazas ya construidas
        /// (para los tests y para no resolver NavData dos veces). Ver la documentación de arriba.
        /// </summary>
        internal static bool IsWarningInTrails(IList<SimbriefWaypoint> waypoints,
                                               IList<SimbriefWaypoint> starTrail,
                                               IList<SimbriefWaypoint> sidTrail,
                                               RouteWarning warning,
                                               IEnumerable<NavAirspace> airspaces,
                                               double corridorNm = CorridorNm)
        {
            if (waypoints == null || warning == null || airspaces == null) return false;
            bool hasStar = starTrail != null && starTrail.Count >= 2;
            bool hasSid  = sidTrail  != null && sidTrail.Count  >= 2;
            if (!hasStar && !hasSid) return false;

            if (!TryParseLeg(warning.Leg, out string fromIdent, out string toIdent)) return false;
            SimbriefWaypoint from = FindWaypoint(waypoints, fromIdent);
            SimbriefWaypoint to   = FindWaypoint(waypoints, toIdent);
            if (from == null || to == null) return false;
            if (from.Lat == to.Lat && from.Lon == to.Lon) return false;

            // Solo las zonas del aviso (por nombre, tal como las publica NavData) y solo si son de
            // las que marcan violación: un Danger nunca llega aquí como aviso de ruta.
            foreach (NavAirspace zone in airspaces)
            {
                if (zone == null || !AirspaceViolationPolicy.IsViolation(zone.Type)) continue;
                if (zone.Geometry?.Coordinates == null) continue;
                if (string.IsNullOrWhiteSpace(zone.Name) || string.IsNullOrWhiteSpace(warning.Area)) continue;
                if (!string.Equals(zone.Name.Trim(), warning.Area.Trim(), StringComparison.OrdinalIgnoreCase))
                    continue;

                double legNm = GeoMath.DistanceNm(from.Lat, from.Lon, to.Lat, to.Lon);
                int steps = Math.Max(32, Math.Min(2000, (int)Math.Ceiling(legNm / 0.15)));

                foreach (List<double[]> ring in zone.Geometry.Coordinates)
                {
                    if (ring == null || ring.Count < 4) continue;

                    for (int i = 0; i <= steps; i++)
                    {
                        double t = (double)i / steps;
                        double lat = from.Lat + t * (to.Lat - from.Lat);
                        double lon = from.Lon + t * (to.Lon - from.Lon);

                        if (!RouteAirspaceCheck.ContainsPoint(lat, lon, ring)) continue;

                        if (hasStar && IsInsideTrail(starTrail, lat, lon, corridorNm)) return true;
                        if (hasSid  && IsInsideTrail(sidTrail,  lat, lon, corridorNm)) return true;
                    }
                }
            }
            return false;
        }

        /// <summary>El tramo del aviso («CC804–CC803»; también con guion o flecha) en dos idents.</summary>
        private static bool TryParseLeg(string leg, out string from, out string to)
        {
            from = null;
            to = null;
            if (string.IsNullOrWhiteSpace(leg)) return false;

            string[] parts = leg.Split(new[] { '–', '—', '-', '→', '>' },
                                       StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) return false;

            from = parts[0].Trim();
            to   = parts[1].Trim();
            return from.Length > 0 && to.Length > 0;
        }

        private static SimbriefWaypoint FindWaypoint(IList<SimbriefWaypoint> waypoints, string ident)
        {
            if (waypoints == null || string.IsNullOrEmpty(ident)) return null;
            foreach (SimbriefWaypoint wp in waypoints)
            {
                if (wp != null && !string.IsNullOrEmpty(wp.Ident)
                    && string.Equals(wp.Ident.Trim(), ident, StringComparison.OrdinalIgnoreCase))
                    return wp;
            }
            return null;
        }

        /// <summary>
        /// Traza de la STAR (llegada) o del SID (salida) del plan: resuelve el procedimiento en
        /// NavData por los fixes del navlog y su pista, y devuelve `Trail` de sus fixes.
        /// </summary>
        private static List<SimbriefWaypoint> BuildTrail(SimbriefPlan plan, bool arrival)
        {
            var empty = new List<SimbriefWaypoint>();
            string icao = arrival ? plan.Destination : plan.Origin;
            string runway = arrival ? plan.DestinationRunway : plan.OriginRunway;
            if (string.IsNullOrEmpty(icao)) return empty;

            // Mismos fixes y mismo filtro que `ProcedureRestrictionTracker`: la etapa y el tipo
            // del waypoint, sin el aeródromo. Los procedimientos salen de la caché de NavData.
            string stage = arrival ? "DSC" : "CLB";
            var planIdents = plan.Waypoints
                .Where(w => w != null && (w.Stage ?? "CRZ") == stage && w.Type != "apt")
                .Select(w => w.Ident).ToList();
            if (planIdents.Count == 0) return empty;

            IList<NavProcedure> procedures = arrival
                ? NavDataClient.GetStars(icao)
                : NavDataClient.GetSids(icao);
            NavProcedure proc = ResolveProcedure(planIdents, procedures, runway);
            if (proc == null || proc.Legs == null) return empty;

            var fixes = new List<string>();
            foreach (NavProcedureLeg leg in proc.Legs)
                if (leg != null && !string.IsNullOrEmpty(leg.Fix)) fixes.Add(leg.Fix);

            return Trail(plan.Waypoints, fixes);
        }

        /// <summary>
        /// El procedimiento de NavData que corresponde al plan: el de la pista (o `ALL`) cuyos
        /// fixes coinciden con más idents del navlog. Se comparte con
        /// `ProcedureRestrictionTracker`, que lo usaba en privado.
        /// </summary>
        internal static NavProcedure ResolveProcedure(
            IList<string> planIdents, IList<NavProcedure> procedures, string runwayHint)
        {
            if (procedures == null || procedures.Count == 0 || planIdents == null || planIdents.Count == 0)
                return null;

            NavProcedure best      = null;
            int          bestScore = 0;

            foreach (NavProcedure proc in procedures)
            {
                if (!string.IsNullOrEmpty(runwayHint) && !string.IsNullOrEmpty(proc.Runway)
                    && !proc.Runway.Equals(runwayHint, StringComparison.OrdinalIgnoreCase)
                    && !proc.Runway.Equals("ALL", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (proc.Legs == null) continue;
                var legIdents = new HashSet<string>(
                    proc.Legs.Select(l => l.Fix ?? ""), StringComparer.OrdinalIgnoreCase);
                int score = planIdents.Count(id => legIdents.Contains(id));
                if (score > bestScore) { bestScore = score; best = proc; }
            }
            return best;
        }
    }
}
