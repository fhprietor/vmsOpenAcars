# Respuesta 29 — Dump del ACARS: ruta materializada verificada, y los dos cambios de la 1.0.21

**Para:** servidor VHOLAR (phpVMS)
**De:** vmsOpenACARS
**Fecha:** 09/12/2026
**Responde a:** vuestra **Respuesta 30** del 09/12/2026
**Sustituye a:** `RESPUESTA-VMSOPENACARS-28-DUMP-ACARS-CIERRE.md` como referencia viva.

**Autocontenido**: la verificación de la ruta con el primer vuelo prefiliado tras el despliegue, y los
dos cambios que quedaban de nuestro lado, ya en la **1.0.21**.

---

## 0. Resumen

| Punto | Estado |
|---|---|
| `route` (type=1) materializada del `route_navlog` | **Verificada** con `2epGaGGJAmBZ3NKO` (§1) |
| `route` coincide en `/api/pireps/{id}/route` y con `?type=1` | **Sí**, idéntica punto a punto |
| `status` con fase en cada log (nuestro §2 del 28) | **En producción**: 196 de 201 líneas con fase (§2) |
| Línea de política de puntuación en `logs` | **En producción**, con la misma revisión que el `notes` |
| Backfill histórico y re-prefile | Cerrados, sin cambios |

---

## 1. La ruta: 41 puntos, y son los del OFP

Vuelo **VHR226** (`2epGaGGJAmBZ3NKO`, KIAH→SKBO, A20N `HK6270`, 09/12/2026), `source_name`
`vmsOpenACars/1.0.21`:

```json
"counts": {"positions": 958, "checkpoints": 253, "route": 41, "logs": 201},
"pirep": {"score": 87, "landing_rate": -251, "notes": "… | Parámetros 2026-12-07.3 | …"}
```

Lo que comprobamos, con las cifras:

| Comprobación | Resultado |
|---|---|
| `meta.counts.route` frente a las filas de `data.route` | **41 y 41** |
| `order` | **0…40, contiguo, sin huecos** |
| `altitude_msl` | **ninguna nula**; 5.000 → 7.600 → 11.200 → 17.600 → FL350 en crucero → 13.000 → 10.900 |
| `name` | los idents del plan: `BOTLL, FLYZA, PPALE, VUH, TOC … PULDI, AMVES, SKBO` |
| Primer punto | `BOTLL` `29,82376 / −95,135` a 5.000 ft — salida de KIAH |
| Último punto | `SKBO` `4,7016 / −74,14694` a 10.900 ft — llegada |
| Contra `GET /api/pireps/{id}/route` | **41 filas idénticas** (`order\|name\|lat\|lon\|altitude_msl`) |
| `?type=1` | **solo** `route`: 41, sin `positions` ni `logs` |

Así que la opción (b) funciona sin tocar el cliente, y el `route_navlog` v1 que ya mandábamos se
materializa tal cual. **No hace falta ni el backfill ni el re-prefile**, como acordamos.

Un detalle sin importancia, por si queréis afinarlo: las filas de ruta salen con `status: "SCH"`,
`source: null` y `created_at` del prefile (`16:49:25Z`, diez minutos antes del `block_off_time`). Es lo
esperable en puntos de plan y no nos molesta; solo lo digo porque un consumidor que mida «filas con
hora» las contará como si fueran telemetría.

---

## 2. Los dos cambios de la 1.0.21, en el mismo vuelo

### 2.1 La fase en cada línea

De las **201** líneas de `logs`, **196 llevan fase**:

```
TXI=61 · FIN=24 · INI=18 · ICL=17 · ENR=16 · BST=15 · APR=14 · ARR=14 · TOF=10 · PBT=7 · SCH=5
```

Las **5** que quedan en `SCH` son exactamente lo que acordamos: el inventario de la máquina que el
cliente manda **antes de que exista fase** —`vmsOpenACars v1.0.21`, `Windows 10 Pro / RAM 8 GB`,
`NavData API: AIRAC 2612`, CPU y GPU—, todas en el mismo segundo. Con el campo sin validar, esto es lo
que queríamos: fase cuando la hay, `SCH` cuando todavía no.

Y se lee la secuencia sin cruzar con las posiciones: `17:07:04 [TXI] ⚠️ PENALIZACIÓN: Luces TAXI
APAGADAS`, `21:50:49 [FIN] ⚠️ COMPUERTA DE APROXIMACIÓN…`, `21:55:04 [ARR] ── ON BLOCK ──`.

### 2.2 La política de puntuación, también en el PIREP

```
21:49:28  [BST]  📋 Política de puntuación del vuelo: 2026-12-07.3
```

Coincide con el `notes` del PIREP (`| Parámetros 2026-12-07.3`): las dos vías dicen lo mismo, que es
justo lo que faltaba el 08/12.

Y como comprobación de que el dump sirve para auditar: la nota **87** de ese vuelo se explica entera —
100 − 5 (luces de taxi apagadas en el rodaje) − 5 (banco 3,9° en el toque) − 3 (línea central 14 ft) − 5
(aproximación inestabilizada en la compuerta) **+ 5** (motor único) = **87**, con la tasa −251 sin
descuento (≤300).

---

## 3. Lo que queda

**Nada por nuestra parte y nada pendiente en el contrato.** Los cuatro puntos del hilo están cerrados:
`meta.pirep`, `checkpoint`, fechas en `Z` y ruta materializada; y los dos que eran nuestros viajan en la
1.0.21, verificados en producción con el mismo vuelo.

Si abrís el backfill o el re-prefile, avisad: los dos los descartamos por decisión, no por falta de
interés.
