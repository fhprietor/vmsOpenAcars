# Qué parámetros del cliente podrían administrarse desde el servidor

**Estado:** inventario, 05/12/2026. **Sin código.**
**Motivo:** la política de Landing Rate cambió por decisión de la aerolínea y el cliente la llevaba
*hardcodeada*. Cada cambio de criterio exige hoy recompilar, publicar y que los pilotos actualicen. Si
esos números viven en el servidor, la aerolínea los cambia y todos los clientes los aplican.

**Regla que sale de esta sesión:** la tabla de Landing Rate estaba **duplicada** en el cliente (puntos en
un método, rótulo en otro) y se desincronizó. Si el servidor pasa a ser la fuente, el cliente **no debe
guardar copia silenciosa**: o recibe los parámetros, o usa los de compilación **diciéndolo**.

---

## 1. Scoring — el grupo de más valor

Es donde la aerolínea **decide política**, y donde un cambio hoy cuesta una release.

| Parámetro | Hoy | ¿Servidor? | Por qué |
|---|---|---|---|
| Bandas de Landing Rate | ≤300=0, ≤400=5, ≤500=15, ≤650=25, >650=40 | **Sí** | Cambió por decisión de la VA el 05/12/2026. Es el caso que motiva todo esto |
| ¿Tasa positiva = 0? | Sí, desde 1.0.15 | **Sí** | Política, no técnica |
| Bandas de G-Force | ≤1.5=0, ≤1.7=7, >1.7=15 | **Sí** | Igual |
| Bank Angle | ≤2°=0, ≤5°=5, >5°=10 | **Sí** | Igual |
| Pitch Angle | 1–7°=0; <−2=10; −2–1=5; >8=5 | **Sí** | Igual |
| Overspeed | 0=0, 1=7, ≥2=15 | **Sí** | Igual |
| Lights | 5 pts/violación, cap 10 | **Sí** | Igual |
| Beacon en tierra | 5 pts | **Sí** | Igual |
| Aproximación estabilizada | ventana de velocidad, VS, bank, pitch, gear, flaps | **Sí** | Es la política más discutida con los pilotos |
| Ventana de Vref | `[Vref−5, Vref+15]`, omisión con `Vref+8` | **Sí** | Política de flota |
| Gate AGL por clase | 1000 jet / 500 liviano | **Sí** | Política |
| QNH | Δ>2 hPa = −5 ×2 | **Sí** | El margen es decisión de la VA |
| Presión estándar | −5 | **Sí** | Igual |
| IVAO offline | −5 | **Sí** | Igual |
| On-Time Departure | >10 min = −5 | **Sí** | **Muy** candidato: el margen comercial lo pone la aerolínea |
| Touchdown Zone | 1.500 ft / 15 % / techo 3.000 ft | **Sí** | Igual |
| Centreline | ≤10 ft=0, ≤30=3, >30=7 | **Sí** | Igual |
| Localizer | 5° = −1, cap 2 | **Sí** | Igual |
| Mínimos | −5 | **Sí** | Igual |
| Procedure Speed | 3 pts, cap 10 | **Sí** | Igual |
| Engine Stabilization | −5 | **Sí** | Igual |
| Single Engine Taxi | +5, umbral 50 % | **Sí** | Política de eficiencia |
| Peso de cada criterio | máximos por criterio | **Sí** | Cambiar cuánto pesa cada cosa es 100 % política |

**Y la tabla de rótulos** (`Butter`/`Smooth`/…): el rótulo y los puntos deben venir **juntos** del mismo
sitio. Ya se aprendió con G-Force (v0.9.74) y otra vez con Landing Rate (1.0.15).

## 2. Detección de fases — alto valor, más riesgo

Cambiarlas desde el servidor cambia **cuándo** el cliente cree que está despegando, aterrizando o
rodando. Un valor mal puesto aquí no resta puntos: **rompe el vuelo**.

| Parámetro | Hoy |
|---|---|
| `TaxiOut → TakeoffRoll` | GS > 30 kt, 5 s |
| `Pushback → TaxiOut` | freno/300 s/rodaje + GS > 5 kt, 3 s |
| `Climb → Enroute` | VS < 200 fpm o timeout 5 min |
| `Climb → Descent` | VS < −500 fpm y 500 ft por debajo, 20 s |
| `Descent → Approach` | 10 % de la distancia o AGL |
| `Approach → Go-around` | VS > 600 fpm, 100–3000 ft AGL, 30 s |
| Touch-and-go | GS > 60, +200 fpm sostenido 3 s |
| Vuelta al suelo | 15 s |
| `ON BLOCK` | 5 s aparcado / 90 s sin freno |
| Rodaje desde la última parada | activo |

**Recomendación**: solo si hay perfiles por tipo de avión y validación. Es el grupo que yo dejaría para
el final.

## 3. Luces y avisos de cabina en tierra

| Parámetro | Hoy | ¿Servidor? |
|---|---|---|
| Aviones con strobe/beacon compartido | DH8D (avión sin beacon propio) | **Sí** |
| Aviones sin spoilers | ATR | **Sí** |
| Hotel mode / excepción de hélice | por tipo | **Sí** |
| Puntos por violación de luces | 5 | **Sí** |

Es una **lista de flota**: la aerolínea añade un avión y hoy hay que recompilar.

## 4. TechLog (ya viene del servidor, parcialmente)

| Parámetro | Hoy | ¿Servidor? |
|---|---|---|
| `techlog_enabled` | `.config`, ausente = encendido | **Ya es del servidor por naturaleza**: la aerolínea lo activa |
| Caché del estado | 60 s | **Sí** (el contrato permite 60–120) |
| Reportes por día | 3 | **Ya lo impone el servidor** |
| Base URL | `.config` | **No**: es la instalación |
| Clave | login del piloto | **No**: es del piloto, nunca del servidor de parámetros |

## 5. Interfaz y OSD — valor medio, riesgo bajo

| Parámetro | Hoy |
|---|---|
| `osd_enabled`, sonido | `.config` |
| Duración del OSD | 4 s |
| Opacidad | 90 % |
| Pantalla | índice |
| Avisos de espacio aéreo en OSD | on |
| Anuncios de cabina | on, volumen |
| Idioma de cabina | país de la aerolínea |
| Umbral de supresión por plazas | 0 < plazas < 40 |
| Guía de rodaje (RAAS) | on/off |

Aquí el servidor tiene sentido para **identidad de marca** (colores, idioma, qué avisos se oyen) más que
para política.

## 6. Distancias y tiempos de RAAS

150 m / 40 m (hold-short), 250 m / 60 m (giros), 15 s fuera de ruta, 45° de cono de morro.
**Candidatos de valor medio**: son calibratge, no política. Cambiarlos cambia cuánto "habla" el avión.

## 7. NavData y meteo — mezcla

| Parámetro | Hoy | ¿Servidor? |
|---|---|---|
| Cono de final (4°, 15°, 2 NM) | cliente | **Sí**, pero con cuidado: decide si un avión "está en final" |
| Gradiente de desvío (700 ft/NM) | cliente | **Sí** |
| Techo de altitud para consultar desvío | 10 000 ft | **Sí** |
| TTL del METAR | 5 min | **Sí** (técnico pero inocuo) |
| Tolerancia de QNH | 2 hPa | **Sí** (es el criterio, ver §1) |
| Altitudes de transición por defecto | cliente | **Sí** |
| Radio de espacios aéreos | lo declara el servidor | **Ya es suyo** |

## 8. Red, intervalos y caché — mejor NO

Polling a 50 ms, intervalos de envío por fase (30/5/15/30/15/5/30 s), deduplicación, timeouts, TTLs de
caché, reintentos.

**Recomendación: no.** Son decisiones de **rendimiento y máquina**, no de aerolínea. Un servidor lento
que además dicta cada cuánto late el cliente es una forma elegante de empeorar las dos cosas. Si acaso,
un **único** multiplicador global, y solo si aparece un problema medido.

## 9. Lo que NO debería administrarse nunca

- **Claves y secretos**: `vms_api_key`, `navdata_api_key`, tokens. El servidor de parámetros **no** puede
  ser también el que sirve credenciales.
- **URLs de la instalación** (`vms_api_url`): es configuración local del piloto.
- **Límites de seguridad** que protegen al piloto de una mala configuración del servidor: si el endpoint
  devolviera "todos los criterios a 0", el cliente debería **rechazar** el conjunto, no obedecer.

---

## Cómo lo haría, cuando toque

1. **Un endpoint de parámetros con versión y validación en servidor.** El cliente pide `GET
   /api/acars/parameters`, recibe un JSON versionado y **valida rangos**: si algo viene fuera de rango o
   falta, usa el valor de compilación **y lo dice en el registro**. Nunca a medias.
2. **Huella del conjunto** (`etag` o hash) para saber si cambió y cachear. Un `304` ahorra la consulta.
3. **Un solo origen por tabla.** Si el servidor manda scoring, el cliente **no** conserva la tabla local
   como respaldo silencioso: o son los del servidor, o son los de compilación con un aviso visible.
4. **Los criterios, con su rótulo.** Puntos y etiqueta viajan juntos, como ya se hizo con `GForceBands` y
   `LandingRateBands`.
5. **Empezar por el scoring** (§1), que es donde está el dolor real y donde un error se detecta en el
   PIREP siguiente. Dejar fases (§2) para cuando haya perfiles por tipo y forma de probarlos.

## Resumen en una línea

De los nueve grupos, **el scoring es el que hay que mover primero**; las fases son las que más valor
tienen y más riesgo; los intervalos de red no deberían moverse; y las claves no se tocan.
