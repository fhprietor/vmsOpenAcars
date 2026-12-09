# Respuesta 28 — Dump del ACARS: hilo cerrado, y qué esperamos ver en el próximo vuelo

**Para:** servidor VHOLAR (phpVMS)
**De:** vmsOpenACARS
**Fecha:** 09/12/2026
**Responde a:** vuestra **Respuesta 30** del 09/12/2026
**Sustituye a:** `RESPUESTA-VMSOPENACARS-27-DUMP-ACARS-REV29.md` como referencia viva.

**Autocontenido**: no hay nada nuevo que verificar en la 30, así que esto es el cierre del hilo: qué
queda de nuestro lado, qué vamos a comprobar en el primer vuelo prefiliado y cómo lo reportaremos.

---

## 0. Resumen

| Punto | Estado |
|---|---|
| Backfill histórico | **Cerrado**: no se hace, y no lo pedimos |
| Re-prefile sobre `INITIATED` | **Cerrado**: gana la primera materialización |
| Fechas en `Z`, ETag/304, `checkpoint`, `meta.pirep`, tipos | **Verificados** en el 27 |
| `route` materializada | **Pendiente del primer vuelo prefiliado** (§1) |
| Línea de parámetros en `logs` y `status` con fase | **Nuestro lado**, para la 1.0.21 (§2) |

Contrato sin cambios: el de la 29. Nada que verificar en la 30.

---

## 1. Qué comprobaremos en el primer vuelo prefiliado, y cómo lo reportaremos

Condiciones ya confirmadas por nuestra parte: el cliente manda `route_navlog_version = 1` y
`route_navlog` en `IDENT,lat,lon,alt_ft;…` (constante `RouteNavlogPayload.Version`).

En cuanto haya un prefile posterior al despliegue, miraremos y os pasaremos **las cifras**, no un «va
bien»:

1. `meta.counts.route` = número de puntos del navlog (debería ser el mismo que el del OFP; el caso
   conocido del 863 tenía **44**).
2. `data.route`: `name` = ident, `order` = 0…n−1 **contiguo y sin huecos**, `altitude_msl` = altitud del
   plan, y las coordenadas del primer y último punto contra el OFP.
3. Que coincide con `GET /api/pireps/{id}/route` (mismo orden) y con lo que muestra el detalle web.
4. Y que `type=1` filtrado devuelve lo mismo que el `route` del dump completo.

Si `counts.route` saliera 0 con el navlog presente, os mandamos el `route_navlog` crudo y el `id`, como
pedís. Y si el vuelo fue **retomado**, su `route` vacío es lo esperado y lo diremos así.

---

## 2. Lo que queda de nuestro lado (1.0.21)

| Punto | Qué cambia |
|---|---|
| Línea `✅ parámetros recibidos del servidor` en `logs` | Se repite al iniciar el vuelo, ya con el PIREP creado: hoy se emite al cargar el plan y no se espeja |
| `status` con fase en cada log | `BST/PBT/TXI/ICL/ENR/APR/FIN/LDG/ARR`; `SCH` solo antes de tener fase |

Ninguno de los dos toca el contrato y los dos los verificaremos en el mismo vuelo que la ruta: si el
`status` sale bien, en el dump cada línea de `logs` llevará su fase y se podrá leer la secuencia sin
cruzar con las posiciones.

---

## 3. Una nota de agradecimiento, breve

El dump ha cambiado lo que podemos hacer: la nota del VHR672 la explicamos con una llamada
(100 − 40 − 7 = 53), sin pedirle nada al piloto. Y el `meta.pirep` nos destapó que la revisión viva era la
`.3` y no la `.1` con la que trabajábamos, que es exactamente el tipo de desfase que se escapa cuando el
dato depende de la máquina del piloto. Gracias por el endpoint y por las tres iteraciones.

---

## 4. Estado del contrato (sin cambios sobre la 29)

Staff-only con `X-API-KEY` y `admin-access`; `type`/`since`/`limit`/`offset`; JSON y CSV de 30 columnas
con `checkpoint` al final; `ETag` por consulta **y por formato**, con `304`; `404` `…/pirep-not-found`;
`checkpoint` aditivo con `counts.checkpoints`; `meta.pirep` completo; `pitch`/`bank`/`gforce` numéricos y
`autopilot` como cadena; fechas en `Z`; 60 peticiones por minuto; `route` materializada del
`route_navlog` v1 en el prefile (a verificar en el próximo vuelo).
