# Administración de parámetros de FDA-ACARS — pantallas y catálogo de campos

**Para:** equipo de desarrollo de VHOLAR (servidor y panel)
**De:** FDA-ACARS
**Estado:** propuesta, 05/12/2026. Complementa a `CONTRATO-PARAMETROS-ACARS.md`.
**Objetivo:** que quien mantenga estos parámetros **no tenga que preguntarnos nada**.

---

## 1. Principios de las pantallas

**No una página en bruto con todos los parámetros.** Un formulario único con 60 campos garantiza que
alguien cambie el que no era. Seis pantallas por grupo, y cada campo con su explicación **en la propia
pantalla**, no en un manual aparte.

**Cada campo lleva, siempre:**

| Elemento | Ejemplo |
|---|---|
| **Nombre humano** | «Deducción por aterrizaje duro» |
| **Identificador técnico** | `scoring.criteria.landing_rate.bands[2].deduction` |
| **Tipo y unidad** | entero, puntos · o fpm · o grados · o hPa |
| **Valor actual** | 15 |
| **Valor de compilación** | el que trae el cliente si esto no llega: 15 |
| **Rango admitido** | 0–40 |
| **Qué hace** | «Puntos que se restan cuando el descenso está en esta banda» |
| **Qué cambia si lo subes** | «Baja la nota de todos los vuelos que caigan aquí; con 25 pasan de "Hard" a penalizar como "Very Hard"» |
| **Ejemplo real** | «En el PIREP del 777F en SKBO, con −272 fpm, esta banda no se aplicó» |

**Y tres cosas de la pantalla, no del campo:**

- **Diff antes de publicar**: «estás cambiando 3 valores; afecta a todas las aeronaves desde la próxima
  consulta del cliente».
- **Historial con quién y cuándo**, y **volver atrás** con un clic: un cambio de puntuación que sale mal
  tiene que deshacerse en un minuto, no en una release.
- **Prueba antes de publicar**: un simulador de nota. Se meten los valores de un PIREP histórico (−272 fpm,
  1,15 g, banco −0,8°, pitch 3,2°) y dice **qué nota saldría** con los parámetros actuales y con los
  nuevos. Es lo que evita publicar un cambio que hunde la flota a 60.

---

## 2. Las seis pantallas

| # | Pantalla | Qué contiene | Quién la toca |
|---|---|---|---|
| 1 | **Puntuación — criterios** | Los 17 criterios: si está activo, cuánto resta como máximo | Dirección de operaciones |
| 2 | **Puntuación — bandas y umbrales** | El detalle de **un criterio** a la vez | Operaciones, con cuidado |
| 3 | **Tiempos y tolerancias** | On-time, QNH, METAR, TA/TL | Operaciones |
| 4 | **Flota y luces** | Aviones con beacon compartido, sin spoilers, hotel mode | Mantenimiento / flota |
| 5 | **Interfaz** | OSD, anuncios de cabina, idioma | Marca / producto |
| 6 | **Probar y publicar** | Simulador de nota, diff, historial, rollback | Quien publica |

**La pantalla 2 se abre desde la 1**: en la lista de criterios, un botón «Editar bandas» por fila. Así el
que ajusta el Landing Rate **no ve** a la vez los umbrales de la aproximación estabilizada.

---

## 3. Catálogo de campos

### 3.1 Criterios con bandas

Todos comparten la misma forma: `max` y una lista de bandas con `up_to` (cota superior inclusive, sobre la
**magnitud**), `deduction` y `label`. La última banda lleva `up_to: null` («el resto»).

| `id` | Nombre | `max` | Unidad de `up_to` | Bandas de hoy |
|---|---|---|---|---|
| `landing_rate` | Tasa de descenso en el toque | 40 | fpm | 300→0 · 400→5 · 500→15 · 650→25 · resto→40 |
| `g_force` | Fuerza G en el toque | 15 | g | 1,5→0 · 1,7→7 · resto→15 |
| `bank` | Ángulo de alabeo en el toque | 10 | ° | 2→0 · 5→5 · resto→10 |
| `pitch` | Ángulo de cabeceo en el toque | 10 | ° | *(no es monótona: 1–7 = 0; <−2 = 10; −2–1 = 5; >8 = 5)* |
| `overspeed` | Excesos de velocidad | 15 | nº de veces | 0→0 · 1→7 · resto→15 |
| `lights` | Luces de despegue y aterrizaje | 10 | nº de violaciones | 1→5 · resto→10 |
| `qnh` | Ajuste de altímetro | 10 | hPa de desvío | 2→0 · resto→5 (por cada extremo) |
| `on_time` | Puntualidad de salida | 5 | minutos | umbral en §3.3 · resta 5 |

**Ojo con `pitch`**: es la única banda **no monótona** (penaliza tanto cabecear poco como demasiado). En la
pantalla hay que pintarla como **tres tramos con signo**, no como una escalera. Si alguien la convierte en
escalera, el criterio deja de funcionar.

### 3.2 Criterios con `params` (sin bandas)

| `id` | Nombre | `max` | Parámetros |
|---|---|---|---|
| `stabilized` | Aproximación estabilizada | 15 | `gate_agl_jet_ft` (1000) · `gate_agl_light_ft` (500) · `speed_below_vref_kt` (5) · `speed_above_vref_kt` (15) · `sink_max_fpm` (1000) · `sink_min_fpm` (100) · `bank_max_deg` (7) · `gear_required` (sí) · `flaps_min_pct` (50) · `pitch_min_deg` (−2) · `pitch_max_deg` (8) · **circular:** `gate_agl_circling_ft` (400) · `circling_axis_deg` (30) · `circling_bank_max_deg` (30) · `circling_detect_agl_ft` (1500) · `circling_detect_dwell_s` (10) |
| `std_pressure` | Presión estándar al cruzar la TA | 5 | `resta` (5) |
| `ivao` | Desconexión de IVAO al iniciar rodaje | 5 | `resta` (5) |
| `tdz` | Zona de toque | 7 | `min_ft` (1500) · `pct_de_pista` (15) · `techo_ft` (3000) · `pct_mitad_pista` (50) |
| `centreline` | Desviación del eje | 7 | `bajo_ft` (10) · `medio_ft` (30) · puntos por tramo |
| `localizer` | Alineación con el localizador | 5 | `grados_umbral` (5) · `cap` (2) · `ils_tolerancia_mhz` (0,05) |
| `minimums` | Mínimos | 5 | `resta` (5) · `tolerancia_ft` (15) |
| `procedure_speed` | Restricciones de SID/STAR | 10 | `puntos_por_violacion` (3) · `cap` (10) |
| `engine_stab` | Estabilización de motores en pista | 5 | `n2_min_pct` (58) · `oil_min_c` · `resta` (5) |
| `single_engine_taxi` | Rodaje con un motor (**bonus**) | +5 | `umbral_pct` (50) · `puntos` (5) |

**En `stabilized` hay tres valores que no son lo mismo y no se deben confundir**: `bank_max_deg` (7)
es el de la recta; `circling_axis_deg` (30) es el ángulo que **detecta** el modo circular; y
`circling_bank_max_deg` (30) es el alabeo que se **sanciona** en circular. El primero no se toca.

**Cada uno de estos campos va en la pantalla con su unidad.** `n2_min_pct` es un porcentaje; `oil_min_c`
son grados; `pitch_min_deg` son grados **con signo**. Confundir unidades aquí no da error de compilación:
da notas absurdas.

### 3.3 Tiempos y tolerancias (pantalla 3)

| Campo | Hoy | Unidad | Qué controla | Riesgo de cambiarlo |
|---|---|---|---|---|
| `on_time_departure_minutes` | 10 | min | Margen para no contar como tarde | Subirlo, perdona retrasos: decisión comercial |
| `qnh_tolerance_hpa` | 2 | hPa | Desvío admitido del altímetro | Bajarlo penaliza a todos en días de transición |
| `metar_ttl_seconds` | 300 | s | Frescura del METAR | Muy bajo = más red; muy alto = QNH viejo |
| `qnh_zona_hpa` | 2 | hPa | Margen de la banda de mínimos | Afecta a `minimums` |
| `transition_alt_default_ft` | por aeropuerto; respaldo del cliente | ft | TA cuando NavData no la trae | Sin respaldo, el cliente no puede evaluar presión estándar |

### 3.4 Flota y luces (pantalla 4)

| Campo | Hoy | Formato | Qué controla |
|---|---|---|---|
| `beacon_strobe_shared` | `["DH8D"]` | lista de ICAO de tipo | Aviones cuyo beacon va con los strobes: no se penaliza |
| `spoilerless` | `["ATR"]` | lista | Aviones sin spoilers: se ignoran los avisos fantasma |
| `hotel_mode_types` | por tipo | lista | Aviones con hotel mode (excepción de beacon) |
| `beacon_violation_points` | 5 | puntos | Penalización por encender motores sin beacon |

**Estas listas son las que más piden cambio**: cada avión nuevo en la flota. Hoy exigen recompilar.

### 3.5 Interfaz (pantalla 5)

| Campo | Hoy | Unidad |
|---|---|---|
| `osd_enabled` / `osd_sound` | sí | booleano |
| `osd_duration_seconds` | 4 | s |
| `osd_opacity_pct` | 90 | % |
| `cabin_announcements` | sí | booleano |
| `cabin_language` | país de la aerolínea | `es` / `en` |
| `cabin_suppress_seats_below` | 40 | plazas |
| `taxi_guidance_enabled` | sí | booleano |

---

## 4. Lo que la pantalla debe **impedir**

Estas comprobaciones van en el servidor **y** en el formulario. No basta con que el cliente las detecte:
si el panel deja guardar algo incoherente, el cliente lo rechaza y el mantenedor no entiende por qué.

| Regla | Motivo |
|---|---|
| Bandas **ordenadas** por `up_to` y **una sola** con `null` al final | Sin esto, la banda que aplica es una lotería |
| `deduction` ≤ `max` del criterio | Una banda que resta más que el máximo rompe la escala |
| `deduction` ≥ 0 | Un valor negativo convertiría un castigo en premio |
| `up_to` > 0 | La banda 0 no tiene sentido y confunde |
| Suma de todos los `max` > 0 | Todo a cero desactiva la puntuación entera |
| `label` no vacío y ≤ 20 caracteres | Es lo que se pinta en el log |
| Los `id` **no se editan** | Son la clave del contrato; renombrar rompe la compatibilidad |
| Aviso al cambiar `max` de un criterio | Cambia la escala de **todas** las notas, no solo la de ese criterio |

---

## 5. El simulador de nota (pantalla 6)

Es la pieza que evita el «lo publico y vemos». Con los datos de un vuelo real:

```
Entrada:  −272 fpm · 1,15 g · banco −0,8° · pitch 3,2° · sin violaciones
Actual:   100  (Landing Rate 0, G-Force 0, resto limpio)
Propuesta: 95  (G-Force pasaría a −5 con el umbral nuevo en 1,10 g)
```

Y un aviso si el cambio afecta a **más del 10 %** de los últimos PIREP: «este cambio mueve la nota de
1.240 de los últimos 2.000 vuelos».

---

## 6. Lo que sigue igual

- El **cliente valida** y puede rechazar el conjunto (contrato §4). La pantalla no sustituye a esa red.
- Los **`id` congelados**.
- **Claves, secretos y URLs** nunca en este endpoint.

---

## 7. Una última cosa, del lado del cliente

Cuando el conjunto cambia, la **`revision`** va al registro del vuelo. Si mañana un piloto pregunta por qué
su vuelo puntuó distinto al de ayer con el mismo aterrizaje, la respuesta tiene que estar en el PIREP, no
en esta conversación.
