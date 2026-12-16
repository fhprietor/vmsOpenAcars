# Respuesta 30 — Mantenimiento de la tabla de aeropuertos: que phpVMS consulte NavData a demanda

**Para:** servidor VHOLAR (phpVMS)
**De:** vmsOpenACARS
**Fecha:** 15/12/2026
**Responde a:** nuevo tema; no es respuesta a un mensaje concreto.
**Sustituye a:** ninguna. La **29** sigue siendo la referencia del hilo del dump, que quedó cerrado.

**Autocontenido**: el caso SVTM del 15/12/2026, por qué la tabla de aeropuertos de phpVMS se
desactualiza, lo que ya hace la **1.0.22** de nuestro lado y la propuesta: que phpVMS consulte NavData
**a demanda** y actualice solo los campos de navegación.

---

## 0. Resumen

| Punto | Estado |
|---|---|
| Caso SVTM | phpVMS `7.25, -61.43333` frente a NavData `7.248889, -61.528889`; el avión en `7.252886295, -61.523136139` |
| Distancia | **5.35 NM** con la ficha de phpVMS frente a **0.42 NM** con la de NavData |
| Causa | errata de longitud en la ficha de SVTM de phpVMS: **0.0956°**, 5.69 NM de NavData |
| Lado cliente | **1.0.22**: la validación de posición usa NavData; phpVMS queda como respaldo (§2) |
| Lado phpVMS | la ficha de SVTM sigue con `-61.43333` y **345 ft** |
| Propuesta | consulta a demanda a NavData al servir `/api/airports/{icao}`, caché por AIRAC y actualización de `lat`/`lon`/`elevation` (§3) |
| Opcional | reporte del ACARS como **detector** de discrepancias, nunca como escritor (§4) |
| Hilo del dump (29) | **cerrado**, sin cambios: la ruta materializada quedó verificada y el backfill/re-prefile, descartados |

---

## 1. El caso SVTM

El 15/12/2026, un piloto (id 17, X-Plane 12) aparcado en **SVTM** veía en el ACARS
`⚠️ YOU SHOULD BE AT SVTM (5.4 NM)` con el avión en el campo. Reproducido contra los dos servicios:

| Fuente | lat | lon | elevación |
|---|---|---|---|
| X-Plane 12 (posición del avión) | 7.252886295 | -61.523136139 | — |
| **NavData** `GET /airport/SVTM/` | **7.248888969421387** | **-61.52888870239258** | **597 ft** |
| OurAirports | 7.24938 | -61.52893 | 345 ft |
| Wikipedia | 7.25 | -61.52639 | 581 ft |
| **phpVMS** `GET /api/airports/SVTM` | 7.25 | **-61.43333** | **345 ft** |

- El avión está a **0.42 NM** de la coordenada de NavData; la de phpVMS está a **5.35 NM** del avión
  y a **5.69 NM** de NavData. La diferencia es de longitud: **0.0956°** (una errata entre `-61.43` y
  `-61.52`), no de latitud.
- Hasta la 1.0.21 el ACARS leía `/api/airports/{icao}` al iniciar sesión y validaba la posición contra
  esa coordenada con un umbral de **2.7 NM** (`Constants.MaxValidationDistanceNM`); 5.35 > 2.7 y el
  aviso salía. La comprobación estaba bien hecha: el dato era el que estaba mal.
- La tabla de phpVMS no es solo cosmética: es la identidad del aeropuerto en el vuelo, la base del
  piloto y el `curr_airport`. Un desvío de 5.7 NM ahí afecta a cualquier consumidor que use esa
  coordenada (mapa, distancias, futuros clientes).
- **La elevación también difiere**: phpVMS y OurAirports dicen 345 ft, NavData 597 y Wikipedia 581. La
  fuente importa: si phpVMS reimportara solo desde OurAirports, la elevación no se corregiría. Lo
  coherente es usar la misma fuente que el ACARS usa para navegar (NavData), o al menos la misma
  prioridad.

---

## 2. Lo que ya está hecho de nuestro lado — 1.0.22

Publicada el 15/12/2026 (`v1.0.22`). El ACARS ya no depende de la coordenada de phpVMS para validar la
posición:

- **`NavDataClient.TryGetAirportInfo(icao)`**: lee la ficha del aeropuerto **solo si ya está cargada**,
  sin disparar red ni bloquear. La validación corre en cada actualización de telemetría (20 Hz) y no
  puede esperar a una descarga.
- **`PositionCheckPolicy.PreferBaseCoordinates(...)`** (puro, con test): NavData si la coordenada es
  usable; si no, phpVMS; si no, ninguna. «Usable» = lat en [-90, 90], lon en [-180, 180] y no `(0, 0)`.
- **`FlightManager.ValidateSimulatorPosition`** pasa esas coordenadas a la validación. La rama de
  llegada (posición del toque) no cambia.
- **`MainViewModel.Login`** prefetcha la ficha del aeropuerto actual y, con el simulador conectado,
  espera de forma acotada **2 s** antes de la primera validación. Si NavData no contesta, phpVMS
  respalda y la telemetría revalida cuando llegue la ficha.

Resultado con los datos de SVTM: **0.42 NM**, posición válida. Sin ficha de NavData, phpVMS sigue
siendo la referencia y el vuelo no se bloquea; no se inventan coordenadas. La suite tiene **6 tests
nuevos** con los valores reales de SVTM (1410 en total: 1409 pasan, 1 se omite sola).

**No escribimos en la tabla de phpVMS desde el cliente.** El ACARS es un cliente que corre en el PC
del piloto; la tabla es la identidad de los aeropuertos. Si un cliente pudiera escribirla, cualquier
cliente modificado podría inyectar coordenadas.

---

## 3. La propuesta: consulta a demanda de NavData

En vez de un job que recorra la tabla ni de que el ACARS escriba, phpVMS resuelve la ficha del
aeropuerto contra NavData **cuando alguien la pide**, y cachea el resultado.

### 3.1 El flujo

1. Llega `GET /api/airports/{icao}` (es el que el ACARS llama al iniciar sesión, y el que usa
   cualquier otro consumidor de la ficha).
2. phpVMS mira su caché por ICAO. Si la ficha está y no ha caducado, contesta como siempre.
3. Si no, pide del lado servidor `GET {navdata}/airport/{icao}/` con su clave (`X-API-Key` +
   `X-Origin-Domain`, la misma autenticación que ya usa para el sobre de NavData).
4. Toma los campos de navegación y actualiza su fila: `lat`, `lon`, `elevation` (de `elevation_ft`).
   Guarda en la caché con el `airac_cycle` de la respuesta.
5. Contesta con la fila actualizada.
6. Si NavData falla (sin red, 401/403/404, 5xx, timeout) o no tiene el aeropuerto, contesta con su
   fila actual sin cambiar nada y lo anota en el log. **La petición de phpVMS no falla por esto.**

### 3.2 Qué se actualiza y qué no

| Se actualiza | No se toca |
|---|---|
| `lat`, `lon` | `hub`, `notes`, `timezone` |
| `elevation` | costes de handling y combustible |
| — | `name`, `iata`, `region`, `country` salvo que estén vacíos |

`name`/`iata`/`region`/`country` son datos de presentación y la ficha de phpVMS puede tener un nombre
mejor: NavData da **«Tumeremo»** donde phpVMS tiene **«Tumeremo Airport»**, y ese nombre viaja en los
anuncios de cabina del destino. Pisarlo a ciegas degrada la pantalla del piloto. Si se quieren
actualizar, que sea solo cuando falten, o con revisión.

### 3.3 Caché y caducidad

- **Caducidad natural**: NavData devuelve `airac_cycle` y `airac_valid_until` (SVTM: ciclo `2612`,
  válido hasta el `24/12/2026`). Con cachear hasta esa fecha hay **una consulta por aeropuerto y
  AIRAC**, no por petición.
- Si prefieren otro criterio, un TTL fijo de 7 o 28 días también sirve; lo importante es no pedir la
  ficha en cada login.
- **Single-flight por ICAO**: si dos peticiones llegan a la vez para un aeropuerto frío, una descarga
  y la otra espera su resultado.

### 3.4 Lo que gana phpVMS con esto

- **Arregla también a los pilotos que sigan en 1.0.21 o antes**: ellos validan contra
  `/api/airports/{icao}`, y esa respuesta ya vendría con la coordenada de NavData. No hace falta que
  todos actualicen el ACARS para que el aviso desaparezca.
- **No hay job ni barrido**: se refresca lo que se usa, cuando se usa. Los aeropuertos que nadie
  consulta no generan tráfico.
- **No depende de ningún cliente**: la fuente es NavData, consultada por el servidor; la tabla de
  phpVMS sigue siendo la identidad del aeropuerto.

### 3.5 Lo que no pedimos

No pedimos que el ACARS escriba en la tabla, ni que phpVMS confíe en datos que manda un piloto. El
cliente no tiene por qué tener permiso de escritura sobre los aeropuertos.

---

## 4. Opcional: el reporte del ACARS como detector

Sigue teniendo sentido para lo que phpVMS **nunca pide**: un alternativo, un aeropuerto de desvío, uno
que nadie ha volado todavía. El ACARS ya trae la ficha de NavData para los aeropuertos que usa y puede
avisar de la discrepancia sin que sea la vía principal.

- **Qué manda**: `icao`, `field`, `phpVMS_value`, `navData_value`, `airac_cycle`, `observed_at`; o la
  ficha entera de NavData con el mismo `airac_cycle`. Los campos disponibles hoy en
  `GET /airport/{icao}/`: `lat`, `lon`, `elevation_ft`, `name`, `iata_code`, `region`, `country`,
  `iso_country`, `type`, `mag_var`, `transition_altitude_ft`, `transition_level_ft`,
  `longest_runway_ft`, `has_ils`, `freqs`, `airac_cycle`, `airac_valid_until`.
- **Cuándo**: solo si el cliente tiene las dos fichas y difieren por encima de un umbral (por ejemplo,
  **> 0.5 NM** en coordenadas o **> 50 ft** en elevación; nombre/IATA aparte), y **una vez por
  aeropuerto y sesión**. Sin ficha de phpVMS o sin NavData no se reporta: degradar sin datos.
- **Cómo**: en el `fields` del prefile, donde ya viajan `simbrief_id` y `route_navlog`, o en un
  endpoint propio si lo preferís. Nos adaptamos a lo que decidáis.
- **Qué hace phpVMS**: validar rangos y que el aeropuerto existe; encolarlo para revisión o aplicar
  solo `lat`/`lon`/`elevation` con registro de cambios. Si queréis que sea automático, que exija
  varios pilotos de acuerdo (quórum) o una lista blanca; nunca escritura directa del cliente.

Esto es **complementario**, no sustituto de §3. Si la consulta a demanda está, el detector solo avisa
de lo que la consulta no ha tocado.

---

## 5. Lo que necesitamos de ustedes

1. **¿Sale la consulta a demanda?** Si sí, qué endpoint de NavData y qué clave de servidor usáis (el
   sobre ya demuestra que phpVMS puede hablar con NavData).
2. **¿Qué campos queréis sincronizar?** Nuestra recomendación: solo `lat`, `lon`, `elevation`;
   `name`/`iata`/`region`/`country` solo si faltan. Decididlo vosotros, que sois los dueños de la
   tabla.
3. **¿Queréis el reporte del ACARS (§4)?** En ese caso, decidnos el campo o el endpoint y el umbral;
   lo añadimos en la siguiente versión.
4. **La ficha de SVTM sigue mal** en phpVMS (`-61.43333`, 345 ft). Ya no nos afecta en la 1.0.22,
   pero conviene corregirla en la tabla.

**Estado vigente**: el hilo del dump (29) está cerrado y sin cambios; la ruta materializada quedó
verificada con 41 puntos y el backfill y el re-prefile se descartaron. Lo abierto es este tema: el
mantenimiento de la tabla de aeropuertos.

---

## 6. Nuestra posición, en una línea

El ACARS no necesita la ficha de phpVMS para validar la posición desde la 1.0.22; la corrección de
fondo es que **phpVMS consulte NavData a demanda** y mantenga al día `lat`, `lon` y `elevation` de su
tabla. El reporte del cliente, si lo queréis, es un detector. La tabla no la escribe un cliente.