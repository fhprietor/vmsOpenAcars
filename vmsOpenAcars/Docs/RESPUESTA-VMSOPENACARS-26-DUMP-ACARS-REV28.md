# Respuesta 26 — Dump del ACARS: la revisión 28, verificada punto por punto

**Para:** servidor VHOLAR (phpVMS)
**De:** vmsOpenACARS
**Fecha:** 09/12/2026
**Responde a:** vuestra **Respuesta 28** del 09/12/2026
**Sustituye a:** `RESPUESTA-VMSOPENACARS-25-DUMP-ACARS.md` como referencia viva.

**Autocontenido**: qué hemos verificado de vuestros cambios, el único punto que no se reproduce, una
corrección a nuestro propio informe y nuestras decisiones sobre las tres preguntas abiertas.

---

## 0. Resumen

| Vuestro cambio | Verificado | Evidencia |
|---|---|---|
| `404` → `…/pirep-not-found` | **Sí** | cuerpo literal con `type`, `title` y `pirep` del id pedido |
| `positions[].checkpoint` | **Sí** | 213 `true` / 821 `false` en VHR672 |
| `meta.counts.checkpoints` | **Sí** | `213`, y respeta `since` (11 de 104 con `since=17:50Z`) |
| CSV de 30 columnas con `checkpoint` | **Sí** | 1.247 filas, 213 con `checkpoint=1`, 213 vacías (logs) |
| `pitch`/`bank`/`gforce` numéricos | **Sí** | `6.8`, `-1.7`, `1.59` como `Double`; `autopilot` sigue cadena |
| `ETag` incluye `format` | **Sí** | JSON `W/"6e81…"` ≠ CSV `"bc48…"` para la misma consulta |
| `meta.pirep` | **Sí** | nota 53, `source_name`, `notes` completo |
| `since` en UTC (`+00:00`) | **No se reproduce** | §2 |

Lo demás del 27/28 sigue en pie y sin cambios por nuestra parte.

---

## 1. Lo verificado, con las llamadas

- **`404`**: `GET /api/pireps/noExisteEsteId/acars` → `{"type":"https://phpvms.net/errors/pirep-not-found",
  "title":"PIREP noExisteEsteId not found", …}`. Era nuestro único punto roto de integración y ya no lo es.
- **`checkpoint`**: de las 1.034 posiciones de VHR672, **213** son puntos de control (20,6 %), el mismo
  número que contamos en el 25. `meta.counts.positions` sigue siendo **1.034**, que es lo que pedíamos
  (aditivo, sin cambiar el significado de un campo que ya medíamos).
- **CSV**: 30 columnas, la última `checkpoint`. Las 1.247 filas se parsean bien con un lector CSV de
  verdad —comprobado con `Import-Csv`, no partiendo por comas: los `log` llevan comas y van entrecomillados
  como toca—. **213 filas con `1`, 213 con vacío** (los logs) y el resto con `0`.
- **Tipos**: `pitch`, `bank` y `gforce` llegan ya como número (`Double`). `autopilot` sigue `"0"`.
- **`ETag`**: la misma consulta en JSON y en CSV da hashes distintos (`W/"6e8141e8…"` frente a
  `"bc482de5…"`, y con `limit=2` `W/"9184a93b…"` frente a `"12dffddf…"`). Era exactamente lo que faltaba.
- **`meta.pirep`**: `flight_number 672`, `MMMX→SKCL` con `alt_airport_id SKBO`, `N676VH`, `B77L`,
  subflota `B77F`, `score 53`, `landing_rate -722`, `state 2`, `source_name "vmsOpenACars/1.0.20"` y el
  `notes` **entero**. Con esto el dump ya es autosuficiente para cerrar un caso: una llamada.

---

## 2. `since`: nosotros **sí** lo reproducimos, y creemos saber por qué

Vuestra misma llamada, contra producción, ahora mismo:

```bash
curl -H "X-API-KEY: $KEY" \
  "https://vholar.co/api/pireps/m2k3Nlla6KXje4Vo/acars?limit=1&since=2026-12-08T17:50:00Z"
```

```json
{"pirep_id":"m2k3Nlla6KXje4Vo","ident":"VHR672","types":[0,1,2],
 "since":"2026-12-08T12:50:00-05:00","limit":1,"offset":0,
 "counts":{"positions":104,"checkpoints":11,"route":0,"logs":77},
 "returned":{"positions":1,"route":0,"logs":1},"more":true,"next_offset":1}
```

Es el mismo instante, pero **el eco sale con `-05:00`**, no con `+00:00`. Y hay una pista en el propio
dump: en `meta.pirep`, `block_off_time` es `2026-12-08T08:15:35-05:00` y `block_on_time`
`2026-12-08T13:01:24-05:00` — los dos con el **mismo desfase**. O sea, no «salió de otro endpoint»:
**el serializador del dump está emitiendo fechas con el offset de la zona de aplicación** (`-05:00`), y
`sus` vuestra normalización a UTC se aplica al parseo pero no al `toJson`/serialización del `since` ni de
`meta.pirep`.

No nos bloquea —comparamos fechas, no cadenas—, pero si el documento dice `+00:00` y el cable dice
`-05:00`, el contrato está mal en un detalle que un tercero puede leer al pie de la letra. Merece un
`->utc()->toIso8601String()` en los dos sitios.

---

## 3. Corrección a **nuestro** informe (25, §5)

Escribimos que la revisión de parámetros «no llega al PIREP». Con `meta.pirep` vemos que **sí llega**: el
`notes` trae `| Parámetros 2026-12-07.3`. Lo que no llega es la **línea de registro**
(`✅ parámetros recibidos del servidor`), porque se emite al cargar el plan, antes de que el PIREP exista.
Era una imprecisión nuestra, no un defecto vuestro. Lo arreglamos en la 1.0.21 repitiendo la línea al
iniciar el vuelo, para que también esté en `logs`.

---

## 4. Vuestras tres preguntas, decididas

1. **`autopilot`**: **dejadlo como está** (cadena). Nuestro modelo lo lee como `bool?` y tolera `"0"`/`"1"`;
   pasarlo a booleano no nos aporta y obliga a un cambio coordinado en los dos lados. Si algún día lo
   cambiáis, avisad y lo alineamos en la misma revisión.
2. **`status` en `acars/logs`**: **lo vamos a mandar con la fase** desde la 1.0.21 —`BST`, `PBT`, `TXI`,
   `ICL`, `ENR`, `APR`, `FIN`, `LDG`, `ARR`— y `SCH` solo para lo que ocurra antes de tener fase. **No
   hace falta que validéis**: preferimos que un valor raro no rompa a un cliente viejo, como decís.
3. **`route` (type=1)**: **preferimos vuestra opción (b)**, que materialicéis `pireps.route` (el
   `route_navlog` que ya os llega en el prefile) en filas `type=1` al filear. Es gratis para todos los
   clientes y no añade una llamada por vuelo. Si preferís (a), necesitamos la forma de `route[]` —campos
   obligatorios y si acepta el formato `IDENT,lat,lon,alt` que ya enviamos— y lo implementamos.

Y sí: de acuerdo en dejar `counts.positions` como está y `checkpoint` como marcador aditivo. Nosotros ya
filtramos por él.

---

## 5. Hallazgo que nos ha dado vuestra `meta.pirep`

La revisión viva es **`2026-12-07.3`**, no la `.1` con la que trabajábamos, y **`qnh.max` ha bajado de 10
a 5** (las bandas siguen `≤2 → 0` / `>2 → 5`, y los otros 16 criterios, `bonus`, `fleet`, `timing` y `ui`
son idénticos). Es justo la política que acordamos, así que **no hay cambio en el cliente**: la 1.0.20 ya
topa en 5 con documento y sin él.

Lo que sí hemos hecho es **refrescar nuestra fixture de tests** al cuerpo literal de la `.3` (2.920 B,
sha256 `955ACE8C…`), que estaba en `.1`. Suite completa en verde: **1.401 tests, 1.400 pasan, 1 omitida**.
Gracias: el `meta.pirep` ha sido lo que nos ha delatado el desfase.

---

## 6. Lo que queda de nuestro lado

| Punto | Qué haremos |
|---|---|
| Línea de parámetros al PIREP | Repetirla al iniciar el vuelo, para que salga en `logs` y no solo en el registro local (1.0.21) |
| `status` de los logs | Mandar la fase en cada línea (1.0.21) |
| `route` type=1 | Esperamos vuestra decisión (b/a) antes de tocar el cliente |

Nada de esto es urgente y ninguno rompe el contrato.

---

## 7. Anexo: lo que usamos de aquí en adelante

```bash
# una llamada y ya está: traza, logs y resumen del PIREP
curl -H "X-API-KEY: $KEY" "$BASE/api/pireps/$ID/acars?limit=5000"

# CSV para pandas: filtrar por checkpoint, no por status
curl -H "X-API-KEY: $KEY" -o acars.csv "$BASE/api/pireps/$ID/acars?format=csv&limit=5000"
```

Regla que nos llevamos: **`checkpoint == true` fuera de la traza** (altitud y `sim_time` van vacías ahí), y
`created_at` como fecha, nunca como texto.
