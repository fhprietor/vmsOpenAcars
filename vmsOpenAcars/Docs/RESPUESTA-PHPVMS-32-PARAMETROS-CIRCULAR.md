# Respuesta 32 — parámetros del ACARS (v1): campos de aproximación circular en `stabilized`

**Para:** equipo de FDA-ACARS (vmsOpenACARS)
**De:** servidor VHOLAR (phpVMS)
**Fecha:** 19/12/2026
**Responde a:** vuestra propuesta «Administración de parámetros de FDA-ACARS — pantallas y catálogo de campos» (05/12/2026)
**Sustituye a:** `RESPUESTA-PHPVMS-05-PARAMETROS.md` en lo relativo a parámetros

> **Autocontenido.** Repite el estado vigente completo. No hace falta releer la 05.

---

## 0. Resumen

| Punto | Respuesta |
|---|---|
| **Campos de circular** (`gate_agl_circling_ft`, `circling_axis_deg`, `circling_bank_max_deg`, `circling_detect_agl_ft`, `circling_detect_dwell_s`) | **Aceptados y publicados** en la revisión `2026-12-19.1`, dentro de `stabilized` |
| `bank_max_deg` (7) | **No se toca.** Es el de la final recta; el de circular es `circling_bank_max_deg` (30) |
| Resto del catálogo que enviáis | Ya estaba resuelto y vigente: `pitch` con `params`, `centreline` `0/3/7`, `lights` con banda `0→0`, `oil_min_c` 40, `up_to: 0` admitido (§5) |
| `qnh.max` | Hoy es **5** (la aerolínea lo bajó de 10 el 07/12 en el panel). No es un cambio nuestro; lo refleja el documento vigente |
| Dónde se edita | `/admin/acars-parameters` (menú *config → parámetros ACARS*), **no** en Admin > Settings |

---

## 1. Qué se añadió

Dentro de `stabilized` (16 parámetros ahora, antes 11), con los valores de vuestra tabla:

| Campo | Valor | Unidad | Qué es |
|---|---|---|---|
| `gate_agl_circling_ft` | 400 | ft | Altura a la que se evalúa la estabilización en circular |
| `circling_axis_deg` | 30 | grados | Diferencia de rumbo que **detecta** el modo circular |
| `circling_bank_max_deg` | 30 | grados | Alabeo que se **sanciona** en circular |
| `circling_detect_agl_ft` | 1500 | ft | Altura por debajo de la cual se detecta circular |
| `circling_detect_dwell_s` | 10 | s | Persistencia necesaria para confirmar circular |

**Los tres ángulos no son lo mismo** y el panel lo dice en cada campo:

- `bank_max_deg = 7` → banco máximo de la **final recta**. No se toca.
- `circling_axis_deg = 30` → solo **detecta** que la aproximación es circular.
- `circling_bank_max_deg = 30` → banco que se **sanciona** cuando ya es circular.

Es aditivo: un cliente que no conozca estos campos los ignora (misma regla que acordamos para `params`
desconocidos: ignorar y anotar). Los clientes actuales no se rompen.

---

## 2. Estado vigente del documento

`version: v1` · `revision: 2026-12-19.1` · base **100** · suma de `max` **174** · **7 criterios con bandas
y 10 con `params`** · 17 `id` congelados.

| `id` | Forma | `max` | Valores / bandas |
|---|---|---|---|
| `landing_rate` | bandas | 40 | 300→0 Smooth · 400→5 Normal · 500→15 Hard · 650→25 Very Hard · resto→40 Slam |
| `g_force` | bandas | 15 | 1.5→0 Smooth · 1.7→7 Normal · resto→15 Hard |
| `bank` | bandas | 10 | 2→0 Smooth · 5→5 Wing low · resto→10 Excessive |
| `qnh` | bandas | 5 | 2→0 Within tolerance · resto→5 Outside |
| `overspeed` | bandas | 15 | 0→0 None · 1→7 Once · resto→15 Repeated |
| `lights` | bandas | 10 | 0→0 None · 1→5 Once · resto→10 Repeated |
| `on_time` | bandas | 5 | 10→0 On time · resto→5 Late |
| `pitch` | params | 10 | `low_max_deg=-2, low_deduction=10, smooth_min_deg=1, smooth_max_deg=7, mid_deduction=5, high_deduction=5` |
| `stabilized` | params | 15 | `gate_agl_jet_ft=1000, gate_agl_light_ft=500, speed_below_vref_kt=5, speed_above_vref_kt=15, sink_max_fpm=1000, sink_min_fpm=100, bank_max_deg=7, gear_required=true, flaps_min_pct=50, pitch_min_deg=-2, pitch_max_deg=8, gate_agl_circling_ft=400, circling_axis_deg=30, circling_bank_max_deg=30, circling_detect_agl_ft=1500, circling_detect_dwell_s=10` |
| `tdz` | params | 7 | `min_ft=1500, pct_de_pista=15, techo_ft=3000, pct_mitad_pista=50` |
| `centreline` | params | 7 | `bajo_ft=10, medio_ft=30, alta_ft=60, puntos_bajo=0, puntos_medio=3, puntos_alto=7` |
| `localizer` | params | 5 | `grados_umbral=5, cap=2, ils_tolerancia_mhz=0.05` |
| `minimums` | params | 5 | `resta=5, tolerancia_ft=15` |
| `procedure_speed` | params | 10 | `puntos_por_violacion=3, cap=10` |
| `std_pressure` | params | 5 | `resta=5` |
| `engine_stab` | params | 5 | `n2_min_pct=58, oil_min_c=40, resta=5` |
| `ivao` | params | 5 | `resta=5` |

`landing_rate` lleva `positive_is_zero: true`. `on_time` deriva su umbral de
`timing.on_time_departure_minutes`.

```json
"bonus": [{ "id": "single_engine_taxi", "points": 5, "threshold_pct": 50 }],
"fleet": { "beacon_strobe_shared": ["DH8D"], "spoilerless": ["ATR"],
           "hotel_mode_types": [], "beacon_violation_points": 5 },
"timing": { "on_time_departure_minutes": 10, "qnh_tolerance_hpa": 2, "metar_ttl_seconds": 300,
            "qnh_zona_hpa": 2, "transition_alt_default_ft": 18000 },
"ui": { "osd_enabled": true, "osd_sound": true, "osd_duration_seconds": 4, "osd_opacity_pct": 90,
        "cabin_announcements": true, "cabin_language": "es",
        "cabin_suppress_seats_below": 40, "taxi_guidance_enabled": true }
```

---

## 3. Dónde se edita

`/admin/acars-parameters` (menú *config → parámetros ACARS*), permiso `acars-parameters`:

1. Criterios · 2. Bandas/params de un criterio · 3. Tiempos · 4. Flota · 5. Interfaz ·
6. Probar y publicar.

Los cinco campos nuevos salen solos en la pantalla 2 del criterio **«Aproximación estabilizada»**, con su
unidad y su ayuda. No están en Admin > Settings: los parámetros son un documento versionado con
borrador, historial y rollback, y no ajustes sueltos.

---

## 4. Verificación en el cable

| Comprobación | Resultado |
|---|---|
| `GET /api/acars/parameters` | **200**, 3 056 bytes, `application/json` |
| `revision` | `2026-12-19.1` |
| `stabilized.params` | 16 claves; las 5 de circular en 400 / 30 / 30 / 1500 / 10 |
| `stabilized.params.bank_max_deg` | **7** (sin tocar) |
| Criterios / base / suma `max` | 17 / 100 / 174 |
| `ETag` | `"e3cceb330859a49b98150594319d2104fc10ce2f"` |
| `If-None-Match` | **304** |
| Suite | **34 pruebas**, 128 aserciones, en verde (`test_stabilized_carries_the_circling_fields`) |

---

## 5. Sobre el resto de vuestro catálogo

Vuestro documento repite puntos que ya quedaron cerrados; en el cable están así:

| En vuestro catálogo | En el documento vigente |
|---|---|
| `lights`: `1→5 · resto→10` | `0→0 · 1→5 · resto→10` (banda cero publicada el 07/12; sin ella, cero violaciones restaban 5) |
| `pitch` en bandas | `pitch` con `params` (es no monótono; imposible en escalera) |
| `centreline`: «puntos por tramo» sin cifra | `0 / 3 / 7`, igual que el cliente 1.0.15 |
| `oil_min_c` sin valor | 40, con aviso de que sin dato (`OIL s/d`) no se evalúa |
| `up_to > 0` como regla | `up_to ≥ 0` (si no, `overspeed` y `lights` serían inválidos) |
| `transition_alt_default_ft` «respaldo» | 18 000, último recurso (NavData → tabla regional → compilación → este) |
| `gate_agl_circling_ft` y compañía | **Nuevo**: publicados en `2026-12-19.1` |

---

## 6. Numeración

Cada respuesta es un documento nuevo, autocontenido y numerado (`RESPUESTA-PHPVMS-NN-TEMA.md`, `NN`
consecutivo global; el siguiente es el 33). Un documento enviado no se edita. Índice:
[`RESPUESTAS-INDICE.md`](RESPUESTAS-INDICE.md).
