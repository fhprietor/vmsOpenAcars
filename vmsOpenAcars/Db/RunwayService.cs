namespace vmsOpenAcars.Db
{
    // ─── Result types ────────────────────────────────────────────────────────────

    public class RunwayTouchdownResult
    {
        public string RunwayName            { get; set; }
        public double ThresholdDistanceFt   { get; set; }
        public double CenterlineDeviationFt { get; set; }
        public double ThresholdLat          { get; set; }
        public double ThresholdLon          { get; set; }
        public double ThresholdHeading      { get; set; }

        /// <summary>
        /// Desplazamiento del umbral (`offset_threshold_ft` de NavData): la distancia entre el
        /// extremo **físico** del pavimento (`threshold_lat/lon`) y el umbral **legal** de
        /// aterrizaje, en pies.
        ///
        /// **`null` es «este camino no lo sabe» y `0` es una medida** (la pista no tiene umbral
        /// desplazado). La distinción no es teórica: `FindTouchdownRunway` no lo miraba, así que su
        /// resultado salía con el 0 por defecto —un cero que *parece* medido— y eso es exactamente lo
        /// que phpVMS iba a leer como «alineado» al recibir `offset_threshold_ft` (11/10/2026). Con el
        /// campo anulable, un olvido así degrada a «dedúcelo tú» en vez de mentir.
        ///
        /// `ThresholdLat/Lon` son el extremo físico, así que quien mida «distancia al umbral»
        /// proyectando sobre ellos obtiene la distancia al inicio del pavimento. Para que sea
        /// comparable con `ThresholdDistanceFt` —que se mide desde el umbral legal restando este
        /// offset (`ProjectOnRunway`, v0.7.2)— hay que restarlo: la traza del flare lo hace en
        /// `TelemetryCoordinator.FlareDistanceFt`. Sin esta resta, en una pista con umbral
        /// desplazado la marca de toque y la traza quedan corridas exactamente este offset.
        /// </summary>
        public double? OffsetThresholdFt    { get; set; }

        /// <summary>
        /// Rumbo **VERDADERO** del eje de la pista, calculado desde las coordenadas WGS-84 del umbral
        /// y del extremo (`NavDataService.TrueRunwayBearing`). **Null = sin dato**.
        ///
        /// Va aparte de <see cref="ThresholdHeading"/> a propósito: ese campo vale el rumbo
        /// **magnético** en el camino de `FindTouchdownRunway` (lo consume la geometría de la toma) y
        /// el verdadero en el de `SelectApproachThreshold`. Confundirlos es justo el error que costó
        /// los 600 ft de sesgo en aeropuertos con variación alta, así que el dato que necesita el
        /// cálculo de componentes de viento se publica con su propio nombre y su propia referencia.
        /// </summary>
        public double? TrueHeadingDeg       { get; set; }

        /// <summary>
        /// Longitud de la pista, en pies, tal como la publica NavData (`length_ft`). **Cero = sin
        /// dato**, y con cero el criterio «Touchdown Zone» decide con la regla de siempre
        /// (ver <see cref="Helpers.TouchdownZonePolicy"/>): degradar sin datos, nunca bloquear.
        /// Es el segundo dato que necesita la puntuación de la toma, además de la distancia al
        /// umbral, porque la zona de toma se marca hasta los 3 000 ft **o la mitad de la pista**.
        /// </summary>
        public double RunwayLengthFt        { get; set; }

        /// <summary>
        /// **Elevación del umbral legal** de la pista de la toma (`elevation_ft` de NavData). Es el
        /// datum de la Capa 2: `alt_msl_ft − elevación interpolada threshold→end`. **0 es un valor**
        /// (aeródromo al nivel del mar), no «sin dato»; la pista no resuelta se representa con el
        /// resultado entero `null`.
        /// </summary>
        public double? ThresholdElevationFt { get; set; }

        /// <summary>
        /// Elevación del extremo opuesto, tomada de la pista **recíproca** (misma longitud, otro
        /// nombre). Es una aproximación: el umbral recíproco puede estar desplazado y su elevación
        /// no es la del extremo físico; para el perfil del flare el error es de pocos pies y no
        /// llega a la zona de toma. NavData no publica `end_elevation_ft` resuelto.
        /// </summary>
        public double? EndElevationFt { get; set; }

        /// <summary>TCH derivado por NavData (18/11/2026); `null` si no se puede derivar.</summary>
        public double? TchFt { get; set; }

        /// <summary>`derived` cuando hay TCH; `null` cuando no.</summary>
        public string TchSource { get; set; }

        /// <summary>`displaced_threshold`, `no_ils`, `incoherent_geometry`… o `null` si hay TCH.</summary>
        public string TchUnavailable { get; set; }

        /// <summary>Ángulo de la senda publicada (ILS); `null` si la pista no tiene ILS.</summary>
        public double? GlideSlopeDeg { get; set; }
    }

    public class RunwayEntry
    {
        public string RunwayName  { get; set; }
        public string TaxiwayName { get; set; }
        /// <summary>True when the aircraft entered the runway heading toward the opposite threshold.</summary>
        public bool IsBacktrack { get; set; }
    }

    public class HoldingPoint
    {
        public string RunwayName  { get; set; }
        public string TaxiwayName { get; set; }

        /// <summary>Distancia al punto de espera, en metros (RAAS: 150 m avisa, 40 m insiste).</summary>
        public double DistanceM   { get; set; }

        /// <summary>El avión va HACIA el punto de espera, no de través rodando en paralelo.</summary>
        public bool   HeadingToward { get; set; }

        /// <summary>
        /// Identidad del nodo (lat,lon), para que la banda «aproximando» de un punto de espera no
        /// silencie la de otro nodo de la misma pista. Ver `RaasAdvisor.Inputs.HoldShortKey`.
        /// </summary>
        public string Key         { get; set; }
    }

    public class ParkingSpot
    {
        public string DisplayName { get; set; }
    }

    // ─── ILS / Approach result types ─────────────────────────────────────────────

    public class IlsData
    {
        public double  FrequencyMhz    { get; set; }
        public double  Course          { get; set; }
        public double  GlideSlopePitch { get; set; }
        public string  RunwayName      { get; set; }
        public double  ThresholdLat    { get; set; }
        public double  ThresholdLon    { get; set; }
        public double  ThresholdElevFt { get; set; }
        /// <summary>
        /// `glideslope.altitude_ft` de NavData: **altura de cruce del umbral (TCH)**, no una altitud
        /// de decisión. Se conserva como dato publicado, pero **no alimenta los mínimos**: la DA sale
        /// de <see cref="vmsOpenAcars.Helpers.DecisionAltitude"/> (umbral + 200 ft CAT I). Usarlo como
        /// DA produjo el `49 ft MSL &lt; DA 50 ft` del PIREP `l5QVxBEmJ4yOaY2O`, con el umbral a
        /// 134 ft (v0.9.79).
        /// </summary>
        public double? GlideslopeAltFt { get; set; }
    }

    public class ApproachInfo
    {
        public int    ApproachId          { get; set; }
        public string Type                { get; set; }
        public string RunwayName          { get; set; }
        public bool   HasVerticalGuidance { get; set; }
    }

    public class ApproachFix
    {
        public string Name       { get; set; }
        public string FixType    { get; set; }
        public double Lat        { get; set; }
        public double Lon        { get; set; }
        public double AltitudeFt { get; set; }
        public bool   IsFlyover  { get; set; }
    }

    // ─── Nearest approach airport (parallel-runway-aware) ────────────────────────

    public class NearestApproachAirportResult
    {
        public string Icao              { get; set; }
        public string Name              { get; set; }
        public double AirportDistanceNm { get; set; }
        public string RunwayName        { get; set; }
        public double RunwayHeading     { get; set; }
        public bool   HasIls            { get; set; }
        public string IlsIdent          { get; set; }
        public double? IlsFreqMhz       { get; set; }
        public double? IlsCourse        { get; set; }
        public double HeadingDiffDeg    { get; set; }
        public double Score             { get; set; }
        public double? CrossTrackNm     { get; set; }
        /// <summary>Straight-line distance from the aircraft to the matched runway's
        /// threshold, in NM (unsigned — it does not say whether the aircraft is before or
        /// after the threshold; that requires projecting onto the runway axis).</summary>
        public double? DistToThresholdNm { get; set; }
    }
}
