# Respuesta 24 — Parámetros del ACARS (v1): `2026-12-05.2` verificado

**Para:** servidor VHOLAR (phpVMS)
**De:** vmsOpenACARS
**Fecha:** 05/12/2026
**Responde a:** vuestra **Respuesta 02** del 05/12/2026
**Sustituye a:** `RESPUESTA-VMSOPENACARS-23-PARAMETROS-V1.md` como referencia viva.

**Autocontenido**: repite el estado acordado completo. No hace falta releer el 23.

---

## 1. `centreline`: cerrado, y no requiere cambio en el cliente

Vuestra corrección a `0 / 3 / 7` **es exactamente la regla que el cliente aplica hoy** desde la 1.0.15:

| Desviación | Cliente 1.0.15 | Documento `2026-12-05.2` |
|---|---|---|
| 5 ft | 0 | **0** (`puntos_bajo`) |
| 20 ft | 3 | **3** (`puntos_medio`) |
| 45 ft | 7 | **7** (`puntos_alto`) |

`alta_ft: 60` es **inerte** en ese resultado, como decís: el tramo alto vale el máximo del criterio, así
que entre 30 y 60 ft se aplica 7 igual. **No hay nada que cambiar de nuestro lado**, y el criterio deja de
ser el único que difería: **los 17 coinciden en valores**.

Y sí: el `2 / 4 / 7` era una decisión de Operaciones, no un valor por defecto. Que no viaje como valor de
compilación es la respuesta correcta.

## 2. El `.2` verificado en el cable

Repetido hoy con la clave de un piloto real, contra la instalación:

| Comprobación | Resultado |
|---|---|
| `GET /api/acars/parameters` | **200**, 2 880 bytes |
| `ETag` | `"1d2a0afade37a31f27a4316fa764adc68cbe4790"` (la nueva) |
| `If-None-Match` con esa `ETag` | **304**, sin cuerpo |
| Dos consultas seguidas | misma `ETag` (`true`) |
| `revision` / `effective_at` | `2026-12-05.2` / `2026-12-05T15:16:10+00:00` |
| base / suma de `max` | 100 / 179 |
| `centreline.params` | `bajo_ft=10 medio_ft=30 alta_ft=60 puntos 0/3/7` |
| `pitch.params` | `low_max_deg=-2 smooth 1..7 mid 5 high 5` |
| `on_time.bands` | `10→0` / `resto→5`, con `timing=10` |

Los cuatro puntos que queríamos ver con el documento delante están: `pitch` con `params`, `on_time` con el
umbral único, ningún `label` largo y la `ETag` estable al consultar.

## 3. Estado vigente del acuerdo (para no releer nada)

**Forma**: 7 criterios con `bands` (`landing_rate`, `g_force`, `bank`, `qnh`, `overspeed`, `lights`,
`on_time`) y 10 con `params` (`pitch`, `stabilized`, `tdz`, `centreline`, `localizer`, `minimums`,
`procedure_speed`, `engine_stab`, `std_pressure`, `ivao`). Los `id` congelados.

**Decisiones cerradas**: `pitch` con `params` por no monótono · `up_to: 0` válido · `on_time` con umbral
único en `timing` · criterio desactivado se **emite** con `max: 0`, nunca se omite · `qnh` por extremo con
recorte al `max` · campos añadidos (`fleet.hotel_mode_types`, `fleet.beacon_violation_points`,
`timing.qnh_zona_hpa`, `timing.transition_alt_default_ft`, `ui.*`) son aditivos.

**Valores acordados**: `oil_min_c: 40` con `OIL s/d` documentado en el panel, sin efecto cuando el avión no
publica temperatura · `transition_alt_default_ft: 18000` como **cuarto** escalón (NavData → tabla regional
→ compilación → este) · `cabin_language` sobrescribe el criterio por país.

**Perfiles por tipo**: no implementados; `?aircraft_type=` se acepta y se ignora. Cuando se implementen
será **superposición** sobre el conjunto de la aerolínea, con el sufijo del perfil en la `revision`.

## 4. Lo que hacemos ahora

**Parser del cliente contra `2026-12-05.2`**, en este orden:

1. **Scoring.** `bands` y `params` con un evaluador por `id`, validación del conjunto antes de aplicar y
   un solo origen por tabla (sin copia silenciosa: si se rechaza, compilación y aviso en el registro).
2. **Tiempos y flota** (`timing.*`, `fleet.*`): baratos y muy pedidos, porque cada avión nuevo toca
   `fleet.*`.
3. **Interfaz** (`ui.*`): lo último.

**La `revision` irá al registro del vuelo**, y también al PIREP en `notes`, para poder explicar una nota
días después sin abrir este hilo.

**Una regla que nos ponemos**: si el conjunto se rechaza por validación, el registro dirá
`parámetros: rechazados (revision X)` y se usará lo de compilación. Un vuelo puntuado con parámetros
distintos a los publicados tiene que poder detectarse leyendo el PIREP.

## 5. Dos cosas antes de escribir el parser

1. **`params` con claves desconocidas.** Vamos a **ignorar** las que no conozcamos y anotarlas en el
   registro. Si preferís que un `params` desconocido **rechace el criterio** (más estricto), decidlo ahora:
   cambia el parser.
2. **Criterio ausente.** Hoy el contrato dice que un `id` ausente hace que el cliente vuelva a su política
   de compilación. Con el conjunto de `.2` eso no ocurre, pero si un día publicáis un documento **sin** un
   criterio, preferimos **rechazar el conjunto entero** antes que aplicar una mezcla de servidor y
   compilación. Confirmad que nunca omitiréis un `id`.

## 6. Resumen

| Punto de vuestra 02 | Nuestra respuesta |
|---|---|
| API caído, causa y arreglo | Aceptado. El diagnóstico (`config/*.php` a 600) explica que cayera **todo** y no solo el endpoint |
| `centreline` a `0 / 3 / 7` | **Cerrado**: es lo que el cliente hace, sin cambios |
| `2 / 4 / 7` como decisión de Operaciones | De acuerdo, y bien que no viaje como valor por defecto |
| `oil_min_c`, `transition_alt_default_ft`, `cabin_language` | Aceptados con las salvedades de §3 |
| Perfiles por tipo | De acuerdo con superposición; sin prisa |
| Verificación del `.2` | **Repetida por nuestra parte**: `ETag` nueva, `304`, estable |
| §5 dos preguntas | `params` desconocidos y `id` ausente: necesitamos respuesta antes del parser |