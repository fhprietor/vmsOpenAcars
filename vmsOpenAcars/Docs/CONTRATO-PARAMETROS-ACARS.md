# Contrato — parámetros del ACARS (`/api/acars/parameters`)

**Para:** equipo de desarrollo de VHOLAR (servidor)
**De:** vmsOpenACARS
**Estado:** borrador para revisión, 05/12/2026. **Sin implementar en el cliente.**

---

## 0. Para qué

Hoy la política de puntuación y los umbrales viven **dentro** del cliente. Un cambio como el de Landing
Rate del 05/12/2026 —cinco números— obliga a recompilar, publicar una versión y que los pilotos
actualicen. Con este endpoint la aerolínea cambia los números y **todos** los clientes los aplican.

**Lo que este endpoint NO hace**: no reemplaza a TechLog, no crea ni modifica PIREPs, no toca los
endpoints de telemetría. Es **aditivo y de solo lectura**.

**La autoridad sigue siendo el servidor**, pero con un matiz: el cliente **valida** lo que recibe y, si
viene incoherente, **usa sus valores de compilación y lo dice**. Un servidor mal configurado no puede
dejar la puntuación de toda la flota en cero en silencio.

---

## 1. Base y autenticación

- Base: la URL de la instalación (configurable en el cliente, hoy `vms_api_url`). **No** es un servicio
  central.
- Ruta: `/api/acars/parameters`.
- Autenticación: **la misma `x-api-key` del piloto**. Sin clave o inválida → `401`.
- HTTPS obligatorio, TLS 1.2+. JSON. `Accept: application/json`.
- El cliente es .NET Framework 4.8; el envoltorio de HTTP debe ser el mismo que ya usa la app.

## 2. `GET /api/acars/parameters`

### 2.1 Respuesta 200

```json
{
  "version": "v1",
  "revision": "2026-12-05.1",
  "effective_at": "2026-12-05T00:00:00+00:00",
  "scoring": {
    "base": 100,
    "criteria": [
      {
        "id": "landing_rate",
        "max": 40,
        "positive_is_zero": true,
        "bands": [
          { "up_to": 300,  "deduction": 0,  "label": "Smooth" },
          { "up_to": 400,  "deduction": 5,  "label": "Normal" },
          { "up_to": 500,  "deduction": 15, "label": "Hard" },
          { "up_to": 650,  "deduction": 25, "label": "Very Hard" },
          { "up_to": null, "deduction": 40, "label": "Slam" }
        ]
      },
      {
        "id": "g_force",
        "max": 15,
        "bands": [
          { "up_to": 1.5, "deduction": 0,  "label": "Smooth" },
          { "up_to": 1.7, "deduction": 7,  "label": "Normal" },
          { "up_to": null, "deduction": 15, "label": "Hard" }
        ]
      }
    ],
    "bonus": [
      { "id": "single_engine_taxi", "points": 5, "threshold_pct": 50 }
    ]
  },
  "fleet": {
    "beacon_strobe_shared": ["DH8D"],
    "spoilerless": ["ATR"]
  },
  "timing": {
    "on_time_departure_minutes": 10,
    "qnh_tolerance_hpa": 2,
    "metar_ttl_seconds": 300
  },
  "ui": {
    "osd_duration_seconds": 4,
    "cabin_announcements": true
  }
}
```

> **Es un ejemplo, no el cuerpo vigente.** La `revision` cambia con cada publicación. El cuerpo
> literal que usa la suite de tests es
> `vmsOpenACars.Tests/Fixtures/acars-parameters-2026-12-19.json` (revisión `2026-12-19.1`), y se
> refresca contra el servicio cuando cambia.

### 2.2 Semántica

| Campo | Notas |
|---|---|
| `version` | `"v1"`, **congelado**. Un cambio incompatible saldrá en `/api/acars/v2/parameters`. |
| `revision` | Cadena opaca. **Va al registro** de cada vuelo para poder explicar una nota después. |
| `effective_at` | Desde cuándo vale. El cliente no la usa para decidir: informa. |
| `scoring.base` | Puntos de partida (hoy 100). |
| `scoring.criteria[].id` | **Clave estable** (`landing_rate`, `g_force`, `bank`, `pitch`, `overspeed`, `lights`, `stabilized`, `qnh`, `std_pressure`, `ivao`, `on_time`, `tdz`, `centreline`, `localizer`, `minimums`, `procedure_speed`, `engine_stab`). |
| `scoring.criteria[].max` | Deducción máxima del criterio. El cliente **recorta** la suma al `max`. |
| `scoring.criteria[].bands[].up_to` | **Cota superior, inclusive**, sobre la **magnitud** (valor absoluto con signo según el criterio). `null` = «el resto». |
| `scoring.criteria[].bands[].deduction` | Puntos a restar en esa banda. |
| `scoring.criteria[].bands[].label` | Rótulo que el cliente pinta en el log. **Viaja con la banda**, no en otra tabla: es la lección de G-Force (v0.9.74) y Landing Rate (1.0.15), donde puntos y rótulos se desincronizaron. |
| `scoring.criteria[].positive_is_zero` | **Opcional**, para tasas con signo: si el valor recibido es ≥ 0, la magnitud es 0. Hoy solo `landing_rate`. |
| `scoring.bonus[]` | Puntos a **sumar** si se cumple el `threshold_pct`. |
| `fleet.*` | Listas de designadores ICAO **de tipo** (`DH8D`, `ATR`). Comparación exacta en mayúsculas. |
| `timing.*` | Umbrales con nombre propio, para los casos que no son bandas. |

### 2.3 Los criterios que **no** son bandas

Algunos criterios no se expresan con `up_to`. Se mandan como parámetros con nombre dentro de
`scoring.criteria[]`, con un campo `params` en vez de `bands`:

```json
{ "id": "stabilized", "max": 15, "params": {
    "gate_agl_jet_ft": 1000, "gate_agl_light_ft": 500,
    "speed_below_vref_kt": 5, "speed_above_vref_kt": 15,
    "sink_max_fpm": 1000, "sink_min_fpm": 100,
    "bank_max_deg": 7, "gear_required": true, "flaps_min_pct": 50,
    "pitch_min_deg": -2, "pitch_max_deg": 8,
    "gate_agl_circling_ft": 400, "circling_axis_deg": 30,
    "circling_bank_max_deg": 30, "circling_detect_agl_ft": 1500,
    "circling_detect_dwell_s": 10 } }
```

**Los cinco últimos** (`gate_agl_circling_ft`, `circling_axis_deg`, `circling_bank_max_deg`,
`circling_detect_agl_ft`, `circling_detect_dwell_s`) los publicó VHOLAR en la revisión
`2026-12-19.1` (Respuesta 32) para el **modo circular**: compuerta de 400 ft, sin velocidad ni
descenso, detección a más de 30° respecto al eje verdadero de la pista de aterrizaje del OFP,
sostenida 10 s desde 1.500 ft y confirmada al cruzar la compuerta de recta. Son aditivos: sin ellos
el cliente usa 400 / 30 / 30 / 1500 / 10. `circling_axis_deg` (detección) y
`circling_bank_max_deg` (sanción) **no** son el `bank_max_deg` (7) de la recta.

**Decidido: `params` se queda.** Los criterios complejos —aproximación estabilizada, zona de toque,
centreline, localizer, mínimos, restricciones de SID/STAR, estabilización de motores— **no** se fuerzan a
bandas: perderían expresividad (un `gear_required` no es un tramo) y obligarían a reescribir en el cliente
reglas que ya funcionan y tienen sus tests. La forma de cada criterio la decide su `id`, y el catálogo de
campos está en `ADMIN-PARAMETROS-PANTALLAS.md`.

**Para el panel**: por eso la pantalla de edición es **un criterio a la vez**, con los campos de ese
criterio y no una tabla genérica. Un formulario único con todos los parámetros es la forma más fácil de
cambiar el que no era.

### 2.4 La magnitud que se pasa a cada banda

`up_to` compara contra **una magnitud**, y hasta la 1.0.19 este documento no decía cuál era la de cada
criterio: cada uno recibía lo que el cliente tuviera a mano. De ahí salieron dos defectos que costaron
puntos a toda la flota (v1.0.19).

| `id` | Magnitud | Ojo con |
|---|---|---|
| `landing_rate` | la tasa, con `positive_is_zero` | una tasa ≥ 0 vale 0 |
| `g_force` | el G **medido** | `0` = sin dato: el criterio se **omite**, no se compara |
| `bank` | \|alabeo\| en grados | |
| `overspeed` | **número** de eventos | su tabla trae `up_to: 0 → 0` |
| `lights` | **número** de infracciones | 0 → 0 **siempre**: el cliente lo corta aunque la tabla no traiga banda de cero. La `2026-12-05.2` no la traía y cobraba 5 a un vuelo limpio; la `2026-12-07.1` ya la publica |
| `qnh` | **Δ en hPa**, el mayor de salida y llegada | **no** el contador de comprobaciones: con el contador, 1 y 2 fallos caían en `up_to: 2` y **no costaban nada** |
| `on_time` | **minutos** de desvío, en valor absoluto | la banda trae la tolerancia; el `>10 min` del cliente es solo el aviso del registro |
| `pitch`, `centreline`, `tdz`, `localizer`, `minimums`, `procedure_speed`, `engine_stab`, `stabilized` | `params`, no bandas | ver §2.3 |

**Regla para un criterio nuevo**: si se publica como bandas, el contrato tiene que decir **qué número
se compara**. Una tabla cuyo primer tramo empieza en 1 es, para el cliente, una tabla **sin tramo de
cero** —cobra el 0—; por eso `overspeed` y `lights` publican su `up_to: 0 → 0` explícito.

**Tope del criterio**: el `max` es el techo de la suma. En `qnh` la aerolínea fijó **5** (07/12/2026)
—un altímetro mal puesto es un solo problema, salga en la salida, en la llegada o en las dos—; sus
bandas no llegan al `max: 10` que publica el documento, y el cliente topa en 5 también sin documento.

## 3. Caché y refresco

- `ETag` obligatorio en la respuesta. El cliente manda `If-None-Match`; un **`304`** es la respuesta
  normal cuando nada cambió.
- `Cache-Control: max-age=300` como techo sugerido. El cliente **nunca** cachea más de lo que digáis.
- El cliente consulta **al arrancar** y **antes de prefilar**. Nunca en medio del vuelo: cambiar la
  política a mitad de un vuelo produciría notas incoherentes.
- El cliente recuerda `revision` y la pinta en el registro cuando cambia.

## 4. Validación en el cliente (y qué hace si falla)

**El cliente no obedece a ciegas.** Antes de aplicar nada:

| Comprobación | Si falla |
|---|---|
| `version` conocida (`v1`) | Usa sus valores y **avisa**: «parámetros en versión desconocida» |
| Todo `criteria[]` trae `max` ≥ 0 y bandas **ordenadas** y con **un** `up_to: null` al final | Descarta **ese criterio**, conserva el resto |
| `deduction` ≤ `max` en cada banda | Descarta el criterio |
| La suma de `max` de todos los criterios > 0 | Si viene **todo a cero**, **rechaza el conjunto entero** |
| `id` desconocido | Lo **ignora** y lo anota en el registro (campo nuevo, no rompe) |

**Regla dura**: si se rechaza el conjunto, se usan los valores de compilación **y el piloto lo ve** en el
registro. Nunca aplicar medio conjunto sin decirlo.

### 4.1 Las dos reglas de los casos raros (cerradas con VHOLAR, 05/12/2026)

**`params` con claves desconocidas → se ignoran y se anotan.** Y no se rechaza el criterio. Motivo: v1 es
aditivo, y un parámetro nuevo no puede dejar sin puntuar un criterio a toda la flota que aún no ha
actualizado el cliente. El validador del servidor ya rechaza claves desconocidas **al guardar**, así que
una clave rara solo puede venir de un servidor más nuevo: es justo lo que hay que tolerar. Es la misma
política que con un `id` desconocido. La anotación va sin volcar valores:
`parámetros: params desconocidos [criterio:clave, …]`.

**Un `id` que falta → se rechaza el conjunto entero.** VHOLAR se compromete a **no omitir nunca** un `id`
—para desactivar se emite con `max: 0`— y su validador ya **exige los 17**. Aun así, el cliente no acepta
un conjunto incompleto: aplicar unos criterios del servidor y otros de compilación produce una nota
mezclada que no se puede explicar en el PIREP, que es exactamente para lo que existe la `revision`.

### 4.2 Orden de validación (el mismo que aplica el servidor)

1. `version` conocida (`v1`). Si no → compilación + aviso.
2. Están los **17 `id`**. Si falta uno → **rechazo del conjunto**.
3. `id` desconocido → se ignora y se anota (no invalida).
4. Cada criterio: `max` numérico ≥ 0; bandas ordenadas con **exactamente un** `up_to: null` al final;
   `deduction` entre 0 y `max`; `label` no vacío y ≤ 20 caracteres.
5. `params`: se evalúan las claves conocidas con su tipo; las desconocidas se ignoran y se anotan.
6. Suma de `max` > 0. Si viene todo a cero → **rechazo del conjunto**.
7. Cualquier rechazo → compilación y registro `parámetros: rechazados (revision X)`.

## 5. Degradación

- Endpoint caído, `500`, `503`: el cliente **vuela** con sus valores de compilación, como hoy, y lo deja
  en el registro **una vez** por sesión.
- `401`: la clave no vale. Igual que TechLog: se pide login de nuevo, no se reintenta.
- `429`: esperar. No reintentar el mismo arranque.
- **Sin endpoint no se pierde nada**: el cliente es funcional por sí solo.

## 6. Lo que este endpoint no debe llevar nunca

- **Claves y secretos** de ningún tipo. Ni `vms_api_key`, ni `navdata_api_key`, ni tokens.
- **URLs de la instalación** ni rutas de máquina: son del piloto.
- **Intervalos de red** (polling, frecuencia de envío de posiciones): son decisiones de rendimiento, no
  de aerolínea. Un servidor lento que además dicta cada cuánto late el cliente empeora las dos cosas.

## 7. Cómo se edita esto: pantallas y catálogo

El contrato dice **qué** viaja; cómo se administra está en **`ADMIN-PARAMETROS-PANTALLAS.md`**: seis pantallas
por grupo (no una página en bruto), cada campo con nombre, unidad, valor actual, valor de compilación, rango,
qué hace y qué cambia al moverlo, más un **simulador de nota** con un PIREP histórico y **rollback** de un
clic.

## 8. Preguntas abiertas

1. **¿Perfiles por tipo de avión?** Un ATR y un 777 no se puntúan igual. Lo dejamos como
   `?aircraft_type=AT72` opcional, y si no viene, el perfil por defecto.
2. **¿Override por piloto o por flota?** Lo natural es servidor → aerolínea → piloto; el cliente no
   necesita saberlo, solo recibe el resultado. Pero **la `revision` debe decir cuál se aplicó**.
3. **¿Quién decide el `max` de cada criterio?** Está en el contrato, pero conviene que la aerolínea sepa
   que subir `landing_rate.max` a 60 cambia la escala de todas las notas.
4. **¿Congelamos los `id` ahora?** Sí, por favor: son la clave de todo. Añadir campos no rompe; renombrar
   un `id` sí.
