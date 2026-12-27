# Respuesta 32 — Zona restringida y procedimiento planificado: la marca de SKR50 en el PIREP `NnBoVyqDoQrenRwO`

**Para:** servidor VHOLAR (phpVMS)
**De:** vmsOpenACARS
**Fecha:** 27/12/2026
**Responde a:** nuevo tema; no es respuesta a un mensaje concreto.
**Sustituye a:** ninguna. La **30** (tabla de aeropuertos) sigue abierta y no cambia. La **31**
(circular) quedó cerrada el 19/12/2026 con la revisión `2026-12-19.1` y tampoco cambia.

**Autocontenido:** el caso de un PIREP marcado `restricted_airspace` volando una STAR publicada
(VHR5555, SKCG→SKCC del 26/12/2026); qué dicen NavData y el AIP; qué hizo el piloto; qué cambia el
ACARS en la 1.1.3; y las cuatro preguntas que tenemos para phpVMS.

---

## 0. Resumen

| Punto | Estado |
|---|---|
| PIREP | `NnBoVyqDoQrenRwO` — VHR5555, SKCG→SKCC, 26/12/2026, A320, `vmsOpenACars/1.1.2`, estado 2 (aceptado) |
| Marca | `fields.restricted_airspace: RESTRICTED SKR50`; además `route_airspace: SKR50 / CUCUTA`, `route_limits: GND–18000ft AGL`, `route_leg: CC804–CC803`, `route_ack: 1` |
| El piloto | voló la STAR `DIMI2F` (RWY 16), aterrizó por la 16, y asegura que solo hizo la llegada según cartas |
| Los datos | **SKR50 = GND / 18.000 ft** y su polígono es el del AIP (ENR 6.2, carta reglamentaria SKR50 SKCC/CUC); NavData lo sirve idéntico. **No hay error de dato** |
| El motivo | la STAR `DIMI2F` **nace dentro de SKR50**: DIMIL está **7,67 NM dentro** y el borde de la zona cruza la pierna DIMIL→CC805 al **82 %** (8.3639,-72.9476). Volarla a los mínimos obliga a bajar de 18.000 ft dentro de la zona |
| Lo que hizo el avión | **3 min 35 s** dentro de SKR50 por debajo del techo (18.000 → ~11.300 ft), de 16:10:05 a 16:13:39 UTC; los fixes, en o por encima de los mínimos `+` |
| Lo que cambia el ACARS (1.1.3, en preparación) | **no** marca la violación en vuelo si el punto cae dentro del **corredor del procedimiento planificado** (SID o STAR del navlog, ≤ 5 NM). El aviso en pantalla/registro sigue; el aviso de ruta del prefile no cambia |
| Puntuación | **no cambia**: los 17 criterios no incluyen espacio aéreo. La nota 74 es de los criterios normales (el aterrizaje de −485 fpm son 15) |
| Qué pedimos | (1) cómo decide phpVMS sobre `restricted_airspace`; (2) revisión del PIREP con esta evidencia; (3) si quieren aplicar el mismo corredor al `route_warning`; (4) un par de confirmaciones de datos (§4) |

---

## 1. Los hechos, con cifras

- **Vuelo:** ruta `CTG2D CTG W10 MGN W7 ELB W19 DIMIL DIMI2F` (el OFP trae `DIMI2F`; el piloto dice
  «DIMIL2F»), llegada a SKCC. El campo `Arrival Runway` del PIREP dice **34** —viene del OFP— pero el
  avión voló y aterrizó por la **16** (rumbo ~148°, toque en 7.9359,-72.5167); no afecta a nada de esto.
- **Aviso de prefile:** el `route_warning` del servidor dio `area: SKR50 / CUCUTA`, `limits:
  GND–18000ft AGL`, `leg: CC804–CC803`, `action: revisar_ruta`; el piloto pulsó «RUTA REVISADA»
  (`route_ack = 1`).
- **Aviso en vuelo (posiciones reales del ACARS):** el avión entró en el polígono de SKR50 a las
  **16:08:01** a 22.323 ft MSL (por encima del techo). Cruzó los **18.000 ft** ya dentro a las
  **~16:10:05** (8.5135,-73.2702, sobre la pierna de entrada **ELB→DIMIL**) y salió del polígono a las
  **~16:13:39** (8.3636,-72.9465) a **~11.244 ft**. Son **3 min 35 s** dentro de la zona por debajo
  del techo. Ese cruce es el que disparó `OnAirspaceAlert` → `LogBoundedAirspace` →
  `RegisterAirspaceViolation`, y de ahí `restricted_airspace` al PIREP.
- **Altitudes en los fixes** (NavData, AIRAC 2612) contra el mínimo publicado `+` (en o por encima de):
  DIMIL **14.993** (+13.000), CC805 **10.611** (+10.000), CC804 **8.905** (+8.000), CC803 **6.024**
  (+6.000), CC422 4.991 (5.000, 9 ft por debajo = ruido de muestreo), CC808 4.503 (+4.500), CC801
  3.728 (+3.600), CC415 3.280 (+3.200). **El piloto no bajó de los mínimos de la carta.**
- **La marca no es una sanción de puntos**: el ACARS no resta por espacio aéreo (los 17 criterios no lo
  incluyen) y la nota 74 del PIREP sale del resto de criterios. Lo que hace el cliente es marcar el
  PIREP para revisión en `fields.restricted_airspace`; la decisión es de phpVMS.

---

## 2. Por qué pasó: la STAR y la zona se solapan

**SKR50.** La carta reglamentaria de Aerocivil (ENR 6.2, «CARTA REGLAMENTARIA DE LA ZONA RESTRINGIDA
SKR50 SKCC/CUC») dice *LÍMITES VERTICALES: GND / 18000'* y el polígono de once puntos que sirve
NavData (`aip-skr50`, `Restricted`, `0`–`18.000 ft`), cuyo `upper_limit` trae `reference: "GND"` con
`display: "18000ft AGL"`. La lista DoD AP1A confirma «SKR50 / CUCUTA / To 18000' / CONT. / COLOMBIAN
AIR FORCE». El área es de la Fuerza Aérea Colombiana (consola militar URANO 126,3 MHz; APP Cúcuta
119,9 MHz) y la autorización para cruzarla la da ATC.

**La STAR `DIMI2F`** (mismas piernas para 16 y 34) trae las altitudes con `+` y su primera pierna
está dentro del polígono:

| Punto | Posición | ¿Dentro de SKR50? | Distancia al borde |
|---|---|---|---|
| DIMIL | 8.412778,-73.138611 | **sí** | **7,67 NM dentro** |
| CC805 | 8.353183,-72.905892 | no | 1,68 NM fuera |
| CC804 | 8.313369,-72.750767 | no | 5,93 NM fuera |
| CC803 | 8.273017,-72.593794 | **sí** | **0,12 NM dentro** |
| CC422 / CC808 / CC801 / CC415 | — | no | 1,97 / 4,71 / 7,47 / 7,60 NM fuera |

La pierna **DIMIL→CC805** sale del polígono al **82 %** del tramo (8.3639,-72.9476). Con los mínimos
publicados (13.000 en DIMIL y 10.000 en CC805, que está 2,4 NM después del borde) no hay forma de
volar la STAR y quedarse por encima de 18.000 dentro de la zona. Es decir: **ni NavData está mal ni el
piloto descendió de más**; el procedimiento publicado y la zona restringida se solapan, y la
autorización es de ATC —que el ACARS no puede conocer—.

**Dos matices de dato que conviene revisar (no cambian la conclusión):**

1. **La etiqueta del techo.** El AIP publica `GND / 18000'` (pies de altitud, sin AGL); NavData lo
   marca como referencia `GND` («18000ft AGL»). El cliente compara la altitud **MSL** indicada contra
   18.000, así que su decisión coincide con el valor del AIP; pero la etiqueta «AGL» puede confundir.
   Agradecemos que confirmen cuál es la intención del dato.
2. **La edición de las STAR de SKCC.** La edición del AIP que consultamos (Aerocartas, **AIRAC 73/26**,
   1 oct 2026) lista para la pista 16 las STAR `DIMI1F/LUCH1A/TIBU1F` y `ESNU2K`; el ciclo que sirve
   NavData (**2612**, válido hasta el 24/12/2026) y el OFP del vuelo usan `DIMI2F` (y `ESNU3K`…). El
   vuelo voló `DIMI2F` —la que da NavData—; agradeceríamos que confirmen con NavData cuál es la
   edición vigente. Con los mínimos de `DIMI2F` (13.000 `+` en DIMIL) el solape con SKR50 existe
   igualmente.

---

## 3. Lo que cambió el ACARS (v1.1.3, en preparación)

**Regla nueva (`Helpers/ProcedureCorridor`):** si en el momento de entrar en una zona **restringida o
prohibida** el punto cae dentro del **corredor del procedimiento planificado**, **no se marca** la
violación en el PIREP.

- **Corredor** = la traza del **SID o de la STAR del navlog del OFP** —los fixes del procedimiento
  (resueltos en NavData por pista y coincidencia de fixes, la misma lógica que ya usa el seguimiento de
  restricciones de procedimiento) **más el fix de entrada**: en la STAR, la pierna anterior al primer
  fix (en este caso **ELB→DIMIL**, que es donde el avión cruzó los 18.000 ft); en el SID, el aeródromo
  de salida— con **≤ 5 NM** de ancho lateral.
- **Qué sigue pasando:** el aviso se pinta y se registra (el log añade `— inside planned procedure`) y
  el OSD muestra la entrada. Lo que **no** se hace es llamar a `RegisterAirspaceViolation`, así que
  `restricted_airspace` no viaja en el PIREP.
- **Fuera del corredor se marca igual** que antes (sigue siendo una zona restringida de verdad).
- **Degrada sin datos:** sin plan, sin navlog o sin procedimiento resuelto, no se suprime nada.
- **No cambia:** el `route_warning` del prefile ni `route_ack`; los campos `route_airspace`/
  `route_limits`/`route_leg`; el aviso en pantalla; la puntuación; la regla de que `Danger` no es
  violación.
- **Compatibilidad:** no hay campo nuevo en el contrato del PIREP ni cambio de API. El PIREP de
  VHR5555 ya presentado no se toca (la marca está en sus datos).
- **Tests:** `ProcedureCorridorTests` (6, con las posiciones reales del vuelo, los fixes de SKCC y el
  navlog real de SKRG→SKBQ). Suite completa: **1.477**.

---

## 4. Lo que necesitamos de ustedes

1. **¿Cómo decide phpVMS sobre un PIREP con `restricted_airspace`?** ¿Lo manda a revisión
   automáticamente, lo penaliza en la nota, o es solo una marca informativa? Lo preguntamos para
   poder explicarle al piloto qué vio en su PIREP: el ACARS no resta puntos por espacio aéreo.
2. **Revisión del PIREP `NnBoVyqDoQrenRwO`** con esta evidencia: el piloto voló la STAR publicada en
   o por encima de sus mínimos y el avión aterrizó por la 16; la zona y la STAR se solapan y la
   autorización la da ATC. ¿Se puede aceptar o reconsiderar la marca?
3. **¿Aplicamos el mismo corredor al `route_warning` del prefile?** Hoy el aviso de ruta es solo la
   intersección de segmentos (y el de este vuelo, tramo CC804–CC803, es geométricamente correcto:
   CC803 está 0,12 NM dentro; el piloto lo acusó). Si el criterio de la aerolínea es que volar una
   STAR publicada no sea «revisar_ruta», podemos avisar solo cuando la ruta cruza la zona **fuera**
   del corredor del procedimiento. Dígannos si lo quieren y lo hacemos en el cliente; hoy solo hemos
   cambiado la marca en vuelo.
4. **Confirmaciones de datos** (para NavData): la referencia GND/AGL del techo de SKR50 y la edición
   vigente de las STAR de SKCC (`DIMI2F` en NavData 2612 frente a `DIMI1F`/`ESNU2K` en el AIP que
   consultamos). No cambian la conclusión, pero conviene alinearlas.

---

## 5. Cómo verificarlo de su lado

- `GET /api/pireps/NnBoVyqDoQrenRwO` → `fields.restricted_airspace`, `route_airspace`,
  `route_limits`, `route_leg`, `route_ack`, `route_warning`; `state: 2`.
- `GET /api/pireps/NnBoVyqDoQrenRwO/acars/position` → las posiciones citadas (16:08:01, 16:10:16,
  16:13:46 UTC, etc.).
- NavData: `/airport/SKCC/stars/` (`DIMI2F`), `/airport/SKCC/waypoints/` (DIMIL, CC805…, ELB) y
  `/airspaces/?lat=8.5&lon=-73.0` (`aip-skr50`).
- AIP: ENR 6.2 de Aerocivil, carta reglamentaria SKR50 SKCC/CUC (`GND / 18000'`).

---

## 6. Estado vigente de la serie

- **30** (mantenimiento de la tabla de aeropuertos): abierto; no cambia con este memorando.
- **31** (aproximación circular): cerrado el 19/12/2026; los campos se publicaron en la revisión
  `2026-12-19.1`.
- **32** (este): nuevo; el cambio del cliente está en la **1.1.3 (en preparación)** y queda pendiente
  su respuesta sobre los puntos 1–4 de §4.

---

## 7. Nuestra posición, en una línea

NavData no está mal y el piloto no descendió de más: la STAR `DIMI2F` nace dentro de SKR50 (DIMIL,
7,67 NM dentro, con mínimo de 13.000 ft), así que volarla a los mínimos entra en la zona. Desde la
1.1.3 el ACARS avisa pero **no manda el PIREP a revisión** cuando el punto cae dentro del corredor del
procedimiento planificado; el aviso de ruta del prefile no cambia.
