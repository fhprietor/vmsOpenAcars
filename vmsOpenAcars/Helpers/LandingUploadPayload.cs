using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using vmsOpenAcars.Models;

namespace vmsOpenAcars.Helpers
{
    /// <summary>
    /// **Convierte lo que el cliente ya tiene guardado en el cuerpo del `POST /pireps/{id}/landing`.**
    ///
    /// Puro a propósito —sin red, sin WinForms, sin estado— porque es donde vive la regla de qué es
    /// un dato y qué es un hueco, y esa regla se prueba con los números de un vuelo real.
    ///
    /// **Las tres reglas que aplica, y por qué:**
    ///
    /// 1. **`null` es «sin dato», nunca `0`.** Es lo que phpVMS necesita para que una mediana no se
    ///    envenene con ceros falsos, y es la regla que este repo ya sigue en todas partes. Aquí eso
    ///    obliga a traducir dos cosas del modelo local:
    ///    - el centinela **`ScoringService.NoLandingData` (-1)** de `LandingRateFpm`, que significa
    ///      «no se capturó ningún toque». Mandarlo tal cual metería un **-1** en su agregación como
    ///      si fuera una tasa real, y un `0` se leería como un aterrizaje perfecto.
    ///    - los **ceros** de `GForce` y `CenterlineDevFt` en un vuelo **con** toque: la puntuación
    ///      los trata como ausencia de dato (`ScoringService` omite el G «si dato = 0» y activa el
    ///      criterio de eje «si `CenterlineDeviationFt > 0`»), así que aquí también son `null`.
    ///      **`touchdown_dist_ft` no entra en esa lista**: tocar justo en el umbral es `0` de verdad
    ///      y ahí el 0 es una medida, no un hueco.
    /// 2. **Nada que no sea finito se cuela como número.** Un `NaN` o un `Infinity` —que
    ///    `FlareTrackPoint` puede tener, y de hecho `FlapTrackSummary` los filtra explícitamente—
    ///    serializan como `NaN` / `Infinity`, que **no son JSON válido**: su validador rechazaría el
    ///    payload entero y perderíamos la traza completa por una muestra. Se convierten en `null`.
    /// 3. **Se respetan sus topes de longitud**, recortando en cliente. No es cosmético: su
    ///    validación es **todo o nada**, así que un METAR de 420 caracteres no perdería el METAR —
    ///    perdería **el vuelo entero**, traza incluida—. Recortar es el mal menor y se dice.
    /// </summary>
    internal static class LandingUploadPayload
    {
        /// <summary>La única versión de esquema que existe hoy. Entero 1–100 en su validación.</summary>
        internal const int SchemaVersion = 1;

        /// <summary>
        /// **La marca de los rellenos históricos**, concretada con phpVMS el 11/10/2026: un envío en
        /// vivo va como `vmsOpenACars/0.9.37` y uno rellenado a mano como
        /// `vmsOpenACars/0.9.37-relleno`. Nos lo pidieron para poder distinguir un aterrizaje
        /// **volado** de uno **rellenado** —el `source_name` es la única marca de procedencia que
        /// guardan— y para documentarlo en su lado. De las dos cadenas, esta es la que no admite
        /// interpretación: el prefijo y la versión los pone el cliente.
        /// </summary>
        internal const string BackfillTag = "relleno";

        // Topes de longitud de su validación (`StoreLandingRequest`). Si alguno cambia allí, aquí
        // solo se recorta de más: el campo sigue llegando, entero hasta ese tope.
        internal const int MaxSourceName    = 64;
        internal const int MaxRunwayName    = 16;
        internal const int MaxAircraftIcao  = 8;
        internal const int MaxAircraftTitle = 191;
        internal const int MaxAircraftModel = 64;
        internal const int MaxFlapsLabel    = 32;

        /// <summary>
        /// Tope del motivo de cierre de la captura: **32 caracteres, que es la validación de phpVMS**
        /// (publicada el 11/10/2026), y no un margen nuestro más holgado.
        ///
        /// **El razonamiento importa porque el evidente es el equivocado.** Aquí ponía 64 «para que un
        /// motivo nuevo no costara el envío entero», y es justo al revés: su validación es **todo o
        /// nada**, así que un motivo de 33–64 caracteres **no se recorta en su lado, tumba el envío
        /// completo** —traza y métricas incluidas—. Recortando nosotros a 32, un motivo nuevo y largo
        /// degrada a una cadena cortada en vez de costar el análisis del vuelo, y **el prefijo
        /// sobrevive**: lo que ellos parsean es hasta el primer espacio, y el prefijo más largo del
        /// vocabulario (`stopped:post-touchdown`) son 22.
        ///
        /// La cadena completa más larga que producimos hoy son **27** (`stopped:post-touchdown 2.0s`),
        /// así que entra sin recorte; el tope solo actúa si el vocabulario crece.
        /// </summary>
        internal const int MaxTraceStopReason = 32;

        /// <summary>
        /// Tope de `tch_source` / `tch_unavailable`: el vocabulario real es corto
        /// (`derived`, `displaced_threshold`, `incoherent_geometry`, `no_ils`), pero el campo es
        /// texto libre del servidor y un valor nuevo no debe tumbar un envío entero por longitud.
        /// </summary>
        internal const int MaxTchReason = 32;

        /// <summary>
        /// **El tope del METAR: 500 desde el 11/10/2026.** phpVMS lo subió desde 400 a petición
        /// nuestra y lo desplegó ese día, así que nuestro recorte en cliente se alinea con el suyo.
        /// Sigue habiendo recorte porque su validación es **todo o nada**: un METAR de 520
        /// caracteres no nos costaría el METAR, nos costaría **la traza entera del vuelo**.
        /// </summary>
        internal const int MaxMetar         = 500;

        /// <summary>
        /// Construye el cuerpo completo. **Siempre el análisis entero**, nunca parcial: su ingesta
        /// es un reemplazo total (un reenvío con menos campos deja el resto en `null`), así que no
        /// existe el envío incremental.
        /// </summary>
        /// <param name="record">El registro del aterrizaje, ya con `Score` y `FlareCaptureArmed`.</param>
        /// <param name="trace">Las muestras de la traza fina, ya copiadas del buffer en vivo.</param>
        /// <param name="appVersion">`AppInfo.Version` — se compone como `vmsOpenACars/{versión}`.</param>
        /// <param name="isBackfill">
        /// `true` para un **relleno histórico**: añade el sufijo <see cref="BackfillTag"/> al
        /// `source_name`. Lo pidió phpVMS para poder responder después «¿esto se voló o se
        /// rellenó?» sin adivinarlo por fechas, y es la única marca de procedencia que guardan.
        /// </param>
        internal static LandingUpload Build(FlightRecord record,
                                            IList<FlareTrackPoint> trace,
                                            string appVersion,
                                            bool isBackfill = false)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));

            var samples = BuildTrace(trace);

            // Los flaps y el corte de potencia salen de los helpers que ya los deciden para el
            // gráfico y el PIREP: no se reimplementa ninguna regla aquí.
            var flaps = FlapTrackSummary.Compute(trace,
                FlapSetting.ResolveFamily(record.AircraftIcao, record.AircraftTitle, record.AircraftModel));
            var power = PowerCut.Compute(trace);

            bool touchdownCaptured = record.LandingRateFpm != Services.ScoringService.NoLandingData;

            // **¿Se resolvió la pista?** El `0` de `TouchdownState.DistanceFt` significa dos cosas
            // distintas: «tocó justo en el umbral» y «no hay geometría» (`_geometry == null`). El
            // contrato no tiene un booleano para eso, pero la longitud y el umbral desplazado salen
            // de la **misma** pista de NavData y llegan juntos, así que su ausencia es la señal.
            bool runwayResolved = record.RunwayLengthFt.HasValue || record.OffsetThresholdFt.HasValue;

            // Los cuatro datos que solo existen si el avión llegó a tocar. Se resuelven antes de
            // componer el objeto para que la regla se lea de un tirón y no dentro de un ternario.
            int?    landingRate  = null;
            double? gForce       = null;
            double? touchdownFt  = null;
            double? centerlineFt = null;
            if (touchdownCaptured)
            {
                // **La tasa va SIEMPRE en negativo, aunque la captura la traiga en positivo.**
                //
                // Una tasa de descenso positiva en el toque no existe: significa que el detector de
                // contacto muestreó un instante de velocidad vertical hacia arriba (un rebote, el
                // borde de una transición). Está medido: **3 de los 41 vuelos del log local con dato
                // (7%) la tienen positiva** —+156 fpm y +34 fpm entre ellos—, y en los tres el toque
                // quedó a 0 ft y sin captura de flare, que es la firma de las capturas antiguas.
                //
                // Nuestro scoring no se equivoca con eso (`CalcLandingRateDeduction` usa `Math.Abs`,
                // así que +156 puntúa como −156), pero **la agregación de phpVMS sí**: su mediana de
                // `landing_rate_fpm` se calcula sobre el valor con signo, y un positivo se va al otro
                // lado del cero y la arrastra hacia arriba. Se normaliza en el borde, que es donde
                // vive la convención, y contra su propio dato: para esos dos vuelos su
                // `pireps.landing_rate` ya decía `−155` y `−26`.
                //
                // No se pierde nada de la medida: la magnitud es el dato y el signo no lo lleva.
                landingRate  = -Math.Abs(record.LandingRateFpm);
                // `> 0` porque la puntuación omite el criterio de G «si dato = 0»: en este modelo un
                // 0 no es una medida de G, es que no hay medida.
                gForce       = PositiveOrNull(record.GForce);
                // Aquí el 0 **sí** es una medida: tocar justo en el umbral — pero solo si la pista se
                // resolvió. Sin geometría ese 0 no mide nada, y publicarlo dibuja el toque encima del
                // umbral: es el caso que phpVMS avisa que no puede situar («Pista sin resolver… el eje
                // es la distancia en la traza»). Con `null` su respaldo hace lo correcto en vez de
                // creerse una toma en el umbral.
                touchdownFt  = runwayResolved ? FiniteOrNull(record.TouchdownDistFt) : null;
                // El eje usa el mismo guard que `ScoringService` (`> 0`): un 0 es «no medido».
                centerlineFt = record.CenterlineDevFt > 0 ? FiniteOrNull(record.CenterlineDevFt) : null;
            }

            return new LandingUpload
            {
                schema_version = SchemaVersion,
                source_name    = Clip("vmsOpenACars/" + (appVersion ?? "")
                                      + (isBackfill ? "-" + BackfillTag : ""), MaxSourceName),
                metrics = new LandingUploadMetrics
                {
                    landing_rate_fpm  = landingRate,
                    g_force           = gForce,
                    touchdown_dist_ft = touchdownFt,
                    centerline_dev_ft = centerlineFt,

                    score = record.Score,
                    runway_name      = ClipOrNull(record.RunwayName, MaxRunwayName),
                    runway_length_ft = FiniteOrNull(record.RunwayLengthFt),
                    runway_true_deg  = FiniteOrNull(record.LandingRunwayTrueDeg),
                    // **El umbral desplazado**: `FiniteOrNull` aquí **no** convierte el 0 en null (solo
                    // mata NaN/Inf), y eso es justo lo que hay que preservar. Sus vecinos usan el mismo
                    // helper sin problema porque su 0 no mide; aquí **0 sí mide** (umbral legal pegado
                    // al extremo físico), así que un 0 tiene que llegar como 0. `null` sale solo si la
                    // pista no se resolvió —la señal para que phpVMS siga deduciendo, como con el
                    // histórico—. Lo que **no** se hace nunca es `> 0 ? valor : null`, que es la regla
                    // de `runway_length_ft` y aquí borraría el caso «esta pista no tiene desfase».
                    offset_threshold_ft = FiniteOrNull(record.OffsetThresholdFt),

                    // ── La Capa 2 del contrato (18/11/2026) ─────────────────────────────
                    // El cero del radar de ESTE vuelo. Sin él, `radio_alt_ft` es una indicación
                    // cruda y la «altura de 10 ft» no significa lo mismo en un ToLiss (0,2 ft) que
                    // en un Fenix (12,15). `null` si el vuelo empezó en el aire.
                    radio_alt_zero_ft = FiniteOrNull(record.RadioAltZeroFt),
                    // Elevación del umbral legal y del extremo opuesto (pista recíproca). El
                    // **0 es un valor** (aeródromo al nivel del mar): no se filtra como la longitud
                    // de pista; solo `null` significa «sin pista resuelta».
                    threshold_elevation_ft = FiniteOrNull(record.ThresholdElevationFt),
                    end_elevation_ft       = FiniteOrNull(record.EndElevationFt),
                    // NavData no publica la TDZ; se manda `null` explícito, no se omite.
                    tdz_elevation_ft       = null,
                    // El TCH **derivado** de NavData, con su procedencia y, si no lo hay, el motivo
                    // (`displaced_threshold`, `no_ils`, `incoherent_geometry`). Es `null` cuando no
                    // se puede derivar; **no se inventa** el de la carta.
                    tch_ft          = FiniteOrNull(record.TchFt),
                    tch_source      = ClipOrNull(record.TchSource, MaxTchReason),
                    tch_unavailable = ClipOrNull(record.TchUnavailable, MaxTchReason),
                    // La senda publicada: `ils_glideslope_angle` de NavData. `null` sin ILS.
                    glide_slope_deg = FiniteOrNull(record.GlideSlopeDeg),
                    // El Vref del plan: entero, y `null` sin TLR.
                    vref_kt          = record.VrefKt,
                    landing_weight_lbs = FiniteOrNull(record.LandingWeightLbs),
                    // El peso de planeo **al que pertenece la Vref**, aparte del medido: phpVMS lo
                    // pidió el 11/11/2026 para auditar la ventana sin depender del log. Aditivo.
                    planned_landing_weight_lbs = FiniteOrNull(record.PlannedLandingWeightLbs),

                    aircraft_icao  = ClipOrNull(record.AircraftIcao,  MaxAircraftIcao),
                    aircraft_title = ClipOrNull(record.AircraftTitle, MaxAircraftTitle),
                    aircraft_model = ClipOrNull(record.AircraftModel, MaxAircraftModel),

                    // El ajuste **en la toma**, que es el que explica el flotado, y su detente real
                    // (sin `≈`) cuando el avión lo publica. Sin muestra en la transición aire→tierra,
                    // los tres van a `null`: no se hereda el del umbral.
                    flaps_label = ClipOrNull(flaps.AtTouchdown?.Label, MaxFlapsLabel),
                    flaps_pct   = flaps.AtTouchdown != null && flaps.AtTouchdown.HasValue
                                      ? FiniteOrNull(flaps.AtTouchdown.Percent)
                                      : null,
                    flaps_index = flaps.AtTouchdownIndex,

                    // Sin valor, `null`: el helper distingue «no cortó» de «no se pudo medir», y lo
                    // que no se pudo medir no se publica como 0 s.
                    power_cut_sec = power.HasValue ? FiniteOrNull(power.SecondsBeforeTouchdown) : null,

                    flare_capture_armed = record.FlareCaptureArmed,
                    // Y **por qué** se cerró la captura. `null` = no llegó a cerrarse (no se armó, o el
                    // vuelo acabó con ella abierta): phpVMS lo lee como «aquí no hubo cierre», y
                    // `stopped:cap` / `stopped:timeout` son los dos que marcan traza **truncada**.
                    trace_stop_reason  = ClipOrNull(record.TraceStopReason, MaxTraceStopReason),
                    landing_metar       = ClipOrNull(record.MetarRaw, MaxMetar),

                    wind_dir_deg   = FiniteOrNull(record.LandingWindDirDeg),
                    wind_speed_kt  = FiniteOrNull(record.LandingWindSpeedKt),
                    wind_gust_kt   = FiniteOrNull(record.LandingWindGustKt),
                    headwind_kt    = FiniteOrNull(record.LandingHeadwindKt),
                    crosswind_kt   = FiniteOrNull(record.LandingCrosswindKt),
                },
                trace = samples,
            };
        }

        /// <summary>
        /// Serializa el cuerpo. **Con la configuración por defecto de Newtonsoft, que emite los
        /// `null` explícitos** —que es justo lo que ellos piden—. Poner aquí
        /// `NullValueHandling.Ignore` convertiría cada hueco en un campo ausente: hoy lo tratan
        /// igual, pero dejaría de estar escrito en el cuerpo lo que de verdad no se midió.
        /// </summary>
        internal static string ToJson(LandingUpload payload)
        {
            return JsonConvert.SerializeObject(payload);
        }

        private static List<LandingUploadSample> BuildTrace(IList<FlareTrackPoint> trace)
        {
            var list = new List<LandingUploadSample>();
            if (trace == null) return list;

            foreach (var s in trace)
            {
                if (s == null) continue;
                list.Add(new LandingUploadSample
                {
                    ts_utc       = ToUtcIso(s.TimestampUtc),
                    // Los dos no anulables del contrato: siempre con valor.
                    dist_ft      = Finite(s.DistFt) ?? 0.0,
                    on_ground    = s.OnGround,
                    agl_ft       = FiniteOrNull(s.AglFt),
                    radar_alt_ft = FiniteOrNull(s.RadarAltFt),
                    alt_msl_ft   = FiniteOrNull(s.AltMslFt),
                    radio_alt_ft = FiniteOrNull(s.RadioAltFt),
                    ias_kt       = FiniteOrNull(s.IasKt),
                    vs_fpm       = FiniteOrNull(s.VsFpm),
                    pitch_deg    = FiniteOrNull(s.PitchDeg),
                    bank_deg     = FiniteOrNull(s.BankDeg),
                    gs_kt        = FiniteOrNull(s.GsKt),
                    n1_1_pct     = FiniteOrNull(s.Eng1Pct),
                    n1_2_pct     = FiniteOrNull(s.Eng2Pct),
                    n2_1_pct     = FiniteOrNull(s.Eng1N2Pct),
                    n2_2_pct     = FiniteOrNull(s.Eng2N2Pct),
                    flaps_pct    = FiniteOrNull(s.FlapsPct),
                    flaps_index  = s.FlapsIndex,
                    spoilers     = s.SpoilersDeployed,
                });
            }
            return list;
        }

        /// <summary>
        /// Instante de la muestra en ISO-8601 UTC, con la `Z` explícita.
        ///
        /// Se compone en vez de dejar que el serializador decida: el formato de un `DateTime` en
        /// JSON depende de su `Kind`, y un `Unspecified` viajaría **sin huso**, que un servidor
        /// razonablemente leería como su hora local y colocaría el flare a las tantas.
        ///
        /// **Los tres `Kind` se tratan distinto, y el `Local` se CONVIERTE, no se reetiqueta.** Ese
        /// reetiquetado era un fallo real: al releer el log local, el `ts_utc` vuelve en hora local y
        /// aquí se escribía como si ya fuera UTC, así que cada muestra salía **el huso entero antes**
        /// —5 horas en Colombia—. Lo destapó el relleno de los vuelos 43 y 44, que es el primer
        /// camino que lee la traza de la base en vez de recibirla en vivo (donde ya viene en UTC y
        /// nunca hubo problema). El `Unspecified` sí se interpreta como UTC, porque es lo que son
        /// nuestras marcas (`DateTime.UtcNow` en toda la telemetría).
        /// </summary>
        private static string ToUtcIso(DateTime value)
        {
            DateTime utc;
            if (value.Kind == DateTimeKind.Local)    utc = value.ToUniversalTime();
            else if (value.Kind == DateTimeKind.Utc) utc = value;
            else                                     utc = DateTime.SpecifyKind(value, DateTimeKind.Utc);

            return utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        }

        /// <summary>Un `double` que no sea finito no es un dato: es un hueco que rompería el JSON.</summary>
        private static double? FiniteOrNull(double? value) => value.HasValue ? Finite(value.Value) : null;

        /// <summary>
        /// El valor **solo si es una medida positiva**. Para los campos donde el 0 del modelo local
        /// significa «no medido» (`GForce`), publicarlo sería inventar una medida.
        /// </summary>
        private static double? PositiveOrNull(double value)
        {
            var finite = Finite(value);
            return finite.HasValue && finite.Value > 0 ? finite : null;
        }

        private static double? Finite(double value)
            => double.IsNaN(value) || double.IsInfinity(value) ? (double?)null : value;

        /// <summary>Recorta al tope del contrato. Vacío o solo espacios es «sin dato», no `""`.</summary>
        private static string ClipOrNull(string value, int max)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            return Clip(value.Trim(), max);
        }

        private static string Clip(string value, int max)
            => value.Length <= max ? value : value.Substring(0, max);
    }
}
