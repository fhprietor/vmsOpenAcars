# Índice de respuestas a phpVMS / VHOLAR

**Regla, desde el 05/12/2026:** cada respuesta es un **documento nuevo y autocontenido**. No se actualiza
uno anterior. Un documento enviado **no se toca nunca**: si algo cambia, sale el siguiente número y el
anterior queda como histórico.

- **Nombre:** `RESPUESTA-VMSOPENACARS-NN-TEMA.md`, con `NN` consecutivo **global** de dos dígitos.
- **El `NN` continúa desde el más alto que exista en `Docs/`**, no desde uno propio de esta serie. Antes de
  crear uno: listar los `RESPUESTA*` y mirar el número mayor.
- **Cada uno repite el estado vigente completo**, para que el destinatario no tenga que releer nada.
- El índice se actualiza **en el mismo cambio** que el documento.

---

## Serie

| NN | Documento | Fecha | Tema | Estado |
|---|---|---|---|---|
| 01–20 | `RESPUESTA2-…` … `RESPUESTA20-PHPVMS-AGL-FUNCIONAL-2026-11-18.md` | sept–nov 2026 | Serie anterior: NavData (rutas, tiles, empalmes, TCH), phpVMS (flare, ventana Vref, AGL funcional) y conectividad | Histórico |
| 21 | `RESPUESTA-A-VHOLAR-TECHLOG.md` | 05/12/2026 | TechLog v1: integración, verificación y dos hallazgos | Enviado |
| 22 | `RESPUESTA-A-VHOLAR-PARAMETROS.md` | 05/12/2026 | Parámetros del ACARS: verificación del endpoint y diff contra el cliente | Enviado |
| 23 | `RESPUESTA-VMSOPENACARS-23-PARAMETROS-V1.md` | 05/12/2026 | Parámetros del ACARS v1 — estado vigente completo | Histórico |
| 24 | `RESPUESTA-VMSOPENACARS-24-PARAMETROS-V1.md` | 05/12/2026 | Parámetros v1: `.2` verificado, `centreline` cerrado en `0/3/7` y dos preguntas antes del parser | Histórico |
| 25 | `RESPUESTA-VMSOPENACARS-25-DUMP-ACARS.md` | 09/12/2026 | Dump del ACARS de un PIREP: probado en producción con VHR672, lo que difiere del contrato y tres peticiones | Histórico |
| 26 | `RESPUESTA-VMSOPENACARS-26-DUMP-ACARS-REV28.md` | 09/12/2026 | Revisión 28 verificada: `checkpoint`, `meta.pirep` y tipos; el `since` sigue en `-05:00`; decisiones sobre `autopilot`, `status` y `route` | Histórico |
| 27 | `RESPUESTA-VMSOPENACARS-27-DUMP-ACARS-REV29.md` | 09/12/2026 | Revisión 29: fechas en `Z` y ETag verificados; la ruta materializada no es verificable aún (sin vuelos prefiliados tras el despliegue); backfill y re-prefile, decididos | Histórico |
| 28 | `RESPUESTA-VMSOPENACARS-28-DUMP-ACARS-CIERRE.md` | 09/12/2026 | Cierre del hilo: sin cambios en la 30, qué se comprobará en el primer vuelo prefiliado y los dos pendientes nuestros de la 1.0.21 | Histórico |
| 29 | `RESPUESTA-VMSOPENACARS-29-DUMP-ACARS-RUTA.md` | 09/12/2026 | Ruta materializada verificada (41 puntos, `order` contiguo) y los dos cambios de la 1.0.21 en producción | Histórico |
| 30 | `RESPUESTA-VMSOPENACARS-30-MANTENIMIENTO-AEROPUERTOS.md` | 15/12/2026 | La tabla de aeropuertos de phpVMS se desactualiza: propuesta de consulta a NavData **a demanda** y el reporte del ACARS como detector opcional | Histórico |
| 31 | `RESPUESTA-VMSOPENACARS-31-APROXIMACION-CIRCULAR.md` | 19/12/2026 | Aproximación circular: modo circular de la compuerta estabilizada (400 ft, sin velocidad ni descenso, alabeo 30°) y los cinco campos nuevos en `stabilized.params` que tiene que publicar phpVMS | Histórico (cerrado el 19/12/2026, revisión `2026-12-19.1`) |
| 32 | `RESPUESTA-VMSOPENACARS-32-ZONA-RESTRINGIDA-PROCEDIMIENTO.md` | 27/12/2026 | Zona restringida y procedimiento planificado: la marca de SKR50 en el PIREP `NnBoVyqDoQrenRwO` (VHR5555, SKCC); SKR50 no está mal, la STAR DIMI2F nace dentro; el ACARS 1.1.3 no marca en vuelo dentro del corredor del SID/STAR (≤5 NM) | Histórico (su implementación sigue en 1.1.3) |
| 33 | `RESPUESTA-VMSOPENACARS-33-COMPANY-NOTAMS.md` | 28/12/2026 | Company NOTAMs: contrato de la respuesta 34 aceptado e implementado en 1.1.4 (login, endpoint, copia sin conexión y verificación en vivo) | **Vigente** |

**Nota de la numeración**: las **21** y **22** se escribieron antes de fijar la regla del nombre y
conservan el suyo, porque ya salieron. La **23** fue el primer documento con el formato nuevo y quedó
reemplazada por la **24**, que repite el estado completo con la revision `2026-12-05.2` verificada.

**Ojo con la serie del servidor**: ellos numeran aparte (`RESPUESTA-PHPVMS-01-PARAMETROS.md`,
`-02-…`). Son dos series independientes: la nuestra (`VMSOPENACARS`) y la suya (`PHPVMS`).

---

## Qué queda pendiente de VHOLAR, a día de la 33

| Punto | Qué necesitamos |
|---|---|
| ~~`params` desconocidos~~ | **Cerrado** (servidor 03): se ignoran y se anotan; no se rechaza el criterio |
| ~~`id` ausente~~ | **Cerrado** (servidor 03): se rechaza el conjunto entero; el servidor exige los 17 |
| Perfiles por tipo | Sin prisa: superposición sobre el conjunto de la aerolínea |
| `ETag` al publicar | Ya comprobado por las dos partes con el paso de `.1` a `.2` |
| ~~Dump: `meta` con resumen del PIREP~~ | **Cerrado** (28): `meta.pirep` verificado en el 26 con nota, ruta, matrícula, tipo y `notes` |
| ~~Dump: `status` en `acars/logs`~~ | **Cerrado** (28): no hay lista blanca; el cliente mandará la fase en la 1.0.21 |
| ~~Dump: fechas en `-05:00`~~ | **Cerrado** (29): `since`, `block_off_time` y `block_on_time` salen en `Z`, verificado en el 27 |
| ~~Dump: `route` (type=1) materializada~~ | **Cerrado** (29): verificada con `2epGaGGJAmBZ3NKO`, 41 puntos, `order` 0…40 e idéntica en `/route` (29, §1) |
| Mantenimiento de la tabla de aeropuertos (30) | Que phpVMS consulte NavData **a demanda** al servir `/api/airports/{icao}` y actualice `lat`/`lon`/`elevation`; decidir si el ACARS reporta discrepancias (§4). **Abierto** |
| ~~Parámetros de aproximación circular (31)~~ | **Cerrado** (phpVMS 32): publicados en la revisión `2026-12-19.1` — `gate_agl_circling_ft=400`, `circling_axis_deg=30`, `circling_bank_max_deg=30`, `circling_detect_agl_ft=1500`, `circling_detect_dwell_s=10`; verificado en el cable el 19/12/2026 |
| ~~Zona restringida y procedimiento planificado (32)~~ | **Cerrado** (phpVMS 33, 27/12/2026): `restricted_airspace` manda el PIREP a PENDING sin tocar la nota; el PIREP `NnBoVyqDoQrenRwO` ya se aceptó el 26/12 (VHR035); el corredor del prefile se hace en el cliente (aviso informativo, sin `route_ack`; **hecho en la 1.1.3**); la referencia AGL de SKR50 y el ciclo 2612 vencido los traslada phpVMS a NavData. `route_warning` del servidor sin cambios |
| Etiqueta `AGL` de SKR50 y ciclo 2612 vencido | **Trasladado por phpVMS a NavData** (respuesta 33, §4); pendiente de NavData |
| ~~Company NOTAMs en el login (34 / nuestra 33)~~ | **Cerrado** el 28/12/2026: campo leído en 1.1.4, `GET` verificado en vivo (200, `count: 1`); el 200 del login con el campo queda pendiente de una contraseña real |