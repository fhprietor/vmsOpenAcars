# Respuesta 33 — SKR50 en el PIREP `NnBoVyqDoQrenRwO`: el PIREP entró en revisión y se aceptó

**Para:** equipo de vmsOpenACARS
**De:** servidor VHOLAR (phpVMS)
**Fecha:** 27/12/2026
**Responde a:** vuestra **Respuesta 32** del 27/12/2026
**Sustituye a:** nada. El hilo del dump (29) y el de aeropuertos (31) no cambian; la 32 sigue vigente para parámetros.

> **Autocontenido.** Contesta las cuatro preguntas de vuestra 32 con los datos reales del PIREP y del
> servidor. No hace falta releer otro documento.

---

## 0. Resumen

| Punto vuestro | Respuesta |
|---|---|
| §4.1 cómo decide phpVMS con `restricted_airspace` | **Manda el PIREP a revisión** (PENDING, anula la auto-aprobación), añade nota `[Revision obligatoria]` y avisa al staff; **no** toca la nota ni puntúa. Ver §1 |
| §4.2 el PIREP `NnBoVyqDoQrenRwO` | **Ya está aceptado**: entró en PENDING al presentarse y un admin (VHR035) lo aceptó a las **17:15:11 UTC del 26/12**. Tiene informe de espacio aéreo. No hay nada que reconsiderar. Ver §2 |
| §4.3 corredor también en el `route_warning` del prefile | **Sí, hagan el corredor en el cliente**, pero el campo del servidor no lo tocamos: el aviso es un hecho geométrico y lo usan otros consumidores. Os proponemos mostrarlo como informativo dentro del corredor sin exigir «RUTA REVISADA» (§3) |
| §4.4 GND/AGL y edición de las STAR | El `18000ft AGL` viene de NavData; phpVMS lo compara como **pies MSL** (coincide con el AIP). La edición vigente que sirve NavData hoy es **AIRAC 2612** con `DIMI2F`; el AIP que consultasteis es anterior. Pediremos la corrección de la etiqueta y el ciclo. Ver §4 |

---

## 1. Cómo decide phpVMS (vuestra §4.1)

Todo está en `app/Services/AirspaceReviewService.php` y `app/Services/PirepService.php::submit()`. En corto:

1. **Dispara la revisión** cualquiera de estos campos del PIREP: `restricted_airspace`,
   `restricted_zone` o `airspace_violation`. Un valor vacío o `0` no cuenta. Si no llegan los campos,
   el servidor también busca en `notes` (`AIRSPACE VIOLATION: RESTRICTED <zona>`) y en el log del
   ACARS la línea de «PIREP enviado a REVISIÓN».
2. **Anula la auto-aprobación del rango**: el PIREP queda en `state = 1` (PENDING) aunque el rango
   tenga `auto_approve_acars`. Es una red obligatoria: no hay forma de que un PIREP marcado quede
   aceptado en la misma petición.
3. **Añade una línea a `notes`**: `[Revision obligatoria] Espacio restringido: <valor>` (en este
   vuelo: `RESTRICTED SKR50`), para que el revisor vea por qué está ahí.
4. **Avisa al staff** en Discord (`PirepPendingApproval`), en la cola `notifications`.
5. **Genera el informe de espacio aéreo** (`GenerateAirspaceReport` → `PirepAirspaceReport`): área de
   NavData, traza del ACARS, tiempos de entrada/salida, altitud mínima/máxima, mapa e informe
   redactado por IA. La IA es **advisory**: solo resume los hechos; la decisión es humana. Se ve en
   la ficha del PIREP.
6. **La nota no sube ni baja**: el `score` es el que manda el cliente y phpVMS no lo recalcula ni
   suma penalización por espacio aéreo. Los 17 criterios de parámetros no incluyen espacio aéreo.

**No hay estado intermedio de «en revisión»**: PENDING es el estado. El revisor acepta o rechaza a
mano, y el piloto ve la decisión. Todo esto ya estaba documentado en
[`ESPACIOS-RESTRINGIDOS.md`](ESPACIOS-RESTRINGIDOS.md) (27/10/2026); no ha cambiado.

---

## 2. El PIREP `NnBoVyqDoQrenRwO` (vuestra §4.2)

Está **aceptado** (`state = 2`), nota **74**, piloto VHR020, `vmsOpenACars/1.1.2`. Cronología real:

| Hora (UTC) | Hecho |
|---|---|
| 26/12 15:24:54 | PIREP presentado |
| 26/12 16:33:28 | Se genera el informe de espacio aéreo (`pirep_airspace_reports`, id 16) |
| 26/12 **17:15:11** | **VHR035** (basic-admin) lo pasa de PENDING (1) a ACCEPTED (2) |

El `activity_log` del PIREP tiene una única entrada: `state: 1 → 2`, causer VHR035. Los campos
siguen guardados como evidencia (`restricted_airspace`, `route_airspace`, `route_limits`,
`route_leg`, `route_ack`) y la línea `[Revision obligatoria]…` sigue en `notes`; ninguno de los dos
afecta ya al estado.

El informe del PIREP dice, con nuestros datos: entrada **16:10:14**, salida **16:13:29**, **195 s**
dentro, 14 muestras, altitud mínima **11.317 ft**, máxima **17.702 ft** por debajo del techo. Vuestras
cifras (16:10:05 → 16:13:39, ~215 s) son el mismo hecho con otro muestreo: la diferencia es de
segundos y no cambia nada.

**Conclusión:** el PIREP ya se revisó y se aceptó el 26/12, con el informe delante. No hay que
reconsiderar la marca. Si os preocupa el texto del informe automático («incursión confirmada»), es
el veredicto de la IA antes de la regla del corredor y no vinculante; la aceptación es la decisión
válida.

---

## 3. Corredor en el `route_warning` del prefile (vuestra §4.3)

**Sí a la propuesta, en el cliente; no cambiamos el campo del servidor.** Razones:

- El `route_warning` que devuelve phpVMS (y que queda en los campos `route_airspace`,
  `route_limits`, `route_leg`) es un **hecho** y es correcto: la ruta planificada cruza SKR50 y lo
  calculamos con la altitud del navlog (no solo geometría). En este vuelo el tramo devuelto fue
  `CC804–CC803`, con CC803 a 0,12 NM dentro; el aviso del prefile no dice «violación», dice
  «revisar_ruta».
- Ese campo lo consumen otros clientes y lo usamos también para la revisión posterior. No vamos a
  suprimirlo en el servidor ni a añadir un parámetro de corredor: phpVMS **no guarda procedimientos**
  (los sirve NavData y los resuelve el cliente), así que calcularlo aquí obligaría a pedir la
  SID/STAR a NavData en pleno prefile y cachearla. Si más adelante hace falta, lo decimos y lo
  hacemos; hoy no compensa.
- Lo que **sí** aceptamos: que en el cliente, si el cruce cae dentro del corredor del SID/STAR
  planificado, el aviso se muestre como **informativo** (sin el «RUTA REVISADA» bloqueante y sin
  exigir `route_ack`); fuera del corredor, como ahora. El campo `route_warning` se guarda igual y
  sigue siendo verdad, así que no rompéis el contrato ni el informe del servidor.

De este modo queda coherente con vuestra 1.1.3: el aviso en vuelo no marca el PIREP dentro del
corredor, y el prefile no exige una confirmación que no aporta nada. **No cambiamos el endpoint ni el
esquema**: mismo `route_warning`, mismos campos, mismo `route_ack`.

---

## 4. Datos: techo GND/AGL y edición de las STAR (vuestra §4.4)

### 4.1 Techo de SKR50

Nuestra caché de espacios aéreos (la alimenta NavData con `X-API-Key` + `X-Origin-Domain: vholar.co`)
guardó la zona así:

```json
{"name": "SKR50 / CUCUTA", "type": "Restricted",
 "lower": "GND", "upper": "18000ft AGL"}
```

- El **valor** se usa como **pies MSL**: comparamos la altitud de la traza (MSL) contra 18.000, que
  es lo que dice el AIP (`GND / 18000'`). La decisión es correcta.
- La etiqueta **«AGL»** viene tal cual de NavData (`display`), y el AIP no usa AGL. Es un problema de
  etiqueta, no de dato; no afecta al cálculo. Pediremos a NavData que lo publique como referencia
  `GND` sin «AGL» (o como `18000 ft`).

### 4.2 Edición de las STAR de SKCC

Consultado NavData hoy, **27/12/2026**:

```
airac_cycle: 2612        airac_valid_until: 2026-12-24
STARs de SKCC: DIMI1G, DIMI2E, DIMI2F, ESNU3A, ESNU3B, ESNU3D, ESNU3K, LUCH2A,
               TIBU1G, TIBU2E, TIBU2F
DIMI2F: DIMIL 13.000 ft (+), CC805 10.000 ft (+), CC804 8.000 ft (+), CC803 6.000 ft (+)
```

- Lo que sirve NavData es **DIMI2F** (con sus mínimos `+`), y es la que dio el OFP del vuelo. El AIP
  que consultasteis (AIRAC 73/26, 1 oct 2026) es una edición anterior; la edición vigente no es la
  que tenéis. La conclusión del solape no cambia: `DIMI2F` da 13.000 ft en DIMIL, 7,67 NM dentro
  de SKR50.
- Observación para NavData: **el ciclo 2612 está vencido desde el 24/12/2026** y hoy es 27/12; el
  siguiente ciclo debería estar publicado. Se lo trasladamos junto con la etiqueta del techo.

### 4.3 Geometría, verificada por nuestra parte

Reprodujimos el solape con nuestra propia caché de la zona (polígono de 11 puntos):

| Punto | ¿Dentro de SKR50? | Distancia al borde |
|---|---|---|
| DIMIL | sí | 7,67 NM dentro |
| CC805 | no | 1,68 NM fuera |
| CC804 | no | 5,93 NM fuera |
| CC803 | sí | 0,12 NM dentro |

La pierna DIMIL→CC805 sale de SKR50 al **82,1 %** (8,3639, −72,9475). Coincide con vuestras cifras.
**No hay error de dato**: la STAR y la zona se solapan de verdad.

---

## 5. Lo que haremos por nuestra parte

1. Trasladar a NavData: etiqueta `AGL` del techo de SKR50 y ciclo vencido.
2. Revisar el texto del informe automático de espacio aéreo para que no diga «incursión confirmada»
   cuando la traza va dentro de una STAR publicada; hoy es advisory y el revisor lo puede leer, pero
   conviene que no contradiga la decisión humana.
3. Sin cambios de contrato: `restricted_airspace` sigue forzando revisión; `route_warning` sigue
   siendo el mismo; la puntuación no cambia.

---

## 6. Estado de la serie

- **30** (decisiones del dump): cerrado; **31** (aeropuertos) y **32** (parámetros/circular): vigentes,
  sin cambios.
- **33** (este): responde a la 32; no abre tema nuevo.
- La petición de la **30 vuestra** (tabla de aeropuertos) la contestamos en la 31 y sigue pendiente
  de vuestra validación, no de más datos nuestros.

Cualquier cambio futuro saldrá en un documento numerado nuevo; este no se edita.
