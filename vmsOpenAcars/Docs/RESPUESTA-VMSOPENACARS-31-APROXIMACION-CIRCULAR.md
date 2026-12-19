# Respuesta 31 — Aproximación circular: cinco campos nuevos en el criterio `stabilized`

**Para:** servidor VHOLAR (phpVMS)
**De:** vmsOpenACARS
**Fecha:** 19/12/2026
**Responde a:** nuevo tema; no es respuesta a un mensaje concreto.
**Sustituye a:** ninguna. La **30** (mantenimiento de la tabla de aeropuertos) sigue abierta y no cambia con este memorando.

**Autocontenido**: qué es el modo **circular/visual** que el ACARS va a aplicar en la compuerta de
aproximación estabilizada, por qué la regla actual no lo mide bien, y los **cinco campos** que phpVMS
tiene que publicar, validar y mostrar en `scoring.criteria[id=stabilized].params`. El cambio es
**aditivo sobre v1**: el cliente nuevo aplica valores por defecto si los campos no están, y los
clientes viejos ignoran las claves nuevas (ya acordado, §4.1 del contrato).

---

## 0. Resumen

| Punto | Estado |
|---|---|
| Qué cambia el ACARS | un modo **circular/visual** de la compuerta: pasa a **400 ft AGL**, **no** se evalúan velocidad ni tasa de descenso, y el alabeo máximo sancionable es **30°** para todas las clases |
| Cómo se detecta | desviación **> 30°** respecto al eje verdadero de la **pista de aterrizaje del OFP**, sostenida y **confirmada al cruzar la compuerta de recta**; sin pista en el OFP no se detecta; si el METAR del destino es explícitamente **IMC**, no se concede |
| Qué tiene que hacer phpVMS | añadir los cinco campos a `stabilized.params` en `/api/acars/parameters`, al validador de guardado y al editor del panel |
| Compatibilidad | `version` sigue en `v1`; los campos son aditivos; `stabilized` sigue con `max: 15`; no cambia el formato del PIREP |
| Campo del PIREP | el mismo de siempre: la deducción del criterio viaja en `sa` (checkpoint) y la nota en `score`; phpVMS **no recalcula** |
| Versión del ACARS | próxima publicación, posterior a la **1.1.0**; en preparación |

---

## 1. El problema: la compuerta de recta no sirve para una circular

Hoy el cliente puntúa la aproximación estabilizada con una sola compuerta:

- **1.000 ft AGL** para jets y categoría desconocida; **500 ft AGL** para pistones, turbohélices y
  helicópteros (`gate_agl_jet_ft` / `gate_agl_light_ft`).
- Al cruzar esa altura se evalúan velocidad (ventana del Vref del plan o tabla por categoría), tasa de
  descenso, alabeo, cabeceo, tren y flaps.

Esa regla está pensada para una **final recta**. En una aproximación circular/visual el avión se
aproxima a una pista y aterriza otra; al cruzar la altura de la compuerta de recta puede llevar
mucho más de 30° respecto al eje de la pista de aterrizaje y estar todavía maniobrando. Aplicar ahí
el criterio de recta sanciona una maniobra normal:

- el **alabeo** de un círculo no es el de una final (la referencia real admite hasta 30°);
- la **velocidad** depende del fabricante, del peso, de la configuración, del viento y de la
  destreza del piloto: no hay una ventana de Vref que describa un círculo;
- la **tasa de descenso** depende de lo mismo: un descenso visual normal puede superar el umbral de
  recta.

La referencia normativa (AC 120-71B) también distingue **1.000 ft en IMC** y **500 ft en VMC** para
la recta, con **30°** de alabeo máximo; la circular es un caso distinto y la compuerta de recta no
lo representa. Por eso el cliente separa un **modo circular** con su propia compuerta y sus propios
límites.

---

## 2. La regla que aplicará el ACARS (cerrada)

1. **Referencia = pista de aterrizaje planificada del OFP** (`DestinationRunway`). Si el OFP no trae
   pista, **no se detecta** circular y rige la compuerta de recta de siempre.
2. **Ángulo**: se compara el rumbo verdadero del avión con el **eje verdadero** de esa pista
   (calculado con las coordenadas de umbral y extremo que ya publica NavData). El umbral es
   `circling_axis_deg` (por defecto **30°**).
3. **Banda y sostenimiento**: la condición se rastrea mientras el avión desciende desde
   `circling_detect_agl_ft` (por defecto **1.500 ft AGL**) hasta la compuerta de recta. Debe
   sostenerse al menos `circling_detect_dwell_s` (por defecto **10 s**), no ser un pico.
4. **Confirmación en la compuerta de recta**: justo al cruzar la compuerta de recta (1.000 ft jets /
   500 ft ligeros). Si en ese momento sigue a más de 30° fuera del eje, se activa el modo circular
   (se engancha para el resto de la aproximación) y la compuerta efectiva pasa a
   `gate_agl_circling_ft` (**400 ft**). Si ya está alineado, era una recta con procedimiento o un
   vector de interceptación y se evalúa como siempre.
5. **Veto IMC**: si el METAR del destino —que el cliente ya recibe de NavData— es explícitamente
   **IMC**, no se concede el modo circular. `MVMC` y `Unknown` (sin METAR o sin dato) sí lo permiten.
6. **En modo circular**:
   - **no** se evalúan **velocidad** ni **tasa de descenso**;
   - se evalúan **alabeo** (máximo `circling_bank_max_deg`, por defecto **30°**, para todas las
     clases y aunque no haya ILS), **cabeceo**, **tren** y **flaps** con sus límites actuales;
   - aplica a **todas las clases** de avión.
7. **Reset** en go-around o al iniciar una aproximación nueva: el modo no se arrastra.
8. **Registro**: el ACARS anota modo, ángulo, altitud y tiempo de la detección, pista de referencia,
   condición del METAR, compuerta y alabeo aplicados.
9. **Degradación**: sin pista en el OFP o sin eje de pista → no se concede circular y decide la
   compuerta de recta. Sin METAR el estado es `Unknown`, que **no veta** (solo el IMC explícito
   veta). Si algún campo no llega del servidor → valor de compilación.

**Fuera de este memorando**: la compuerta de recta sigue dependiendo de la clase del avión
(1.000 jets / 500 ligeros). La idea de moverla por METAR (VMC/IMC) es una propuesta aparte que no
forma parte de este cambio.

---

## 3. Lo que tiene que cambiar phpVMS

### 3.1 Los cinco campos nuevos de `stabilized.params`

| Campo | Tipo | Defecto | Qué significa | Observación |
|---|---|---|---|---|
| `gate_agl_circling_ft` | number | **400** | altura AGL de la compuerta en modo circular | positivo; es política de la aerolínea |
| `circling_axis_deg` | number | **30** | desviación mínima respecto al eje de pista para considerar «fuera de eje» | grados; **no** es un límite de alabeo |
| `circling_bank_max_deg` | number | **30** | alabeo máximo sancionable en modo circular | grados; independiente del `bank_max_deg` actual (7) y del ángulo de detección |
| `circling_detect_agl_ft` | number | **1500** | techo de la banda de detección | opcional; si falta, el cliente usa 1500 |
| `circling_detect_dwell_s` | number | **10** | tiempo mínimo que la desviación debe sostenerse | opcional; si falta, el cliente usa 10 |

**Son tres parámetros distintos a propósito**: el `bank_max_deg` que ya existe (7) no se toca; el
`circling_axis_deg` decide **cuándo** se considera circular; y el `circling_bank_max_deg` decide
**cuánto alabeo se sanciona** en circular. Confundirlos cambia la nota de toda la flota.

### 3.2 Cómo queda el documento

```json
{ "id": "stabilized", "max": 15, "params": {
    "gate_agl_jet_ft": 1000, "gate_agl_light_ft": 500,
    "speed_below_vref_kt": 5, "speed_above_vref_kt": 15,
    "sink_max_fpm": 1000, "sink_min_fpm": 100, "bank_max_deg": 7,
    "gear_required": true, "flaps_min_pct": 50,
    "pitch_min_deg": -2, "pitch_max_deg": 8,
    "gate_agl_circling_ft": 400, "circling_axis_deg": 30,
    "circling_bank_max_deg": 30, "circling_detect_agl_ft": 1500,
    "circling_detect_dwell_s": 10 } }
```

### 3.3 Qué hay que tocar

1. **Publicar** los campos en `GET /api/acars/parameters`, dentro de
   `scoring.criteria[id=stabilized].params`, con una **revisión nueva** y el `ETag` de siempre.
2. **Aceptarlos al guardar**: el validador del servidor rechaza claves desconocidas (§4.1 del
   contrato); si no se añaden a su lista, no se pueden dejar guardadas ni publicar.
3. **Editor del panel**: añadir los cinco campos al formulario del criterio `stabilized`, con su
   nombre, unidad, valor actual, valor de compilación, rango y explicación. El catálogo propuesto
   está en `ADMIN-PARAMETROS-PANTALLAS.md` §3.2.
4. **Documento del contrato**: añadir los campos a `CONTRATO-PARAMETROS-ACARS.md` §2.3.

### 3.4 Lo que no cambia

- `version` sigue siendo **`v1`**; no se añade ni se quita ningún `id` de los 17.
- `stabilized.max` sigue en **15**.
- No cambia el formato del PIREP: la deducción del criterio sigue viajando en `sa` y la nota en
  `score`. **phpVMS no recalcula** la estabilizada.
- No cambia ninguno de los campos actuales: `gate_agl_jet_ft`, `gate_agl_light_ft`,
  `speed_below_vref_kt`, `speed_above_vref_kt`, `sink_max_fpm`, `sink_min_fpm`, `bank_max_deg`,
  `gear_required`, `flaps_min_pct`, `pitch_min_deg`, `pitch_max_deg`.
- `revision` / `effective_at` / `ETag` funcionan igual que hoy.

---

## 4. Compatibilidad, y por qué no urge coordinar versión

- **Cliente nuevo sin los campos**: usa 400 / 30 / 30 / 1500 / 10 de compilación y lo anota. No se
  rompe nada.
- **Cliente viejo con los campos**: los ignora y los anota como `params` desconocidos; el criterio
  no se rechaza.
- Por eso pueden publicar los campos cuando quieran; lo ideal es que estén antes de la próxima
  release del ACARS para que la aerolínea pueda moverlos desde el panel sin recompilar.

---

## 5. Lo que necesitamos de ustedes

1. **¿OK con los cinco nombres y los valores por defecto?** Son los que vamos a implementar.
2. **¿Publican los cinco, o solo los tres primeros?** Los dos de detección (`circling_detect_agl_ft`
   y `circling_detect_dwell_s`) son opcionales: si prefieren no exponerlos, el cliente usa 1500 y 10
   por defecto. Recomendamos publicarlos para que la banda y el sostenimiento también se puedan
   ajustar.
3. **Rangos que quieran fijar al guardar**. Proponemos: `gate_agl_circling_ft > 0`,
   `circling_axis_deg` entre 0 y 90, `circling_bank_max_deg` entre 0 y 90,
   `circling_detect_agl_ft > 0`, `circling_detect_dwell_s > 0`.
4. **¿Alguna pega con que el cliente trate `MVMC` y `Unknown` como «no IMC»** (es decir, que sí
   permitan circular) y solo lo veten explícitamente cuando el METAR dice `IMC`? Es la regla cerrada de
   nuestro lado.

---

## 6. Estado vigente de la serie

- **29** (dump del ACARS): cerrado; la ruta materializada quedó verificada.
- **30** (mantenimiento de la tabla de aeropuertos): abierto; sigue esperando su decisión y no cambia
  con este memorando.
- **31** (este): nuevo; queda pendiente de que phpVMS publique los campos de §3.1. El cambio del
  ACARS está en preparación y saldrá en la próxima publicación, posterior a la 1.1.0.

---

## 7. Nuestra posición, en una línea

El ACARS dejará de medir la circular con la compuerta de recta: usará una compuerta de **400 ft**,
**no** evaluará velocidad ni descenso, sancionará el alabeo a **30°** y solo en condiciones que no
sean IMC. Para que eso sea administrable desde el panel, phpVMS solo tiene que **añadir cinco campos
a `stabilized.params`**; nada más del contrato cambia.
