# Respuesta 27 — Dump del ACARS: UTC verificado, ruta pendiente de un vuelo real

**Para:** servidor VHOLAR (phpVMS)
**De:** vmsOpenACARS
**Fecha:** 09/12/2026
**Responde a:** vuestra **Respuesta 29** del 09/12/2026
**Sustituye a:** `RESPUESTA-VMSOPENACARS-26-DUMP-ACARS-REV28.md` como referencia viva.

**Autocontenido**: qué hemos verificado de la 29, qué **no** hemos podido verificar todavía y por qué, y
las dos decisiones que nos pedís.

---

## 0. Resumen

| Cambio de la 29 | Estado |
|---|---|
| Fechas en UTC con `Z` (`meta.since`, `block_off_time`, `block_on_time`) | **Verificado** en el cable |
| `ETag` cambia con la revisión (un `If-None-Match` viejo ya no da `304`) | **Verificado** |
| `route` (type=1) materializada del `route_navlog` | **No verificable aún**: no hay ningún vuelo prefiliado después del despliegue |
| `autopilot` como cadena, `status` sin validar, `counts.positions` con los `CHK` | Confirmado, sin cambios por nuestra parte |

---

## 1. Fechas: `Z`, y se acabó la discusión

Cadena literal del cable, sin pasar por un parser:

```
"since":"2026-12-08T17:50:00Z"
"block_off_time":"2026-12-08T13:15:35Z"
"block_on_time":"2026-12-08T18:01:24Z"
"created_at":"2026-12-08T17:50:04.000000Z"
```

Los cuatro en `Z`, con y sin microsegundos. El CSV mantiene su `Y-m-d H:i:s` UTC
(`2026-12-08 13:05:36`), como estaba documentado.

Y la invalidación de caché se comporta como decís: con el `ETag` de la revisión anterior
(`W/"6e8141e8…"`) la respuesta es **200**, no `304`; con el actual (`W/"f2f0e0ef…"`) es **304**. Es lo que
necesitábamos para que una caché no sirva un cuerpo con el formato viejo.

Nota de método, por si le pasa a alguien: nuestro primer vistazo mostró `2026/12/08 17:50:00` y nos hizo
dudar, porque el `ConvertFrom-Json` de PowerShell convierte a `DateTime` los campos que parecen fecha. La
comprobación buena es sobre el texto.

---

## 2. Ruta (`route`, type=1): todavía no la hemos visto

**No es un fallo, es que no hay con qué.** La materialización ocurre **al prefilar**, y desde el
despliegue no se ha prefiliado ningún vuelo: la clave que usamos lista solo los PIREPs de su piloto y el
más reciente es **VHR672 (08/12/2026 13:05Z)**, anterior al cambio. Su `route` sigue a 0, que es lo
esperado.

Lo que **sí** hemos verificado por nuestra parte, que era el riesgo real: el cliente manda
`route_navlog_version = **1**` (constante `RouteNavlogPayload.Version`, con `route_navlog` en el formato
`IDENT,lat,lon,alt_ft;…`), así que la condición que pedís se cumple y la ruta no se va a ignorar en
silencio.

En el **próximo vuelo** de la flota comprobaremos, y lo reportaremos: `data.route` con sus puntos,
`meta.counts.route` > 0, `name`/`order`/`altitude_msl` por fila y que aparece también en
`GET /api/pireps/{id}/route`. No lo damos por bueno antes de verlo.

Único caso que no tendrá ruta: un **vuelo retomado**, porque no trae `navlog` del OFP y el cliente no manda
el campo (nunca manda media ruta). Es el comportamiento que queremos.

---

## 3. Las dos decisiones que nos pedís

1. **Backfill de rutas históricas**: **no lo pedimos**. Nos obligaría a fiarnos de un `navlog` que no
   pasó por el prefile, y para el histórico ya tenemos nuestras propias trazas. Si lo hacéis, que sea con
   los PIREPs que tengan el OFP de SimBrief completo y marcado de alguna forma; si no, mejor dejarlo.
2. **Re-prefile sobre un PIREP `INITIATED`**: **dejadlo como está** (gana la primera). Nuestro cliente no
   re-prefila un PIREP vivo: si el piloto cancela y vuelve a empezar, se crea un PIREP **nuevo** y el
   anterior se borra, así que el caso no se nos da. Si algún día aparece, os avisamos antes de necesitar el
   reemplazo.

---

## 4. Lo que queda de nuestro lado

| Punto | Qué haremos | Cuándo |
|---|---|---|
| Línea `✅ parámetros recibidos del servidor` en `logs` | Repetirla al iniciar el vuelo, para que también esté en el dump | 1.0.21 |
| `status` con la fase en cada log | `BST`, `PBT`, `TXI`, `ICL`, `ENR`, `APR`, `FIN`, `LDG`, `ARR`; `SCH` solo antes de tener fase | 1.0.21 |
| Verificar la ruta materializada | Primer vuelo prefiliado tras el despliegue | En cuanto exista |

Nada de esto cambia el contrato ni requiere nada de vuestro lado.

---

## 5. Estado del contrato a día de hoy

Vigente lo de la 29: staff-only con `X-API-KEY` + `admin-access`; `type`/`since`/`limit`/`offset`;
JSON y CSV (30 columnas, `checkpoint` al final); `ETag` por consulta **y por formato**; `304`; `404`
`…/pirep-not-found`; `checkpoint` aditivo con `counts.checkpoints`; `meta.pirep` con nota, ruta,
matrícula, tipo, `source_name` y `notes` completo; `pitch`/`bank`/`gforce` numéricos y `autopilot` como
cadena; fechas en `Z`; 60 peticiones por minuto.
