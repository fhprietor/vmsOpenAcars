# vmsOpenAcars — Guía para Claude

## Proyecto

Cliente ACARS de escritorio (Windows Forms, .NET 4.8, C# 7.3) que conecta simuladores de vuelo con aerolíneas virtuales basadas en phpVMS v7. Lee datos del simulador vía FSUIPC/XUIPC y los envía a la API REST de phpVMS.

**Versión actual:** v1.1.5  
**Marca visible:** FDA-ACARS; el nombre técnico (repo, solución, namespaces, exe/config, AppData, source_name, User-Agent y cifrado NavData) sigue siendo vmsOpenAcars.
**IDE:** Visual Studio 2017 (compilar siempre desde el IDE, nunca desde CLI)

## Stack

- **FSUIPC** (FSUIPCClientDLL 3.3.16) · **NAudio** (2.3.0) · **Newtonsoft.Json** · **GMap.NET** (2.1.7)
- **System.Data.SQLite** (1.0.119) — `landing_log.sqlite` + `NavData_cache.sqlite`
- **phpVMS v7** — backend REST · **SimBrief** — planes de vuelo / OFP

> **Credenciales — dev vs. distribución:**
> - `App.config` es la **configuración local de desarrollo**: contiene las claves del
>   entorno propio para no reconfigurar la app en cada compilación. No se distribuye.
> - `App.Release.config` es la **plantilla que viaja en el zip** y que el cliente copia a
>   `vmsOpenACars.exe.config` **en el primer arranque y solo si ese fichero no existe** (v1.0.0,
>   `Helpers/ConfigBootstrap`); después abre Ajustes. Nunca lleva credenciales, URLs de aerolínea ni
>   rutas de máquina, solo marcadores `your_*` (que `AppConfig` trata como «no configurado»).
>   **El zip nunca incluye `vmsOpenACars.exe.config`**: el `Updater`
>   copia sin borrar nada, así que el config del piloto sobrevive a las actualizaciones; meterlo lo
>   pisaría, y zipear `bin\Release` en bloque filtraría la `vms_api_key`.
> - `Helpers/AppConfig.cs` no debe tener credenciales como valor por defecto: un default
>   en código sobrevive aunque el despliegue limpie su `.config`.

---

## Reglas de trabajo

Escritas aquí porque **el repo es la única memoria que sobrevive a un cambio de modelo, de
sesión o de máquina**. Lo que no está en un archivo, no existe.

**Verificación**
- **Reproducir contra el servicio real antes de tocar código.** NavData, phpVMS y SimBrief se
  consultan en vivo (las claves están en `App.config`, que es local y no se distribuye). Un
  diagnóstico sin reproducción es una hipótesis, no un hecho.
- **Los tests de una corrección usan datos reales**: coordenadas, altitudes, rumbos y navlogs
  de vuelos del piloto. Nada de geometría inventada. `ApproachThresholdTests` y
  `RouteCorridorTests` son el patrón.
- **Si algo no se pudo verificar, decirlo explícitamente** y anotarlo en "Próximas áreas".
  Nunca presentar una corrección no validada con la misma confianza que una validada.
- **Correr build (Debug y Release) y la suite completa antes de dar algo por terminado.** La
  guía dice compilar desde el IDE; la verificación automatizada se hace con el `MSBuild.exe`
  de VS2017 desde la línea de comandos — mismo toolchain, sin la interfaz. Si aparece un fallo
  raro de binding redirects o de `SQLite.Interop`, probar desde el IDE antes de culpar al código.

**Diseño**
- **Un helper puro por regla, con su test.** Las decisiones (qué es un desvío, qué es estar en
  final, qué es estar en la llegada planificada) van a `internal static` sin red ni WinForms:
  `GeoMath`, `RouteCorridor`, `TransitionDefaults`, `AtcStationOrder` y los `*Plausible*` de
  `NavDataService` siguen ese patrón.
- **Un filtro nuevo no reemplaza a los otros.** Cada regla cubre un escenario distinto;
  documentar en el propio test qué decide cada una. El caso KOWD lo ilustra: solo lo para el
  cono angular, ni la distancia ni el gradiente.
- **Comentario en español explicando el *por qué*** —la causa raíz, con las cifras reales que
  la demuestran—, no el qué. El código ya dice qué hace.
- **Los filtros de plausibilidad degradan sin datos**: si falta el dato no bloquean, y deciden
  las otras reglas. Nunca suprimir una acción por una suposición.

**Idioma**
- `Languages/es.json` y `en.json` se mantienen **simétricos** (hoy 625 claves cada uno): toda
  clave que se añade o se quita va en los dos.
- **Antes de escribir un rótulo, mirar si la clave ya existe**: los `.json` tienen claves definidas y sin
  cablear (128 contadas en v0.9.45, casi todo `Fp_*` y `Status_*`), y **un rótulo de botón o de casilla
  no se escribe a mano** —`ButtonLabelsTests` exige `_("Clave")` o un símbolo puro—. **El tamaño de la
  leyenda lo decide el grupo, nunca cada tecla**: la barra **reparte el ancho** (`MainButtonBar.ButtonWidthFor`,
  suelo 108 px y mínimo de ventana 910) y `McduKeyButton.CommonLegendSize` encoge **todas a la vez** si hace
  falta. Se mide y se dibuja la cadena **entera** con GDI: por carácter la medida se infla (24 px por letra
  donde la cadena mide 16) y encogía rótulos que cabían.
- **Los rótulos de `SettingsForm` se traducen por `_(clave)` con el texto inglés como clave**
  (`CreateLabel("Duration (s)")` → *Duración (s)*). Una clave que falte **no cae al inglés**:
  `LocalizationService.GetString` devuelve `[[clave]]` y se pinta `[[Airspace]]` en la pantalla. Al añadir
  una fila hay que añadir su clave a los dos `.json`.
- Al añadir un criterio a `ScoringService`: su test, su entrada en `PirepBuilder._critKeyMap`
  y su clave `Score_Crit*` en ambos idiomas.

**Documentación**
- **`CLAUDE.md` tiene techo duro** (`Docs/SETUP-ENTORNO.md` §3.1): el presupuesto de instrucciones es de
  ~65 KB y el harness **trunca en silencio** lo que sobra **empezando por el final** —o sea *Próximas
  áreas*—. Pasó en v0.9.13 (67 KB) y volvió a pasar en v0.9.45: **lo largo va a `Docs/architecture.md`**,
  y antes de añadir hay que medir con `(Get-Item CLAUDE.md).Length`.
- `Docs/CHANGELOG.md` es el **canónico**: cada entrada lleva causa raíz y las cifras que la
  demuestran. Se actualiza junto con `CLAUDE.md`, en el mismo cambio.
- `Docs/README.md` es el índice: un `.md` nuevo se lista ahí o queda huérfano.
- **`Docs/MEMORY.md` y `Docs/project_vmsOpenAcars.md` no son fuente de verdad** (se quedan atrás: `MEMORY.md` dijo v0.9.2 con el cliente en
  v0.9.9). La verdad es `CLAUDE.md` + `Docs/CHANGELOG.md`.
- Para montar el proyecto en otro equipo está `Docs/SETUP-ENTORNO.md` (toolchain y `dsh`).

**Git**
- **No commitear por iniciativa propia**: el mantenedor pide el commit.
- No commitear artefactos generados (PDF/HTML/PNG) ni `App.config`.

**Respuestas a phpVMS / VHOLAR (`RESPUESTAS-INDICE.md`)**
- **Cada respuesta es un documento NUEVO y autocontenido**, no una actualización del anterior:
  `RESPUESTA-VMSOPENACARS-NN-TEMA.md`, con `NN` consecutivo **global** de dos dígitos.
- **Un documento enviado no se toca nunca.** Si algo cambia, sale el siguiente número y el anterior queda
  como histórico.
- **Cada uno repite el estado vigente completo**, para que el destinatario no tenga que releer nada.
- El índice (`Docs/RESPUESTAS-INDICE.md`) se actualiza **en el mismo cambio** que el documento.
**Versionado**
- Publicar una versión toca **tres** atributos de `Properties/AssemblyInfo.cs`, no dos:
  `AssemblyVersion`, `AssemblyFileVersion` y **`AssemblyInformationalVersion`**. `AppInfo.Version`
  (`Core/Helpers/AppInfo.cs`) **prefiere el informativo** sobre el numérico, y ese valor es el que
  se pinta en la cabecera de la ventana, el que se escribe en el log de ACARS
  (`FDA-ACARS v{AppInfo.Version}`) y el que se envía a phpVMS. Subir solo los dos primeros deja
  al cliente mostrando la versión **anterior** aunque el `.exe` recién compilado tenga otro
  `FileVersion` — pasó exactamente al publicar 0.9.10, que se seguía viendo como 0.9.9.
  Comprobación: `(Get-Item bin\Release\vmsOpenAcars.exe).VersionInfo` → `ProductVersion`.
- La versión del proyecto de tests se alinea a la del cliente. En **Release ese proyecto no se
  compila**, así que es fácil que se quede atrás sin que nadie lo note (estuvo en 0.9.4.0 hasta
  v0.9.10).
- **Publicar una release («PUBLICA RELEASE»)**: la receta completa —versión, notas del piloto, zip
  sin el `.config`, etiqueta, Release con el binario y verificación— está en
  **`Docs/PUBLICA-RELEASE.md`**, con las dos trampas de esta sesión de agente: `git add <ruta>` no
  stagea —solo `git add -A`— y el caso `vmsOpenACars` (namespace) contra `vmsOpenACars` (directorio).

---

## Parámetros del ACARS desde el servidor — v1.0.16

**La puntuación viene de `GET /api/acars/parameters` (v1)**, publicado por VHOLAR, **para toda la flota
desde la 1.0.18**. Los 17 criterios y el bonus se leen antes de prefilar
(`MainViewModel.LoadParametersAsync`, desde `SetActivePlan`); sin documento válido mandan los valores de
compilación, que son los de la 1.0.15. **El interruptor `acars_parameters_enabled` es «ausente =
encendido»** (`AppConfig.AcarsParametersEnabled`, como `techlog_enabled`): el `.config` del piloto no trae
la clave y el `Updater` no lo pisa, así que el default del binario es lo que decide; `= false` lo apaga
para una aerolínea. **La beta por id de piloto se retiró el 06/12/2026** —fuera `AcarsParametersBetaPilots`
y `AcarsParametersEnabledFor(pilotId)`—: el vuelo `JQZxdGR0vNamkZ9p` validó la nota y la política la
decide el servidor, no una lista en el binario.

- **Documento y validación**: `Helpers/AcarsParameters` (léelo, `Parse` + `Validate`, siete pasos).
  `Services/AcarsParametersService` (GET con `ETag`/`If-None-Match`, **304 reutiliza**, caché ≤300 s,
  **nunca lanza**).
- **Evaluadores**: `Helpers/AcarsParamsPolicy` (los 10 con `params`, todos puros) y
  `Helpers/ScoringParameters`, que es **el único punto por el que el scoring pregunta**: cada método
  recibe el valor de compilación como respaldo y solo lo usa cuando NO hay documento.
- **Dos reglas cerradas con el servidor (05/12/2026)**: un `params` desconocido **se ignora y se anota**
  (v1 es aditivo); un `id` **que falta rechaza el conjunto entero** (media tabla da una nota que no se
  puede explicar en el PIREP). El orden completo está en `Docs/CONTRATO-PARAMETROS-ACARS.md` §4.2.
- **La revisión viaja al PIREP** en el `notes` (`| Parámetros <revisión>`) y al registro al cargar con
  la procedencia: `✅ parámetros recibidos del servidor — <revisión>`. Un rechazo se anota
  recibido-y-rechazado, que no es lo mismo que no haberlos recibido.
  Desde la 1.0.21 la línea se **repite al iniciar el vuelo** (`📋 Política de puntuación del vuelo: <rev>`):
  la de `LoadParametersAsync` sale al cargar el plan y entonces el PIREP no existe, así que no se espeja.
- **El documento publica magnitudes, no tasas**: `sink_max_fpm: 1000` es «hasta 1.000 fpm de
  hundimiento» y la tasa del simulador es negativa al descender. La conversión vive en
  `ExcessiveDescentTolerance.IsExcessive(vs, nominal)`, nunca en el llamador. En la 1.0.16–1.0.17 se
  pasó sin convertir y restaba **5 puntos en todos los vuelos** (PIREP `JQZxdGR0vNamkZ9p`, −809 fpm).
- **Lo que NO se sustituye**: el reparto de **alabeo por clase** (`StabilizedApproachGate`, 15/20/30°)
  no se cambia por el `bank_max_deg` único (7° endurecería a los ligeros); la ventana del `localizer`
  (500-50 ft AGL) es del cliente. El **modo circular** (rev. `2026-12-19.1`) tiene campos propios:
  `gate_agl_circling_ft` (400), `circling_axis_deg` (30, detección), `circling_bank_max_deg` (30,
  sanción), `circling_detect_agl_ft` (1500) y `circling_detect_dwell_s` (10); ver `Docs/architecture.md`.
- **Fixture real**: `vmsOpenACars.Tests/Fixtures/acars-parameters-2026-12-19.json` es el cuerpo literal
  del cable; los `ScoringParametersWiringTests` **alteran** una banda para probar el enganche.
## Avisos de la aerolínea (`company_notams`) — v1.1.4

Ver `Docs/architecture.md` → "Avisos de la aerolínea".
## Scoring — `Services/ScoringService.cs`

17 criterios + 1 bonificación. Parte de 100, deduce (mín 0), luego bonus (máx 100):

| Criterio | Máx | Umbrales / condición |
|---|---|---|
| Landing Rate | 40 | **≤300=0** (normal/firme), ≤400=5, ≤500=15, ≤650=25, >650=40. **Una tasa ≥ 0 puntúa 0** (artefacto de pendiente/medición). Tabla y rótulo en `Helpers/LandingRateBands` (v1.0.15): antes estaban duplicados — la misma trampa que G-Force en v0.9.74 |
| G-Force | 15 | ≤1.5g=0, ≤1.7g=7, >1.7g=15 (omitido si dato=0). **Es el G medido** (`0x11BA`, ventana de 1 s del contacto, `Helpers/TouchdownGForceWindow`): desde v0.9.70 no se deduce del descenso. **El rótulo y los puntos salen de la misma tabla** (`Helpers/GForceBands`, v0.9.74): antes el registro decía «Normal» por `< 1,8` mientras el scoring cobraba 15 por `> 1,7` |
| Bank Angle | 10 | ≤2°=0, ≤5°=5, >5°=10 |
| Pitch Angle | 10 | 1°–7°=0; <−2°=10; −2°–1°=5; >8°=5 |
| Overspeed | 15 | 0=0, 1=7, ≥2=15 |
| Lights Compliance | 10 | 5 pts/violación cap 10; Beacon exempto en `BeaconStrobeSharedAircraft` (DH8D). **0 infracciones = 0**: el cliente lo corta aunque la tabla no traiga banda de cero —la 2026-12-05.2 no la traía y la 2026-12-07.1 sí, a petición nuestra (v1.0.19)— |
| Stabilized Approach 1000 ft | 15 | **speed fuera de la ventana = −5**: con el **Vref del plan** (`metrics.vref_kt`, del TLR de SimBrief) la ventana es **`[Vref − 5, Vref + 15]`** desde v0.9.71 (`Helpers/ApproachSpeedWindow`, dependiente del peso); **sin Vref** (plan sin TLR, vuelo retomado) manda la tabla por tipo —140–185 en wide-body—. VS<−1000=−5, VS>−100=−5, bank>7°=−3, pitch±límites=−3, gear up=−5, flaps<50%=−4 (**umbral sin mover**; la escala es una sola desde v0.9.70: `Helpers/FlapsScale`, el % del recorrido del mando). **Vapp informativa** en la línea del veredicto (`Vref + clamp(en cara/3, 5, 15)`, v0.9.72): se publica, **no** entra en el criterio. **v0.9.74**: la Vapp nunca baja del Vref de referencia y se marca `(del plan)` cuando el Vref es del plan y no del avión (`ApproachSpeedWindow.VappText`), y con la velocidad **≥ `Vref_plan + 8`** y fuera de ventana **el criterio de velocidad se omite** (`PlanVrefExplainsSpeed`, +8 kt = una configuración de flaps distinta): el lado lento no se relaja. **Circular** (rev. 2026-12-19.1): compuerta 400 ft, banqueo 30° y sin velocidad ni descenso; detección >30° sostenida 10 s desde 1.500 ft, confirmada en la compuerta de recta y con veto solo IMC — ver `Docs/architecture.md` |
| QNH Compliance | **5** | **La magnitud es el Δ en hPa** (`QnhMaxDeltaHpa`), no el contador: bandas del servidor ≤2 → 0, >2 → 5. **La deducción máxima es 5** (política del 07/12/2026: un altímetro mal puesto es un solo problema), y el respaldo sin documento también topa en 5 (salida vs METAR origen; llegada vs QNH bajo TL) |
| Standard Pressure | 5 | −5 si no se aplica 1013 al cruzar la TA (`StdPressureViolation`); la resta es `std_pressure.resta` del servidor |
| IVAO Offline | 5 | −5 si desconectado al iniciar TaxiOut; la resta es `ivao.resta` del servidor |
| On-Time Departure | 5 | **Bandas del servidor sobre los minutos de desvío** (`DepartureDelayMinutes`, hoy ≤10 → 0, >10 → 5); sin documento manda el >10 min de `sched_out` del cliente |
| Touchdown Zone | 7 | **v0.9.30, proporcional a la pista** (`Helpers/TouchdownZonePolicy.cs`): 0 si ≤ `max(1.500 ft, 15 % de la pista)` con techo **3.000 ft**; 3 si ≤ `min(3.000 ft, mitad de pista)`; 7 por encima. **Sin dato de longitud → 1.500/2.500.** El techo no se negocia: en pista larga, 3.200 ft siguen siendo 7 |
| Centreline Deviation | 7 | ≤10 ft=0, ≤30=3, >30=7 — activo si `CenterlineDeviationFt>0` |
| Localizer Alignment | 5 | ILS not tuned=−3; **una desviación >5° = −1** (`ExcursionCounter`: 0,5 s fuera y re-arma al volver; cap 2). Omitido si NAV1 difiere >0.05 MHz del ILS a 1000 ft |
| Minimums Compliance | 5 | −5 si `BelowMinimums=true` (resta de `minimums.resta`); la tolerancia de la DA también es del servidor. Omitido si Localizer fue omitido |
| Procedure Speed | 10 | 3 pts/violación de restricción SID/STAR al pasar el fix, cap 10 |
| Engine Stabilization | 5 | −5 si algún motor en marcha no establecido (aceite/N2) al entrar en pista. **N2 real de `0x2008`/`0x2108`** (`FLOAT64`, +0x08 del bloque); hasta la 1.0.9 se leía `0x2220`/`0x2420`, que son fuel flow del motor 3 y, en un trimotor, daban −5 en cada vuelo (`Lqp1y7MRjlnnEWZb`, N2 de 65.515 % a 13.025.521 %). Guardas **por motor** y la línea de pista publica cifra y umbral |
| **Single Engine Taxi** | **+5** | ≥50 % del **tiempo** en movimiento con un motor, por fase (salida **o** llegada), **medido por desplazamiento** (`GroundMotion`: la GS del sim publica 4-7 kt con el avión aparcado) y **sin contar el tiempo sin motor en marcha**. El rodaje completo se publica en el log, pero **no relaja nada**: `(a+b)/(w1+w2) ≥ 0,5` con las dos fases por debajo es imposible (`SingleEngineTaxiPolicyTests`) |

---

## NavData

### NavDataService — `Services/NavDataService.cs`

```csharp
void PrefetchAirport(icao)
RunwayTouchdownResult FindTouchdownRunway / FindTakeoffRunway / GetRunwayThreshold(airport, lat, lon, heading)
RunwayTouchdownResult SelectApproachThreshold(runways, lat, lon, heading)   // internal static, puro (v0.9.9)
    // "¿está en final?" = rumbo ±15° (magnético) + ≤2 NM del eje VERDADERO + along ≤ 0 (antes del umbral)
bool IsWithinFinalCone(crossTrackNm, distToThresholdNm)                     // internal static, puro (v0.9.9)
    // plausibilidad angular: |cross| ≤ max(0.25 NM, dist·tan 4°)
bool IsPlausibleDiversionDescent(altMslFt, fieldElevFt, distToThresholdNm)  // internal static, puro (v0.9.9)
    // gradiente de descenso usable: AGL/dist ≤ 700 ft/NM (6.6°)
bool IsPlausibleDiversionDistance(alternateNm, plannedNm)                   // internal static, puro (v0.9.9)
RunwayEntry    FindRunwayEntry(airport, lat, lon, heading)
string         FindNearestTaxiway(airport, lat, lon, heading)       // penaliza ×2.5 segmentos >50°
double         FindTaxiwaySegmentBearing(airport, taxiwayName, lat, lon)
HoldingPoint   FindHoldingPoint / ParkingSpot FindNearestParking
IlsData        GetIlsForRunway / ApproachInfo GetApproachType / IList<ApproachFix> GetApproachFixes
(double DistNm, double LateralFt) ComputeApproachMetrics(...)  // static
Task<NearestApproachAirportResult> FindApproachAirport(lat, lon, heading, radiusNm=20, headingTolDeg=15)
    // GET /nearest/approach-airport/ — resuelve aeropuerto+pista por posición/heading,
    // desambigua pistas paralelas por cross-track (score); ver sección dedicada abajo (v0.8.9)
```

**Geometría flat-earth** (`ProjectOnRunway`/`WithinFootprint`):
- `along = dE·sin(bearing) + dN·cos(bearing)` → dist al umbral; `Math.Max(0,…)` es crítico
- `cross = dE·cos(bearing) - dN·sin(bearing)` → desviación centreline
- `bearing_rad` es el **bearing geográfico verdadero** via `TrueRunwayBearing(rwy)` (threshold→end WGS-84). Usar `rwy.Heading` (magnético) produce hasta 600 ft de error en aeropuertos con variación ≥13° (casos TJSJ −14°W, SKBO crab 3°).

**La capa 2 de la pista (v0.9.75).** `NavRunway` publica desde el 18/11/2026
`tch_ft`/`tch_source`/`tch_unavailable` (TCH **derivado** por NavData; `null` con
`displaced_threshold`, `no_ils` o `incoherent_geometry`). `elevation_ft` de la pista es la elevación
del **umbral**, no la del aeropuerto (que es el extremo más alto); el `end_elevation_ft` sale de la
pista **recíproca** (aproximación de pocos pies, porque su umbral puede estar desplazado).
`SelectApproachThreshold`/`ProjectOnRunway` los copian a `RunwayTouchdownResult` y de ahí a
`TouchdownState` → `flights` → `metrics`; el **TCH de carta no se inventa**.

### NavDataClient — `Services/NavDataClient.cs`

```csharp
static bool IsReachable, IsKeyValid, IsAiracExpired
static void PrefetchAirport(icao)
static List<NavRunway/Taxiway/Parking/HoldShort/Approach> Get*(icao)
static NavAirportInfo     GetAirportInfo(icao)          // transition_altitude/level_ft → double?
static List<NavProcedure> GetSids / GetStars(icao)
static List<NavIls>       GetIls(icao)
static List<NavAirportWaypoint> GetAirportWaypoints(icao, radiusNm)
static Task<NavAirspacesResult> GetAirspacesAsync(lat, lon)
    // el radio lo declara el servidor (`radius_nm`): 200 nm con su índice propio (29/09/2026;
    // había bajado a 54). El resultado distingue «no pude preguntar» (Unavailable) de «aquí no
    // hay nada» (200 vacío), respeta `Retry-After` del 503 POR PUNTO y trae `source`
    // (local|openaip_api), `capped` y `countries`, que el log de la ruta pinta
static Task<NavApiTestResult>   TestApiAsync(apiKeyOverride, urlOverride = null)  // llama NavDataCache.SyncAirac()
static Task<BriefingCheckResult> CheckAnnouncementAsync(phase, lang)
static Task<byte[]>              FetchBytesAsync(path)
static Task<NavWeather>          GetWeatherAsync(icao, forceRefresh = false)  // TTL 5 min + hora de observación
```

Caché por capas: (1) `ConcurrentDictionary` en sesión por ICAO → (2) `NavDataCache` SQLite por AIRAC → para airspaces: (3) `_airspaceMemCache` en sesión + (4) `airspace_entries` SQLite TTL 7 días.

Auth: `X-API-Key` + `X-Origin-Domain`. **La clave NO sale del `.config`** (desde 0.9.26 no hay respaldo: si alguien la escribe ahí, se ignora): llega en el sobre de phpVMS, y sin sobre la sesión vuela **sin NavData** avisando una vez con el motivo.

**La clave ya no viaja en el `.config` y no tiene respaldo (v0.9.25–v0.9.26).** La `navdata_api_key` **estaba publicada** en el
`.config` que se descarga del gestor de ficheros —**hay que rotarla**, el cambio solo evita que viaje
de aquí en adelante—, así que el `.config` publicado la deja **vacía** y se pide a phpVMS
(`GET {vms_api_url}/api/navdata` con **`X-API-KEY`**; `Authorization: Bearer` **no** vale, 401) en un
sobre **HKDF-SHA256 + AES-256-CBC + HMAC-SHA256** con **BCL pura** (GCM exigiría BouncyCastle):
salt/AAD `vmsopenacars/navdata/v1`, info `navdata-api-key-cbc`, 64 B de material (32 enc + 32 mac),
IKM = la `vms_api_key` del piloto, **MAC antes de descifrar** y en tiempo constante. Se abre **una vez
por sesión** (límite del servidor: **30/min por piloto**), vive **solo en memoria** hasta `expires_at`
y **nunca** se escribe en config, logs ni telemetría; `503`/`401`/`400` dejan la sesión sin NavData y
**el vuelo sigue**. La `url` del sobre (**base completa**) se usa **tal cual**, y solo si no viene se
cae a `navdata_api_url`. Código: `Helpers/NavDataCipher.cs`, `Helpers/NavDataKeyState.cs`,
`Helpers/NavDataKeyPolicy.cs`, `Services/NavDataKeyProvider.cs`, `Services/Http/NavDataRequest.cs`.

**Aviso de NavData del 29/09/2026** (respuesta y confirmación en `Docs/`): de sus seis cambios,
**cinco no nos tocaban** —no leemos `parkings[].heading`, ni `ils_freq_mhz` sin comprobar `null`, ni
`airway.direction`, ni `has_vertical_angle`; y el 404 de `/nearest/approach-airport/` ya se trataba
como «sin resultado»—. **El que dolía era `/airspaces/`**: devolvía **503** cuando OpenAIP no
respondía y no había caché, y eso llegaba como lista vacía = «cielo vacío». Medido entonces en un
SKCG→KBOS: **12 de 16 muestras daban 503**. **Ya está arreglado en su lado** (índice propio desde los
bulk exports por país, 129 países, radio de vuelta a 200 nm): recorriendo la ruta con el muestreo
actual, **24/24 consultas OK y 613 espacios aéreos** (antes 11). Confirmado a NavData que **enviamos
rumbo verdadero**; cerrado con `heading_reference=true`, que hace que el servidor convierta con el
`mag_var` del candidato —medido en SKCG: `heading_diff_deg` de 7,8° a **0,7°**—. Pendiente menor:
las comparaciones **locales** de pista (`SelectApproachThreshold`) siguen siendo verdadero contra
magnético; se arreglaría con el `mag_var` del aeropuerto, **ya publicado** (30/09/2026) en `/airport/{icao}/` y `/runways/` o
leyendo la variación del simulador.

**La sección *NavData API* del formulario se retiró en v0.9.27**: la clave llega en el sobre y la URL
ya no se edita —cambiarla exige el `.exe.config`, como antes de v0.9.11—. El botón **TEST** (histórico,
v0.9.11) validaba una URL escrita sin guardarla. `navdata_api_domain` **sigue** sin campo: se deduce del
host de `vms_api_url` y solo se define a mano si NavData vive en otro dominio.

**Rejilla del formulario: una celda, un control.** `SettingsForm` construye todo con índices de
fila explícitos y sin comprobación: dos controles en la **misma celda** de un `TableLayoutPanel`
no dan error —el último se pinta encima— y el síntoma es un rótulo tapado, no un fallo. Pasó al
añadir la URL en v0.9.11 (el rótulo *NavData API* se quedó en la fila de la Key) y se corrigió en
v0.9.12. Al insertar una fila hay que **renumerar todo lo que va debajo** y comprobar el resultado
celda por celda, no solo que compile.

**Reparto de espacio en `SettingsForm` (v0.9.12).** El alto útil de contenido es `alto de ventana
− 99` px: barra de título 35 + panel de botones 44 + `Padding` 4 y 16. La columna izquierda son
filas de 35 px, así que **cada fila nueva hay que pagarla**: 12 filas = 420 px y de ahí la ventana
en 920×530 (`MinimumSize` al mismo alto, para no poder encogerla hasta cortar la rejilla). Un
resultado de texto largo no debe compartir celda con botones ni resolverse con aritmética de
`Resize`: eso es lo que recortaba el mensaje de estado de NavData hasta v0.9.12. Se usan filas
separadas y `FlowLayoutPanel` para los grupos de botones.

Rótulos y campos de la columna izquierda, en orden: ApiUrl, ApiKey, SimbriefUser, Airline,
Language · *── SimBrief Dispatch ──* · SimbriefUnits, SimbriefCI, SimbriefRmk · *── NavData API ──* ·
NavData (resultado del test), y una fila sin rótulo para `[REFRESH] [TEST]`. **Los campos de la URL y de la clave se retiraron en v0.9.27.**

### NavDataCache — `Services/NavDataCache.cs`

SQLite `NavData_cache.sqlite` junto al exe. Tres tablas:
- `airport_entries (icao, data_type PK, airac_cycle, json_data)` — data_type ∈ block/sids/stars/ils/waypoints
- `navaid_entries (cache_key PK, airac_cycle, json_data)`
- `airspace_entries (tile_key PK, cached_at, json_data)` — TTL 7 días, **no vinculado al AIRAC**

`SyncAirac(cycle, validUntil)` purga `airport_entries` y `navaid_entries` del ciclo anterior (no toca airspaces). `Initialize()` auto-purga todo si `airac_valid_until` expiró.

Tile key airspaces: `"{round(lat)}:{round(lon)}"` — bucketing a 1° para maximizar hits de caché.

### AirspaceMonitorService — `Services/AirspaceMonitorService.cs` (v0.6.9)

Monitorea espacios aéreos de la ruta activa e IVAO ATC/ATIS. Thread-safe; eventos en thread-pool.

```csharp
event Action<NavAirspace>                  OnAirspaceAlert    // Prohibited/Restricted/Danger
event Action<NavAirspace, NavAirspaceFreq> OnAirspaceEntered  // CTR/TMA/RMZ entrada
event Action<NavAirspace>                  OnAirspaceExited   // CTR/TMA/RMZ salida
event Action<IList<IvaoAtcStation>>        OnAtcUpdated       // poll IVAO completo (3 min)

Task InitRouteAsync(originIcao, destIcao)  // muestrea el arco cada 0.75×radio (AirspaceRouteSampler)
                                           // y no pisa lo cargado si no hay datos frescos
void CheckPosition(lat, lon, altFt)        // ray-casting GeoJSON + límites verticales
void TriggerIvaoRefresh()
// LastAirspaceLoadUnavailable / Partial / Samples / Count / Source / Capped / Countries: cómo fue
// la última carga, para que el log no diga «0 espacios aéreos» cuando el servidor no contestó (503)
// y para poder reportar a NavData los corredores servidos por el respaldo o sin export de país
```

IVAO polling: `GET https://api.ivao.aero/v2/tracker/whazzup` → `root["clients"]["atcs"]`. Callsign `{ICAO}_{POS}` — match por ICAO exacto o prefijo 2 chars FIR. **`originIcao` y `destIcao` se añaden explícitamente a `_relevantIcaos`** (v0.6.7) — garantiza que TWR/GND/DEL locales siempre se capturan incluso si NavData no devuelve ningún airspace cuyo `ExtractIcao()` coincida.

**Integración MainViewModel (v0.6.9):** `InitRouteAsync` dispara tanto en `StartFlight()` como en `SetActivePlan()` (background Task) con posición inicial del avión → airspaces + ATC visibles en cuanto se carga el OFP. `CheckPosition` + `UpdateAircraftState` throttleado a 30 s en `OnRawDataUpdated`. `TriggerIvaoRefresh()` en fases Descent y Approach. `Reset()` en los 3 exit paths. `PollIvaoAsync` aplica 3 filtros: suppressión de duplicados consecutivos, distancia (150 NM / 80 NM en approach), y priorización por fase (solo destino + APP/DEP en approach).

**MapForm.SetAirspaces:** `GMapPolygon` por tipo — opacidades al 50% respecto a v0.6.6. Prohibited=rojo(20,220,0,0 / 95,200,0,0), Restricted=naranja, Danger=amarillo, CTR=cyan, TMA=azul, ATZ=azul claro, RMZ=violeta. GeoJSON `[lon,lat]` → `PointLatLng(lat,lon)`.

**MapForm.SetAtcStations (v0.6.7):** formas geográficas `GMapPolygon` estilo WebEye — radio 20 nm, escalan con el zoom:
- TWR → círculo, borde rojo (170,220,50,50), relleno rojo muy bajo (30,220,50,50)
- GND → estrella 4 puntas alineada N/S/E/W, amarillo (170,220,190,0)
- DEL → estrella 4 puntas rotada 45°, naranja (170,255,130,0)
- Puntas de GND rozan el borde del círculo de TWR (mismo radio 20 nm)
- `AtcLabelMarker` centrado en ARP: texto ICAO 7pt Consolas Bold + shadow 4px + dot 4px
- APP/CTR/DEP/FSS → `AtcStationMarker` text-box sin cambios
- Helpers: `MakeCirclePolygon(lat, lon, radiusNm, fill, stroke, n=72)` / `MakeStarPolygon(lat, lon, outerNm, innerRatio, startDeg, fill, stroke)`

`IvaoAtcStation` (en `AirspaceMonitorService.cs`): `Callsign`, `Icao`, `Position`, `Frequency`, `AtisLines`. DTOs airspace en `Models/NavData.cs`: `NavAirspace`, `NavAirspaceLimit`, `NavAirspaceGeometry`, `NavAirspaceFreq`.

**Crédito de las teselas del mapa (v0.9.16).** El mapa pinta en su esquina inferior derecha el crédito
del proveedor activo —lo exigen las condiciones de CARTO («CARTO and OpenStreetMap must be credited on
every map») y las de ESRI—. Cada proveedor lo publica en el campo `Copyright` que GMap.NET define para
esto, `MapAttribution.For` decide el texto y **`MapAttributionTests` impide que un proveedor quede sin
crédito**: al añadir uno nuevo al combo hay que darle el suyo. El rótulo es transparente al ratón
(`AttributionLabel` → `HTTRANSPARENT`), para que esa esquina siga arrastrando el mapa.

---

## Revisión de la ruta antes del despegue — v0.9.73

**El aviso que llega a tiempo es el del prefile, no el de vuelo.** Caso que lo motiva (phpVMS,
16/11/2026): el vuelo **863 (SKBO–KATL)** entró en **SKR11 / BARRANQUILLA** (restringida,
GND–FL999, permanente) porque el plan de SimBrief pasaba por dentro; el ACARS lo detectó **en vuelo**
(17:30:55) y al presentar el PIREP ya no había nada que corregir.

- **Se manda `simbrief_id` en el prefile** (`SimbriefPlan.SimbriefId` = `params.request_id` de
  SimBrief; **no** `static_id`, que en el OFP real del 16/11/2026 venía **vacío** y se repite entre
  planes). Sin ese campo el servidor no revisa nada y `route_warning` vuelve `null`. Se **omite** del
  cuerpo cuando no hay id.
- **Se lee `route_warning`** del recurso (`{area, limits, leg, action}`, `null` si no hay nada) con
  `Helpers/RouteWarningParser`: defensivo y **nunca lanza** —el prefile no puede fallar por esto—.
  `ApiService.PrefileFlight` devuelve `Models/PrefileResult` (id + hora + aviso).
- **Y se manda el `navlog`, que es el camino que sí funciona** (`route_navlog` +
  `route_navlog_version`, `Helpers/RouteNavlogPayload`): `IDENT,lat,lon,alt_ft;…`, **1.402 bytes** en
  el 863 (44 puntos), 6 decimales con **punto** siempre. Es el dato que el servidor necesita para
  intersectar segmentos **sin bajar el OFP ni tocar credenciales**, y la altitud es imprescindible
  (sobrevolar no es invadir). Degrada sin datos: sin `navlog`, con un punto sin coordenadas o con más
  de **200** puntos no se manda —**nunca media ruta**— y el prefile viaja igual. Y **phpVMS lo implementó y está verificado de punta a punta el 16/11/2026**.
- **Aviso visible antes de conectar**, con dos salidas: «RUTA REVISADA» sigue y manda
  **`fields.route_ack = 1`** al filear; «CORREGIR PLAN» **no inicia el vuelo** y cancela el prefile.
  Es el `EcamDialog` de la compuerta con **rótulos propios** (`RouteReview_BtnAck`/`_BtnFix`);
  `RouteReviewAnswer.Unavailable` = no se pudo preguntar ⇒ se sigue **sin acuse**. El acuse se une a
  la marca `restricted_airspace` en el mismo `fields` y no se manda si no hubo aviso.
  **Es un aviso previo, no una puerta**: solo el botón «CORREGIR PLAN» detiene el vuelo; cerrar la
  ventana con la ✕ continúa **sin acuse** (`RouteReviewAnswer.Dismissed`) y el texto lo dice.
- **La comprobación del cliente va por segmentos, no por muestras** (`Helpers/RouteAirspaceCheck`,
  puro): los tramos del `navlog` contra los polígonos que NavData ya dio para la ruta. Muestrear cada
  ~130 nm **no ve** una zona como SKR11 —**72 × 53 nm**— y la pierna real `DIBA1A`
  (`DIBAM → EGOKU`, **153,7 nm**) la cruza **con los dos extremos fuera**. La altitud manda
  (sobrevolar no es invadir) y sin altitud **no se descarta** el aviso. Si el prefile trae aviso, ese
  es el que se enseña; el local solo cuando el servidor no avisó.
- **`Danger` no es violación** (`Helpers/AirspaceViolationPolicy`): se pinta, no manda el PIREP a
  revisión. De los **10 PIREP** que el cliente marcó, **2 eran `Danger`**.
- **En vuelo, dentro del corredor del procedimiento planificado no se marca** (v1.1.3,
  `Helpers/ProcedureCorridor`): si el punto está a ≤5 NM de la traza del SID/STAR del navlog,
  `LogBoundedAirspace` avisa (registro y OSD) pero no llama a `RegisterAirspaceViolation`. **En el
  prefile** el `route_warning` dentro del corredor es informativo (sin «RUTA REVISADA» ni `route_ack`;
  phpVMS 33 §3). Caso `NnBoVyqDoQrenRwO` (DIMI2F nace 7,7 NM dentro de SKR50); detalle en
  `Docs/architecture.md`.
- **Verificado de punta a punta el 16/11/2026** (PIREP `aYZP527BrpMMkGAz`, cancelado): el prefile con
  el `navlog` del 863 devolvió `route_warning = {"area":"SKR11 / BARRANQUILLA","limits":"GND–FL999",
  "leg":"KAGEM–EVPIP","action":"revisar_ruta"}` y guardó `route_airspace`/`route_limits`/`route_leg`
  en `fields`. El tramo es **el que predijo la geometría del cliente**, y tarda **3,4 s** frente a
  0,6 s de cuando el campo se ignoraba: la comprobación se ejecuta. Esa respuesta literal es un test
  (`RouteWarningParserTests`).
- Test con datos reales: `vmsOpenACars.Tests/Fixtures/route-airspace-2026-11-16.json` (polígono real
  de SKR11, piernas publicadas que la cruzan, límites de SKR17/SVR2508 y la ruta real SEQM→KMIA con
  30 zonas acotadas). Detalle en `Docs/architecture.md` → "La revisión de la ruta antes de despegar".

---

## CabinAnnouncementService — `Services/CabinAnnouncementService.cs` (v0.5.9, voz 0.9.48)

**Clip si existe, voz SAPI si no.** Clips de `/briefing/check/` + `/briefing/download/` (caché `%TEMP%\vmsacars\briefing\`); las fases que NavData no publica las locuta `CabinVoice` (`System.Speech`) con `Helpers/CabinAnnouncementScript` (es/en; destino por nombre de `name`+`city`, hora local de `Helpers/LocalTimeOfDay`). `Helpers/SapiVoicePolicy` elige el idioma contra las voces instaladas.

**13 fases** (detalle en `architecture.md` → «Los anuncios de cabina»): `pushback`, `taxi_out`,
`top_of_descent`, `approach`, `on_block` por fase; `boarding` al acabar el prefetch; `after_takeoff` a
10 000 ft AGL; `cruise` >10 000 ft AGL 30 s; `on_runway` a la 1.ª luz con GS ≤ 40 kt; turbulencia
(`turbulence_on`/`_off`, `Helpers/TurbulenceAdvisor`, oscilaciones de g, 10 min de enfriamiento).
`top_of_descent`/`taxi_in` refrescan el METAR (3 s); cada PA deja línea al empezar el audio.
**`pushback`** antes de moverse y **sin chime**; **`slides_disarm`** al frenar en `TaxiIn`;
**`taxi_in`** al despejar la pista, no en el toque ni a 40 kt.

**Idioma:** `Pilot.AirlineCountry` → `SpanishCountries` → `"es"`/`"en"` (no anglohablante: inglés). **Supresión:** `aircraftSeats ∈ (0,40)`. **Settings:** `chkCabinAnnouncements`, `trkCabinVolume` (en caliente), `btnTestCabin` (13 fases). Claves: `cabin_announcements_enabled` / `_volume`.

Detalle: `architecture.md` → "Los anuncios de cabina".

---

## SystemInfoHelper — `Helpers/SystemInfoHelper.cs` (v0.6.6)

```csharp
static string OsSummary   // "{ProductName} / RAM {n} GB" — detecta Win11 por BuildNumber ≥22000
static string CpuSummary  // "{ProcessorNameString} / {ProcessorCount} threads"
static string GpuSummary  // "{DriverDesc} / VRAM {n} GB"  (o "VRAM ?")
static string SimSummary  // asignado en SetSimVersion() al conectar FSUIPC
```

**GPU** (`GetBestGpu`): registro `HKLM\...\{4d36e968...}`. Rango: NVIDIA=3, AMD/Arc=2, otros=1, Intel=0. Filtra adaptadores virtuales. Fallback DXGI COM P/Invoke (`CreateDXGIFactory`) cuando VRAM del registro=0 — necesario para GPUs ≥4 GB (DWORD overflow) y Optimus Render-Only.

**CPU** (`GetCpuString`): `HKLM\HARDWARE\DESCRIPTION\System\CentralProcessor\0\ProcessorNameString` + `Environment.ProcessorCount`.

**Uso en StartFlight:** batch ACARS de 5 entradas `log` → phpVMS: versión, CPU, GPU, OS, NavData AIRAC.
**Prefile:** `GetPrefileNotes()` → campo `notes` phpVMS (versión + OS + GPU + Sim).

---

## OSD Overlay — v0.5.4

TopMost, click-through, centrado en pantalla configurada, 40 px desde borde. Thread-safe. Audio: `OsdAudio.Play(severity)`, 4 WAV EmbeddedResource.
**v0.9.81 — tarjeta pintada:** GDI+ (`OsdStyle`/`OsdCardText`/`OsdCardRenderer`), Segoe UI en vez de Consolas, `ShowCard` para el toque (720×200) y plantilla simple con el texto intacto; esquinas por `Region` y banco de pintado en `%TEMP%\osd-preview\`. Detalle en `Docs/architecture.md` → "OSD: la tarjeta pintada (v0.9.81)".

App.config: `osd_enabled`, `osd_sound_enabled`, `osd_duration_seconds` (def 4), `osd_screen_index`, `osd_opacity` (def 90), `osd_airspace_alerts` (def true).

**Log visible (`debug_log`, v0.9.77):** la casilla *Show debug lines* → *Mostrar líneas de depuración*
(auto-guardada y aplicada en caliente, sin reiniciar) enseña los volcados que `Helpers/DebugLogPolicy`
clasifica como depuración (`🛠` del panel, `↳ TWY …`, `Reversa:`, `Motor:`, `📊 PIREP Status`).
**Ausente = apagado** y no se añade a `App.config`/`App.Release.config`: el `.config` ya instalado no la
trae. Filo imprescindible: **solo se filtra la línea visible**; el espejo al PIREP sigue recibiendo
**todo**, con la bandera `[DBG] ` delante (literal estable para que phpVMS filtre con `LIKE '[DBG] %'`).
**Marca explícita (v0.9.78):** el informe de arranque (OS/CPU/GPU, bitness, nativas) y el aviso del
enlace (`SimLink_Unavailable`, traducido) van con `UIService.AddLogDebug`; la guarda de «nunca ocultar»
manda también sobre la marca, y en arranque (sin PIREP) lo oculto no se guarda.

**Avisos de espacio aéreo en el OSD (v0.9.10, +v0.9.56):** `osd_airspace_alerts` (fila *Airspace zones* →
*Alert on the OSD*) silencia **todo** aviso de espacio aéreo en el OSD: las zonas acotadas y las entradas en
CTR/TMA/ATZ/RMZ (`nk2a96dl5vO0B2ab`: **19** con la casilla apagada). Las **`CTA`** (clase E) van **solo al
registro** (`Helpers/AirspaceOsdPolicy`). Log y polígono **no** se suprimen, aplica en vuelo, y una **invasión
real** se anota igual: manda el vuelo a revisión.


**Triggers OSD (MainViewModel → OnOsdMessage / OnOsdCard):**

| Momento | Texto | Sev |
|---|---|---|
| StartFlight ok | `FDA-ACARS ACTIVE` | Success |
| TaxiOut / TakeoffRoll / Cruise / Descending / Approach / OnBlock | texto de fase | Info |
| Touchdown | `ShowCard` — tarjeta con fpm, G, IAS/GS, actitud y hora UTC | según fpm |
| PIREP filed | `PIREP FILED — SCORE: XX/100` | Success |
| Climb ≥10 000 ft AGL | `10 000 FT` | Info |
| Descent ≤10 500 ft luces apagadas | `LANDING LT OFF` | Warning |
| Penalty lights | `PENALTY  <LT>  −5 PTS` | Warning |
| TA / TL | `TRANS ALT SET STD 1013` / `TRANS LEVEL SET QNH` | Warning |
| Overspeed | `OVERSPEED  XXX KTS` | Critical |
| Unstabilized | `UNSTABILIZED  −N PTS` | Critical |
| Single engine taxi | `SINGLE ENGINE TAXI  +5 PTS` | Success |
| Airspace Prohibited/Restricted/Danger | `AIRSPACE  {TYPE}  {ICAO}` | Critical |
| Airspace CTR/TMA/RMZ entrada | `{TYPE}  {ICAO}  {freq} MHz` | Info |

---

## Landing Analysis

SQLite `landing_log.sqlite`. Tablas: `flights` (1/vuelo) + `approach_track` (puntos 2 s, AGL<3000 ft).

**Orden crítico en SendPirep:**
```
SnapshotLandingRecord()   ← ANTES de await FilePirep — captura plan + touchdown
                             + copia de las DOS trazas (aproximación y flare) — v0.9.34
await FilePirep()         ← llama ResetFlightState() → _activePlan=null, touchdown data=0
ResetTelemetry            ← corre TelemetryCoordinator.Reset() → vacía el buffer del flare
éxito → record.Score = LastFlightScore  ← única propiedad que NO se resetea
      → LandingLogService.SaveFlight(record, approachSnapshot) + SaveFlareTrack(flareSnapshot)
```

**Las dos trazas se copian antes del `await` (v0.9.34)**: el reset del vuelo vacía el buffer del flare
y el guardado va después, así que leerlo en vivo dejaba `flare_track` con **0 filas en todos los
vuelos**. `flights.flare_capture_armed` guarda «la captura se armó» y **no** es «hay filas en
`flare_track`». El caso medido, en **`Docs/architecture.md` → "El orden de la copia de las trazas"**.

`LandingAnalysisForm`: 4 gráficos VERTICAL/LATERAL/IAS/VS, eje X 5NM→0. Suavizado Gaussiano (window=7) en LATERAL/IAS/VS, no en VERTICAL. **En el aterrizaje se guarda la meteo** (METAR del destino + viento del simulador y sus componentes en cara/cruzada, `Helpers/WindComponents.cs`), que va al PIREP en el `notes`, y el perfil vertical tiene un **closeup del toque** con la pista, el umbral y el punto de toque (`Helpers/TouchdownCloseupGeometry.cs`) — v0.9.31. **El analisis del aterrizaje y el flare** (v0.9.31 a v0.9.38) esta contado entero, con sus causas y sus cifras, en **`Docs/architecture.md` -> "El analisis del aterrizaje y el flare"**, y su deuda de verificacion en **`Docs/ESTADO-FLARE-2026-10-08.md`**. En una linea: traza fina del flare en `flare_track` a 10 Hz nominales (~8 reales, v0.9.37), closeup del toque con la Y autoescalada y el eje X en pies, ventana propia del FLARE, flaps y corte de potencia (N1), cabecera de datos para compartir el grafico, y **el analisis fileado a phpVMS**; la traza de 2 s es el respaldo cuando no hay fina, y el grafico dice cual usa.

**La altura del aterrizaje (v0.9.75).** El `agl_ft` de la traza es `altitud − elevación del plan`, y
el plan puede no traerla (licitación, retomado): `SimbriefPlan.HasDestinationElevation`/`HasOriginElevation`
lo distinguen y `FlightManager.TraceAglFt` devuelve **`null`** en vez de 0; la traza **no fuerza 0 en
tierra** (ese 0 era un cierre, no una medida). Viajan además `alt_msl_ft` y `radio_alt_ft` por muestra y
`radio_alt_zero_ft` en `metrics`: `radio_alt_ft` es la **altura de ruedas**
(`max(0, radar − cero)`, `Helpers/RadioAltPolicy`), con el cero medido como mediana de las muestras en
tierra del principio del vuelo (**0,41 ft** en el ToLiss A320, **12,15** en el Fenix: el mismo tipo).
La referencia de llegada es **pegajosa**: un go-around (`Approach → Climb`) ya no vuelve al origen.

**Cambio de semántica del `agl_ft` (v0.9.75)**: en tierra ya no es 0; es `altitud − referencia` y
puede ser negativo (el desfase del datum). El consumidor que descartaba las muestras en tierra por
ese 0 debe descartar solo **`on_ground && agl == 0`**, que es el cierre de las trazas **viejas**; un
valor en tierra distinto de 0 es una medida y se conserva. phpVMS corrigió su filtro el 18/11/2026.

**La pista se resuelve en el primer contacto (v0.9.76)**: `LookupRunwayData` usa
`TouchdownLat`/`TouchdownLon`/`TouchdownHeadingDeg` del `TouchdownState`, no la posición del evento de
FSUIPC, que puede llegar **después de la rodadura** (33 s en `nELjXrV8mvZg2PZK`, ya pasado el extremo
de la 35) y dejaba a null umbral, extremo, TCH y senda. **Pero hasta la 1.0.17 esa sustitución copiaba
ceros**: `DetectEvents()` corre **antes** de `EmitRawData()`, así que la captura aún no existe y la
geometría salía `null` en **todos** los vuelos (3/3 medidos el 06/12/2026, con «heading 0°» en el
registro). Desde la 1.0.18 solo sustituye **si hay captura**, y sin pista `touchdown_dist_ft` viaja
`null`, no `0`. Y la muestra del cierre
**`stopped:on-ground` sí se guarda** (la única excepción a «la muestra del cierre no entra»), para que
la traza tenga `on_ground = true` y el toque real; `stopped:post-touchdown` sigue sin guardarla.

---

## ILS / Approach Detection — v0.4.4

Carga al entrar en fase Approach → `Task.Run(LoadApproachData)` → `FlightManager.SetApproachData(ils, approach, fixes)`.

A 1000 ft AGL: compara `Nav1FrequencyMhz` vs `_expectedIls.FrequencyMhz` (±0.05 MHz).
- Coincide → ILS confirmado, scoring normal.
- No coincide → anula ILS, omite Localizer + Minimums sin penalizar (`Log_IlsApproachSkipped`).

Bajo 500 ft AGL: `_localizerViolations++` si |hdgDelta|>5° (cap 2). Check DA para `_belowMinimums`.

FsuipcService offsets: `0x0350 INT16` NAV1 freq BCD (`100+d3×10+d2+d1×0.1+d0×0.01`), `0x0C4E INT16` NAV1 OBS. **Cada ciclo de 20 Hz** (`polling_interval_ms` 50 ms) hace **una** llamada a `FSUIPCConnection.Process()` que trae **todos** los offsets: muestrear más fino **no cuesta lecturas nuevas**, solo decodificar.

---

## Aeropuerto de llegada distinto al planeado — v0.8.8–v0.9.42

Aterrizar en un aeropuerto distinto al planeado se detecta con `NavDataService.FindApproachAirport`
tras seis filtros y fuera del corredor de la llegada del plan; el PIREP se corrige al filear.
**v0.9.42**: la puerta previa a la consulta (`Helpers/DiversionQueryGate`) pregunta por la **altitud
MSL** (techo 10 000 ft), no por el AGL del destino planeado; `CurrentAGL` no se toca.

> Causa raíz, cifras y los casos reales (`wk0896ajpxKalPrp` a SKMR, falso SKTL/SKGY, KBOS, SKBO) en
> **`Docs/architecture.md` → "Aeropuerto de llegada distinto al planeado"**: lo largo va allí.

## RAAS y guía de rodaje — v0.9.14–v0.9.15

Dos piezas: los avisos tipo RAAS y la guía giro a giro por la ruta que elige el piloto.

- **Cuándo (v0.9.17)**: el popup sale **después del pushback**, nunca durante. Las tres salidas para
  abrirlo son el fin del empuje (freno puesto), la luz de taxi ya con el avión libre y `TaxiOut`
  para un puesto remoto; además, **«Cambiar ruta de rodaje (ATC)»** en el menú de la bandeja se
  salta el «una vez por vuelo» y el filtro de «la ruta no cambió», y recalcula desde la posición
  actual. El popup trae la lista de pistas (por defecto la del OFP, `SimbriefPlan.OriginRunway`), la
  ruta editable que sugiere el grafo y los ajustes de RAAS.
- **Avisos** (`Helpers/RaasAdvisor.cs`, puro y con estado): `APROXIMANDO PISTA` y `ESPERA ANTES DE
  PISTA` a 150 m / 40 m del hold-short **yendo hacia él**: desde v0.9.74 «hacia él» es el **cono de morro de 45°** sobre el punto de espera y `HoldingPoint.HeadingToward` lo calcula de verdad (`HoldShortSelector.IsToward`) — antes era `true` fijo y con 90° de tolerancia, y en `ez9OqzRnYxbnGLR8` avisó tres veces de la 14L rodando por `A→P` con la `A2` en paralelo; `CALLE X A LA DERECHA/IZQUIERDA EN N M`
  a 250 m del cruce y `GIRA AHORA` a 60 m; `FUERA DE RUTA` (15 s fuera de ruta y **≥50 m** de
  progreso hacia el umbral); `RUTA COMPLETA`. Uno por situación y **una vez por maniobra** (v0.9.67): cada giro por `turn:<índice>:<calle>`, el hold-short por **punto de espera** y solo se re-arma cuando la situación cambia —pasar el cruce, cambiar de tramo o de pista, o salir de la banda de distancia y volver a entrar—, nunca por reloj (con los 20 s de antes, `K1 A LA DERECHA EN 80 M` salió 6 veces en `nROPdk4GxYY5AOy1`). Se evalúan a **1 Hz sobre la
  telemetría cruda**, no sobre el envío de posiciones a phpVMS; **con la guía activa ese envío baja
  a 5 s desde 0.9.23** (`UpdateIntervalPolicy`, que decide las **tres** puertas que lo frenaban: el
  intervalo, el suelo de envío y el umbral de deduplicación de `HasSignificantChange`); **sin guía
  no cambia nada** — y desde v0.9.31 la guia entera se apaga con un **checkbox en Settings** (`taxi_guidance_enabled`): corta avisos, voz y popup de ruta, y devuelve la traza a 30 s, todo **sin reiniciar**.
- **Grafo** (`Helpers/TaxiGraph.cs`, puro): extremos de segmento a ≤45 m son un nodo, Dijkstra
  hasta el umbral de la pista → secuencia de calles; resuelve también el cruce y el lado del giro.
  El `node_id` está implementado y **apagado**. Desde 0.9.23 el cliente **publica su ruta propuesta**
  (`planned` con `text`, `runway`, `polyline` y `dataset_version`) por
  `POST /taxi-routes/observations`, una vez por vuelo (**apagado por defecto desde 0.9.24** hasta que NavData publique su almacén: `taxi_planned_observation_enabled`; con el interruptor apagado no se construye el cuerpo ni se sale a la red).
- **Voz SAPI** (`Services/RaasVoice.cs`): cola FIFO en hilo propio —el hilo de telemetría nunca se
  bloquea—, volumen propio, y **degrada en silencio** si el equipo no tiene voces (lo dice una vez
  en el log). Usa `System.Speech`, que va con .NET Framework: nada que distribuir.
- **Cada log lleva su fase** (`Helpers/AcarsLogStatus`, v1.0.21): hasta la 1.0.20 las 213 líneas de un
  vuelo iban con `status: "SCH"` y la fase se perdía (medido en el dump de VHR672). Ahora sale de
  `FlightPhaseHelper.GetStatusCode`, **el mismo helper que las posiciones**, para que no puedan
  desincronizarse; `SCH` solo sin vuelo. phpVMS no valida el campo (09/12/2026).
- **Un cuerpo ilegible no rompe el prefile** (`ApiService.ParsePrefileResponse` y
  `DescribePrefileError`, v1.0.20): vacío o HTML → resultado **sin id** más `Diagnostic` al registro, y
  un error HTTP se cuenta por su código. Misma regla que el `route_warning`: el prefile no falla por
  leer mal. El 07/12/2026 un vuelo no empezó por un `JObject.Parse("")` dentro de `StartFlight`.
- **Un aviso, un registro (v0.9.70)**: el aviso viaja al PIREP por `/acars/logs` con el prefijo
  `RAAS:` (`LogRaasCallout`) y el log local **no** lo espeja (`Helpers/AcarsLogMirror`). Antes se
  registraba dos veces —`RAAS: APPROACHING RUNWAY 26` y `🛫 APPROACHING RUNWAY 26` a las 01:03:09
  del PIREP `D0Wy9Pa7GNB5pYEo`— porque `UIService.AddLog` espeja al PIREP todo el log. La voz no se
  duplicaba: hay una sola llamada a `RaasVoice.Speak`.

> El detalle —historia del punto de espera, base de rutas, dos fuentes de coordenadas, empalmes,
> `node_id` y el caso G74 → A3— está en **`Docs/architecture.md` → "El grafo de rodaje"**.

## Aeronave del simulador vs. OFP — v0.9.16

Tres datos del simulador para identificar la aeronave: el *title* (`0x3D00` → `AircraftTitle`,
«777-200LR»), el **modelo ATC** (`0x0618` → `AircraftIcao`, de **familia**: `B777`, `B737`,
`B747`) y `AircraftModel` (`0x0B26`). SimBrief publica en `aircraft.icao_code` el **designador ICAO
de tipo**, de **variante** (`B77L`, `B77W`, `B738`). Compararlo todo con igualdad exacta daba un
falso «AIRCRAFT MISMATCH» con el avión correcto (PMDG B77L en MSFS 2024, bloqueaba el START).

- `Helpers/AircraftTypeMatch.cs` (puro, con test) resuelve en **dos niveles**: **exacto** cuando la
  variante se puede resolver del modelo/título (`VariantFromText`, tabla de más específico a más
  genérico) y el OFP trae designador de variante —ahí `B77W` contra `B77L` **sí avisa**, que es lo
  que pidió el mantenedor—; y por **familia** (tres primeros caracteres) cuando al simulador solo le
  sale el modelo ATC. La tabla incompleta cae a familia, nunca a un aviso equivocado. Sin dato
  (`????`, vacío) no se bloquea nada.
- La variante se resuelve del `AircraftModel` **y** del `AircraftTitle`: el log ya lo enseñaba
  (`✈️ Aeronave: 777-200LR` con `📋 ICAO: B777`), solo que no se usaba para comparar. La línea del
  log pasa a ser `📋 ICAO: B77L  (modelo ATC: B777)` (`Log_IcaoResolved`) para que diga lo mismo que
  decide la validación.
- **Una pintura no lleva dígitos** (`Helpers/AircraftLivery.cs`, puro y con test): el detector de
  pintura vivía dentro `FsuipcService.GetAircraftLivery` y su último recurso devolvía cualquier
  token de 3–4 caracteres en mayúsculas, así que con el título `777-200LR` imprimía «🎨 Pintura:
  777» —el modelo disfrazado de pintura—. Si el título solo dice el modelo, no se pinta la línea.
- **El ACARS no escanea el disco del piloto** (decisión del mantenedor, v0.9.16). El nombre de la
  pintura no está en FSUIPC; se implementó resolverlo leyendo la matrícula (`0x3138`) y buscando su
  `livery.cfg` en la carpeta de paquetes del simulador, y se **retiró**: «no quiero que escanee mi
  carpeta de community; si no se puede por FSUIPC, prefiero no tener esa exactitud». Consecuencia
  asumida: un avión cuyo título solo publica el modelo no muestra pintura. No reintroducir ese
  recorrido sin que lo pida el mantenedor.
- `FlightPlannerForm` compara el OFP contra el **tipo del vuelo licitado**, no contra el
  simulador, y desde la 1.0.9 lo hace por notación (`MD11F` ≡ `MD11`, sin `F` final): el plan
  tiene que ser el del avión asignado, aunque SimBrief lo publique con otro de sus nombres.

**En X-Plane el tipo sale del `.acf` (v0.9.49).** XPUIPC no publica el tipo (`0x0618` vacío) y su `0x3D00` es la **carpeta**; `Helpers/XPlaneAcfIdentity.cs` lee `P acf/_ICAO` del `.acf` y **`AircraftTypeSource`** dice de dónde salió el designador (`flights.aircraft_type_source`). Detalle en `Docs/architecture.md`.

## Detección de fases — umbrales

| Transición | Condición | Debounce |
|---|---|---|
| Climb → Enroute | VS<200 fpm + cerca crucero, o timeout 5 min + VS<100 fpm | 10 s |
| Climb/Enroute → Descent | VS<−500 fpm **y** alt<máx−500 ft | 20 s |
| Enroute → Climb step | VS>500 fpm + alt<crucero−500 ft | 10 s |
| Descent → Approach | dist<10% totalDist o AGL<aglThreshold | inmediato |
| Approach → Go-around | VS>600 fpm + AGL 100–3000 ft + ≥30 s en Approach | 10 s |
| TaxiOut → TakeoffRoll | GS>30 kt + Pitch<1.0° | 5 s (v0.9.2) |
| Pushback → TaxiOut | **(freno puesto —fin del empuje—, o 300 s en la fase, o rodaje real: GS ≥ 8 kt 15 s con motor) + GS>5 kt sostenido** | 3 s (v0.9.40/41/55) |

> Detalle completo —la gracia de entrada de fase, el tope del pushback, el estado de motores,
> el tren y los spoilers, las reversas y el panel de PMDG— en **`Docs/architecture.md`** →
> "Detección de fases: gracia de entrada, el tope del pushback y el panel (v0.9.40–v0.9.55)".
> **Los aviones sin spoilers son una lista de tipos** (`Helpers/SpoilerlessAircraft`, ATR): su
> indicador fantasma escribía pares DEPLOYED/RETRACTED, y un tipo que no esté en la lista se
> comporta como siempre (v0.9.70).

---

## Falso "TAKEOFF ROLL" durante taxi rápido — v0.9.2

La regla que quedó: **`TaxiOut → TakeoffRoll` exige `GS > 30 kt` sostenido 5 s**
(`TakeoffRollConfirmSec`), porque un pico breve durante el rodaje declaraba un despegue que ya no se
revertía y cobraba luces y QNH de salida de forma irreversible. La causa raíz completa —el
`ProjectOnRunway` que devolvía la pista por rumbo sin validar posición, y los dos guards de un solo
intento por vuelo— está en **`Docs/architecture.md` → "El falso «TAKEOFF ROLL» durante el rodaje"**.

---

## Fase de vuelo con el avión en el suelo — v0.9.43

Del PIREP real **`RBmrBApLOjWlYmO2`** (BE58, `vmsOpenACars/0.9.38`): un rebote en la toma declaró un
touch-and-go **inexistente** 5 s después del toque (88 kt, **−178 fpm**), la fase se fue a `Climb` y no
volvió —`OnBlock` sólo se alcanza desde `TaxiIn`—, así que el piloto se quedó **sin poder enviar el
PIREP** y lo único que le quedaba era cancelar, que lo borra. Cuatro reglas nuevas, cada una con su
helper puro y su test:

- **`Helpers/TouchAndGoPolicy.cs`**: además de `GS > 60` y ≥5 s del toque, exige **ascenso sostenido**
  (+200 fpm, 3 s). La velocidad no distingue rodar de despegar; la tasa vertical sí.
- **`Helpers/GroundContactGate.cs`**: la bandera de suelo se confirma **en las dos direcciones** (3
  frames). El código ya sabía que el sim publica `OnGround=0` brevemente tras el primer contacto.
- **`Helpers/StuckAirPhasePolicy.cs`**: el reparto suelo/aire **no se fía sólo de esa bandera** (<40 kt
  y sin tasa vertical no se vuela) y una fase de vuelo con el avión rodando **vuelve al suelo** a los
  15 s, a `AfterLanding` si ya aterrizó. Es la garantía de que `OnBlock` siempre es alcanzable.
- **Referencia de elevación**: con un toque capturado es el campo de **llegada** en cualquier fase. Sin
  eso la fase equivocada medía el AGL contra el **origen** y daba **264 ft** con el avión aparcado.
- **El rodaje cuenta desde que el avión se mueve** (v0.9.54): en `rMBVEKj5PZzx0pX9` `TAXI OUT` llegó **299 s** tarde (rescate de 300 s) y **110 s** de rodaje no entraban en motor único; `Helpers/TaxiStartAccrual` los guarda desde la última parada.

- **`ON BLOCK` en 5 s con el avión aparcado (v0.9.74)**: con **freno de parqueo puesto y todos los motores
  parados** el vuelo está cerrado y no hay nada que esperar. En `ez9OqzRnYxbnGLR8` el freno se puso a las
  **02:37:45**, los motores se apagaron a las **02:38:09** y `ON BLOCK` no llegó hasta las **02:39:12** —87 s
  después del freno— porque la regla exigía 90 s y no miraba el freno. `Helpers/OnBlockPolicy` decide el
  plazo: **5 s** aparcado, **90 s** cuando falta el freno o hay hotel mode (la detección de siempre), y con
  un motor en marcha **no se cierra nunca**. `ForceOnBlock` y el rescate de `StuckAirPhasePolicy` no cambian.
- **La reversa del rodaje se ignora si es imposible (v0.9.74)**: `Helpers/ReverserPlausibility` exige
  **≥40 kt de GS** y **≤30 s desde el toque**. En `ez9OqzRnYxbnGLR8` el despliegue real fue `ENG1 11% /
  ENG2 2%` en el toque (sigue valiendo) y **22 s después**, ya rodando, el PMDG publicó **100 % / 100 %**,
  que entraba en el resumen del PIREP y arrastraba el cool-down de 180 s. Sin dato no bloquea.
- **Un backtrack por maniobra (v0.9.74)**: `↩️ BACKTRACK RWY 17` salió **dos veces** en el mismo retroceso
  (02:26:15 y 02:26:39) porque las dos ramas del seguimiento de rodaje llevaban su propia bandera;
  `Helpers/BacktrackCallout` es un estado único que se re-arma **saliendo de la pista**.

Y **`ON BLOCK` manual** (`FlightManager.ForceOnBlock`) en la bandeja y en el diálogo de `CANCEL`, que
ahora avisa de que cancela **eliminando** el PIREP. Hace el **mismo** cierre que la detección y
**publica la transición**: sin eso `MainViewModel` no habilita `SEND PIREP`.

## Teclas y piel MCDU — v0.9.45

Los 34 botones son teclas con la leyenda **retroiluminada** (`Controls/McduKeyRenderer.cs`, con test) y la ventana es un MCDU: carcasa gastada (`UI/McduChassis.cs`) y grupos hundidos como LCD (`Controls/McduSurface.cs`), paleta de `UI/McduPalette.cs`; lo apaga `mcdu_look`. Todo en **Docs/PROPUESTA-MCDU-CARCASA.md**.
**Dos trampas**: nada lleva `BackColor = Color.Transparent` sobre una superficie pintada a mano, y la rampa del plástico se calcula con `McduChassis.RampAt` (no con un degradado de GDI+ ni `PointToScreen`).
## Referencias de archivos clave

El índice de archivos está en **`Docs/architecture.md`**.

---

## Tests

`vmsOpenACars.Tests/` (proyecto hermano de `vmsOpenACars`, en la solución). **1521 tests** (1 se omite sola).
**v1.0.23**: los flaps se rotulan por el detente del 777 (`1/5/15/20/25/30`) en el registro y el
aterrizaje, y la banda 8 de `FlapsScale` separa el 25 del 30 (PIREP `37GLbJaaaar1OLZY`); detalle en
`Docs/architecture.md`.
**v1.0.24**: `FlapsLabel` sale del notch (`0x0BFC`) y `FlapChangePolicy` evita el `5 → 5`, los spoilers del mando/las dos superficies y
la presión estándar se confirma con `0x3324`/`0x34B0` (PIREP `MKal0Z40olvm8ayq`); detalle en
`Docs/architecture.md`.
**v1.1.0**: marca visible **FDA-ACARS** en pantallas/logs/mensajes; el nombre técnico y lo que lee phpVMS no cambian; detalle en Docs/CHANGELOG.md.
**v1.1.5**: panel de vuelo y tarjeta OFP rediseñados (+29 tests).
Lo que cada versión fijó en la suite —`EngineStartMonitorTests` (N2 por motor), el tipo del OFP por
notación y el B77W, la instancia única y el WAL, el OSD pintado, `FlapsScale`, `TouchdownZonePolicy`— está
en **`Docs/CHANGELOG.md`**, que es el canónico; aquí solo vive la trampa que sigue viva.

**Qué cubre la suite** — cada bloque con sus casos reales, sus fixtures y lo que no se puede
re-ejecutar sin red: **`Docs/architecture.md`** → "Las suites de tests y sus casos reales".


`InternalsVisibleTo("vmsOpenAcars.Tests")` en `Properties/AssemblyInfo.cs` permite que los
tests accedan a los tipos `internal` sin tener que hacerlos públicos.

```bash
msbuild vmsOpenAcars.sln /p:Configuration=Debug
vstest.console.exe vmsOpenAcars.Tests\bin\Debug\vmsOpenAcars.Tests.dll
```

El scoring vive en un `WinExe`, así que el proyecto de tests lo referencia vía
`ProjectReference` con `ReferenceOutputAssembly=false` (**solo** para forzar el orden de
compilación) más un `<Reference>` a `..\vmsOpenAcars\bin\$(Configuration)\vmsOpenAcars.exe`
que sí lo copia para el runtime. En **Release** el proyecto de tests no se compila.


---

## Próximas áreas

Cerradas en v0.9.8 (MetarRaw en el LOGBOOK, fallback regional de TA/TL, panel ATC/ATIS y los tramos
de carta sin coordenadas) y en v0.9.9 (la clase de falso desvío por alineación casual con un
aeródromo de la derrota: SKTL, 28M/1B9/KOWD). Lo que queda **no es falta de trabajo: es una
decisión pendiente**, casi siempre del mantenedor.

- **Circular sin vuelo real**: el modo circular está implementado y probado con geometría real de pista, pero **falta un PIREP real de circular**; ver `Docs/architecture.md`.
- **El N2 de `0x2008`/`0x2108` está pendiente de un vuelo real**: la tabla de FSUIPC lo documenta como
  «Turbine Engine N2 (%)» y el arreglo le quita al trimotor la basura de `0x2220`, pero el **58 %** no
  se ha revalidado contra un 737/777/MD-11 a ralentí —y al corregir el offset el criterio pasa a
  evaluarse en **toda** la flota, no solo en los trimotores—. Medir dos o tres tipos antes de tocar el
  umbral.
- **Rotar las claves** de phpVMS y NavData: siguen en el **historial de git**; solo el mantenedor
  puede rotarlas.
- **`vmsOpenAcars.txt`** (540 KB en la raíz, sí trackeado): volcado generado, desactualizado y con
  el usuario de SimBrief dentro. Candidato a eliminar.
- **El vuelo SKCG→KBOS del 22-23/09/2026 no tiene PIREP en la API**: o el `/file` falló, o se borró.
- **Encender el grafo por `node_id`**: medido y desbloqueado por NavData; gana en precisión.
- **La base de rutas de rodaje de NavData**: falta su fecha y sus `crossings`; el cliente ya observa.
- **`zfw` sin unidad declarada**: falta que la aerolínea diga en cuál lo espera.
- **`landing_rate = 0` frente a `null`**: si phpVMS acepta `null`, sería más honesto omitirlo.
- **Touch-and-go de varios ciclos**: solo se conserva el último aterrizaje.
- **Verificar el viaje de ida y vuelta de `fields.route_ack`**: el aviso **ya llega** del servidor
  (verificado el 16/11/2026: `route_warning` con SKR11, tramo KAGEM–EVPIP). Falta comprobar en un
  vuelo real que phpVMS guarda `route_ack = 1` cuando el piloto elige «RUTA REVISADA». El
  `simbrief_id` sigue mandándose por procedencia, pero **no es lo que hace funcionar el aviso**: eso
  es el `route_navlog`.

> Detalle completo —causa raíz, cifras, casos y lo ya cerrado— en **Docs/DEUDA-Y-DECISIONES.md** →
> "SayIntentions.AI — investigación cerrada y nada implementado", "Base de rutas de rodaje reales en
> NavData", "Campos del PIREP y avisos del RAAS", "El grafo y el `node_id`", "Tile proxy de NavData",
> "SimConnect y datarefs de X-Plane — evaluado y descartado", "Rumbo verdadero y magnético",
> "Decisiones del mantenedor pendientes", "El fin del pushback no está en NavData", "Touch-and-go,
> `landing_rate` y `PirepState`", "Deuda estructural".

