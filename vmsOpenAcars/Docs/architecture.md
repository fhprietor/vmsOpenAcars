# vmsOpenAcars — Documentación de Arquitectura

> Versión del documento: 0.9.16  
> Última actualización: 2026-09-29

---

## ¿Qué es vmsOpenAcars?

Cliente ACARS de escritorio para Windows que conecta un simulador de vuelo con una aerolínea virtual basada en **phpVMS v7**. El piloto vuela en el simulador y la aplicación registra, valida y envía el PIREP automáticamente, sin intervención manual.

---

## Stack Técnico

| Componente | Tecnología |
|---|---|
| Plataforma | .NET Framework 4.8, C# 7.3 |
| UI | Windows Forms (WinForms) |
| Sim → App | FSUIPC / FSUIPC7 — FSUIPCClientDLL 3.3.16 · XUIPC (X-Plane) |
| App → VA | phpVMS v7 REST API |
| Serialización | Newtonsoft.Json 13 |
| Plan de vuelo | SimBrief API (JSON) |
| BD de pista | NavData API (REST, HTTP client estático con caché ICAO) |
| BD de historial | System.Data.SQLite 1.0.119 (landing_log.sqlite) |
| Gráficos | System.Windows.Forms.DataVisualization (incluido en .NET 4.8) |
| PDF | PdfiumViewer 2.13 + pdfium.dll x64 |
| Audio cabina | NAudio 2.3.0 (`AudioFileReader` + `WaveOutEvent`) |
| Clima / QNH | METAR vía WeatherService |
| Localización | JSON (en.json / es.json) |
| Configuración | App.config + Settings.settings |

---

## Capa de telemetría: SimConnect y datarefs de X-Plane — evaluado y descartado (se sigue con FSUIPC)

**Estado: evaluación cerrada, NO se migra.** Lo planteó el mantenedor (quitar a los pilotos de MSFS
el requisito de instalar FSUIPC7) y lo cerró él mismo: **«mejor dejémoslo quieto, seguimos con
FSUIPC»**. El análisis se queda aquí a propósito —es el motivo de la decisión y evita que alguien
repita el estudio—, y al final están los **disparadores** que la reabrirían.

### Por qué se planteó

Hoy **todo** el acceso al simulador pasa por `Services/FsuipcService.cs` (FSUIPCClientDLL 3.3.16,
offsets crudos; XUIPC para X-Plane). Eso obliga a que un piloto de **MSFS tenga FSUIPC7 instalado**
para usar el cliente, y nos ata a que los offsets sigan significando lo mismo entre versiones del
simulador —justo lo que falló en v0.9.16, cuando `0x3D00` dejó de devolver el *title* y pasó a
devolver el modelo—.

SimConnect es la API **nativa** de MSFS (FSUIPC7 va por encima de ella) y, para lo que hacemos,
aporta:

1. **Nada que instalar** en MSFS: el cliente SimConnect viene con el simulador. Es el argumento
   fuerte de la migración.
2. **Rumbo sin ambigüedad**: `PLANE HEADING DEGREES MAGNETIC` y `...TRUE` por separado, lo que
   cierra el pendiente de "Próximas áreas" sobre en qué referencia llega el rumbo del avión.
3. **Identidad del avión como variables** (`TITLE`, `ATC MODEL`, `ATC TYPE`, `ATC ID`) en vez de
   offsets que cambian de significado entre versiones.
4. **Unidades reales**: N1/N2 en porcentaje, aceite en °C, flaps y tren como ratios/posiciones. Se
   simplifica el decodificado por familia (`DetectAircraftFamily`, `DecodeFlapsByFamily`).
5. **Eventos del simulador** (`SimStart`, `Pause`, `AircraftLoaded`, `Crash`) y valores por cambio
   en vez de deducir «freno puesto» comparando offsets.

### Lo que cuesta (dicho sin adornos)

- **X-Plane sigue en FSUIPC/XUIPC**: serían **dos fuentes para siempre**, y la costura tiene que
  ser real, no decorativa.
- El `Microsoft.FlightSimulator.SimConnect.dll` gestionado **no está en NuGet**: hay que traerlo del
  SDK de MSFS, empaquetarlo, redistribuirlo (solo x64) y revisar los términos del SDK.
- El patrón clásico necesita **bomba de mensajes** (ventana oculta + `WndProc` + `WM_USER`) y los
  callbacks llegan en el hilo que abrió la conexión; hoy la telemetría es un timer.
- Los dos orígenes deben producir **la misma semántica** (velocidad, `SIM ON GROUND`, flaps,
  reversas…). Se valida reproduciendo una traza real, como con el RAAS.

### Lo que hay que saber antes de tocar nada (medido el 2026-09-24)

- **Plataforma**: `AnyCPU` con `Prefer32Bit=false` → la app corre **x64**, que es lo que exige el
  SimConnect de MSFS. No hay bloqueo de arquitectura.
- **El acoplamiento con FSUIPC ya está contenido**: `Offset<>` y `FSUIPCConnection` aparecen **solo**
  en `Services/FsuipcService.cs`.
- **Pero el tipo se filtra a diez archivos**: `FsuipcService.AircraftCategory` (un enum de dominio)
  se usa en `MapForm`, `MapRouteController`, `EngineMonitorPanel`, `FlightManager` y compañía, y
  `RawTelemetryData` (el snapshot crudo con sus eventos) vive **dentro del mismo archivo**. **No hay
  interfaz**: `FsuipcService` se inyecta como tipo concreto en `MainViewModel`,
  `TelemetryCoordinator`, `AcarsReporter` y `MainForm`.

### Lo que se gana y lo que NO (para no vender humo)

Lo que se gana sin discusión:

- **Nada que instalar**: hoy un piloto de MSFS necesita FSUIPC7 (y de X-Plane, XUIPC). Es barrera de
  adopción y, sobre todo, **fuente de soporte**: «no me conecta» casi siempre es eso.
- **El rumbo, sin ambigüedad** (SimConnect da magnético y verdadero por separado): cierra el
  pendiente de "Próximas áreas" que en Boston deja la tolerancia de 15° en ~1.3° de margen real.
- **Modelo de datos documentado por el fabricante** en vez del mapa de offsets de un tercero; el
  fallo de v0.9.16 (`0x3D00` devolviendo el modelo) es de esa clase.
- **En X-Plane, además**: XUIPC es una *emulación* del mapa de FSUIPC sobre datarefs, así que ir
  directo quita una capa de traducción; el espacio de datarefs es el modelo nativo de Laminar, y de
  ahí sí salen identidad y pintura del avión (`acf_tailnum`, `acf_icao`, `acf_livery_*` — a
  verificar por versión), que en MSFS no se publican.

Lo que **no** se gana, y hay que decirlo antes de empezar:

- **«Más completo» no es cierto para los aviones complejos.** Un PMDG o un Fenix llevan su estado
  (autopiloto, mando de flaps, autobrake, luces que gestiona el addon) en **LVars**, y SimConnect a
  secas **no lee LVars**: hace falta un módulo WASM dentro del simulador, que es justo lo que
  FSUIPC7 incorpora. En esos datos, una migración ingenua puede dar **menos** que hoy. La dinámica de
  vuelo (posición, velocidad, actitud, motores básicos) sí es del simulador y está en ambos mundos.
- **El mapa de offsets es una abstracción gratis**: el mismo código lee FSX, P3D y MSFS. Con
  SimConnect, la familia Microsoft se parte en dos caminos, y **FSX de 32 bits queda fuera del
  alcance** de un proceso x64.
- **Se pierde la calibración**: umbrales de fases, antirrebote de 2.5 s, `ParkingBrakeChanged`,
  `FlapsChanged`… todo se afinó con datos de FSUIPC, y las trazas de replay que tenemos son de
  FSUIPC.

Conclusión operativa: **la paridad de datos no se decide por arquitectura, se mide por avión** (uno
complejo y uno de stock). Por eso la fase 0 debería ser una **medición en paralelo** —leer el mismo
vuelo con las dos fuentes y registrar la diferencia— y no solo una tabla.

### En MSFS 2024, en concreto

Es el simulador del mantenedor y donde está el PMDG 777 con el que se probó todo esto. **Hoy no
está roto nada**: el cliente funciona vía FSUIPC7. Así que no es un arreglo, es cambiar una
dependencia.

Se gana: **nada que instalar ni licencia de terceros** (FSUIPC7 es una pieza aparte, con modo
gratuito limitado y licencia de pago —términos a mirar si se decide—); **no depender de que el
mantenedor de los offsets reaccione a cada parche** de un simulador que se actualiza mucho;
**rumbo magnético y verdadero por separado**; **identidad del avión por variables documentadas**
(la clase de fallo de v0.9.16 desaparece); **eventos** (`AircraftLoaded`, `FlightLoaded`, `SimStart`)
en vez de deducir el cambio de avión diffeando el título; y ser la API por la que va todo lo nuevo
del SDK.

Se pierde: **las LVars** —el estado de sistemas de un PMDG vive ahí y SimConnect a secas no las lee
(hace falta un WASM dentro del simulador, que es lo que FSUIPC7 lleva)—, así que una migración
ingenua puede saber **menos** del 777 que ahora; **la calibración** ya hecha contra datos de FSUIPC
(fases, antirrebote, eventos) y las trazas de replay, que son de FSUIPC; **la cobertura
multiejercicio** de un mismo código (FSX 32-bit queda fuera de un proceso x64); y **el colchón del
offset**, que hoy se come las rarezas de cada addon.

Y lo que no se sabe: si el SDK de 2024 expone la **pintura** seleccionada, si su DLL gestionado es
intercambiable con el de 2020, y **cuánto del 777 está en variables estándar y cuánto en LVars**.
Eso último no se deduce: se mide. De ahí que la fase 0 sea una medición en paralelo y no un papel.

### ¿Y X-Plane? También tiene acceso directo (datarefs por UDP)

X-Plane **no necesita XUIPC**: expone su propio protocolo **UDP** para *datarefs*, que es el que usan
las EFB y las apps de red. Se pide un dataref con **`RREF`** (índice propio + frecuencia N/s) y el
simulador lo devuelve por UDP; **`DREF`** escribe. No hay plugin que instalar ni versiones de XUIPC
que mantener. La alternativa nativa es un **plugin XPLM** en C/C++ (acceso completo a datarefs y
comandos), pero eso es compilar y distribuir un `.xpl` y hablar con el C# por IPC: exactamente lo
que ya hace XUIPC, sin ganancia para lo que necesitamos.

Ventaja de encaje: el modelo es **pull** (pedimos a N Hz), así que respeta el timer de telemetría
actual, al contrario que los callbacks de SimConnect.

**A verificar antes de prometerlo** (no hay X-Plane en el equipo de desarrollo): nombres exactos de
dataref y unidades según versión (11 vs 12) y, sobre todo, **la precisión de lat/lon** — un `RREF`
de 4 bytes deja la posición en ~1-2 m, y hay que ver si la versión del piloto admite el de 8 bytes.

### El reparto que sale de todo esto

| Simulador | Vía | ¿El piloto instala algo? |
|---|---|---|
| MSFS / 2024 (x64) | SimConnect | **No** |
| Prepar3D v4/v5 (x64) | SimConnect (DLL de P3D) | **No** |
| FSX, FSX:SE, P3D ≤ v3 (**32-bit**) | FSUIPC | Sí |
| X-Plane 11/12 | datarefs por UDP | **No** |

SimConnect es la API nativa desde **FSX**, no solo de MSFS. Así que con dos fuentes nuevas
**XUIPC desaparece** y **FSUIPC queda reducido a los simuladores de 32 bits** — límite que no se
puede salvar: la app corre **x64** (`AnyCPU` con `Prefer32Bit=false`) y un proceso de 64 bits no
carga el SimConnect de FSX, que es de 32. Si esos simuladores no son un caso real para la aerolínea,
FSUIPC se retira del todo y el cliente no exige instalar nada.

Consecuencia de diseño: la costura **no** puede llamarse `IFsuipcService`. Es una interfaz de
**fuente de telemetría** con **N implementaciones desde el principio**
(`SimConnectTelemetryService`, `XPlaneDatarefTelemetryService` y `FsuipcService` como respaldo
heredado), y un `telemetry_source=auto` que decide por el proceso del simulador.

### Plan por fases (solo si alguna vez se reabre)

| Fase | Qué | Riesgo |
|---|---|---|
| 0 | Tabla dato a dato (offset actual → simvar de SimConnect / dataref de X-Plane + unidad), lo que ninguna fuente da, y el reparto por simulador | ninguno, es estudio |
| 1 | **La costura**: sacar `RawTelemetryData` y `AircraftCategory` de `FsuipcService`, definir la interfaz de **fuente de telemetría** (snapshot + eventos + `Start`/`Stop`/`IsConnected`) y que `FsuipcService` la implemente. Sin cambio de comportamiento, suite verde | bajo, refactor puro |
| 2 | Prueba de concepto con **una** fuente nueva (SimConnect primero, que es el caso de más pilotos), detrás de `telemetry_source=auto\|fsuipc\|simconnect\|xplane`, validada contra una traza real | medio |
| 3 | La otra fuente, y `auto` repartiendo por proceso: MSFS/P3D → SimConnect · X-Plane → datarefs UDP · FSX 32-bit → FSUIPC | medio |

La fase 1 tiene valor propio aunque la migración no siga: hoy un enum de la capa FSUIPC aparece en
los formularios del mapa, y eso estorba a cualquier cambio de fuente.

### Decisión del mantenedor y disparadores

**Se sigue con FSUIPC y XUIPC. No se migra** (v0.9.16). Pesó más lo que se pierde que lo que se
gana: el beneficio real es operativo —nada que instalar—, y el coste toca justo los aviones que
vuela el mantenedor, porque el estado de sistemas de un PMDG o un Fenix vive en **LVars** que
SimConnect a secas no lee.

Se reabriría solo si pasa algo de esto, y con el dato delante:

1. **Un parche del simulador rompe el mapeo de offsets y el tercero no reacciona.** Es el escenario
   que ya nos mordió en pequeño con `0x3D00` en v0.9.16; si se repite en algo que no tiene rodeo, la
   dependencia deja de ser cómoda y pasa a ser un riesgo.
2. **La instalación de FSUIPC7 se vuelve fricción real de soporte** con los pilotos (no lo instalan,
   no lo entienden, o la licencia les frena).
3. **Una medición en paralelo demuestra paridad suficiente** en un avión complejo: leer el mismo
   rodaje y despegue con las dos fuentes y ver que del 777 no se pierde nada que nos importe.

Mientras no pase nada de eso, el contrato del cliente son **los offsets de FSUIPC**, y el pendiente
del rumbo se cierra con la puerta doble que ya está anotada en "Próximas áreas": aceptar el valor si
pasa el filtro **magnético** o el **verdadero**, que solo puede ampliar la puerta.

---

## Estructura de Carpetas

```
vmsOpenAcars/
├── Controls/               EngineMonitorPanel (panel N1/aceite/reversa por motor)
├── Core/
│   ├── Flight/             FlightManager (partial), FlightPhaseStateMachine,
│   │                       ApproachValidator, TouchdownState, PenaltyState,
│   │                       FlightManager.Telemetry, FlightManager.Lifecycle,
│   │                       EngineStartMonitor, ThrustReverserMonitor,
│   │                       FlightTimer, PirepBuilder
│   └── Helpers/            AppInfo
├── Db/                     Solo tipos resultado (RunwayTouchdownResult, IlsData, ApproachInfo…)
├── Docs/                   BRIEFING.md (guía usuario), architecture.md, CHANGELOG.md
├── Helpers/                AppConfig, Constants, FlightPhaseHelper, L (localización), UnitConverter, SystemInfoHelper
├── Languages/              en.json, es.json
├── Models/                 Aircraft, Flight, Pirep, SimbriefPlan, FlightPhase,
│                           FlightScoreData (ScoredEngineType), TouchdownData, TakeoffData,
│                           FlightRecord, ApproachTrackPoint, NavData
├── Properties/             AssemblyInfo, Resources, Settings
├── Services/               ApiService, FsuipcService, ScoringService, MetarService,
│                           IvaoService, SimbriefEnhancedService, LandingLogService,
│                           NavDataService, NavDataClient, NavDataCache,
│                           AirspaceMonitorService, CabinAnnouncementService
├── UI/
│   ├── Forms/              MainForm, FlightPlannerForm, OFPViewerForm, SettingsForm,
│   │                       MetarDecodeForm, EcamDialog,
│   │                       FlightHistoryForm, LandingAnalysisForm,
│   │                       OsdOverlayForm, MapForm, ApproachChartForm
│   ├── Map/                MapRouteController (+ .Approach.cs + .Helpers.cs),
│   │                       MapOverlayManager, SidebarController
│   └── Theme.cs            Paleta de colores centralizada
└── ViewModels/             MainViewModel, TelemetryCoordinator, AcarsReporter
```

---

## Arquitectura General

El proyecto sigue un patrón **MVVM ligero**:

```
MainForm.cs  (Vista — WinForms)
    │
    └── MainViewModel.cs  (ViewModel — coordinación, eventos, lógica de botones)
            │
            ├── TelemetryCoordinator.cs   Puente FsuipcService→FlightManager; throttling OSD/map
            ├── AcarsReporter.cs          Envío PIREP, resume desde historial, checkpoint 60 s
            ├── FlightManager.cs          Núcleo de vuelo (partial + archivos satélite):
            │     ├── FlightPhaseStateMachine.cs   Máquina de estados; umbrales y debounce
            │     ├── ApproachValidator.cs          Gate 1000 ft; localizer; DA/MDA
            │     ├── TouchdownState.cs             TDZ, centreline, g-force, bank, pitch
            │     ├── PenaltyState.cs               Acumulación de penalizaciones y violaciones
            │     ├── EngineStartMonitor.cs         Idle time y estabilización de motores
            │     ├── ThrustReverserMonitor.cs      Cool-down post-reversa
            │     ├── FlightManager.Telemetry.cs    Procesamiento de RawTelemetryData
            │     └── FlightManager.Lifecycle.cs    Ciclo de vida PIREP (prefile, file, resume)
            ├── FsuipcService.cs          Polling del simulador (FSUIPC/XUIPC)
            ├── ApiService.cs             HTTP client → phpVMS REST API
            ├── PhpVmsFlightService.cs    Vuelos, bids, PIREPs
            ├── SimbriefEnhancedService.cs Plan de vuelo + OFP PDF
            ├── WeatherService.cs         QNH vía METAR
            ├── NavDataService.cs         Runway/taxiway/ILS/approach (NavDataClient + caché)
            ├── AirspaceMonitorService.cs Espacios aéreos + ATC IVAO
            └── LandingLogService.cs      Historial de aterrizajes (SQLite)
```

La comunicación ViewModel → Vista se hace mediante **eventos** (`Action<T>`, `Func<T>`). La Vista nunca llama directamente a servicios de infraestructura.

---

## Fases de Vuelo

La máquina de estados central (`FlightManager`) gestiona las siguientes fases:

```
Idle
 └─► Boarding
      └─► Pushback ──────────────────────────────────────────┐
      └─► TaxiOut (directo sin pushback)                     │
           └─► TakeoffRoll                                   │ (pushback → taxi)
                └─► Takeoff                                  │
                     └─► Climb                               │
                          └─► Enroute                        │
                               └─► Descent                   │
                                    └─► Approach             │
                                         │                   │
                                         ├─► Climb (go-around)
                                         │
                                         └─► (touchdown)
                                              └─► AfterLanding
                                                   └─► TaxiIn
                                                        └─► OnBlock
                                                             └─► Arrived
                                                                  └─► Completed
```

Cada transición envía un código de estado al servidor phpVMS:

| Fase | Código phpVMS |
|---|---|
| Boarding | `BST` |
| Pushback | `PBT` |
| TaxiOut / TaxiIn | `TXI` |
| Takeoff | `TOF` |
| Climb | `ICL` |
| Enroute | `ENR` |
| Descent | `APR` |
| Approach | `FIN` |
| Landing | `LDG` |
| OnBlock / Completed | `ARR` |

---

## Módulos

### FsuipcService

Servicio de lectura del simulador. Opera en un timer a **50 ms** e interpola los offsets FSUIPC.

**Offsets principales leídos:**

| Dato | Offset | Conversión |
|---|---|---|
| Latitud | 0x0560 | `raw × 90 / (10001750 × 65536²)` |
| Longitud | 0x0568 | `raw × 360 / 2⁶⁴` |
| Altitud MSL | 0x0570 | `(raw / 65536²) × 3.28084` ft |
| Heading | 0x0580 | `raw × 360 / 2³²` |
| Ground Speed | 0x02B4 | `(raw / 65536) × 1.94384` kts |
| Vertical Speed | 0x02C8 | `(raw / 256) × 196.85` fpm |
| IAS | 0x02BC | `raw / 128` kts |
| Radar Altímetro | 0x31E4 | metros → feet |
| Luces | 0x0D0C | bitfield (ver tabla de luces) |
| QNH (Kohlsman) | 0x0330 | `raw / 16.0` hPa |
| Viento velocidad | 0x0E90 | kts directo |
| Viento dirección | 0x0E92 | `raw × 360 / 65536` grados |
| OAT | 0x0E8C | `raw / 256` °C |
| G-Force | 0x11BA | `raw / 625.0` |

**Bitfield de luces (0x0D0C):**

| Bit | Luz |
|---|---|
| 0 | NAV |
| 1 | BEACON |
| 2 | LANDING |
| 3 | TAXI |
| 4 | STROBE |
| 5 | SEAT BELT SIGN |

**Detección de eventos con debounce:**

| Evento | Tipo | Umbral |
|---|---|---|
| NAV light | Hold (v0.6.7) | 2.5 s estable |
| STROBE light | Hold (v0.6.7) | 2.5 s estable |
| BEACON light | Hold (v0.6.7) | 2.5 s estable |
| LANDING light | Hold (v0.6.7) | 2.5 s estable |
| TAXI light | Hold (v0.6.7) | 2.5 s estable |
| Parking Brake | Cooldown | 2.0 s |
| Flaps | Cooldown | 500 ms + histéresis 1% |
| Touchdown / Liftoff | Cooldown | 2.0 s + umbral GS |

> **Hold vs. Cooldown:** el hold debounce exige que el nuevo estado se mantenga estable `N` segundos antes de disparar el evento — cualquier revertido cancela el contador. El cooldown dispara inmediatamente y bloquea repetidos durante `N` segundos. Para las luces se usa hold porque los glitches del sim (~1.6 s) revertían el estado antes de que expirara el cooldown anterior (1.5 s), generando falsos positivos.

**Telemetría adaptativa por fase:**

| Fase | Intervalo |
|---|---|
| Taxi | 30 s |
| Takeoff / Approach | 5 s |
| Climb / Descent | 15 s |
| Enroute | 30 s |
| Otros | 30 s |

---

### FlightManager

Núcleo de la lógica del vuelo, implementado como `partial class` en varios archivos satélite:

| Archivo | Responsabilidad |
|---|---|
| `FlightManager.cs` | Propiedades públicas, `CheckProcedureAtPhaseEntry`, `CheckViolations`, `GetEngineLifecycleSnapshot` |
| `FlightPhaseStateMachine.cs` | Máquina de estados, umbrales de fase, debounce, `_boardingStationaryConfirmed` |
| `ApproachValidator.cs` | Gate 1 000 ft AGL (speed, VS, bank, pitch, gear, flaps), localizer, DA/MDA |
| `TouchdownState.cs` | TDZ, centreline, g-force, bank, pitch; reset en `ResetFlightState()` |
| `PenaltyState.cs` | Contadores de violaciones + `EngineWarmupViolation` / `EngineCooldownViolation` |
| `EngineStartMonitor.cs` | Idle time por motor, estabilización N2/aceite, `CheckPreTakeoff()` |
| `ThrustReverserMonitor.cs` | Despliegue de reversas post-touchdown, cool-down 180 s |
| `FlightManager.Telemetry.cs` | Procesamiento ciclo a ciclo de `RawTelemetryData` |
| `FlightManager.Lifecycle.cs` | `PrefilePirep`, `FilePirep`, `ResetFlightState`, `BuildScoreData()` |
| `PirepBuilder.cs` | `ComputeScore(FlightScoreData)`, `LogScore(ScoringResult)`, `BuildPayload()` |

Recibe `RawTelemetryData` cada ciclo y:

1. Actualiza propiedades públicas (altitud, GS, VS, luces, motores…)
2. Aplica **debounce de luces** (2.5 s hold) antes de actualizar los campos internos usados en compliance
3. Detecta transiciones de fase con umbrales relativos al plan de vuelo
4. Llama a `CheckProcedureAtPhaseEntry()` en cada transición
5. Llama a `CheckViolations()` cada ciclo mientras el avión está airborne y hay PIREP activo

**Propiedades públicas de touchdown** (expuestas para LandingLogService):

```csharp
public double TouchdownDistanceFt   => _touchdownDistanceFt;
public double TouchdownCenterlineFt => _touchdownCenterlineDeviationFt;
public string TouchdownRunwayName   => _touchdownRunwayName;
public double TouchdownGForce       => _touchdownGForce;
```

#### Cálculo de AGL

| Condición | Fuente |
|---|---|
| En tierra (`IsOnGround = true`) | `0` siempre |
| Fase **Enroute** | Radar altímetro (`RadarAltitude`); fallback a baro si = 0 |
| Resto de fases aéreas | `CurrentAltitude − ReferenceAirportElevation` |

`ReferenceAirportElevation` devuelve la elevación del aeropuerto de **salida** en fases de despegue/climb, y la elevación del aeropuerto de **destino** en fases de llegada.

> El radar altímetro **no se usa en aproximación** porque en terrenos montañosos (Andes, Alpes, Himalaya) lee la orografía bajo las ruedas, que puede estar muy por encima del aeropuerto, dando un AGL incorrecto.

#### Detección de Go-Around

Un go-around se confirma si se cumplen **todos** los criterios simultáneamente:

| Criterio | Valor |
|---|---|
| VS positivo | > 600 fpm |
| Duración sostenida | ≥ 8 segundos consecutivos |
| Tiempo mínimo en fase Approach | ≥ 30 segundos |
| AGL (MSL − destElev) | entre 100 y 3 000 ft |

El umbral de 600 fpm elimina falsos positivos por turbulencia o ajustes de pitch en final.

#### Compliance de Procedimientos (penalizaciones)

| Momento | Verificación | Penalización |
|---|---|---|
| Motores ON | BEACON encendida | −5 pts |
| Pushback | NAV encendida | −5 pts |
| TaxiOut | NAV + TAXI encendidas | −5 pts c/u |
| TakeoffRoll | STROBE + LANDING encendidas | −5 pts c/u |
| Vuelo < 9 500 ft AGL | LANDING encendida | −5 pts |
| TakeoffRoll | QNH ±2 hPa vs METAR origen | −5 pts |
| Gate 1 000 ft AGL (Approach) | QNH ±2 hPa vs METAR destino (o alterno si desvío) | −5 pts |

#### Detección de Pushback — `_boardingStationaryConfirmed` (v0.8.6)

El contador de pushback (`_pushbackStartTime`) solo comienza a correr después de que el avión haya estado estático (GS ≤ 0.5 kt) al menos una vez durante la fase Boarding. Esto evita que un avión que ya viene en movimiento al pulsar START (tractor enganchado, jitter de GS del sim) dispare un pushback falso tras exactamente `PushbackMinSec = 8 s`.

```csharp
// FlightPhaseStateMachine.cs — case Boarding:
if (inp.GroundSpeed <= 0.5)
{
    _boardingStationaryConfirmed = true;
    _pushbackStartTime = DateTime.MinValue;
}
else if (_boardingStationaryConfirmed)
{
    // evalúa pushback/taxi normalmente
}
// else: ya en movimiento al hacer START → ignora hasta detenerse
```

#### Debounce en TaxiOut → TakeoffRoll (v0.9.2)

Único caso de `FlightPhaseStateMachine.cs` que carecía del patrón "temporizador pendiente,
confirmar tras N s sostenidos" ya usado por el resto de transiciones sensibles (ver tabla de
umbrales arriba). Un pico breve de GS>30 kt durante un rodaje ágil (confirmado en vivo: 1-2 s
por encima de 30 kt en una calle paralela a la pista) bastaba para disparar `TakeoffRoll` y, con
él, de forma irreversible, la tabla de "Compliance de Procedimientos" de arriba (STROBE+LANDING,
QNH de salida) — pensada para un avión genuinamente en pista.

```csharp
// FlightPhaseStateMachine.cs — case TaxiOut:
if (inp.GroundSpeed > 30 && inp.Pitch < 1.0)
{
    if (_takeoffRollStart == DateTime.MinValue) _takeoffRollStart = DateTime.UtcNow;
    else if ((DateTime.UtcNow - _takeoffRollStart).TotalSeconds >= TakeoffRollConfirmSec) // 5 s
        TransitionTo(FlightPhase.TakeoffRoll, prev);
}
else { _takeoffRollStart = DateTime.MinValue; }
```

Complementado por dos fixes fuera del state machine (mismo incidente real,
`CLAUDE.md` § "Falso TAKEOFF ROLL durante taxi rápido"):
- `NavDataService.ProjectOnRunway` ahora retorna `null` (en vez del mejor match por rumbo sin
  validar posición) cuando ninguna pista pasa `WithinFootprint` — evita reportar una pista
  "detectada" con una desviación de centerline geométricamente imposible.
- `ApproachValidator._departureQnhChecked`/`_takeoffLightsChecked` — guard de un solo disparo
  por vuelo para el QNH de salida y las luces de `TakeoffRoll`, evitando doble penalización si
  la fase rebota o si hay un rechazo de despegue real seguido de un segundo intento.

---

### NavDataService — `Services/NavDataService.cs`

Reemplaza a `RunwayService`. Misma interfaz pública; datos vía `NavDataClient` en lugar de SQLite. Configurado en `App.config` con claves `navdata_api_url`, `navdata_api_domain` (`navdata_api_key` se retiró: la clave llega en el sobre cifrado de phpVMS y una escrita en el `.config` se ignora).

**API pública:**

```csharp
bool IsAvailable  // siempre true
void PrefetchAirport(icao)  // dispara carga en caché; llamar al iniciar vuelo
RunwayTouchdownResult FindTouchdownRunway(airport, lat, lon, heading)  // touchdown zone + centreline
RunwayTouchdownResult FindTakeoffRunway(airport, lat, lon, heading)    // pista de despegue
RunwayEntry           FindRunwayEntry(airport, lat, lon, heading)      // entrada a pista
string                FindNearestTaxiway(airport, lat, lon, heading)   // taxiway más cercano (heading opcional; penaliza ×2,5 segmentos >50°)
double                FindTaxiwaySegmentBearing(airport, taxiwayName, lat, lon)  // bearing del segmento más cercano (v0.5.8)
HoldingPoint          FindHoldingPoint(airport, lat, lon, heading)     // holding short
ParkingSpot           FindNearestParking(airport, lat, lon)            // gate / parking
RunwayTouchdownResult GetRunwayThreshold(airport, lat, lon, heading)   // umbral de aproximación — exige heading-delta ≤15°, |cross| ≤2 NM, along<0
(double DistNm, double LateralFt) ComputeApproachMetrics(...)         // proyección flat-earth (static)
IlsData              GetIlsForRunway(airport, runwayName)
ApproachInfo         GetApproachType(airport, runwayName)
IList<ApproachFix>   GetApproachFixes(airport, runwayName)
```

`RunwayTouchdownResult` incluye: `ThresholdDistanceFt`, `CenterlineDeviationFt`, `RunwayName`, `ThresholdLat`, `ThresholdLon`, `ThresholdHeading`.

**ILS / Approach result types:**
- `IlsData` — `FrequencyMhz`, `Course`, `GlideSlopePitch`, `RunwayName`, `ThresholdLat/Lon/ElevFt`
- `ApproachInfo` — `ApproachId`, `Type` ("ILS", "RNAV"…), `RunwayName`, `HasVerticalGuidance`
- `ApproachFix` — `Name`, `FixType` ("IF", "FAF", "MAP"), `Lat`, `Lon`, `AltitudeFt`

**Geometría flat-earth:**

```
dN = (lat - thLat) × 111320
dE = (lon - thLon) × 111320 × cos(thLat_rad)
along = dE × sin(hdg_rad) + dN × cos(hdg_rad)   → distancia desde extremo físico (m)
cross = dE × cos(hdg_rad) − dN × sin(hdg_rad)   → desviación centreline (m, signed)
distFt = along × 3.28084 − NavRunway.OffsetThresholdFt   → distancia desde umbral legal
ThresholdDistanceFt = Math.Max(0.0, distFt)              → 0 si toca antes del umbral
```

`threshold_lat/lon` es el **extremo físico** del pavimento; `OffsetThresholdFt` es el desplazamiento al umbral legal de aterrizaje. Restar el offset garantiza que la penalización TDZ se mide desde donde empieza legalmente la pista (v0.7.2). Pistas sin umbral desplazado tienen `OffsetThresholdFt = 0`; el comportamiento es idéntico al anterior.

---

### NavDataClient — `Services/NavDataClient.cs`

Cliente HTTP estático con caché por ICAO. Configura URL/key/domain desde `AppConfig`.

```csharp
static bool IsReachable   // true tras primer fetch exitoso
static bool IsKeyValid    // true si la key pasó el check en /airport/LEMD/runways/
static void PrefetchAirport(icao)              // GetOrAdd en caché; no bloquea
static List<NavRunway>    GetRunways(icao)
static List<NavTaxiway>   GetTaxiways(icao)
static List<NavParking>   GetParkings(icao)
static List<NavHoldShort> GetHoldShorts(icao)
static List<NavApproach>  GetApproaches(icao)  // incluye Transitions por approach (v0.7.0)
static List<NavProcedure> GetSids(icao)
static List<NavProcedure> GetStars(icao)
static NavAirportInfo     GetAirportInfo(icao)  // transition_altitude_ft / transition_level_ft (double?, null si no disponible)
static Task<NavApiTestResult> TestApiAsync(string apiKeyOverride = null)
    // Paso 1: GET /status/ → reachability
    // Paso 2: GET /airport/LEMD/runways/ con key → 401/403 = key inválida
static Task<BriefingCheckResult> CheckAnnouncementAsync(string phase, string lang)
    // GET /briefing/check/?phase={phase}&lang={lang} → { available, version }
static Task<byte[]> FetchBytesAsync(string path)
    // GET {NavDataApiUrl}/{path} — descarga binaria genérica; usado por CabinAnnouncementService
static void ClearMemoryCache()
    // Limpia todos los ConcurrentDictionary de aeropuertos/procedimientos en sesión.
    // No toca _airspaceMemCache. Llamar junto con NavDataCache.PurgeAirportData()
    // para forzar re-descarga completa desde el API. (v0.7.0)
```

- Caché: `ConcurrentDictionary<string, Task<NavAirportCache>>` — carga paralela de 6 endpoints por aeropuerto.
- Auth: cabeceras `X-API-Key` + `X-Origin-Domain`.
- Todos los endpoints usan la forma singular `/airport/` (no `/airports/`).

### La caché del METAR: dos relojes (v0.9.68)

El 10/11/2026 a las 03:36 UTC `GET /weather/SKRG/` ya devolvía
`METAR SKRG 100300Z VRB01KT 9999 NSC 14/12 Q1028` y el cliente seguía pintando el de las **0200Z**;
el botón REFRESH no cambiaba nada. Eran **dos defectos encadenados**:

1. **La caché solo caducaba por reloj y nadie la invalidaba.** `_weatherCache` (por ICAO) vivía
   5 minutos (`DateTime.UtcNow - cached.FetchedAt < _weatherTtl`) y en todo el proyecto no había
   ningún `Clear`/`Invalidate`/`ForceRefresh` de esa caché. Con `MetarService.RefreshMs` también en
   5 minutos, el refresco manual y el temporizador caían en la misma ventana y recibían la
   observación vieja sin salir a la red.
2. **`"wind_dir":"VRB"` no se podía deserializar.** `NavWeather.WindDir` era `int?` y la misma
   respuesta trae `"VRB"` (viento variable): Json.NET lanzaba
   `Could not convert string to integer: VRB. Path 'wind_dir'` y `GetWeatherAsync` caía en su
   `catch` devolviendo la entrada vieja, así que la nueva **no se guardaba nunca**. Verificado con
   el JSON real en una compilación aparte: fallaba siempre.

Lo que quedó:

- **`GetWeatherAsync(icao, forceRefresh = false)`**. El refresco explícito —`FetchNowAsync` del botón
  REFRESH y el temporizador de `MetarService`, ambos en `FetchByIcaoAsync`— pasa `forceRefresh: true`
  y pide red aunque la entrada sea válida. `WeatherService` y `MainViewModel` (contexto de cabina)
  lo dejan en `false` y siguen usando el TTL.
- **`Helpers/WeatherCacheFreshness`** (puro, `internal static`, con test): la entrada caduca si la
  observación del `ddHHMMZ` es **anterior a la última hora en punto UTC**. A las 03:00:20 el
  `100200Z` ya no sirve aunque tenga 40 s; el `100300Z` sí. La comparación es entre instantes
  completos, así que el cambio de día/mes queda resuelto por `MetarObservationTime` (que ancla el
  `dd` al mes de la captura y lo manda al anterior si saldría en el futuro). **Sin grupo de hora no
  caduca por esta vía**: decide el TTL, que se conserva como red.
- **`MetarService.RefreshMs` = 3 minutos**, deliberadamente distinto del TTL de 5 min. Se eligen las
  dos medidas a la vez: `forceRefresh` porque la caché no debe filtrar un refresco explícito, y 3
  min porque acotan cuánto puede tardar en verse un METAR horario recién publicado.
- **`"wind_dir"` se lee como texto** en `NavWeather` y `Helpers/MetarWindDirection` (puro, con test)
  lo convierte: `VRB` → `null` (sin dirección fija; 0 sería norte), no numérico → `null`. El DTO ya
  deserializa la respuesta real, y el test lo fija con el JSON literal del servicio para que no
  vuelva a romperse en silencio.


### NavDataCache — `Services/NavDataCache.cs`

Caché SQLite persistente (`NavData_cache.sqlite` junto al exe) para datos estáticos de NavData, renovados con el ciclo AIRAC.

**Tres tablas:**

| Tabla | Clave | Contenido |
|---|---|---|
| `airport_entries` | `(icao, data_type)` | Block, SIDs, STARs, ILS, waypoints por ICAO + ciclo AIRAC |
| `navaid_entries` | `cache_key` | Navaids por clave personalizada + ciclo AIRAC |
| `airspace_entries` | `tile_key` | Polígonos de espacio aéreo — TTL 7 días, **no vinculado al AIRAC** |

**API pública:**

```csharp
static void Initialize()       // crea esquema; auto-purga si airac_valid_until venció
static void SyncAirac(cycle, validUntil)
    // purga airport_entries + navaid_entries del ciclo anterior; no toca airspace_entries
static void PurgeAirportData() // (v0.7.0) elimina TODAS las filas de airport_entries
                               // y navaid_entries sin condición de ciclo; deja airspace_entries intacto
static bool TryGet*(icao, cycle, out json)   // lectura por ICAO + data_type
static void Store*(icao, cycle, json)        // escritura por ICAO + data_type
static bool TryGetAirspace(tileKey, out json, out cachedAt)  // TTL 7 días
static void StoreAirspace(tileKey, json)
```

`PurgeAirportData()` es el complemento de `ClearMemoryCache()` en NavDataClient: juntos garantizan que la siguiente llamada a `PrefetchAirport(icao)` descargue datos frescos tanto de la BD como del API, sin reiniciar la aplicación.

**Cobertura, 503 y muestreo de espacios aéreos (v0.9.16, por el aviso de NavData del 29/09/2026).**
El radio de `/airspaces/` lo declara el servidor en `radius_nm`; llegó a bajar a **54 nm** y volvió a
**200 nm** el mismo día, cuando NavData sustituyó la API de OpenAIP por un **índice propio desde los
bulk exports por país** (129 países, 31.930 espacios, sin rate limit). Medido antes del arreglo, en
la ruta real **SKCG→KBOS** (1.931 nm): de 16 muestras **12 devolvían 503** y sólo 4 respondían —las
que había en caché—; KBOS dio 503 en tres intentos seguidos. Medido después, con el muestreo actual:
**24/24 consultas OK, `source=local` en toda la ruta y 613 espacios aéreos** en la unión (antes 11).

De ahí tres reglas de cliente que siguen valiendo con cualquier radio: (1) `FetchAsync` devolvía
`null` ante cualquier no-2xx y eso se convertía en lista vacía, **pisando** lo ya cargado →
`NavAirspacesResult.Unavailable` distingue «no pude preguntar» de «aquí no hay nada» (un `200` con
lista vacía —medido: dos puntos de la ruta sobre el Atlántico— sí es «no hay»); (2) el bloqueo por
`Retry-After` es **por punto**, porque uno global habría dejado sin pedir los otros puntos de la
ruta; (3) la cobertura deja de ser 3 puntos (origen, destino y a veces el medio) para **muestrear el
arco** cada `0.75 × radio` con tope de **24** peticiones (`Helpers/AirspaceRouteSampler`,
interpolación esférica) — el tope está puesto por las zonas densas, donde el servidor recorta a 500
espacios y el radio garantizado baja (medido en Londres: **91 nm**, con `capped: true`); con 200 nm
la misma ruta son 13 peticiones.

La respuesta trae además `source` (`local`|`openaip_api`), `capped` y `countries`: los tres se pintan
en el log de la ruta porque un corredor servido por el respaldo —o con un país que OpenAIP no publica
como export— es un hueco que NavData puede cerrar, y lo ofrecieron.

**DTOs en `Models/NavData.cs` relacionados:**

- `BriefingCheckResult`: `bool Available`, `string Version`.
- `NavApproach`: campos principales + `Transitions` (`List<NavApproachTransition>`, v0.7.0).
- `NavApproachTransition` (v0.7.0): `Fix` (nombre del IAF), `FixType`, `FixRegion`, `Type`, `Legs` (`List<NavApproachLeg>`).
- `NavAirspace`, `NavAirspaceGeometry`, `NavAirspaceFreq`, `NavAirspaceLimit`.

---

### CabinAnnouncementService — `Services/CabinAnnouncementService.cs` (v0.5.9)

Reproduce anuncios de cabina pregrabados descargados desde la NavData API. Opera en segundo plano con una cola FIFO de ítems de audio.

**Fases soportadas:** `boarding`, `taxi_out`, `on_runway`, `cruise`, `top_of_descent`, `approach`, `taxi_in`

**Caché local:** `%TEMP%\vmsacars\briefing\` — los MP3 se guardan como `{phase}_{lang}_{version}.mp3` y se reutilizan si ya existen.

**Idioma:** determinado por `airline.country` del piloto (phpVMS `GET /api/user`). Países hispanohablantes → `es`; resto → `en`. En vuelos internacionales (prefijo ICAO de país distinto) se reproducen los dos idiomas: inglés primero, luego nativo.

**Supresión automática:** si `Pilot.AircraftSeats > 0 && AircraftSeats < 40` (aeronave pequeña), el prefetch se cancela y no se reproducen anuncios.

**API pública:**

```csharp
Task   PrefetchAsync(string originIcao, string destIcao, string airlineCountry, int aircraftSeats = 0)
void   QueueAnnouncement(string phase)    // encola chime WAV + MP3 para la fase dada
Task<string> TestAnnouncementAsync(string phase, string lang = "en")  // descarga y reproduce en Settings
void   Reset()                            // limpia cola, rutas y caché de disco
void   Dispose()                          // ClearCacheFiles()
```

**Orden de cola por anuncio:**

| Vuelo | Ítems encolados |
|---|---|
| Doméstico / aerolínea anglohablante | `[__chime__, native.mp3]` |
| Internacional (nativo ≠ en) | `[__chime__, en.mp3, native.mp3]` |

**Playback:** NAudio `AudioFileReader` + `WaveOutEvent` + `ManualResetEventSlim` — bloquea el hilo `Task.Run` hasta que `PlaybackStopped` se dispara. El chime WAV usa `System.Media.SoundPlayer` desde recurso embebido (`Resources/Audio/chime_warning.wav`).

**Volumen en tiempo real:** `_currentReader` (volatile `AudioFileReader`) se asigna antes de `Play()` y se limpia tras `done.Wait()`. `SetVolume(int volume)` actualiza `AppConfig.CabinAnnouncementsVolume` y aplica `_currentReader.Volume = volume / 100f` inmediatamente. Cadena: `trkCabinVolume.ValueChanged` → `CabinVolumeChangedCallback` → `MainViewModel.SetCabinVolume()` → `SetVolume()`.

**Auto-save de controles de cabina:** el slider de volumen y el toggle "Enabled" llaman a `SaveConfigKey(key, value)` (helper privado de `SettingsForm`) en su propio handler, persistiendo el cambio en `App.config` en el acto. No participan en `HasChanges()` ni en `BtnSave_Click`, por lo que modificarlos no activa el botón Save ni provoca el cierre del diálogo.

**Stop:** `StopCurrent()` llama `_currentOutput?.Stop()` → dispara `PlaybackStopped` → libera `done` → el `Task.Run` termina limpiamente. Invocado en `TestAnnouncementAsync` (al seleccionar nueva fase de test) y en `Reset()` (fin o cancelación de vuelo).

**Triggers en MainViewModel:**

| Fase | Origen del trigger |
|---|---|
| `boarding` | `PrefetchAsync()` completado (al hacer START) |
| `taxi_out` | `OnFlightPhaseChanged(TaxiOut)` |
| `on_runway` | `LandingLightChanged(on=true)` o `StrobeLightChanged(on=true)` con GS ≤ 40 kt |
| `cruise` | `OnRawDataUpdated`: Enroute + AGL > 10 000 ft sostenido 30 s |
| `top_of_descent` | `OnFlightPhaseChanged(Descent)` |
| `approach` | `OnFlightPhaseChanged(Approach)` |
| `taxi_in` | `OnFlightPhaseChanged(TaxiIn)` |

Flags de guarda: `_cabinCruiseSent`, `_cabinOnRunwaySent` (reset en `StartFlight()` y en los tres exit paths). Configurable con `AppConfig.CabinAnnouncementsEnabled` (toggle live desde Settings).

---

### EngineStartMonitor — `Core/Flight/EngineStartMonitor.cs` (v0.8.5)

Monitorea el tiempo de ralentí de cada motor desde el arranque hasta el despegue, y evalúa criterios de estabilización de aceite.

**Umbrales de calentamiento:**

| OAT | Tiempo mínimo en ralentí |
|---|---|
| ≥ 5 °C | 120 s (2 min) |
| < 5 °C (cold soak) | 300 s (5 min) |

**Criterios de estabilización (por motor):** N2 ≥ 58 % + presión de aceite ≥ 15 PSI + temperatura de aceite ≥ 40 °C. El N2 sale del `+0x08` del bloque FLOAT64 (`0x2008`/`0x2108`, el mismo campo que en un pistón es el RPM); hasta la 1.0.9 se leía `0x2220`/`0x2420`, que no son N2. Si el addon no escribe el dato **de ese motor**, su criterio se omite (guardas `_eng1N2Seen`/`_eng2N2Seen`/`_eng1OilSeen`/`_eng2OilSeen`, por motor desde la 1.0.9). La entrada en pista publica la traza con las cifras y el umbral (`EngineStartMonitor.DescribeState`/`DescribeFailure`).

**Patrón `_needsInit`:** en el primer ciclo tras `Reset()`, `_eng1PrevRunning` se inicializa desde el estado actual del simulador — garantiza que motores ya en marcha al iniciar el vuelo no generen un falso "arranque tardío". Consecuencia: `Eng1IdleTime == TimeSpan.Zero` para motores pre-arrancados; el panel muestra `STAB ✓` / `CALENTANDO...` en su lugar.

**API pública:**

```csharp
bool     Eng1Stabilized, Eng2Stabilized   // N2 + aceite en rango verde
TimeSpan Eng1IdleTime, Eng2IdleTime       // 0 si motor pre-arrancado
EngineReadinessResult CheckPreTakeoff(double oatCelsius, bool eng1Running, bool eng2Running)
void Update(eng1Running, eng2Running, n2_1, n2_2, oilPress1, oilPress2, oilTemp1, oilTemp2)
void Reset()
```

**`EngineLifecycleSnapshot` (struct):** snapshot para el panel de UI. Incluye `Eng1/2Running`, `Eng1/2Stabilized`, `Eng1/2IdleTime`, `OilTemp1/2`, `OilPress1/2`, `OatCelsius`, `RequiredIdleSeconds`, más los campos de reversa de `ThrustReverserMonitor`.

---

### Los spoilers son una posición, no un booleano (v0.9.50)

Lo que publica FSUIPC7, según su propia tabla (`FSUIPC7 Offsets Status.pdf`, página de
`SPOILERS`):

| Offset | Tamaño | Variable | Significado |
|---|---|---|---|
| `0x0BD0` | 4 | `SPOILERS HANDLE POSITION` | posición del mando (0–16383) |
| `0x0BD4` | 4 | `SPOILERS LEFT POSITION` | *Spoiler Left position indicator (0-16383)* |
| `0x0BD8` | 4 | `SPOILERS RIGHT POSITION` | *Spoiler Right position indicator (0-16383)* |
| `0x0BCC` | 4 | `SPOILERS ARMED` | *Spoilers arm (0=off, 1=arm for auto deployment)* |

El cliente leía `0x0BD8` y `0x0BCC` **como booleanos**: `valor > 0`. Con eso, **una posición de 1
sobre 16 383 —el 0,006 % de recorrido— contaba como «EXTENDIDOS»**, y **estar armado** también, que es
lo normal antes de aterrizar. De ahí el parpadeo del registro en el PIREP real **`5ow69vzDNW5ZMayB`**:
**26 líneas de spoilers en 44 s** de final, con pares partidos por menos de un segundo, y rachas en el
ascenso con el avión impecable.

La regla que queda (`Helpers/SpoilersPosition`): se lee la **posición**, se pasa a fracción 0,0–1,0 y
se considera desplegado a partir del **10 %** (1 639 de 16 383) —el despliegue automático de la toma
va al 100 %—. El bit de armado **no** cuenta. La posición que va al bloque de aterrizaje es la
**real**: antes se publicaba `1.0` por convenio y salía «Spoilers: 100 %» aunque estuvieran al 20 %.

El `Helpers/StateChangeGate` (2,5 s de sostenido) se queda como **segunda** línea de defensa, no como
la única: con el umbral de posición el temblor de unas cuentas ya no cruza, y el filtro cubre lo que
quede.
### ThrustReverserMonitor — `Core/Flight/ThrustReverserMonitor.cs` (v0.8.5, umbral 0.9.50)

Monitorea el despliegue de reversas tras el aterrizaje y controla el cool-down mínimo antes de apagar motores.

**Dos umbrales, porque son dos preguntas distintas (v0.9.50).** Que el addon **publique** el dato
(`ReverserDataAvailable`) se da por bueno con cualquier lectura por encima de **0,5 %**; que la
reversa se haya **usado** (`ReversersUsed`) exige **10 %**. Antes el umbral era **0,6 %** para todo,
así que una lectura de una décima contaba como despliegue, activaba el cool-down de 180 s y el
comentario decía «filters out noise» sin filtrar nada. El despliegue real medido en el PIREP
**`5ow69vzDNW5ZMayB`** (SKRG, 21/10/2026) fue de **95,2 % en los dos motores**.

**El 0 % del instante del toque no es una medida.** Las reversas se despliegan 1-3 s *después* de la
toma, así que leer el offset en el mismo tick del toque da 0 siempre: eso es lo que publicaba el
bloque de datos de aterrizaje (`Reversas: 0% / 0%` a las 20:25:39) y lo que hacía creer que no se
habían detectado. Ahora el dato se publica **cuando ocurre** (`FirstDetection`, que `FlightManager`
escribe en el log en ese mismo ciclo) y el **máximo** del rodaje se resume al entrar en `TaxiIn`.

**Cool-down requerido:** 180 s desde el touchdown si las reversas fueron usadas. `CheckShutdown()` devuelve un mensaje de advertencia si los motores se apagan antes de completar el cool-down (solo durante TaxiIn). El reloj es inyectable (`Func<DateTime>`) para poder probarlo sin esperar.

**API pública:**

```csharp
const int COOLDOWN_REQUIRED_SECONDS = 180
bool   ReversersUsed, ReverserDataAvailable
double MaxEng1RevPct, MaxEng2RevPct
int    SecondsSinceTouchdown
void   OnTouchdown()
void   Update(rev1Pct, rev2Pct)
string CheckShutdown()     // null si OK; mensaje si cool-down insuficiente
string CheckAddonSupport() // null si OK; mensaje si offset sin datos tras 30 s
void   Reset()
```

---

### EngineMonitorPanel — `Controls/EngineMonitorPanel.cs` (v0.8.5–0.8.6)

Control WinForms personalizado que muestra el estado de 1–4 motores en tiempo real. Se ubica en el panel de información lateral de `MainForm`.

**Layout por motor (3 filas):**

| Fila | Contenido |
|---|---|
| Row 0 (40 %) | `N1: 85.2 %` / `RPM: 1800` / `TRQ: 72.5 %` según categoría |
| Row 1 (35 %) | Estado idle: `IDLE 45s/2m` rojo → amarillo → `IDLE 2m05s/2m ✓` verde |
| Row 2 (25 %) | `OIL 55°C  28PSI` — rojo <40 °C / amarillo 40–70 °C / verde >70 °C |

Barra inferior (`DockStyle.Bottom`, 16 px): estado de reversas post-aterrizaje.

**Métodos públicos:**

```csharp
void UpdateEngines(RawTelemetryData data)          // N1/RPM/TRQ; rebuild si cambia categoría
void UpdateLifecycle(EngineLifecycleSnapshot snap)  // idle labels + oil labels + reverser bar
int  EngineCount { get; set; }                     // 1–4; rebuild automático
```

Actualizado cada ciclo desde `MainForm` vía:
```csharp
_engineMonitorPanel.UpdateEngines(fm.LastRawData);
_engineMonitorPanel.UpdateLifecycle(fm.GetEngineLifecycleSnapshot());
```

---

### ScoringService

Calcula un score de 0–100 al finalizar el vuelo. El score comienza en 100 y se aplican deducciones de 17 criterios (la suma bruta supera 100, por lo que el resultado se acota a 0):

| Criterio | Máx. deducción | Escala |
|---|---|---|
| Landing Rate | −40 pts | ≤150 fpm: 0 / ≤250: −5 / ≤350: −15 / ≤450: −25 / ≤650: −35 / >650: −40 |
| G-Force touchdown | −15 pts | ≤1.5g: 0 / ≤1.7g: −7 / >1.7g: −15 |
| Bank Angle touchdown | −10 pts | ≤2°: 0 / ≤5°: −5 / >5°: −10 |
| Pitch Angle touchdown | −10 pts | 1°–7°: 0 (ideal) / <−2°: −10 / −2°–1°: −5 / >8°: −5 |
| Overspeed | −15 pts | 0 eventos: 0 / 1: −7 / ≥2: −15 |
| Lights Compliance | −10 pts | −5 pts por violación, cap −10 |
| Stabilized Approach (1000 ft) | −15 pts | Evalúa speed, VS, bank, pitch, gear y flaps a 1000 ft AGL |
| QNH Compliance | −10 pts | −5 pts si Δ > 2 hPa — salida (TakeoffRoll) + llegada (gate 1000 ft AGL), independientes |
| Standard Pressure | −5 pts | −5 si no se aplica 1013 hPa al cruzar la altitud de transición (climb), vía `StdPressureViolation` |
| IVAO Offline | −5 pts | −5 si el vuelo se realizó sin conexión IVAO |
| On-Time Departure | −5 pts | −5 si Blocks Off difiere > 10 min del STD (`sched_out`) |
| Touchdown Zone | −7 pts | ≤1500 ft = 0 / ≤2500 ft = −3 / >2500 ft = −7 · requiere NavData API |
| Centreline Deviation | −7 pts | ≤10 ft = 0 / ≤30 ft = −3 / >30 ft = −7 · requiere NavData API |
| Localizer Alignment | −5 pts | ILS not tuned −3; heading >5° ×2 máx −2; cap −5 · requiere NavData API + ILS approach |
| Minimums Compliance | −5 pts | −5 si descenso bajo DA (threshold elevation + 200 ft) sin aterrizar |
| Procedure Speed | −10 pts | −3 pts por violación de restricción SID/STAR al pasar el fix; cap −10 |
| Engine Stabilization | −5 pts | −5 si algún motor en marcha no estaba estabilizado (aceite/N2) al entrar en pista |

**Single Engine Taxi bonus (+5 pts):** requiere ≥ 50 % del tiempo de rodaje con un solo motor. Elegibilidad por tipo de propulsión:

| Tipo | Regla |
|---|---|
| **Piston** | Nunca elegible |
| **Turboprop** (Q400, ATR, etc.) | Siempre elegible — no requiere lifecycle compliance |
| **Jet** / Unknown | Elegible solo si `EngineWarmupViolation = false` **y** `EngineCooldownViolation = false` |

Si la bonificación se deniega a un jet, `ScoringResult.SingleEngineTaxiDeniedReason` contiene la razón (`"warm-up insuficiente"`, `"cool-down insuficiente"` o `"warm-up + cool-down incumplidos"`), y `PirepBuilder.LogScore` la registra como Warning.

Los criterios **Touchdown Zone** y **Centreline Deviation** solo se evalúan si `TouchdownDistanceFt > 0`. Los criterios **Localizer Alignment** y **Minimums Compliance** solo se evalúan si se detectó un procedimiento ILS y la frecuencia NAV1 coincide con el ILS esperado a 1 000 ft AGL (±0.05 MHz).

**`ScoredEngineType` (enum en `Models/FlightScoreData.cs`):** `Jet` (default), `Turboprop`, `Piston`. Poblado en `BuildScoreData()` desde `LastRawData.EngineCategory`.

**Landing ratings:** Butter (≤150 fpm) · Smooth · Normal · Hard · Very Hard · Slam (>650 fpm)

#### La compuerta circular (revisión de parámetros `2026-12-19.1`)

Hasta aquí la compuerta de aproximación estabilizada era una sola para cualquier aproximación:
1.000 ft AGL para jets (500 ft para ligeros) y, al cruzarla, velocidad, tasa de descenso, alabeo,
cabeceo, tren y flaps. En una **circular/visual** el avión se aproxima a una pista y aterriza otra;
al cruzar la compuerta de recta puede llevar más de 30° fuera del eje de la pista de aterrizaje y
estar todavía maniobrando. La referencia (AC 120-71B) admite hasta **30°** de alabeo en el círculo,
y ni la velocidad ni la tasa de descenso tienen una ventana de final que describa un círculo
(dependen del fabricante, del peso, de la configuración, del viento y de la destreza). El caso que
lo motivó está en la Respuesta 31 y en la 32 de phpVMS; el servidor publicó los campos en la
revisión `2026-12-19.1`.

**Regla cerrada** (19/12/2026):

- **Referencia**: la pista de aterrizaje planificada del OFP (`DestinationRunway`). Si el OFP no
  trae pista no se detecta circular y rige la compuerta de recta.
- **Detección**: más de `circling_axis_deg` (30°) entre el rumbo verdadero del avión y el eje
  verdadero de esa pista (coordenadas umbral→extremo de NavData), sostenido
  `circling_detect_dwell_s` (10 s) dentro de la banda que va de `circling_detect_agl_ft` (1.500 ft)
  hasta la compuerta de recta. Se **confirma al cruzar** la compuerta de recta: si en ese momento
  sigue fuera de eje se engancha el modo circular; si ya alineó (procedure turn, vector) sigue
  siendo una recta.
- **Veto IMC**: solo si el METAR del destino es explícitamente `IMC`; `MVMC` y `Unknown` no vetan.
  La condición sale de `MetarService.CurrentMetars` (el mismo METAR que pinta la UI);
  `MainViewModel` cablea `DestinationMetarCondition` en el validador.
- **Efecto**: compuerta `gate_agl_circling_ft` (**400 ft**), alabeo máximo
  `circling_bank_max_deg` (**30°**) para todas las clases y **aunque no haya ILS**; se evalúan
  cabeceo, tren y flaps con sus límites actuales. **No** se evalúan velocidad ni tasa de descenso.
- **Reset** en go-around o aproximación nueva. Sin pista, sin eje o en un aeropuerto distinto del
  planificado (desvío) no se concede. Si el servidor no publica los campos, rigen
  400 / 30 / 30 / 1500 / 10 de compilación.

Los **tres ángulos no son lo mismo**: `bank_max_deg` (7) es el de la recta y no se toca;
`circling_axis_deg` (30) solo detecta; `circling_bank_max_deg` (30) es el que se sanciona en
circular. El log de banqueo publica el límite aplicado (antes decía siempre 7°, que no era el de
ninguna clase).

**Implementación**: `Helpers/CirclingApproachGate.cs` (helpers puros `IsOffAxis`, `IsImcVeto`,
`ShouldEnterCircling` y el estado `CirclingOffAxisTracker` con reloj inyectado),
`ApproachValidator.CheckStabilizedApproachGate` (confirma en la compuerta de recta y evalúa a 400),
`StabilizedApproachGate` (compuerta de recta por clase, sin cambios), `AcarsParamsPolicy.Stabilized`
(los cinco campos nuevos con valores por defecto y degradación de rangos absurdos),
`AcarsParameters.KnownParams("stabilized")`, `FlightManager.SyncPlannedLandingRunway` (lee
`NavDataClient.TryGetRunways`, sin bloquear la telemetría) y
`MainViewModel.DestinationMetarCondition`. El fixture del cable es
`vmsOpenACars.Tests/Fixtures/acars-parameters-2026-12-19.json` (revisión `2026-12-19.1`, 3.056
bytes; verificado el 19/12/2026). Tests: `CirclingApproachGateTests`,
`CirclingApproachValidatorTests`, `AcarsParamsPolicyTests` (nuevos campos, fixture vieja sin ellos y
rangos fuera de rango). Suite: **1.464** total (1.463 pasan, 1 se omite sola).

**Fuera de este cambio**: la compuerta de recta sigue dependiendo de la clase del avión (1.000 jets
/ 500 ligeros). La idea de moverla por METAR (VMC/IMC) es una propuesta aparte que no se implementó
aquí.

---

### LandingLogService — `Services/LandingLogService.cs`

Gestiona la base de datos SQLite local `landing_log.sqlite`. Ruta configurada en `App.config` clave `landing_log_path`.

**Tablas:**

```sql
flights (
    id INTEGER PRIMARY KEY,
    flight_number, origin, destination, runway_name, metar_raw TEXT,
    flight_date TEXT,  -- ISO 8601 UTC
    landing_rate_fpm INTEGER,
    score INTEGER,
    g_force REAL,
    touchdown_dist_ft REAL,
    centerline_dev_ft REAL
)

approach_track (
    id INTEGER PRIMARY KEY,
    flight_id INTEGER,  -- FK → flights.id
    seq_no INTEGER,
    lat REAL, lon REAL,
    alt_ft REAL, agl_ft REAL,
    ias_kt REAL, vs_fpm REAL,
    heading_deg REAL,
    dist_nm REAL,       -- distancia al umbral (positiva = antes del umbral)
    lateral_ft REAL     -- desviación centreline (signed: + derecha, - izquierda)
)
```

**API pública:**

```csharp
bool IsAvailable
int  SaveFlight(FlightRecord record, IList<ApproachTrackPoint> track)
void DeleteFlight(int id)       // borra en transacción: approach_track primero, luego flights
List<FlightRecord>        GetFlights()
List<ApproachTrackPoint>  GetTrackPoints(int flightId)
bool HasFlights()
```

**Flujo de captura de aproximación:**

```
{Descent, Approach} tratado como un superestado único (v0.8.10) — el reset solo dispara
al ENTRAR al par desde afuera (ej. Climb → Descent), no en la transición interna
Descent → Approach, así lo ya resuelto durante Descent sobrevive esa transición:
    → _approachBuffer.Clear(); _approachThreshold = null; _approachDestination = null
         _lastApproachAirportQuery = DateTime.MinValue
OnRawDataUpdated (fase = Descent O Approach — extendido a Descent en v0.8.10), throttled
a 5 s, activo mientras AGL > 1000 ft:
    → Task.Run(ReconfirmApproachRunway(lat, lon, hdg))
         → NavDataService.FindApproachAirport(lat, lon, hdg, radiusNm=20, headingTolDeg=15)
              GET /nearest/approach-airport/ — desambigua pistas paralelas por score
              (dominado por cross_track_nm — validado NavData para SKBO 14L/14R, ~355 m)
         → si null (404 o sin match) → no hace nada, reintenta en 5 s
         → si icao == plan.Destination → ClearDivertedAirport() y sigue la rama de runway de abajo
         → si diverted (icao ≠ plan.Destination): un pre-filtro contra el propio plan [v0.9.9]
              y seis filtros independientes. Se rechaza en cuanto uno falla, con log único por
              aeródromo+motivo (LogRejectedMatchOnce → Lnm_DiversionRejected*).
              Pre-filtro — RouteCorridor.IsOnArrival(plan.Waypoints, lat, lon) [v0.9.9]: si el
                   avión está dentro de los últimos 40 NM de la traza del navlog de SimBrief
                   (corredor de 5 NM a cada lado), está donde su propio plan dice, y que el
                   matcher nombre otro aeródromo solo puede ser la llegada pasando cerca de él →
                   RevertDiversionIfAny() + return. Sin navlog (plan de phpVMS o sin OFP) no
                   opina. Medido con el OFP real del SKRG→SKBQ: el falso SKTL estaba a 25–33 NM
                   de esa traza, así que la regla no lo toca; actúa en el caso opuesto.
              1. lateral — !CrossTrackNm.HasValue || CrossTrackNm <= 3.0 NM  [v0.9.1]: un giro de
                   STAR puede alinear casualmente el heading con la pista de un aeródromo
                   cercano estando a >10 NM del eje (SKGY: heading_diff 3.1° pero
                   cross_track_nm 11.36 — el endpoint ya envía el campo, antes se descartaba)
              2. angular — IsWithinFinalCone: |cross| ≤ max(0.25 NM, dist_umbral·tan 4°). El
                   corte lateral fijo no separa los casos reales —el falso SKTL pasó por
                   0.007 NM— pero como ángulo están a un factor de cuatro (9.0° contra 2.1°)
              3. vertical — IsPlausibleDiversionDescent: AGL medido contra la elevación del
                   campo EMPAREJADO, dividido entre las NM que faltan, ≤ 700 ft/NM. Caza la
                   clase SKTL desde el primer sondeo (906–2 224 ft/NM y empeorando al acercarse);
                   los falsos de Boston tenían perfil normal (295–622) y pasan
              4. distancia — IsPlausibleDiversionDistance: el alterno tiene que estar más cerca
                   que el destino planeado. Detiene el 28M de Boston (15.1 NM) con Logan a
                   6.5 NM; KOWD (6.58 NM) estaba MÁS cerca que Logan (11.35) y solo lo para el
                   filtro 2 — cada regla cubre un caso distinto
              5. establecido en final — GetRunwayThreshold/SelectApproachThreshold: rumbo ±15°
                   (magnético contra magnético) + ≤2 NM del eje VERDADERO + along ≤ 0
              6. persistencia — DiversionConfirmPolls = 2 sondeos consecutivos nombrando el
                   mismo alterno: una sola muestra no dispara el OSD ni reorienta el destino
              (el último alterno que pasó el filtro 1 se recuerda en _lastAlternateCandidateIcao
              aunque no se actúe sobre él — alimenta TouchdownFallbacks)
         → al pasar todo, si aún no estaba marcado:
              _approachDestination = icao; SetEffectiveDestination(icao); SetDivertedAirport(icao)
              GetAirportElevationFt(icao) → si éxito: SetArrivalAirportElevation(elevFt)  [v0.9.0]
                   corrige ReferenceAirportElevation/CurrentAGL y BuildPhaseInput().DestinationElevation
                   (antes seguían usando la elevación del destino planeado incluso tras confirmar
                   el desvío — con diferencias grandes de elevación, el AGL calculado nunca bajaba
                   lo suficiente y el buffer de aproximación no capturaba puntos)
              log Lnm_DiversionDetected + OSD Critical
              (se marca ANTES de resolver el threshold completo — los gates de QNH/Localizer
              necesitan EffectiveDestination lo antes posible, no solo al filear)
         → si !runwayChanged:
              si !diverted → ClearDivertedAirport()  [v0.9.1] — revierte un desvío marcado por
                   un poll anterior si este poll ya vuelve a confirmar el destino planeado sin
                   que cambien ni el ICAO ni la pista localmente resueltos
              return
         → si runwayChanged (icao o runway.name distintos al ya resuelto):
              (el threshold ya viene resuelto del filtro 5 de arriba — newThreshold)
              si resuelto → _approachThreshold = nuevo; _approachDestination = icao
                          → ApproachBuffer.Clear() (puntos previos, umbral equivocado)
                          → Task.Run(LoadApproachData(icao, runway.name))
                               → GetIlsForRunway() + GetApproachType() + GetApproachFixes()
                               → _flightManager.SetApproachData(ils, approach, fixes)
                          → si no diverted y ya había resuelto antes:
                               ClearDivertedAirport()  [v0.9.1]
                               si había un desvío marcado → log Lnm_DiversionReverted
                               si no → log "↻ RUNWAY UPDATED"
    → si AGL < 3000 ft && ≥ 2 s desde último punto && _approachThreshold != null:
         ComputeApproachMetrics(threshold, lat, lon) → (distNm, lateralFt)
         _approachBuffer.Add(ApproachTrackPoint)
OnTouchdownDetectedEvent → LookupRunwayData(data)  [red de seguridad, v0.8.8]
    → FindTouchdownRunway(_approachDestination ?? plan.Destination, lat, lon, hdg)
    → si null → prueba en orden TouchdownFallbacks [v0.9.9]: plan.Origin → último alterno
         propuesto por el matcher (_lastAlternateCandidateIcao) → destino planeado, sin
         duplicados. Cubre tres huecos: que la capa de Descent/Approach no resolviera nada
         (aproximación muy corta, servicio caído), un desvío real sin final recta (circuito o
         final corta, que nunca pasa el filtro 5) y un _approachDestination equivocado, que
         antes dejaba el destino planeado sin probar nunca
         si encontrado →
             _approachDestination = airport; SetEffectiveDestination(airport); SetDivertedAirport(airport)
             GetAirportElevationFt(airport) → si éxito: SetArrivalAirportElevation(elevFt)  [v0.9.0]
             → log Lnm_ArrivalAirportMismatch + OSD Critical
    → CheckFlownDistance(plannedDest)  ← si distancia volada <60% de la planeada, loguea
         Lnm_DistanceMismatch para revisión manual, independientemente de si hubo match de pista

    [v0.8.10] El fallback adicional a GetNearestAirport (phpVMS /api/airports/nearest) se
    RETIRÓ — confirmado roto en producción (404 "No query results for model
    [App\Models\Airport] NEAREST", esa ruta no existe). Fallaba siempre en silencio
    (catch{} vacío).
    [v0.9.8] Ese método y su único llamador (FlightManager.DetectNearestAirport, que a su
    vez no tenía ningún llamador) se ELIMINARON por completo. Si algún día se confirma la
    ruta correcta de phpVMS, hay que reimplementarlo desde cero.

SendPirep()
    → SnapshotLandingRecord()          ← captura plan + touchdown ANTES de FilePirep
    → FilePirep()
        → arrivalIcao = _effectiveDestination ?? plan.Destination  (calculado una vez,
             reusado por la reconciliación de QNH y por la corrección del PIREP debajo)
        → await FinalizeArrivalQnhAsync(arrivalIcao, AircraftQnhMb)  [v0.8.10, ver bloque
             QNH provisional abajo] — ANTES de BuildScoreData()/ComputeScore()
        → BuildScoreData() / ComputeScore()
        → si _effectiveDestination != plan.Destination:
             UpdatePirep(id, { arr_airport_id: _effectiveDestination })  [v0.8.8]
             log Log_ArrivalAirportCorrected
             (no se llama a ningún método de reubicación de piloto: se intentó con
              MovePilotAsync (PUT api/user) y se confirmó roto en producción — 405 "PUT
              method not supported for route api/user". [v0.9.8] El método se eliminó de
              ApiService/IApiService. Confirmado en vuelo real que phpVMS reubica
              curr_airport por su cuenta al procesar diversion-airport en el payload de
              /file más abajo)
        → BuildPayload() — Dictionary<string,object>, no objeto anónimo, para poder omitir
             la clave por completo cuando no aplica (v0.8.9):
             incluye arr_airport_id siempre (refuerzo del UpdatePirep previo)
             incluye diversion-airport SOLO si _divertedAirport != null — phpVMS solo procesa
                  una diversión si el pirep INCLUYE esa clave; un valor null explícito no basta
        → ResetFlightState() ← borra _activePlan, touchdown data, _divertedAirport
    → éxito → SaveLandingRecord(record)
        → record.Score = LastFlightScore  ← no se resetea en ResetFlightState
        → LandingLogService.SaveFlight(record, _approachBuffer)
        → _approachBuffer.Clear()
        → log de diagnóstico (éxito o motivo de fallo) (v0.4.9)
```

> `SnapshotLandingRecord()` debe ejecutarse **antes** de awaitar `FilePirep()`. `LastFlightScore`
> es la única propiedad que `ResetFlightState()` no borra, por lo que puede leerse después.

> **v0.8.8 — corrección de `arr_airport_id`:** validado contra producción (vholar.co) que
> `PUT /api/pireps/{id}` con `arr_airport_id` es aceptado por phpVMS mientras el PIREP está
> `state=0` (`in_progress`) — exactamente el momento en que `FilePirep()` lo llama, antes de
> transicionar a `Accepted` vía `/file`. Un PIREP ya `Accepted` (`state=2`) rechaza el mismo
> `PUT` con `503 "This action is unauthorized"` — no afecta el flujo normal.

> **v0.8.10 — por qué `FlightPhase.Approach` puede no alcanzarse nunca:**
> `FlightManager.Telemetry.cs` hardcodea `DistanceToDestinationNm = -1` siempre en
> `BuildPhaseInput()`, dejando muerta la rama de distancia en la transición
> `Descent → Approach` de `FlightPhaseStateMachine`. Solo puede disparar la rama de
> altitud (`altAboveDest = altitud − elevación del DESTINO PLANEADO < aglThr`). Si el
> aterrizaje real es en un aeropuerto con elevación muy distinta a la planeada (caso
> real: SKCL 3162 ft planeado vs SKBO 8361 ft real), `altAboveDest` puede no bajar del
> umbral ni en el touchdown — la fase interna `Approach` nunca se alcanza (el log de
> status salta de `APR` directo a `LDG`, sin pasar por `FIN`). Por esto la
> re-confirmación de `ReconfirmApproachRunway` se extendió a `FlightPhase.Descent`.
> Efecto colateral conocido, no corregido: `CheckStabilizedApproachGate`/
> `CheckApproachBelowGate` solo corren `if (CurrentPhase == FlightPhase.Approach)` —
> el criterio Stabilized Approach completo (hasta 15 pts) no se evalúa en este
> escenario (omisión neutra).

## Aeropuerto de llegada distinto al planeado — v0.8.8–v0.9.42

Corrige el caso donde el avión aterriza en un aeropuerto distinto al destino planeado (emergencia, regreso a origen, desvío real) sin que el PIREP quede registrado con el `arr_airport_id`/`diversion-airport` correctos en phpVMS, y sin penalizar QNH/Localizer/Minimums contra el METAR de un destino nunca alcanzado.

**Mecanismo principal — `NavDataService.FindApproachAirport` (`GET /nearest/approach-airport/`):** dado lat/lon/heading, NavData devuelve el aeropuerto+pista más alineados dentro de `radius_nm` (20) y `heading_tol` (15°), con desambiguación de **pistas paralelas** por `score` (dominado por `cross_track_nm`, la desviación perpendicular al eje extendido de cada pista — validado por NavData para SKBO 14L/14R, ~355 m de separación). Se confía directamente en `icao`/`runway.name`/`score`, sin reimplementar el desempate localmente.

**Re-confirmación continua durante Descent + Approach** (`TelemetryCoordinator.ProcessRawData` + `ReconfirmApproachRunway`, throttled a 5 s, activo mientras AGL > 1000 ft — **extendido a `FlightPhase.Descent` en v0.8.10**, antes solo corría en `Approach`): a diferencia de una resolución única, sigue consultando el endpoint durante todo el descenso/aproximación — necesario tanto por pistas paralelas con fix inicial compartido (ambigüedad geométrica que solo se resuelve al divergir hacia el curso final) como por desvíos severos donde la fase interna `Approach` puede no alcanzarse nunca (ver más abajo). Si el ICAO/pista resuelto cambia respecto al ya confirmado:
- **Diversión** (ICAO ≠ destino planeado): se marca **solo cuando el avión está establecido en una final** para esa pista, tras pasar seis filtros (lateral ≤3 NM, cono angular de 4°, gradiente de descenso ≤700 ft/NM, alterno más cerca que el destino, `SelectApproachThreshold` con `along ≤ 0` y persistencia de 2 sondeos — v0.9.9, ver la subsección dedicada) vía `FlightManager.SetEffectiveDestination` + `SetDivertedAirport`, log `Lnm_DiversionDetected`, OSD Critical. Sigue ocurriendo **antes** de los gates de QNH (TL−1000 ft y 1000 ft AGL en `ApproachValidator.cs`, que usan `EffectiveDestination ?? DestIcao`) — clave para que el METAR/ILS correcto se use en tiempo real, no solo al filear.
- **Corrección de pista paralela sin diversión** (mismo ICAO, pista distinta): re-resuelve `_approachThreshold` vía `GetRunwayThreshold` (geometría más estricta, necesaria para el buffer de aproximación/`ComputeApproachMetrics`), limpia `ApproachBuffer` (los puntos previos se calcularon contra el umbral equivocado) y relanza `LoadApproachData` para recargar el ILS/approach de la pista correcta.

`TelemetryCoordinator.OnPhaseChanged` trata `{Descent, Approach}` como un superestado único: el reset de `_approachThreshold`/`_approachDestination` solo ocurre al **entrar** al par desde afuera (ej. `Climb → Descent`), no en la transición interna `Descent → Approach` — así lo ya resuelto durante Descent sobrevive si la máquina de fases sí llega a `Approach` más tarde.

**Por qué la fase `Approach` puede no alcanzarse nunca (v0.8.10):** `FlightManager.Telemetry.cs` hardcodea `DistanceToDestinationNm = -1` siempre, dejando muerta la rama de distancia en `FlightPhaseStateMachine`'s transición `Descent → Approach`; solo puede disparar la rama de altitud (`altAboveDest = altitud − elevación del DESTINO PLANEADO < aglThr`). Si el aterrizaje real ocurre en un aeropuerto con elevación muy distinta a la planeada (caso real: SKCL 3162 ft planeado vs SKBO 8361 ft real, ~5200 ft de diferencia), `altAboveDest` puede no bajar del umbral — la fase interna `Approach` puede no alcanzarse nunca, el log de status salta de `APR` (código de `Descent`) directo a `LDG` sin pasar por `FIN`. La re-confirmación en `Descent` (párrafo anterior) es lo que permite detectar el desvío de todas formas.

**Elevación de referencia (AGL) corregida tras confirmar un desvío (v0.9.0):** `FlightManager.ReferenceAirportElevation`/`CurrentAGL`, `BuildPhaseInput().DestinationElevation` (el mismo campo que alimenta `altAboveDest` arriba) y `TelemetryCoordinator.PrepareTelemetry`'s `altitude_agl` (enviado a phpVMS) usaban **siempre** `_activePlan.DestinationElevation` — la elevación del destino planeado — incluso después de confirmar un desvío. Con SKCL/SKBO (~5200 ft de diferencia), el AGL calculado nunca bajaba de 3000 ft ni en touchdown real, así que el buffer de aproximación nunca capturaba puntos (`⚠️ Landing log no grabado: solo 0 puntos en buffer`, confirmado en vuelo real) y el gate de Stabilized Approach tampoco disparaba. Fix: `FlightManager.SetArrivalAirportElevation(double)`/`ArrivalAirportElevationFt` (nuevo campo `_arrivalAirportElevation`), seteado en los mismos dos call sites de `ReconfirmApproachRunway`/`LookupRunwayData` vía `NavDataService.GetAirportElevationFt(icao)` (nuevo, usa `NavDataClient.GetAirportInfo(icao)?.ElevationFt`). `ReferenceAirportElevation` y `BuildPhaseInput()` ahora hacen `_arrivalAirportElevation ?? <elevación planeada>` (v0.9.5: el campo se guarda como patrón de bits en un `long` y se accede con `Interlocked`, con `double.NaN` como "sin dato" — C# no permite `volatile` sobre `double`, y el campo se publica desde `Task.Run` mientras el hilo de polling lo lee) — esto también resuelve de rebote la transición `Descent → Approach` para desvíos con diferencia de elevación (una vez `altAboveDest` usa la elevación real), por lo que el criterio Stabilized Approach (hasta 15 pts) ahora sí puede evaluarse en un desvío detectado a tiempo.

**Red de seguridad en touchdown** (`LookupRunwayData`): si el aeropuerto que resolvió la fase de aproximación no matchea la huella de pista del touchdown, prueba una lista ordenada y sin duplicados — **aeropuerto resuelto → origen → último alterno propuesto por el matcher → destino planeado** (v0.9.9; antes solo resuelto → origen, así que un `_approachDestination` equivocado dejaba el destino planeado sin probar nunca). El fallback adicional a `IApiService.GetNearestAirport` (phpVMS `/api/airports/nearest`) se retiró en v0.8.10 y **[v0.9.8] el método se eliminó por completo** — estaba roto en producción (`404 "No query results for model [App\Models\Airport] NEAREST"`, esa ruta no existe en esta instalación de phpVMS) y su único llamador (`FlightManager.DetectNearestAirport`) no tenía a su vez ningún llamador. También evalúa `CheckFlownDistance`: si la distancia volada es <60% de la planeada, loguea aviso de revisión (`Lnm_DistanceMismatch`) **independientemente** de si hubo match de pista.

**Corrección del PIREP y del piloto** — `FlightManager.Lifecycle.cs` (`FilePirep`): si `_effectiveDestination` difiere del destino planeado, antes de filear:
1. `_apiService.UpdatePirep(id, new { arr_airport_id = ... })` (mecanismo PUT ya usado para `block_off_time`/status) → log `Log_ArrivalAirportCorrected`.
2. `PirepBuilder.BuildPayload` incluye `diversion-airport` (solo si `_divertedAirport != null` — el payload se construye como `Dictionary<string,object>`, no objeto anónimo, para que la clave quede **ausente** y no `null` cuando no hay desvío; phpVMS solo procesa una diversión si el pirep **incluye** ese campo) y `arr_airport_id` como refuerzo del `UpdatePirep` previo.

La reubicación del piloto **no la hace el cliente**: se intentó con `MovePilotAsync` (`PUT /api/user { curr_airport_id }`) y se confirmó roto en producción (`405 "The PUT method is not supported for route api/user"`). [v0.9.8] El método se eliminó junto con `GetNearestAirport` (404 confirmado) y `FlightManager.DetectNearestAirport` (sin llamadores). Confirmado en un vuelo real desviado que phpVMS reubica al piloto por su cuenta al procesar `diversion-airport` en el payload de `/file`.

vmsOpenAcars es responsable de garantizar `arr_airport_id` — la reubicación de `curr_airport` del piloto queda a cargo de phpVMS vía `diversion-airport`.

**Validado contra producción (vholar.co):** el `PUT arr_airport_id` es aceptado mientras el PIREP está `state=0/in_progress` (justo cuando se llama, antes de `/file`); un PIREP ya `Accepted` (`state=2`) lo rechaza con 503 — irrelevante para el flujo normal.

### QNH de llegada: provisional durante el vuelo, confirmado/revertido al filear (v0.8.10)

El check de QNH de llegada (`ApproachValidator`, gate TL−1000 ft o fallback a 1000 ft AGL) usa `EffectiveDestination ?? DestIcao` — si dispara antes de que el desvío se detecte (posible incluso con la re-confirmación en Descent, ej. a mucha altitud/distancia todavía), penalizaba contra el destino planeado equivocado **de forma permanente e irreversible** (caso real: avión a 1028 hPa comparado contra SKCL a 1011 hPa mientras en realidad se aproximaba a SKBO). Rediseñado estilo "comisarios de F1": se advierte en tiempo real, pero el veredicto que puntúa se decide una sola vez, al filear, con la mejor información disponible:

- `ApproachValidator.CheckArrivalQnhProvisionalAsync(icao, aircraftQnhMb)` — reemplaza a `CheckQnhAsync` en los dos call sites de llegada (TL−1000 ft y fallback 1000 ft AGL). Loguea/OSD en tiempo real (`Log_QnhPenaltyProvisional`) pero **no toca `QnhViolations`** — guarda el veredicto en `_provisionalArrivalQnhViolation` (tri-state: null/true/false).
- `ApproachValidator.FinalizeArrivalQnhAsync(finalDestIcao, currentAircraftQnhMb)` — único punto que suma a `QnhViolations` para el componente de llegada. Llamado una sola vez, **awaited**, desde `FlightManager.Lifecycle.FilePirep()` **antes** de `BuildScoreData()`/`ComputeScore()`, usando el destino final (`_effectiveDestination ?? plan.Destination`) y el QNH **actual** del avión (no el capturado en el check temprano — el piloto pudo haber corregido el altímetro después). Si no hay METAR definitivo, nunca puntúa en ningún sentido (ni penaliza ni revierte silenciosamente lo ya marcado).
- Los checks de salida (vs METAR de origen) y de clima (vs STD 1013) **no cambiaron** — nunca son ambiguos, siguen siendo inmediatos y definitivos vía `CheckQnhAsync`/`CheckStdPressure`.
- Claves nuevas: `Log_QnhPenaltyProvisional`, `Log_QnhFinalPenalty`, `Log_QnhPenaltyReversed`, `Log_QnhFinalIndeterminate`.

**Nuevos tipos/métodos (v0.8.8–v0.8.9):** `Models/NavData.cs` → `NavApproachAirportResponse`/`NavApproachAirportRunway`; `Db/RunwayService.cs` → `NearestApproachAirportResult`; `NavDataClient.GetNearestApproachAirportAsync`; `NavDataService`/`INavDataService.FindApproachAirport`; `FlightManager.SetDivertedAirport`/`DivertedAirport`.

**Claves de log nuevas (v0.8.8–v0.8.9):** `Lnm_ArrivalAirportMismatch`, `Lnm_DiversionDetected`, `Lnm_DistanceMismatch`, `Log_ArrivalAirportCorrected`, `Log_ErrorArrivalAirportUpdate`, `Log_ErrorPilotPositionUpdate` (`Languages/en.json` + `es.json`).

### Falsos positivos de desvío durante giros de STAR (v0.9.1)

Vuelo real (`9QJYgErnggMdgKPO`, SKLT→SKBO) reveló que `ReconfirmApproachRunway` podía marcar como "desvío" un aeropuerto que el avión solo cruzaba de pasada durante un giro de STAR, a decenas de NM de distancia — y que ese falso positivo **nunca se revertía** aunque el tracking local volviera a confirmar el destino planeado segundos después, sobreviviendo incluso un touch-and-go y una segunda aproximación completa. Confirmado en vivo contra NavData con las coordenadas exactas del log: `GET /nearest/approach-airport/` matcheó SKGY con `heading_diff_deg: 3.1` (coincidencia casual de rumbo durante el giro) pero `cross_track_nm: 11.36` — el avión estaba a más de 11 NM del eje extendido de esa pista, nada parecido a una aproximación real.

Dos causas independientes, ambas corregidas:

1. **Sin filtro de plausibilidad geométrica** — `NearestApproachAirportResult` no exponía `cross_track_nm` (el endpoint ya lo devuelve, se descartaba). Ahora se mapea (`NavDataService.FindApproachAirport`) y `ReconfirmApproachRunway` exige `cross_track_nm ≤ 3.0` (o ausente) antes de aceptar un match como desvío genuino — la rama `GetRunwayThreshold` más abajo, que resuelve el runway real, no cambia (ya tenía su propia tolerancia estricta de 2 NM).
2. **Sin reconciliación** — `SetEffectiveDestination`/`SetDivertedAirport`/`SetArrivalAirportElevation` solo se reseteaban en `ResetFlightState()`/`ResumeFlight()` (inicio/fin de vuelo). Nuevo `FlightManager.ClearDivertedAirport()`, llamado desde `ReconfirmApproachRunway` en cuanto un poll no-desviado reconfirma el destino planeado (tanto si `runwayChanged` como si no) — revierte los tres campos a `null`, que `ApproachValidator`/`FilePirep()` ya tratan como "usar el destino planeado" (`EffectiveDestination ?? DestIcao`). Log `Lnm_DiversionReverted` cuando había un desvío marcado que se revierte.

Fuera de alcance (evaluado y descartado): filtro de tamaño de pista (`length_ft`/`width_ft`, propuesto por el usuario con SKMA/SKGY como evidencia — ni el endpoint `/nearest/approach-airport/` los expone ni hacía falta, el filtro de `cross_track_nm` ya cubre el caso real con datos que el endpoint ya envía) y conciencia de fixpoints de STAR (mismo motivo).

**Claves de log nuevas:** `Lnm_DiversionReverted` (`Languages/en.json` + `es.json`).

### Falso desvío por alineación casual con un aeródromo de la derrota (v0.9.9)

Reportado en vuelo (PIREP `E7DK47e88XdabzoL`, SKRG→SKBQ del 20/09/2026 con desvío simulado a
SKCG): a las 15:12:47, descendiendo a ~17 000 ft en lat 9.22349, lon -75.43016, rumbo 348, el
cliente anunció `DIVERTING TO SKTL`. **SKTL comparte la alineación costera de la llegada** —su
rwy 35 va a 348.9° magnética y el avión volaba a 348, `heading_diff_deg` **0.9°**— así que el
endpoint lo devolvió durante **siete minutos** de descenso.

El filtro de 3 NM de v0.9.1 lo dejó pasar por **0.007 NM** (`cross_track_nm` 2.993) durante **un
solo sondeo**; 5 s después ya era 3.06 NM. Clave del diagnóstico: el match falso y el real están
**ambos a ~19 NM del umbral** (19.13 vs 19.04), así que la distancia no discrimina — lo que los
separa es el **ángulo** (9.0° contra 2.1°).

`ReconfirmApproachRunway` exige ahora **seis** filtros geométricos independientes, más una
comprobación contra el propio plan de vuelo:

1. **Lateral** — `cross_track_nm ≤ MaxCrossTrackNm` (3 NM), como en v0.9.1.
2. **Angular** — `NavDataService.IsWithinFinalCone`: `|cross| ≤ max(FinalConeFloorNm 0.25 NM,
   dist_umbral · tan(MaxFinalConeAngleDeg 4°))`. El corte lateral fijo no puede separar los
   casos reales; como cono están a un factor de cuatro. El suelo evita que el cono colapse a cero
   cerca del umbral, donde el ángulo degenera.
3. **Vertical** — `NavDataService.IsPlausibleDiversionDescent`: el AGL sobre el aeródromo
   emparejado dividido entre las NM que faltan no puede pasar de `MaxDiversionGradientFtPerNm`
   (700 ft/NM ≈ 6.6°, justo por encima de la aproximación publicada más empinada del mundo; una
   senda estándar son 318 ft/NM). Caza por sí solo la clase SKTL desde el primer sondeo —su serie
   corrió a 906–2 224 ft/NM y **empeoraba** al acercarse— y **no** caza los falsos de Boston,
   cuyo perfil era normal (2.8°–5.8°). Se mide contra la elevación del aeródromo **emparejado**,
   no la del destino planeado.
4. **El alterno más cerca que el destino** — `IsPlausibleDiversionDistance`: no se desvía uno a
   un aeropuerto que está más lejos que aquel al que ya iba.
5. **Establecido en final** — `SelectApproachThreshold` (`GetRunwayThreshold`, con `along ≤ 0`
   además de ≤2 NM laterales y rumbo dentro de 15°).
6. **Persistencia** — `DiversionConfirmPolls` (2) sondeos consecutivos nombrando el mismo
   alterno, para que una sola muestra no dispare el OSD ni reoriente el destino efectivo.

### La puerta de la consulta: altitud MSL, no el AGL del destino planeado (v0.9.42)

Vuelo real **`wk0896ajpxKalPrp`** (SKBQ→SKCL, `vmsOpenACars/0.9.40`, UTC del 11/10/2026): el avión
**alternó a SKMR** y el cliente **no lo detectó**.

- **Aterrizó en SKMR** (41 ft de elevación): los dos toques quedaron a **0,08 NM** y **0,38 NM** del
  ARP y los rumbos **316°/136°** son los de su pista **14/32**; SKCZ queda a 44 NM y SKCL a 319 NM.
- **Causa raíz:** la puerta que antecede a la consulta exigía `computedAgl > 1000`, y `CurrentAGL` se
  mide contra **`_activePlan.DestinationElevation`** = **SKCL (3162 ft)**. El avión a **3181 ft MSL**
  sobre SKMR daba `3181 − 3162 = 19 ft` de «AGL» — **la prueba literal está en el log del vuelo**: a
  las 04:11:12, con el avión a 3181 ft MSL, el cliente escribió *"COMPUERTA DE APROXIMACIÓN (18 ft
  AGL)"*. Con esa referencia el AGL fue **negativo en el 100 % de los sondeos** de las dos finales
  (de **−43** a **−3111 ft**), la puerta no abrió **ni una vez** y **SKMR nunca llegó a ser
  candidato**. Los descartes que sí se loguean —SKCB, SKCZ— ocurrieron en descenso, cuando la
  referencia todavía era el origen **SKBQ (95 ft)**.
- **No era culpa de los filtros:** llamando **en vivo al endpoint con las posiciones reales**, el
  servidor devolvió SKMR en **todos** los sondeos y **los seis filtros pasaban**: lateral
  **0,001–0,081 NM** en la final de la 32, cono de 4°, gradiente **318 ft/NM**, alterno **8,2 NM
  frente a 313**, `along ≤ 0`, persistencia, y **285 NM fuera** del corredor de la llegada ULQ4E de
  SKCL.
- **El cambio:** la puerta pasa a `Helpers/DiversionQueryGate` (puro, con test, usado en
  `ViewModels/TelemetryCoordinator.cs:659`) y pregunta por la **altitud MSL** del avión con techo de
  **10 000 ft**, sin depender del destino; **sin dato de MSL degrada a la condición de siempre**
  (`AGL > 1000`). **`CurrentAGL` NO se toca**: sin desvío confirmado no hay otra referencia de
  elevación posible, y ese es justamente el círculo que la puerta rompe.
- **La consecuencia que queda:** como el aeropuerto de llegada nunca cambió, ese PIREP quedó con
  `arr_airport_id = SKCL` (y el QNH se puntuó contra el METAR de SKCL: **1018 hPa** del METAR frente
  a los **1013** del avión). Hay que **corregirlo del lado de phpVMS**; el cliente no puede
  enmendarlo solo.

### La llegada del propio plan: "¿estoy donde debería?" (v0.9.9)

Antes de todo lo anterior, `ReconfirmApproachRunway` comprueba si el avión está dentro del
corredor de la llegada que él mismo presentó: **`Helpers/RouteCorridor.IsOnArrival`**, 5 NM a cada
lado de los últimos 40 NM de la traza del navlog de SimBrief (`SimbriefPlan.Waypoints`, que
`SimbriefEnhancedService` llena con las coordenadas de cada fix). Si está dentro, un match que
nombre otro aeródromo no es un desvío —es la llegada pasando cerca de él— y se revierte cualquier
bandera. Es la comprobación más directa de todas y la única que usa lo que el piloto planificó.

**Validación con datos reales:** el último OFP del usuario en SimBrief (`simbrief_user` en
`App.config`) seguía siendo el del vuelo SKRG→SKBQ, así que se descargó entero. Los puntos de su
llegada planificada dan 0 NM y el avión estuvo a **25–33 NM** de esa traza durante todo el
descenso del falso SKTL (se había ido hacia SKCG): la regla **no** toca ese caso. Actúa en el
opuesto, que es donde ocurrieron los tres falsos de KBOS. **De ese caso no se pudo verificar el
beneficio**: ese vuelo no tiene PIREP en la API (comprobados los 20; ninguno con KBOS), así que no
hay ruta ni OFP que medir. Es la única pieza del arreglo sin validar contra vuelo real.

El corredor se define por distancia, no por las banderas `IsSidStar`/`Stage`: en ese OFP real el
fix de transición **LOLUD** llegó con `is_sid_star = 0` pese a pertenecer a la llegada, así que
filtrar por bandera dejaba el corredor en un tramo de 11 NM. Un desvío real empieza saliéndose de
la llegada, así que el coste es retrasar la detección lo que se tarde en abandonar 5 NM. Sin
navlog (plan desde phpVMS, o sin OFP) la regla no opina.

`GeoMath.DistanceToSegmentNm` es nueva: el código solo tenía proyección sobre la recta infinita y
medir desviación de traza necesita la recta **recortada** a sus extremos.

### Tres falsos desvíos en la aproximación a KBOS (v0.9.9, segundo caso real)

PIREP del 22-23/09/2026 (SKCG→KBOS, A320, **v0.9.2**): durante el descenso y el viraje de encaje
a la final de Logan el cliente anunció `DIVERTING TO 28M` (03:44:33), `TO 1B9` (03:45:38) y
`TO KOWD` (03:46:09), y revirtió a KBOS a las 03:47:49 — dejando además la captura de
aproximación apuntando a la pista 28 de Norwood mientras el avión estaba en Logan
(`INICIO CAPTURA APROX: PISTA 28 | Dist 3,4 NM`, 03:47:16).

Mecanismo **distinto** al de SKTL: aquí el destino real estaba **dentro del radio de 20 NM** del
matcher (a 6.5 NM en el primer evento), pero durante el viraje no tenía ninguna pista a menos de
15° del rumbo, así que el endpoint devolvía el aeródromo pequeño mejor alineado. Los tres
`cross_track_nm` —1.244, 2.993 y 1.203 NM— pasaban el corte de 3 NM de v0.9.1 (el de 1B9 por
0.007 NM, igual que SKTL). Es el caso que justifica el **filtro 4**: el "alterno" 28M estaba a
15.1 NM mientras el avión tenía Logan a 6.5 NM, y esa regla lo detiene con un margen de 2.3×
donde el cono sólo lo detenía por 0.7°. KOWD, en cambio, estaba a 6.58 NM —**más cerca** que
Logan a 11.35 NM— así que sólo el cono lo detiene: las dos reglas cubren cosas distintas.

Replay de la aproximación real (14 posiciones, 03:44–03:50) contra el endpoint en vivo con la
puerta nueva: **cero falsos desvíos**, y KBOS 04R resuelta desde 9.45 NM — 33 s antes de la
reversión observada, de modo que la captura de aproximación habría sido la correcta.

Replay equivalente del primer caso (22 posiciones, 15:11–15:24): SKTL **rechazado en los 13
sondeos** en que el endpoint lo devolvió, y SKCG **aceptado** desde 17.4 NM con 0.58 NM del eje.

**Claves de log nuevas:** `Lnm_DiversionRejectedCrossTrack`, `Lnm_DiversionRejectedCone`,
`Lnm_DiversionRejectedFarther`, `Lnm_DiversionRejectedNotOnFinal`.

**El eje de proyección debe ser el verdadero, no el magnético (v0.9.9).** `SelectApproachThreshold`
proyectaba con `rwy.Heading` (magnético) mientras `ProjectOnRunway` ya usaba `TrueRunwayBearing`.
La variación local (8.4°E aquí) rota el eje y produce `distancia × sin(variación)` de error: 2.8 NM
a 19 NM. Con ese error el desvío **real** a SKCG (0.70 NM del eje según el endpoint, 0.703) se
calculaba como 3.51 NM y superaba la tolerancia de 2 NM — la primera versión del fix habría
**dejado pasar el desvío real mientras rechazaba el falso**, por el motivo equivocado. La
comparación de rumbo sigue siendo magnética-contra-magnética (ambos valores vienen de referencias
magnéticas y la variación se cancela); solo la proyección usa el bearing verdadero. Y
`ThresholdHeading` devuelve el verdadero porque alimenta `ComputeApproachMetrics`, que proyecta
con él (hasta ~600 ft de error lateral en el landing log con variación ≥ 13°).

Marcar el desvío algo más tarde (al establecerse en final, no al primer match) no degrada nada:
desde v0.8.10 el QNH de llegada es provisional y se decide al filear, y los gates de QNH/ILS
disparan a TL−1000 ft / 1000 ft AGL, después de esa final. Los rechazos se registran **una sola
vez** por aeródromo y motivo (`Lnm_DiversionRejectedCrossTrack`, `Lnm_DiversionRejectedCone`,
`Lnm_DiversionRejectedFarther`, `Lnm_DiversionRejectedNotOnFinal`) — el endpoint devuelve el
mismo aeródromo en cada sondeo de 5 s durante todo el descenso.

---


### QNH de llegada — provisional durante el vuelo, confirmado/revertido al filear (v0.8.10)

El check de QNH de llegada (`ApproachValidator`, gate TL−1000 ft o fallback 1000 ft AGL)
puede disparar antes de que `EffectiveDestination` se resuelva (a mucha distancia/
altitud todavía), penalizando contra el destino planeado — potencialmente equivocado —
de forma antes irreversible. Rediseño estilo "comisarios de F1":

```
CheckViolations() / CheckStabilizedApproachGate()  (gates TL−1000 ft / 1000 ft AGL)
    → CheckArrivalQnhProvisionalAsync(destIcao, ctx.QnhMb)
         destIcao = EffectiveDestination ?? DestIcao  ← puede seguir siendo el planeado
         log/OSD en tiempo real (Log_QnhPenaltyProvisional si Δ>2 hPa)
         → NO toca QnhViolations — guarda _provisionalArrivalQnhViolation (null/true/false)

FilePirep()  (antes de BuildScoreData())
    → await FinalizeArrivalQnhAsync(arrivalIcao, AircraftQnhMb)
         arrivalIcao = destino FINAL conocido; AircraftQnhMb = QNH ACTUAL (no el
         capturado en el check temprano — el piloto pudo haber corregido después)
         → re-consulta METAR fresco contra arrivalIcao
         → si Δ>2 hPa: QnhViolations++ ; log Log_QnhFinalPenalty
         → si Δ≤2 hPa y había flag provisional: log Log_QnhPenaltyReversed (sin sumar)
         → sin METAR definitivo: no puntúa en ningún sentido; descarta el flag
           provisional con Log_QnhFinalIndeterminate en vez de mantenerlo silenciosamente
```

Los checks de salida (vs METAR de origen, `CheckQnhAsync`) y de clima (vs STD 1013,
`CheckStdPressure`) **no cambiaron** — nunca son ambiguos, siguen siendo inmediatos y
definitivos. El de STD sí cambió de contabilidad (v0.9.3): escribe `StdPressureViolation`
en lugar de incrementar `QnhViolations`, porque compartir contador con el QNH de
salida/llegada permitía que un STD incorrecto agotara el tope de −10 pts y enmascarara la
penalización del QNH de llegada.

---

### LandingAnalysisForm — `UI/Forms/LandingAnalysisForm.cs`

Ventana no-modal que muestra 4 gráficos de la trayectoria de aproximación. Soporta modo individual y modo comparación (2-5 vuelos).

**Constructor:** `LandingAnalysisForm(IList<(FlightRecord Record, List<ApproachTrackPoint> Track)> flights)`

**Gráficos:**

| Gráfico | Y | Referencia |
|---|---|---|
| Vertical Profile | AGL (ft) | Línea 3° = dist_nm × 319 ft/NM |
| Lateral Deviation | Desviación (ft, signed ±) | Línea cero = eje de pista |
| IAS | Velocidad indicada (kt) | Línea promedio ≈ Vref |
| VS | Vertical speed (fpm) | Línea cero |

- Eje X invertido: 5 NM izquierda → 0 (umbral) derecha
- Suavizado Gaussiano (window=7, σ=window/4) aplicado a Lateral, IAS, VS — NO a Vertical Profile
- En comparación, cada vuelo usa un color de la paleta `TrackColors[]` (azul, naranja, verde, violeta, dorado)
- Nombres de series: `"{FlightNumber} #{i+1}"` en comparación; `"Actual"` en modo individual

---

### OsdOverlayForm — `UI/Forms/OsdOverlayForm.cs`

Ventana de notificaciones en pantalla (OSD — On-Screen Display). TopMost, sin borde, sin entrada en la barra de tareas, completamente click-through (`WM_NCHITTEST → HTTRANSPARENT`).

**Enum de severidad:**

```csharp
public enum OsdSeverity { Info, Success, Warning, Critical }
```

#### OSD: la tarjeta pintada (v0.9.81)

El OSD dejó de ser un `Label` con Consolas 17 Bold y pasó a **pintado propio con GDI+**. La
referencia es la tarjeta de otro ACARS que pasó el mantenedor: fondo casi negro con tinte morado,
esquinas redondeadas, borde sutil, texto blanco, secundarios grises, acento morado y una píldora
verde. **No se ata al cian de `UI/Theme.cs`**: el OSD es una superficie de vuelo, no la consola.

**Piezas.** `Helpers/OsdStyle` es la paleta y los tamaños en puntos (familia **Segoe UI**, que ya
viene con Windows; no se distribuye ninguna fuente). `Helpers/OsdCardText` compone todas las
cadenas con datos reales y degrada sin inventar. `UI/OsdCardRenderer` dibuja las dos plantillas
sobre un `Graphics` cualquiera, así que el formulario solo aporta el lienzo y el DPI.
`Helpers/OsdCardPlacement` decide tamaño y anclaje.

**Paleta.** Fondo `#0D0A13`, borde `#2E263C`, texto primario `#F7F4FB`, secundario `#948DA2`,
acento `#B89CFF`, verde de píldora `#6EE4A4` y verde suave `#9ED6B4`. Severidades: Info lavanda
`#96ACFF`, Success menta `#6EE4A4`, Warning ámbar `#EBB760`, Critical coral `#E46E7C` — semántica
conservada, sin lima ni rojo puro. La etiqueta `LANDED` va en morado; la píldora toma el color de la
**banda del G medido** (`Smooth` verde, `Firm` verde suave, `Hard` ámbar, `Severe` coral), no el de
la severidad del fpm.

**Tipografía (puntos).** Rótulo `7,5` con *tracking* de `1,2 px`; número `28`; unidad `10`; estado
`8,5` con tracking `1,5`; ICAO `14`; metadatos `8,5`; columna derecha `9`; píldora `8`; plantilla
simple: etiqueta `8,5` y mensaje `16`. `OsdStyle.CreateFont` convierte puntos a píxeles con la
escala del DPI real.

**Dos plantillas.** La **simple** (todos los mensajes que ya existían) tiene el mismo texto, tamaño
automático al contenido y un mínimo de 420×90 lógicos: si el mensaje trae el separador doble
(`"PENALTY  NAV LIGHTS  −5 PTS"`) la primera parte es la etiqueta y el resto el detalle; si no, la
etiqueta es la severidad y el mensaje entero va al detalle. La **tarjeta del toque** mide 720×200
lógicos y se pinta con `ShowCard(OsdCardPayload)`: `LANDED` + ICAO + nombre · hora + estado vivo,
tres columnas (`LANDING RATE`, `TOUCHDOWN G` y las líneas IAS/GS, actitud y hora de contacto) y la
píldora de **`GForceBands`** (`Perfect`/`Normal`/`Hard`/`Crash`, la misma tabla que el registro y el
scoring; con 1,21 g dice `Perfect`) con `· by vmsOpenACars scoring`. **No lleva contador de toques**:
el cliente solo conserva el último touchdown, así que un `1` fijo no informaría de nada.

**Formato de `OsdCardText`.** `−145` con menos tipográfico **U+2212** y cero decimales; `1.18` con
dos decimales (el G medido por `0x11BA`); `134 kt IAS · 141 kt ground`; `Pitch 4.2° · Bank 0.8°`
con un decimal y U+00B0; `on the ground since 15:15z` en UTC `HH:mm`; `Rolling out · 24 kt`. El
punto medio `·` separa los tramos y **sin dato la línea desaparece** (ni `0 kt` ni `--`).

**Esquinas y opacidad.** El formulario se recorta con una `Region` construida con un
`GraphicsPath` redondeado. Es el compromiso que mantiene funcionando `Opacity` y `HTTRANSPARENT`:
la `Region` no tiene antialias, así que el borde de la esquina queda levemente escalonado; el
relleno, el borde y el texto sí van suavizados. `UpdateLayeredWindow` daría esquinas perfectas pero
obligaría a rehacer la animación y el click-through.

**Tamaño en pantalla.** La tarjeta mide 720×200 a 96 DPI y 1440×400 a 192 DPI; `OsdCardPlacement`
la centra a 40 px lógicos del borde y la pega dentro de `Screen.Bounds` si no cupiera. Comprobado
en 1920×1080 y 3840×2160 (`OsdCardPlacementTests`).

**Estados de animación** (sin cambios):

```
Idle → FadeIn (Opacity 0→target, paso 0.06/tick) → Hold (_holdTicks) → FadeOut (paso −0.04/tick) → Idle+Hide
```

Para **Critical**: en lugar de FadeIn, activa el `_flashTimer` (220 ms) que alterna el fondo de la
tarjeta entre el normal y un rojo muy oscuro durante 3 ciclos completos, luego Hold → FadeOut.

**API:**

```csharp
void ShowMessage(string text, OsdSeverity severity, int durationMs = 4000)        // plantilla simple
internal void ShowCard(OsdCardPayload payload, int durationMs = 4000)             // tarjeta del toque
void HideOsd()
```

Las dos son thread-safe (`InvokeRequired`). Recalculan la posición en cada llamada con
`Screen.Bounds` (área completa, también con la taskbar) y respetan `osd_opacity`,
`osd_duration_seconds` y `osd_screen_index`. `AcarsReporter.HandleLandingDetected` construye el
payload (ICAO real o del plan, nombre de la caché de NavData, fpm, G, IAS/GS, pitch, bank y hora
UTC) y llama a `ShowCard`; el log y la severidad no cambian.

**Banco de pintado.** `OsdCardRenderer.GeneratePreviewImages()` (internal static, no abre ninguna
ventana) pinta las dos plantillas en un `Bitmap` y las guarda en `%TEMP%\osd-preview\`:
`osd-card-touchdown.png` con el toque real de `YxzZxO92Qnbxlqla` y `osd-simple-penalty.png` con
`PENALTY  NAV LIGHTS  −5 PTS`. Los tests usan el `Bitmap` directamente (`OsdCardRendererTests`),
nunca instancian el `Form`.

**Puntos de disparo en MainViewModel:**

| Evento | Mensaje | Severidad |
|---|---|---|
| `StartFlight()` confirmado | `ACARS ACTIVE` | Success |
| `OnFlightPhaseChanged(TaxiOut)` | `TAXI OUT` | Info |
| `OnFlightPhaseChanged(TakeoffRoll)` | `TAKEOFF ROLL` | Info |
| `OnFlightPhaseChanged(Enroute)` | `CRUISE` | Info |
| `OnFlightPhaseChanged(Descent)` | `DESCENDING` | Info |
| `OnFlightPhaseChanged(Approach)` | `APPROACH` | Info |
| `OnFlightPhaseChanged(OnBlock)` | `ON BLOCK` | Info |
| Touchdown detectado | `OnOsdCard` → tarjeta (`ShowCard`) | varía por fpm |
| Touch-and-go | `TOUCH AND GO` | Warning |
| `SendPirep()` exitoso | `PIREP FILED — SCORE: XX/100` | Success |
| Airspace predictivo (heading hacia espacio restringido) | `AIRSPACE AHEAD  {TYPE}  {ICAO}` | Warning |
| Sobrevuelo de espacio restringido (encima del límite superior) | `ABOVE  {ICAO}  DO NOT DESCEND` | Warning |

**Integración en MainForm:**

```csharp
_viewModel.OnOsdMessage += (text, severity) =>
    _osd.ShowMessage(text, severity, AppConfig.OsdDurationMs);
_viewModel.OnOsdCard += card =>
    _osd.ShowCard(card, AppConfig.OsdDurationMs);
```

---

### MapForm — `UI/Forms/MapForm.cs` (v0.7.0)

Ventana no-modal con mapa en movimiento basado en **GMap.NET 17.2.0**. Se abre con el botón MAP y se mantiene sincronizada con la posición del simulador.

**Actualización de posición:** evento `OnMapPositionUpdate(lat, lon, heading)` disparado cada 5 ciclos de `RawDataUpdated` (~250 ms) desde `MainViewModel`. Thread-safe vía `BeginInvoke`.

**Overlays:**

| Overlay | Contenido |
|---|---|
| `_routeOverlay` | Polilínea de ruta suavizada (Bézier) |
| `_waypointOverlay` | Marcadores de waypoints (fixes, SID/STAR, navaids) |
| `_ambientOverlay` | Waypoints ambient de origen/destino (zoom ≥ 10) |
| `_approachOverlay` | Legs de aproximación + extended centerline + missed approach |
| `_airspaceOverlay` | Polígonos GeoJSON de espacios aéreos |
| `_atcOverlay` | Formas ATC IVAO (círculo/estrella) + label markers + text-box área |
| `_aircraftOverlay` | Marcador de aeronave |

**Capas toggleables (v0.6.7):** cuatro `CheckBox` en la barra inferior con `DockStyle.Right`:
- **TILES**: conmuta entre el proveedor activo y `EmptyProvider.Instance`.
- **ROUTE**: `_routeOverlay.IsVisibile` + `_waypointOverlay.IsVisibile` + `_ambientOverlay.IsVisibile` + `_approachOverlay.IsVisibile`.
- **SPACES**: `_airspaceOverlay.IsVisibile`.
- **IVAO**: `_atcOverlay.IsVisibile`.

> Nota: `GMapOverlay.IsVisibile` — así deletreado en GMap.NET (no `IsVisible`).

**Marcador de aeronave (`AircraftMarker`, v0.6.7):** dibuja siluetas diferentes según `FsuipcService.AircraftCategory`. Tamaño 32×32 px, centrado en la posición. `public FsuipcService.AircraftCategory Category { get; set; }` — actualizado desde `MainForm.SetAircraftCategory()` al abrir el mapa y al cambiar el OFP. `GetShape(cat)` devuelve `PointF[]` por categoría; la rotación por heading se aplica con `g.RotateTransform()`.

**ATC IVAO (v0.6.7) — `SetAtcStations(IList<IvaoAtcStation>)`:**

Posiciones locales (TWR/GND/DEL) agrupadas por ICAO. Para cada grupo:
1. `MakeCirclePolygon` si hay TWR (primer polígono — capa inferior).
2. `MakeStarPolygon(startDeg=0)` si hay GND (N/S/E/W).
3. `MakeStarPolygon(startDeg=45)` si hay DEL (NE/SE/SW/NW).
4. `AtcLabelMarker` con ICAO text + dot — `TooltipContent` = posiciones + frecuencias.

Posiciones de área (APP/CTR/DEP/FSS): `AtcStationMarker` text-box sin cambios.

**Conversión geográfica para polígonos de 20 nm:**
```
latDelta = R / 60.0 × cos(θ_rad)
lonDelta = R / 60.0 / cos(lat_rad) × sin(θ_rad)
```
donde θ es el azimut desde el Norte (grados) y R es el radio en nm. Los 8 vértices de la estrella alternan `outerNm` / `innerNm` a pasos de 45° desde `startDeg`.

**Espacios aéreos — `SetAirspaces(IList<NavAirspace>)` (v0.6.7):** opacidades reducidas al 50 % respecto a v0.6.6. GeoJSON `[lon, lat]` → `PointLatLng(lat, lon)`. Fill α ∈ 5–20, stroke α ∈ 40–95.

**Proveedores de mapa** (`MapForm.ProviderForIndex`, `map_provider_index` en `App.config`, defecto **1**):

| Índice | Opción | Provider | Teselas |
|---|---|---|---|
| 0 | Street (Carto) | `CartoLightProvider` (custom, en `MapForm.cs`) | `a.basemaps.cartocdn.com/light_all/…` |
| 1 | Dark (Carto) | `CartoDarkProvider` (custom) | `a.basemaps.cartocdn.com/dark_all/…` |
| 2 | Satellite (ESRI) | `EsriSatelliteProvider` (custom) | ESRI World Imagery |

**La caché de teselas es por provider, y su clave es el `Guid` del provider.** El constructor de
`GMapProvider` calcula `DbId = Abs(BitConverter.ToInt32(SHA1(Id.ToByteArray()), 0))` (verificado en
el IL de `GMap.NET.Core.dll`) y `PureImageCache.GetImageFromCache`/`PutImageToCache` reciben ese `int`
como `type`; en la base compartida `%LOCALAPPDATA%\GMap.NET\TileDBv5\en\Data.gmdb` es la columna
`Type`. Consecuencia práctica: **GMap no vuelve a pedir una tesela que ya tiene en disco**, así que
un cambio en la URL del provider (una clave nueva, un proxy, otro esquema) **no se ve** hasta que se
cambia también el `Guid`: las teselas viejas se siguen sirviendo desde la caché. Pasó al añadir la
API key de CARTO —el cubo de Street (`DbId 2108911682`) tenía teselas con la marca de agua de 2049 B
de mayo, y las de hoy son mapa real— y se resolvió cambiando los dos `Guid` (`591066992` para Street
y `333360744` para Dark, cubos nuevos), que invalida la caché de todos los pilotos sin pedirles nada.
Comprobación útil: borrar `Data.gmdb` equivale a invalidar todo; cambiar el `Guid` invalida solo ese
provider.

Los dos de CARTO llevan la **API key** en la URL (`Helpers/CartoTileUrl.cs`, clave `carto_api_key` de
`App.config`): desde que CARTO retiró el acceso sin clave, las teselas llegan marcadas con «API key
required». El formato es el mismo endpoint con `?key=…`. **La clave debe crearse sin restricción de
web**: una app de escritorio no envía `Referer` y CARTO responde 403 (mapa en blanco); si se quiere
restringir, hay que fijar además `GMapProvider.RefererUrl` (existe en esta versión de GMap.NET) al
dominio autorizado. Sin clave configurada el mapa sigue funcionando, con la marca de agua.

**Crédito de las teselas (v0.9.16).** Hasta v0.9.16 el cliente **no mostraba ningún crédito**, y eso
incumplía las condiciones de uso de CARTO («CARTO and OpenStreetMap must be credited on every map»).
Ahora cada proveedor publica el suyo en el campo `Copyright` que **ya define GMap.NET** para esto
(`Carto Credit` para los dos estilos de CARTO, `Esri Credit` para el satélite) y `MapForm` lo pinta en
un rótulo en la **esquina inferior derecha** del mapa, que se repinta al cambiar de proveedor en el
combo y al apagar/encender la capa de teselas. El rótulo es **transparente al ratón**
(`AttributionLabel` responde `HTTRANSPARENT` a `WM_NCHITTEST`), para que esa esquina siga sirviendo
para arrastrar el mapa. `MapAttribution.For` decide qué enseñar si un proveedor no publicase crédito
—acredita a las tres fuentes: acreditar de más no incumple, de menos sí— y `MapAttributionTests`
impide que eso llegue a pasar con los proveedores del combo.

### Tile proxy en NavData — planteado, con un bloqueo por despejar

El mantenedor propuso que **NavData sirva las teselas con caché**, para que la clave no viaje a cada
piloto ni cada piloto gaste cuota propia. Lo que resuelve de verdad:

- **La clave deja de distribuirse** (vive solo en el servidor) y **desaparece la trampa del
  `Referer`/403**, porque el servidor sí es un cliente HTTP normal.
- **La cuota se divide por el número de pilotos**: 20 pilotos mirando el mismo aeropuerto pasan de
  20× las mismas teselas a **una** petición upstream por tesela y ventana.
- **Cuando CARTO cambie otra vez, se arregla en el backend** en vez de publicar una versión nueva
  del cliente, y el cliente deja de depender del esquema de URL de un tercero.
- **Precalentado**: NavData ya sabe qué aeropuertos tiene el OFP del piloto (el cliente los pide por
  ICAO), así que puede precalentar sus teselas y tener el mapa listo al abrirlo. Hoy es imposible.

Lo que **no** resuelve: no elimina el tráfico a CARTO, lo **centraliza y amortigua** —el ahorro es un
divisor, no un cero— y mete la infraestructura de la VA en medio de cada paneo y zoom, con lo que
añade ancho de banda, disco y un **punto único de fallo** (hoy el mapa funciona con NavData caído).
Mitigación barata: el cliente cae a CARTO directo si NavData falla, y por eso `carto_api_key` no
desaparece del todo.

**Bloqueo por despejar antes de diseñarlo:** si los términos de CARTO permiten **cachear y reservir**
las teselas a los propios usuarios. El plan gratuito exige atribución y tiene topes, y si el proxy se
considera un servicio de teselas para terceros puede requerir plan comercial. Hay que preguntarlo a
`support-basemaps@carto.com`; sin esa respuesta no se invierte trabajo.

Si sale adelante, lo que hay que pedirle al equipo de NavData:

- `GET /api/v1/tiles/{style}/{z}/{x}/{y}.png` con la misma `X-API-Key` que ya usan.
- **`style` con lista blanca cerrada** (`light_all`, `dark_all`…): aceptar cualquier valor lo
  convertiría en un **proxy abierto (SSRF)**.
- Validar `z` (2–19) y `x`/`y` contra el rango del zoom → 400/404, sin reenviar a upstream.
- Caché en disco por `style/z/x/y`, TTL largo (las basemaps se actualizan cada semanas: 7–30 días),
  tope con LRU y `ETag`/`Cache-Control` al cliente.
- La clave **solo en el servidor**; contador de consumo por piloto.

En el cliente el cambio es pequeño justo porque la URL se construye en un único sitio
(`CartoTileUrl`): es cambiar la base y quitar el `?key=`. El proveedor de ESRI no se toca.

**Panel ATC/ATIS detallado — `UI/Forms/AtcPanel.cs` (v0.9.8):**

Botón **ATC ▸** en la barra inferior que despliega un `Panel` acoplado a la derecha
(`DockStyle.Right`, 320 px) con **todas** las posiciones activas en IVAO: callsign,
frecuencia y **el texto completo del ATIS** de cada estación.

Complementa las formas geográficas del `AtcOverlay`: aquellas indican *dónde* está cada
posición a 20 NM, este panel dice *qué* hay activo y con qué frecuencia, y es el único
sitio donde el ATIS se lee entero sin pasar el ratón por encima de cada marcador.

- Se repuebla desde `MapForm.SetAtcStations`, es decir con cada poll de IVAO (3 min).
- `SetStations` es thread-safe (`InvokeRequired` → `BeginInvoke`): el poll entrega desde
  el thread-pool.
- Agrupa por aeropuerto y ordena las dependencias locales primero
  (DEL → GND → TWR → ATIS → APP → DEP → CTR), porque durante el rodaje lo urgente es la
  torre, no el centro de área.
- Orden de docking en `BuildLayout`: `_map` (Fill) → `bar` (Bottom) → `_sidebarPanel`
  (Left) → `_atcPanel` (Right) → `titleBar` (Top, última prioridad).

La regla de orden vive en `Helpers/AtcStationOrder.cs`, **fuera** del control WinForms: es
una decisión de dominio, no de dibujo, y así se prueba sin arrastrar
`System.Windows.Forms` al proyecto de tests.

**Sidebar de procedimientos (v0.6.5 / ampliado v0.7.0):**

Campos internos:
```csharp
ComboBox _cmbDestRwy, _cmbStar, _cmbStarTrans, _cmbApproach, _cmbApproachTrans;
string   _selApproachKey, _selApproachTransition;
```

Métodos relevantes:
- `FillApproachTransCombo(cmb, approach, ref selection)` — puebla `_cmbApproachTrans` con `(none)` + `approach.Transitions` ordenados por `Fix`. Preserva la selección si el fix sigue disponible.
- `OnApproachChanged` — limpia `_selApproachTransition`, llama `FillApproachTransCombo`, invoca `DrawApproachOverlay(app, null, rwy, ils)`.
- `OnApproachTransChanged` — resuelve la `NavApproachTransition` seleccionada, llama `DrawApproachOverlay(app, trans, rwy, ils)`.
- `DrawApproachOverlay(NavApproach app, NavApproachTransition trans, NavRunway rwy, NavIls ils)` — si `trans != null`, prepende los legs de transición con coordenadas a la lista de puntos antes de los legs del procedimiento. Firma ampliada en v0.7.0 (antes era `(app, rwy, ils)`).
- `GetCompatibleRunways(procedures, runways)` — devuelve pistas cuyos nombres aparecen en al menos un procedimiento de la lista; usado en `OnSidChanged` y `OnStarChanged` (v0.7.0).
- `MatchProcedure(name, procedures)` — lookup en cuatro pasos: exacto, base (trunca al primer punto), base invertida, prefijo 4 chars. Garantiza preselección de SID/STAR con nombres de sufijo NavData (ej. `"BIVI3C.01"` → `"BIVI3C"`) (v0.7.0).

**Controles de la barra inferior (de izquierda a derecha):**
Status label (DockStyle.Fill, v0.7.0) · TILES · ROUTE · SPACES · IVAO · [+] [−] · dropdown proveedor · FOLLOW

> **v0.7.0:** `_lblStatus` cambiado de `DockStyle.Left` (ancho fijo 380 px) a `DockStyle.Fill`, añadido al final de la secuencia `Controls.Add`. Los controles `DockStyle.Right` siempre quedan visibles independientemente del ancho del formulario.

---

### AirspaceMonitorService — `Services/AirspaceMonitorService.cs` (v0.7.1)

Monitorea espacios aéreos de la ruta activa e IVAO ATC/ATIS. Thread-safe; eventos en thread-pool.

**Eventos:**

```csharp
event Action<NavAirspace>                  OnAirspaceAlert       // Prohibited/Restricted/Danger — entró
event Action<NavAirspace>                  OnAirspaceApproaching // heading hacia espacio restringido (predictivo)
event Action<NavAirspace>                  OnAirspaceOverflight  // dentro del polígono pero sobre el límite superior
event Action<NavAirspace, NavAirspaceFreq> OnAirspaceEntered     // CTR/TMA/RMZ entrada
event Action<NavAirspace>                  OnAirspaceExited      // CTR/TMA/RMZ salida
event Action<IList<IvaoAtcStation>>        OnAtcUpdated          // poll IVAO completo (cada 3 min)
```

**Flujo de inicialización:**

```
SetActivePlan() / StartFlight()
    → Task.Run → InitRouteAsync(origin, dest)
         → NavDataClient.GetAirspacesAsync(oLat, oLon)   // origen (200 nm fijos)
         → NavDataClient.GetAirspacesAsync(dLat, dLon)   // destino
         → NavDataClient.GetAirspacesAsync(mLat, mLon)   // midpoint (si dist > 100 nm)
         → deduplicar por Id → relevant.Add(originIcao) + relevant.Add(destIcao)  ← v0.6.7
         → _pollTimer (dueTime=0, period=3 min) → PollIvaoAsync()
```

> **Por qué se añaden origin/dest explícitamente (v0.6.7):** `_relevantIcaos` se construía únicamente a partir de `ExtractIcao()` de los objetos airspace. Si ningún airspace devuelto coincidía con el ICAO del aeropuerto (p. ej. SKRG cuya CTR puede tener nombre distinto), las posiciones TWR/GND/DEL del aeropuerto quedaban filtradas en `PollIvaoAsync`.

**IVAO polling:** `GET https://api.ivao.aero/v2/tracker/whazzup` → `root["clients"]["atcs"]`. Callsign `{ICAO}_{POS}`:
- Match exacto: `relevant.Contains(icao)`
- Match FIR: `icao.StartsWith(r.Substring(0, 2))` para cualquier `r` en `_relevantIcaos`

**Filtrado de estaciones ATC (v0.6.9):** `PollIvaoAsync` aplica tres filtros antes de disparar `OnAtcUpdated`:
1. **Suppressión de duplicados consecutivos** — `_lastAtcPoll` (Dictionary por callsign) compara frequency, position y AtisText con el poll anterior; si no hay cambios, la estación se omite.
2. **Filtro de distancia** — `_airportCoordsCache` (lazy, via `NavDataClient.GetAirportInfo`) calcula la distancia al avión. Se omiten estaciones a >150 NM (80 NM en Approach/Landing). ICAOs sin coordenadas en caché (matches de prefijo FIR) pasan sin filtrar.
3. **Priorización por fase** — en Approach/Landing, solo se muestran estaciones del destino + APP/DEP de aeropuertos cercanos.

`UpdateAircraftState(lat, lon, phase, destIcao)` se llama desde MainViewModel cada 30 s para mantener la posición y fase actuales para el filtrado.

**`CheckPosition(lat, lon, altFt, headingDeg=0, groundSpeedKts=0)` (v0.7.1):**

Para cada espacio aéreo de la lista:

1. **Entrada/salida** (igual que antes): ray-casting GeoJSON en `Coordinates[0]` + `IsWithinVerticalLimits`. Dispara `OnAirspaceAlert` (Prohibited/Restricted/Danger) o `OnAirspaceEntered/Exited` (CTR/TMA/ATZ/RMZ/CTA) al entrar/salir. Al entrar, `_approachingIds` se limpia para ese ID.

2. **Sobrevuelo** (alert-type, no dentro): si `laterallyInside && altFt > GetUpperLimitFt(a)` → dispara `OnAirspaceOverflight` (una sola vez por entrada lateral). Se limpia al salir del polígono. OSD: `ABOVE  {ICAO}  DO NOT DESCEND` (Warning).

3. **Predictivo** (alert-type, fuera del polígono, GS ≥ 30 kt): proyecta `lookaheadNm = min(GS×3/60, 20)` hacia `headingDeg` con `ProjectPosition`. Si la posición proyectada cae en el polígono Y dentro de `IsWithinVerticalLimits` → dispara `OnAirspaceApproaching` (una sola vez mientras la trayectoria apunte al espacio). Se limpia al girar fuera. OSD: `AIRSPACE AHEAD  {TYPE}  {ICAO}` (Warning).

```
_approachingIds  — HashSet<string>  IDs donde ya se disparó OnAirspaceApproaching
_overflightIds   — HashSet<string>  IDs donde ya se disparó OnAirspaceOverflight
```

`ParseAltDisplay(string display)` — parsea `NavAirspaceLimit.Display` cuando `ValueFt == null`:
- `"FL095"` → 9500 ft · `"GND"`/`"SFC"` → 0 ft · cadenas numéricas → ft · `"UNL"` → null

`GetUpperLimitFt(NavAirspace)` — `UpperLimit.ValueFt ?? ParseAltDisplay(UpperLimit.Display)`.

`ProjectPosition(lat, lon, headingDeg, distNm)` — desplazamiento flat-earth, misma fórmula que `DispGeoNm` en MapForm.

Throttleado a 30 s en `MainViewModel.OnRawDataUpdated`.

**`IvaoAtcStation`:** `Callsign`, `Icao`, `Position`, `Frequency`, `AtisLines`, `AtisText`.

---

### Criterio Angular de Cambio de Calle de Rodaje (v0.5.8)

La transición entre calles de rodaje en `HandleTaxiPositionUpdate` (MainViewModel) usa un criterio **angular** en lugar de puramente temporal:

1. Si el avión ya está en una calle confirmada (`_lastLoggedTaxiway`), se consulta `FindTaxiwaySegmentBearing()` para obtener el bearing geográfico del segmento más cercano de esa calle.
2. Se calcula `HeadingDeltaBidirectional` = `min(|heading − bearing|, |heading − (bearing+180°)|)`.
3. El contador de histéresis (`_pendingTaxiwayCount`) solo avanza si `HeadingDeltaBidirectional > 25°`.
4. Si la divergencia es ≤ 25°, el contador se resetea a cero: la calle candidata se descarta mientras el avión siga el rumbo de la calle actual.
5. Al alcanzar 3 ciclos consecutivos con divergencia > 25°, se confirma el cambio de calle.

Esto elimina los falsos cambios causados por calles paralelas o de cruce que momentáneamente resultan más próximas. El umbral de primera detección (cuando `_lastLoggedTaxiway == null`) sigue siendo solo temporal (3 ciclos).

---

### AircraftPerformanceTable y Detección de Overspeed

#### ¿Qué es Vmo?

**Vmo** (Velocity Maximum Operating) es la velocidad máxima operativa publicada en el FCOM/AFM de cada aeronave, expresada en nudos IAS. En vmsOpenAcars es el único umbral de velocidad para penalizar al piloto (no se implementa Mmo por requerir datos de temperatura y presión variable con la altitud).

#### Resolución del Tipo de Aeronave

```
1. Match exacto (case-insensitive)   "B738"  → Boeing 737-800, Vmo 340 kts
        ↓ no encontrado
2. Prefijo de 4 chars
        ↓ no encontrado
3. Prefijo de 3 chars                "B38M"  → prefijo "B3" → familia B737 MAX, Vmo 340 kts
        ↓ no encontrado
4. Default genérico                  320 kts
```

#### Tabla de Vmo por Categoría

**Pistones ligeros y GA**

| Tipo ICAO | Aeronave | Vmo (kts) |
|---|---|---|
| C172 | Cessna 172 | 163 |
| C182 | Cessna 182 | 175 |
| C208 | Cessna Caravan | 175 |
| PA28 | Piper PA-28 | 148 |
| PA44 | Piper Seminole | 169 |
| BE58 | Beechcraft Baron 58 | 195 |
| BE20 | King Air 200 | 260 |
| BE30 | King Air 300/350 | 260 |
| PC12 | Pilatus PC-12 | 210 |

**Turboprops regionales**

| Tipo ICAO | Aeronave | Vmo (kts) |
|---|---|---|
| AT42–AT46 | ATR 42 (todas variantes) | 250 |
| AT72–AT76 | ATR 72 (todas variantes) | 250 |
| DH8A / DH8B | Dash 8-100/200 | 220 |
| DH8C / DH8D | Dash 8-300/400 (Q400) | 260 |
| SB20 | Saab 2000 | 290 |
| SF34 | Saab 340 | 250 |
| E120 | Embraer 120 | 255 |

**Jets regionales**

| Tipo ICAO | Aeronave | Vmo (kts) |
|---|---|---|
| CRJ2 | CRJ-200 | 320 |
| CRJ7 | CRJ-700 | 320 |
| CRJ9 | CRJ-900 | 320 |
| CRJX | CRJ-1000 | 320 |
| E135 / E145 | ERJ-135 / ERJ-145 | 320 |
| E170 / E175 | Embraer E170 / E175 | 320 |
| E190 / E195 | Embraer E190 / E195 | 320 |

**Narrow-body jets**

| Tipo ICAO | Aeronave | Vmo (kts) |
|---|---|---|
| A318–A321 | Airbus A318/319/320/321 | 350 |
| A20N / A21N | A320neo / A321neo | 350 |
| B731–B739 | Boeing 737 Clásico y NG | 340 |
| B37M–B3XM | Boeing 737 MAX 7/8/9/10 | 340 |
| MD82 / MD83 | McDonnell Douglas MD-80 | 340 |

**Wide-body jets**

| Tipo ICAO | Aeronave | Vmo (kts) |
|---|---|---|
| A332 / A333 / A339 | Airbus A330-200/300/900neo | 330 |
| A342–A346 | Airbus A340 (todas variantes) | 330 |
| A359 / A35K | Airbus A350-900/1000 | 330 |
| A388 | Airbus A380-800 | 330 |
| B752 / B753 | Boeing 757-200/300 | 350 |
| B762–B764 | Boeing 767-200/300/400 | 350 |
| B772–B77W | Boeing 777-200/300/ER/LR | 330 |
| B779 | Boeing 777X | 330 |
| B787–B78X | Boeing 787-8/9/10 | 330 |
| B744 / B748 | Boeing 747-400/8 | 365 |
| B74F / B74S | Boeing 747-400F / 747SP | 365 |

**Prefijos fallback (3 chars):**

| Prefijo | Familia | Vmo (kts) |
|---|---|---|
| A32 | A320 family | 350 |
| A33 | A330 family | 330 |
| A34 | A340 family | 330 |
| A35 | A350 family | 330 |
| A38 | A380 family | 330 |
| B73 | B737 family | 340 |
| B3  | B737 MAX | 340 |
| B74 | B747 family | 365 |
| B75 | B757 family | 350 |
| B76 | B767 family | 350 |
| B77 | B777 family | 330 |
| B78 | B787 family | 330 |
| AT4 | ATR 42 family | 250 |
| AT7 | ATR 72 family | 250 |
| DH8 | Dash 8 family | 260 |
| DHC | DHC family | 215 |
| CRJ | CRJ family | 320 |
| E17 | E-jet 170 | 320 |
| E19 | E-jet 190 | 320 |
| BE2 | King Air | 260 |
| BE3 | King Air 350 | 260 |
| C20 | Caravan | 175 |

Si ningún prefijo coincide → **320 kts** (default genérico conservador).

#### Ciclo de Detección de Overspeed (v0.7.3)

`CheckViolations()` se llama **una vez por ciclo de telemetría** (~50 ms) mientras airborne con PIREP activo:

```
Por cada ciclo:
    IAS actual > Vmo?
        SÍ y _wasOverspeed=false → _overspeedCount++
                                   IsOnAtcFrequency?.Invoke() != true → _overspeedPenaltyCount++
                                   log Warning + OSD Critical
        NO                       → _wasOverspeed=false
```

El flag `_wasOverspeed` actúa como latch: un overspeed sostenido cuenta como **un solo evento**.

`IsOnAtcFrequency` es un `Func<bool>` inyectado por `MainViewModel` que comprueba si `FsuipcService.Com1FrequencyMhz` (offset `0x034E` BCD) coincide con alguna `IvaoAtcStation.Frequency` en `AirspaceMonitorService.GetAtcStations()` (tolerancia ±0.005 MHz). Devuelve `false` si la lista está vacía (IVAO offline) o si COM1 está en 122.8 (UNICOM, nunca presente en la lista ATC).

| Eventos penalizados (`_overspeedPenaltyCount`) | Deducción |
|---|---|
| 0 | 0 pts |
| 1 | −7 pts |
| ≥ 2 | −15 pts (máximo) |

Los eventos exentos (COM1 en ATC) se contabilizan en `_overspeedCount` (total) pero no en `_overspeedPenaltyCount`. El desglose del score muestra ambos: `"3 event(s), 1 penalized (ATC exempt: 2)"`.

La misma lógica aplica al sub-criterio de velocidad del **gate de 1 000 ft AGL** (`CheckStabilizedApproachGate`): la deducción de −5 pts por velocidad fuera de Vapp se suprime si `IsOnAtcFrequency?.Invoke() == true`; el log Warning sigue activo.

---

### Turboprop — Hotel Mode y offset TRQ (v0.7.5)

#### Offset TRQ corregido

En FSUIPC7 el bloque de motor FLOAT64 (0x2000 por motor 1, 0x2100 por motor 2) tiene la siguiente distribución:

| Offset (+base) | Variable |
|---|---|
| +0x00 (0x2000) | N1 % |
| +0x08 (0x2008) | RPM eje |
| +0x20 **(0x2020)** | **Torque % del máximo** |
| +0x28 (0x2028) | Throttle lever % |
| +0x38 (0x2038) | Torque ft·lb absoluto |
| +0x40 (0x2040) | Prop RPM |
| +0x68 (0x2068) | Fuel flow (lb/hr) ← anteriormente se leía como TRQ% |

`FsuipcService._eng1TorquePctF64` usa ahora `0x2020` (motor 1) y `0x2120` (motor 2).

#### Hotel Mode

Algunos turbohélices (ATR72-600, etc.) soportan **Hotel Mode**: arrancan la turbina del motor 2 como generador de tierra con la hélice bloqueada. El Beacon permanece apagado correctamente en este estado.

**Detección** (`FsuipcService.EmitRawData`, categoría Turboprop):
```
hotelModeActive = (eng1Running && propRpm_1 < 50) || (eng2Running && propRpm_2 < 50)
```

Propagado en `RawTelemetryData.HotelModeActive`.

**Exención de beacon** (`FlightManager`): hay dos puntos de verificación, ambos exentos cuando `HotelModeActive`:
1. Transición `EnginesRunning OFF→ON` (usa `data.HotelModeActive` directamente — `_hotelModeActive` aún no se ha actualizado en ese punto).
2. Loop continuo `CheckViolations` (`beaconExempt ||= _hotelModeActive`).

En cuanto `PropRpm ≥ 50` (hélice girando), hotel mode se desactiva y el Beacon vuelve a ser obligatorio.

---

### Correcciones v0.7.6

#### Hotel Mode — Block Off falso y Block On bloqueado

**Timing invariant:** en `FlightManager.OnRawDataUpdated`, el campo `_hotelModeActive` se actualiza al final del método (~línea 1774), **después** del bloque de detección de motores. Todos los checks dentro de ese bloque deben usar `data.HotelModeActive` (valor del frame actual) en lugar de `_hotelModeActive` (valor del frame anterior).

**Block Off falso (salida):** la sub-rama que registra Block Off al detectar el arranque de motores en fase Boarding incluye ahora la guarda `!data.HotelModeActive`:

```csharp
// FlightManager.cs ~línea 1766
if (CurrentPhase == FlightPhase.Boarding && !_blockOffRecorded && !data.HotelModeActive)
    UpdateBlockOffTime();
```

Sin esta guarda, arrancar el motor 2 en Hotel Mode durante el boarding registraba Blocks Off inmediatamente con un delta de 0 s respecto al momento de START.

**Block On bloqueado (llegada):** la condición de Block On en fase TaxiIn requería `!_areEnginesOn`. En Hotel Mode el motor 2 mantiene `Eng2Running = true`, de modo que `_areEnginesOn` nunca bajaba a `false` y el sistema nunca transitaba a OnBlock. Corrección: Hotel Mode se admite como equivalente de motores apagados:

```csharp
// FlightManager.cs ~línea 1478
if ((DateTime.UtcNow - _stoppedStartTime).TotalSeconds >= 90 &&
    (!_areEnginesOn || data.HotelModeActive))
```

La lógica de `CancelFlight` no se ve afectada: sigue protegida por `IsBlockOnRecorded`.

#### SEND/CANCEL — tres causas simultáneas

Situación reportada: al finalizar un vuelo el PIREP se enviaba exitosamente pero el botón SEND permanecía activo y CANCEL no cambiaba a EXIT. Al pulsar CANCEL se eliminaba el PIREP ya archivado.

| # | Causa | Corrección |
|---|---|---|
| 1 | `SendPirep()` carecía de rama `else` y `try/catch` — un fallo posterior al éxito HTTP dejaba la UI sin actualizar | `try/catch` con log de error; rama `else` con mensaje de reintento; SEND permanece activo para reintento |
| 2 | `ActivePirepId` no se limpiaba hasta `ResetFlightState()` — si algo fallaba antes, `CancelFlight()` encontraba el ID y borraba el PIREP ya archivado | `ActivePirepId = ""` inmediatamente tras el `await` exitoso de la API, antes de `ResetFlightState()` |
| 3 | `OnFlightPhaseChanged` (async void) podía re-habilitar SEND tras el éxito si un evento asíncrono tardío llegaba con fase OnBlock | Guard `!string.IsNullOrEmpty(_flightManager.ActivePirepId)` en la condición de habilitación del botón |

Principio resultante: **si la API confirma el PIREP, `ActivePirepId` queda vacío de inmediato**. Cualquier código posterior que dependa de ese campo para tomar decisiones destructivas (borrar, reenviar) encontrará string vacío y no actuará.

---

### Correcciones v0.7.7

#### FilePirep — verificación de estado tras respuesta HTTP no-2xx

**Síntoma:** phpVMS archivaba el PIREP correctamente (quedaba "pendiente de aprobar" en el servidor) pero devolvía un código HTTP no-2xx. `FilePirep()` retornaba `false`, el mensaje "No se pudo enviar el PIREP" aparecía, SEND permanecía activo, y si el piloto pulsaba CANCEL el PIREP archivado se eliminaba.

**Causa raíz:** `ApiService.FilePirep()` solo comprueba `response.IsSuccessStatusCode`. Si phpVMS procesa el request (crea/actualiza el PIREP) pero el código de respuesta no es 2xx (comportamiento observado en instalaciones en producción), el cliente no puede distinguir un fallo real de un éxito con error de protocolo.

**Corrección — `FlightManager.FilePirep()`** (línea ~1971):

```csharp
bool success = await _apiService.FilePirep(ActivePirepId, finalData);
if (!success)
{
    // phpVMS puede procesar el PIREP y devolver un código no-2xx.
    // Verificamos el estado real antes de asumir fallo.
    try
    {
        var pirepDetail = await _apiService.GetPirepDetail(ActivePirepId);
        if (pirepDetail?.Status != null &&
            pirepDetail.Status != "1" && pirepDetail.Status != "6")
        {
            // Estado distinto de in_progress/paused → el PIREP fue archivado
            success = true;
        }
    }
    catch { }
}
```

**Estados phpVMS relevantes:** `1` = in_progress, `6` = paused, `2` = pending (archivado, pendiente de aprobación), `3` = accepted, `4` = rejected, `5` = cancelled. Cualquier estado distinto de 1/6 indica que el PIREP salió del ciclo activo y fue procesado.

**Comportamiento resultante:**

| Escenario | Resultado |
|---|---|
| HTTP 2xx | éxito inmediato — sin cambios |
| HTTP no-2xx + PIREP en servidor con status ≠ 1/6 | GET confirma éxito — `ActivePirepId` limpio, UI actualizada |
| HTTP no-2xx + PIREP sigue in_progress | GET confirmará status=1 → fallo real → SEND habilitado para reintento |
| HTTP no-2xx + GET también falla (sin red) | catch silencioso → fallo real → SEND habilitado para reintento |

#### Hotel Mode Block On — variable `data` inaccesible en UpdatePhase()

La corrección de v0.7.6 (`!_areEnginesOn || data.HotelModeActive`) usaba el parámetro `data` (de tipo `RawTelemetryData`) dentro del método `UpdatePhase(int, int, bool, int, double)`, que no recibe ese parámetro. Corregido usando el campo de instancia `_hotelModeActive`, que `UpdateTelemetry()` actualiza en cada ciclo antes de que `UpdatePhase()` sea invocado desde `MainViewModel`.

---

### Correcciones v0.7.8

#### PIREP — flujo de archivado y auto-aprobación

**Causa raíz identificada:** al entrar en fase `OnBlock`, `UpdatePhase()` lanzaba siempre:
```csharp
Task.Run(() => UpdatePirepStatus(FlightPhaseHelper.GetStatusCode(CurrentPhase)));
// → PUT /api/pireps/{id}  { status: "ARR" }
```

phpVMS, al recibir `status = "ARR"`, archivaba el PIREP internamente (lo movía a estado "pending") **sin pasar por el endpoint `/file`**. Consecuencias:
- El endpoint `/file` fallaba con HTTP no-2xx (PIREP ya en estado "pending"), produciendo el mensaje "No se pudo enviar el PIREP".
- La auto-aprobación de phpVMS no se disparaba porque se activó por la ruta incorrecta, requiriendo aprobación manual del admin.

**Tres correcciones:**

**1. Supresión de `UpdatePirepStatus` en fases terminales**

```csharp
// Antes:
if (previousPhase != CurrentPhase)
    Task.Run(() => UpdatePirepStatus(...));

// Después:
if (previousPhase != CurrentPhase &&
    CurrentPhase != FlightPhase.OnBlock &&
    CurrentPhase != FlightPhase.Completed)
    Task.Run(() => UpdatePirepStatus(...));
```

`FlightPhase.OnBlock` y `FlightPhase.Completed` devuelven el mismo código `"ARR"` en `FlightPhaseHelper`. Ambas fases quedan excluidas — el endpoint `/file` es el único que gestiona la transición de estado final en phpVMS.

**2. `block_on_time` consolidado en el payload de `FilePirep()`**

`_serverBlockOnTime` se establece sincrónicamente al detectar OnBlock (ya no depende del resultado de una llamada HTTP asíncrona). El valor se incluye en `finalData`:

```csharp
// En UpdatePhase, al detectar OnBlock:
_serverBlockOnTime = DateTime.UtcNow;
OnLog?.Invoke(_("Log_BlockOn", _serverBlockOnTime.ToString("HH:mm:ss")), Theme.MainText);

// En FilePirep(), en finalData:
block_on_time = (_serverBlockOnTime != default ? _serverBlockOnTime : DateTime.UtcNow)
                .ToString("yyyy-MM-dd HH:mm:ss"),
```

Esto garantiza que `block_on_time` llegue a phpVMS junto con el archivado, en un único request atómico.

**3. `UpdateBlockOffTime()` — eliminado acceso directo a HttpClient**

`UpdateBlockOffTime()` usaba `_apiService.HttpClient.PutAsync(...)` directamente (acceso a propiedad pública del `HttpClient`). Refactorizado para usar el método encapsulado `_apiService.UpdatePirep()`, consistente con el resto del código.

**Secuencia resultante:**

```
OnBlock detectado
  ├── _serverBlockOnTime = DateTime.UtcNow   ← local, inmediato
  ├── Log "Block On registrado a las HH:MM"
  └── (no se envía status a phpVMS)

Piloto pulsa SEND:
  POST /api/pireps/{id}/file
    { state: 2, block_on_time: ..., distance: ..., score: ..., ... }
    → phpVMS archiva + dispara auto-aprobación
```

---

### SystemInfoHelper — `Helpers/SystemInfoHelper.cs` (v0.6.2)

Clase estática interna que recopila información de hardware y simulador al arrancar la aplicación, sin dependencias de WMI (que requiere permisos elevados y es lento).

**Propiedades públicas:**

```csharp
string OsSummary   // "Windows 10 Home Single Language / RAM 16 GB"
string GpuSummary  // "NVIDIA GeForce 840M / VRAM ?"
string SimSummary  // "MSFS 2024 / 1.39.15"
```

**`Initialize()`** — llamado en `MainForm` tras `ConnectViewModelEvents()`. Rellena `OsSummary` y `GpuSummary`.

**`SetSimVersion(simName)`** — llamado en `MainViewModel.OnFsuipcConnected`. Rellena `SimSummary`.

**`GetPrefileNotes()`** — devuelve un bloque multilínea con versión + OS + GPU + Sim, incluido en el campo `notes` del prefile phpVMS via `ApiService.PrefileFlight`.

**Detección de GPU (`GetBestGpu`):**

1. Lee `HKLM\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}` (subkeys numéricas = adaptadores de vídeo instalados).
2. Lee `DriverDesc` (nombre) y `HardwareInformation.MemorySize` (VRAM como QWORD, soporta >4 GB).
3. Filtra adaptadores virtuales: Microsoft Basic, Hyper-V, Remote Desktop, VMware, VirtualBox, Parsec, VDDM.
4. Asigna un rango discreto (`DiscreteRank`):

| Rango | Condición |
|---|---|
| 3 | Nombre contiene NVIDIA / GeForce / Quadro / RTX / GTX |
| 2 | Nombre contiene Radeon RX / Radeon Pro / AMD Radeon / Intel Arc |
| 1 | Cualquier otro fabricante |
| 0 | Nombre contiene Intel (integrado) |

5. Selecciona la GPU con **rango más alto** (VRAM como desempate dentro del mismo rango).

> **Portátiles NVIDIA Optimus:** la GPU discreta es `Render-Only Device` y su VRAM aparece como 0 bytes en el registro. La iGPU Intel muestra ~1 GB de memoria compartida. El criterio de rango primario garantiza que NVIDIA (3) siempre gane a Intel (0). La VRAM se muestra como `?` cuando es 0.

**Detección de RAM:** P/Invoke `GlobalMemoryStatusEx` (kernel32). Sin WMI, sin permisos elevados.

**Detección de versión del simulador:** `Process.GetProcessesByName(procName)` → `FileVersionInfo.GetVersionInfo(MainModule.FileName)` → `ProductVersion` recortado a 3 partes (`X.Y.Z`).

**Flujo en MainViewModel.StartFlight():** al confirmar el inicio del vuelo, se envía un `AcarsPositionUpdate` con 4 entradas log a la tabla ACARS de phpVMS:

```
AcarsPosition[0].log = OsSummary       → "Windows 10 Home / RAM 16 GB"
AcarsPosition[1].log = GpuSummary      → "NVIDIA GeForce 840M / VRAM ?"
AcarsPosition[2].log = SimSummary      → "MSFS 2024 / 1.39.15"
AcarsPosition[3].log = "{Type} / {Dev}"  → "B738 / PMDG"
```

Todos con `status = "ground"` y `source = "vmsOpenAcars"`. Envío asíncrono (`Task.Run`).

---

### SimbriefEnhancedService

**`GenerateDispatchUrl()`** — Genera URL para pre-cargar el plan en SimBrief:
- Hora de salida: UTC actual + 30 min
- Parámetros: aerolínea, número, origen, destino, tipo aeronave, matrícula, ruta, CI, unidades

**`FetchAndParseOFP()`** — Descarga y parsea el JSON de la API de SimBrief:
- Construye `SimbriefPlan` completo: routing, combustible, pesos, tiempos, elevaciones, URL del PDF
- Maneja que `files.pdf` puede ser string o objeto `{name, link}`
- Campos de combustible: `BlockFuel` ← `fuel.plan_ramp` · `TripFuel` ← `fuel.enroute_burn`

---

### OFP PDF — Flujo Completo

```
FlightPlannerForm (acepta OFP)
    │
    ├─► SetActivePlan(plan)
    └─► DownloadOFPPdfAsync()  ← background, fire-and-forget
              │
              └─► plan.LocalPdfPath = "/temp/vmsOFP_xxxx.pdf"

BtnOfp_Click
    ├─ GetCachedOFPPath()  ←─ archivo en disco?
    │       ├─ Sí → OFPViewerForm(cachedPath)  [instantáneo]
    │       └─ No → DownloadOFPPdfAsync() → OFPViewerForm(newPath)
    │
    └── OFPViewerForm.OnFormClosed → File.Delete(tempPath)
```

---

## Modelos Principales

### SimbriefPlan

```csharp
// Vuelo
string FlightNumber, Airline, Origin, Destination, Alternate, Route
int DestinationElevation, OriginElevation, CruiseAltitude, EstTimeEnroute
long TimeGenerated, ScheduledOffTime

// Aeronave
string Aircraft, AircraftIcao, Registration, FlightId, BidId

// Combustible / Pesos
double BlockFuel, TripFuel, DepartureFuel, PayLoad, ZeroFuelWeight
string Units   // "KG" | "LBS"
int PaxCount

// PDF
string PdfUrl, LocalPdfPath
```

### Pilot

```csharp
int    Id, AirlineId, IvaoId, AircraftSeats
string PilotId, Name, AirlineName, Rank, CurrentAirport, AirlineCountry
double? CurrentAirportLat, CurrentAirportLon
```

`AirlineCountry` — ISO-2 country code de la aerolínea (p. ej. `"CO"`, `"ES"`). Fuente: `airline.country` del `GET /api/user` de phpVMS.  
`AircraftSeats` — capacidad de asientos del avión asignado. Fuente: `curr_aircraft.subfleet.total_seats`. Cero = no disponible → anuncios de cabina activados (safe default).

---

### FlightRecord

```csharp
int    Id, LandingRateFpm, Score
string FlightNumber, Origin, Destination, RunwayName, MetarRaw
DateTime FlightDate
double GForce, TouchdownDistFt, CenterlineDevFt
// Display helpers:
string DisplayDate  → "yyyy-MM-dd HH:mm"
string DisplayRoute → "ORIG → DEST"
string DisplayScore → "score/100"
```

### ApproachTrackPoint

```csharp
int    FlightId, SeqNo
double Lat, Lon, AltFt, AglFt, IasKt, VsFpm, HeadingDeg, DistNm, LateralFt
```

### FlightPhase (enum)

`Idle → Boarding → Pushback → TaxiOut → TakeoffRoll → Takeoff → Climb → Enroute → Descent → Approach → Landing → Landed → AfterLanding → TaxiIn → OnBlock → Arrived → Completed`

---

## Localización

Dos archivos JSON en `Languages/`: `en.json` y `es.json`.  
Acceso mediante el helper estático `L._("key")` importado con `using static vmsOpenAcars.Helpers.L`.  
El idioma se selecciona en `SettingsForm` y se persiste en `App.config`.

---

## Configuración (App.config / AppConfig)

| Clave | Default | Descripción |
|---|---|---|
| `polling_interval_ms` | 50 | Intervalo de polling FSUIPC |
| `update_interval_taxi` | 30 | Telemetría en taxi (s) |
| `update_interval_takeoff` | 5 | Telemetría en despegue (s) |
| `update_interval_climb` | 15 | Telemetría en subida (s) |
| `update_interval_cruise` | 30 | Telemetría en crucero (s) |
| `update_interval_descent` | 15 | Telemetría en descenso (s) |
| `update_interval_approach` | 5 | Telemetría en approach (s) |
| `fuel_tolerance_percent` | 10 | Tolerancia combustible (%) |
| `fuel_tolerance_absolute` | 50 | Tolerancia combustible (kg) |
| `simbrief_civalue` | 30 | Cost Index para SimBrief |
| `simbrief_units` | lbs | Unidades combustible SimBrief |
| `navdata_api_url` | _(vacío)_ | URL base del servicio NavData API. Editable en Settings → NavData API desde v0.9.11; antes solo se cambiaba a mano en el `.config` |
| `navdata_api_key` | _(vacío)_ | **Obsoleta: se ignora.** La clave llega en el sobre cifrado de phpVMS (`GET {vms_api_url}/api/navdata`) y vive en memoria. Se eliminó de `App.config` y `App.Release.config`: la del fichero era la clave que se filtró y su respaldo enmascaraba que el sobre se rompiera |
| `navdata_api_domain` | _(vacío)_ | Dominio de la aerolínea (cabecera `X-Origin-Domain`) |
| `landing_log_path` | _(vacío)_ | Ruta al archivo `landing_log.sqlite` |
| `osd_enabled` | true | Activa el overlay OSD |
| `osd_sound_enabled` | true | Activa los chimes del OSD (Info/Success/Warning/Critical) |
| `osd_duration_seconds` | 4 | Tiempo de visualización por notificación (s) |
| `osd_screen_index` | 0 | Índice de pantalla para el OSD (0 = primaria) |
| `osd_opacity` | 90 | Opacidad del OSD (10–100 %) |
| `raas_enabled` | true | Muestra el popup de rodaje (RAAS) al encender la luz de taxi o al entrar en TaxiOut (v0.9.14) |
| `raas_voice_enabled` | true | Voz SAPI del RAAS; se elige en el popup y se recuerda (v0.9.14) |
| `raas_volume` | 80 | Volumen de los avisos hablados, 0–100 (v0.9.14) |
| `osd_airspace_alerts` | true | Muestra en el OSD los avisos de zona restringida (Prohibited/Restricted/Danger, `AIRSPACE AHEAD`, `ABOVE … DO NOT DESCEND`). No afecta al log de vuelo ni al polígono del mapa (v0.9.10) |
| `cabin_announcements_enabled` | true | Activa los anuncios de cabina pregrabados |
| `cabin_announcements_volume` | 80 | Volumen de los anuncios (0–100 %) |

---

## Referencias de archivos clave

| Archivo | Contenido relevante |
|---|---|
| `Core/Flight/FlightManager.cs` | partial (532 l): `CheckStabilizedApproachGate`/`CheckApproachBelowGate`; `CheckViolations` (TA/TL/QNH/10k ft); `SetRunwayTouchdownData`; `SetApproachData`; `SetOriginTransitionAlt/SetDestTransitionLevel`; `TransitionTo`; `SetResumedPenalties`; `BeaconStrobeSharedAircraft` (DH8D beacon exemption); `SetArrivalAirportElevation`/`ArrivalAirportElevationFt` — override de elevación de referencia tras desvío confirmado (v0.9.0); `ClearDivertedAirport()` — revierte un desvío marcado por error (v0.9.1); `SyncPlannedLandingRunway` y `SetDestinationMetarConditionProvider` — pista del OFP y METAR para el modo circular (rev. 2026-12-19.1) |
| `Core/Flight/FlightPhaseStateMachine.cs` | `TransitionTo(phase)`; umbrales y debounce de fase; timers de transición; `TaxiOut→TakeoffRoll` con debounce 5 s (`_takeoffRollStart`, v0.9.2) |
| `Core/Flight/ApproachValidator.cs` | gate 1 000 ft (speed, VS, bank, pitch, gear, flaps); `CheckLocalizerAlignment`; `CheckMinimums`; flag `IlsTunedCorrectly`; `CheckArrivalQnhProvisionalAsync`/`FinalizeArrivalQnhAsync` — QNH de llegada provisional/confirmado (v0.8.10); `CheckQnhAsync`/`CheckPhaseEntryLights` (TakeoffRoll) con guard una-vez-por-vuelo (`_departureQnhChecked`/`_takeoffLightsChecked`, v0.9.2); compuerta circular: confirma en la de recta y evalúa a 400 ft sin velocidad ni descenso (rev. 2026-12-19.1) |
| `Core/Flight/TouchdownState.cs` | `LandingRate`, `GForce`, `BankAngle`, `PitchAngle`; geometría de pista (`DistanceFt`/`CenterlineDeviationFt`/`RunwayName`) publicada como una referencia inmutable `RunwayGeometry` para que el lector nunca vea un conjunto a medio actualizar (v0.9.5); reset en `ResetFlightState()` |
| `Core/Flight/PenaltyState.cs` | `OverspeedCount`, `LightsViolations`, `StabilizedPenalty`, `QnhPenalty`; `_singleEngineTaxiDistance`; consolidado en `ScoringService` |
| `Core/Flight/FlightManager.Telemetry.cs` | procesamiento de `RawTelemetryData`; actualiza `TouchdownState` y `PenaltyState` por ciclo |
| `Core/Flight/FlightManager.Lifecycle.cs` | `PrefilePirep`; `FilePirep` (incluye `block_on_time` en payload; corrige `arr_airport_id` vía `UpdatePirep` y agrega `diversion-airport` cuando hay desvío confirmado — v0.8.8–v0.8.9; awaita `FinalizeArrivalQnhAsync` antes de `BuildScoreData()` — v0.8.10; sin reubicación de piloto: `MovePilotAsync` se eliminó por roto, phpVMS reubica solo — v0.9.8); `CancelPirep`; `UpdatePirepStatus` (excluye OnBlock/Completed); `ResetFlightState` |
| `ViewModels/MainViewModel.cs` | 711 l: `WireAirspaceMonitor`; `StartFlight`+`SetActivePlan`; `GetAircraftCategory()`; `HandleTaxiPositionUpdate` (criterio angular 25°); `SnapshotLandingRecord`→`SaveLandingRecord`; `UpdateAircraftState`; `DestinationMetarCondition` — condición del METAR del destino para el veto IMC del modo circular (rev. 2026-12-19.1) |
| `ViewModels/TelemetryCoordinator.cs` | puente `FsuipcService`→`FlightManager`; throttling OSD/map; eventos `OnFlightPhaseChanged`, `OnTouchdown`; **detección de aeropuerto de llegada distinto al planeado (v0.8.8–v0.9.9)** — ver sección dedicada abajo; `OnPhaseChanged` trata `{Descent, Approach}` como superestado (v0.8.10); `ReconfirmApproachRunway` con los seis filtros de desvío — lateral, cono angular, gradiente de descenso, alterno más cerca, "en final" y persistencia (v0.9.9); `TouchdownFallbacks` en `LookupRunwayData` (v0.9.9) |
| `ViewModels/AcarsReporter.cs` | `SendPirep`; `ResumeFromAcarsHistoryAsync`; `SendScoringCheckpointAsync` (CHK 60 s) |
| `UI/Forms/MapForm.cs` | 1 473 l: event wiring; zoom/tile; delega en `MapRouteController`, `MapOverlayManager`, `SidebarController`; capas toggleables TILES/ROUTE/SPACES/IVAO |
| `UI/Map/MapRouteController.cs` | `LoadRoute` + SID/STAR virtual + suavizado Bézier; `UpdatePosition`; `SetAircraftCategory` |
| `UI/Map/MapRouteController.Approach.cs` | `ClearApproachOverlay`; `DrawApproachOverlay` (transition, final, centerline, missed, hold racetrack) |
| `UI/Map/MapRouteController.Helpers.cs` | 22 helpers estáticos: `MatchProcedure`, `InterpolateArcLegs`, `BuildSmoothedRoutes`, `ComputeDmeArc`, `ComputeDepartureArc`, `ComputeHoldRacetrack`, `GeodesicBearing`, `DistanceKm`, etc. |
| `UI/Map/MapOverlayManager.cs` | `SetAirspaces` (polígonos GeoJSON, opacidades por tipo); `SetAtcStations` (TWR círculo rojo, GND/DEL estrella, formas WebEye) |
| `UI/Map/SidebarController.cs` | `BuildSidebar` (SID/STAR/APP con restricciones); `OpenApproachChart()` |
| `UI/Forms/ApproachChartForm.cs` | carta GDI+ (v0.6.8). Plan view: legs, arcos AF (`DrawDmeArc`), IAF/FAF/MAP. Profile: glideslope naranja, glidepath verde, DA/MDA rojo. Se abre desde `SidebarController.OpenApproachChart()` |
| `Services/NavDataService.cs` | `SelectApproachThreshold` — "está en final" (rumbo ±15° magnético-contra-magnético + ≤2 NM del eje **verdadero** + `along ≤ 0`), `internal static` y puro para poder testearlo (v0.9.9); `IsWithinFinalCone` + `MaxFinalConeAngleDeg` (4°) + `FinalConeFloorNm` (0.25) — plausibilidad angular de un match (v0.9.9); `IsPlausibleDiversionDescent` + `MaxDiversionGradientFtPerNm` (700) + `MinGradientDistanceNm` (0.5) — gradiente de descenso usable hasta el campo emparejado (v0.9.9); `IsPlausibleDiversionDistance` + `GetAirportDistanceNm` — un desvío tiene que ser a un aeropuerto más cercano que el destino (v0.9.9); `ProjectOnRunway`+`WithinFootprint` (retorna `null` si ninguna pista pasa el footprint, v0.9.2); `TrueRunwayBearing`; `FindTaxiwaySegmentBearing`; `NextIntersection`; `GetAirportElevationFt` (vía `NavDataClient.GetAirportInfo`, v0.9.0) |
| `Services/NavDataClient.cs` | `LoadAirportAsync` (6 endpoints paralelos); `GetAirspacesAsync` (sin radius_nm, caché 2 capas); `GetWeatherAsync` (TTL 5 min); `GetNearestApproachAirportAsync` (sin caché, posición cambia cada llamada — v0.8.9); `TryGetRunways` — pistas solo si la descarga ya terminó, sin bloquear la telemetría (rev. 2026-12-19.1) |
| `Services/NavDataCache.cs` | `CreateSchema` (3 tablas); `TryGetAirspace/StoreAirspace` (TTL 7 días); `SyncAirac` (purga airport+navaid, no airspaces) |
| `Services/AirspaceMonitorService.cs` | `InitRouteAsync` (acepta initLat/initLon); `CheckPosition` (ray-casting GeoJSON); `PollIvaoAsync` (filtrado duplicados/distancia/fase); `UpdateAircraftState`; timer 3 min |
| `Services/FsuipcService.cs` | debounce 2.5 s luces: `_pendingXxxState/At` — nuevo estado estable ≥2.5 s antes de disparar evento; elimina falsos positivos por parpadeo ~1.6 s del sim |
| `Services/CabinAnnouncementService.cs` | `PrefetchAsync`; cola FIFO; NAudio playback; `TestAnnouncementAsync` |
| `Services/ScoringService.cs` | 17 criterios + bonus; TDZ+Centreline ~l213; Localizer+Minimums ~l247 |
| `Models/NavData.cs` | `NavAirspace`, `NavAirspaceGeometry` (GeoJSON [lon,lat]), `NavAirspaceFreq`; `BriefingCheckResult` |
| `Helpers/SystemInfoHelper.cs` | `GetBestGpu` (DXGI fallback, rango 0–3); `GetCpuString` (registro + ProcessorCount) |
| `vmsOpenAcars.Tests/ScoringServiceTests.cs` | 132 tests MSTest de `ScoringService`: un test por criterio y por frontera (ambos lados de cada umbral). Ver "Tests" más abajo |
| `vmsOpenAcars.Tests/PirepStateTests.cs` | 13 tests de la clasificación de estado de PIREP (`Pirep.IsActiveState`), que decide el fallback de `FilePirep()` (v0.9.6) |
| `vmsOpenAcars.Tests/GeoMathTests.cs` | 44 tests de geometría flat-earth (incluida `DistanceToSegmentNm` y su recorte en los extremos), del respaldo regional de TA/TL y de la lectura de `NavAirportInfo` (v0.9.8, v0.9.9) |
| `vmsOpenAcars.Tests/RouteCorridorTests.cs` | 7 tests de `RouteCorridor` sobre el **navlog real de SimBrief** del vuelo SKRG→SKBQ: la llegada son los últimos tramos por distancia y no los marcados `is_sid_star` (LOLUD llegó sin bandera), los puntos de la llegada dan 0 NM, el corredor aguanta 3 NM al lado y suelta a 7, un punto en crucero no cuenta como llegada, las posiciones reales del falso SKTL están a más de 20 NM del plan, y sin navlog no se suprime nada (v0.9.9) |
| `vmsOpenAcars.Tests/AtcPanelTests.cs` | 6 tests del orden de posiciones ATC (v0.9.8) |
| `vmsOpenAcars.Tests/ApproachThresholdTests.cs` | 28 tests de "está en final" (`SelectApproachThreshold`), del cono angular (`IsWithinFinalCone`), del gradiente de descenso (`IsPlausibleDiversionDescent`) y de la regla de distancia (`IsPlausibleDiversionDistance`). Nueve usan las **coordenadas y altitudes exactas de dos vuelos reales**: el falso SKTL (sus seis sondeos, todos rechazados por el gradiente) y el SKCG legítimo; más los tres falsos de la aproximación a KBOS —28M, 1B9 y KOWD, que **pasan** el gradiente porque su perfil era normal— y la final correcta de Logan 04R. Además comprueban que el eje devuelto es el **verdadero** (340.58° SKTL rwy 35, 2.31° SKCG rwy 01) y no el magnético, el límite y el suelo del cono, la frontera exacta y el suelo del gradiente, que el AGL se mide contra la elevación del campo emparejado, 1 NM pasado el umbral, 3 NM laterales, rumbo fuera de 15°, la recíproca y el desempate de paralelas (v0.9.9) |
| `Helpers/GeoMath.cs` | Único punto de verdad de la geometría flat-earth: `Project`, `ProjectPoint`, `DistanceNm/Km`, `BearingDeg`, `BearingDiffDeg`, `ToMeters`, `CosLat` con guarda polar, y `DistanceToSegmentNm` — recta **recortada** a los extremos, que es lo que hace falta para medir desviación de traza (v0.9.8, v0.9.9) |
| `Helpers/RouteCorridor.cs` | Corredor de la llegada planificada: `ArrivalFixes` (los últimos `ArrivalWindowNm` 40 NM de la traza del navlog, por distancia y no por `IsSidStar`), `DistanceFromArrivalNm`, `IsOnArrival` (5 NM). Sin navlog no opina (v0.9.9) |
| `Helpers/CirclingApproachGate.cs` | Modo circular: `IsOffAxis` (diferencia verdadera contra el eje de pista), `IsImcVeto` (solo `IMC` explícito), `ShouldEnterCircling` (fuera de eje en la compuerta + sostenido + sin veto + con pista) y `CirclingOffAxisTracker` (reloj inyectado; un pico no cuenta). Puro, con test (rev. 2026-12-19.1) |
| `vmsOpenAcars.Tests/CirclingApproachGateTests.cs` | 6 tests del modo circular con la geometría real de la 04R de KBOS: eje verdadero, umbral estricto de 30°, veto solo IMC, sostenimiento de 10 s y las cuatro condiciones (rev. 2026-12-19.1) |
| `vmsOpenAcars.Tests/CirclingApproachValidatorTests.cs` | 4 tests del enganche en `ApproachValidator` con la 04R de KBOS: confirma a 1.000 ft, evalúa a 400 sin velocidad ni descenso y con alabeo de 30°; IMC, OFP sin pista y procedure turn que alinea en la compuerta (rev. 2026-12-19.1) |
| `Helpers/FireAndForget.cs` | `Run(work, onError, operationName)` — trabajo en segundo plano sin esperar, con la excepción **observada** y reportada al log (v0.9.8) |
| `Helpers/TransitionDefaults.cs` | Respaldo regional de TA/TL por `iso_country` cuando NavData no los publica; devuelve 0 si el país es desconocido (v0.9.8) |
| `Helpers/AtcStationOrder.cs` | Orden de presentación de posiciones ATC (locales primero); fuera del control WinForms para poder probarlo (v0.9.8) |
| `UI/Forms/AtcPanel.cs` | Panel lateral ATC/ATIS detallado del mapa, con el texto completo del ATIS por estación (v0.9.8) |
| `Helpers/TaxiGraph.cs` | Grafo de calles: fusión de extremos a ≤45 m, Dijkstra al umbral, cruce entre dos calles y lado del giro (v0.9.14) |
| `Helpers/RaasAdvisor.cs` | `TaxiRoutePlan` (ruta editable, `Parse`/`ToText`/`SameRoute`), `ResolveGuidance` (próximo giro y lado) y el motor de avisos con antirrebote; puro y sin reloj propio. Las reglas de «fuera de ruta» (insistencia sin acercarse a la pista), «ruta completa» (solo dentro de la pista, una vez) y la comparación de rutas son de v0.9.15 |
| `Services/RaasVoice.cs` | Voz SAPI con cola FIFO en hilo propio, volumen y degradación silenciosa si no hay voces (v0.9.14) |
| `UI/Forms/TaxiRouteForm.cs` | Popup de rodaje: pista, ruta editable, RAAS/voz/volumen y prueba hablada. Si vuelve tras el pushback cambia su texto de ayuda y explica por qué (`Raas_RepromptHint`) (v0.9.14, v0.9.15) |
| `ViewModels/TaxiRoutePrompt.cs` | Lo que el popup necesita para pintarse (pistas, pista por defecto, ruta sugerida, recalculador y si es el segundo aviso del vuelo) (v0.9.14, v0.9.15) |
| `vmsOpenAcars.Tests/RaasTests.cs` | 16 tests con 106 segmentos reales de SKBO y el rodaje real del `MNjR664PBAr25RbD`: ruta por grafo, parseo de la ruta, guía, avisos, y las reglas de «fuera de ruta» y «ruta completa» de v0.9.15 (v0.9.14, v0.9.15) |
| `vmsOpenAcars.Tests/TaxiRouteCaseTests.cs` | El caso **G74 → A3 de la 14L en SKBO** sobre 237 segmentos reales (`Fixtures/SKBO-taxi-2026-09-29.csv`): lo que propone el grafo y sus variantes sin `X`/sin `B5`, que **ninguna** da la ruta del piloto, y la coherencia del fixture (v0.9.16) |
| `vmsOpenAcars.Tests/RaasReplayTests.cs` | Un test que **reproduce el rodaje completo** del `MNjR664PBAr25RbD` (569 segmentos, 35 hold-shorts, 4 pistas, las 72 líneas `SCH` del log real y las 42 posiciones entre el pushback y el takeoff roll) y escribe la secuencia de avisos a `%TEMP%\raas_replay_MNjR664.txt`. Exige los cinco avisos y su orden, no solo los vuelca: es el banco para juzgar el RAAS sobre una traza real sin volar (v0.9.14, v0.9.15) |
| `Helpers/AircraftTypeMatch.cs` | ¿La aeronave del simulador es la del OFP? Compara exacto cuando resuelve la variante desde el modelo/título (`777-200LR` → `B77L`) y por **familia** cuando el simulador solo publica el modelo ATC (`B777`); desde v0.9.49 recibe el **origen** del designador (`AircraftTypeSource`): `AcfFile` manda sobre el título y `TitleGuess` solo compara por familia, con `FamilyKey` agrupando la familia A320 (CEO y NEO no comparten prefijo) (v0.9.16, v0.9.49) |
| `Helpers/AircraftTypeSource.cs` | De dónde salió el designador ICAO del simulador: `AtcModel` (publicado en `0x0618`), `AcfFile` (`_ICAO` del `.acf` cargado en X-Plane) o `TitleGuess` (deducido del título porque el simulador no lo publica) — decide cuánto se puede afirmar al comparar (v0.9.49) |
| `Helpers/XPlaneAcfIdentity.cs` | El tipo ICAO de X-Plane desde el `.acf`: `IcaoFromAcfText` (línea `P acf/_ICAO`), `IcaoFromAcfTexts` (consenso de los varios `.acf` de la carpeta; si discrepan, sin dato), `IsPlausibleDesignator` y las carpetas candidatas a partir del nombre que publica XPUIPC en `0x3D00`. Puro, sin disco (v0.9.49) |
| `vmsOpenAcars.Tests/XPlaneAcfIdentityTests.cs` | 7 tests con el texto real de `a320.acf` alrededor de la clave (línea 63.505) y el nombre de carpeta real (`ToLissA320_V1p2p1 `): lectura, mayúsculas, centinela `????`, `_name` que no es `_ICAO`, los cuatro `.acf` que coinciden y los que discrepan, y las carpetas candidatas con el anidado de Laminar (v0.9.49) |
| `UI/Forms/EcamDialog.cs` | Popup de confirmación de toda la app: mensaje en un panel con desplazamiento (`Dock.Fill`) y botones abajo (`Dock.Bottom`), con el alto ajustado al texto (`FitToMessage`) (v0.9.16) |
| `Helpers/AircraftLivery.cs` | La pintura del avión a partir del título: aerolínea conocida o un código alfabético de 3–4 caracteres — **una pintura no lleva dígitos**, así que `777`/`200LR` nunca se confunden con ella; si el título solo dice el modelo, no hay pintura que enseñar (v0.9.16) |
| `vmsOpenAcars.Tests/AircraftLiveryTests.cs` | 3 tests de la pintura: el título real del mantenedor (`777-200LR`) no produce pintura, los títulos con aerolínea sí, y un código alfabético se conserva (v0.9.16) |
| `vmsOpenAcars.Tests/EcamDialogTests.cs` | 2 tests que miden el reparto de espacio del popup sin enseñarlo: el mensaje no invade los botones y el texto cabe (v0.9.16) |
| `vmsOpenAcars.csproj` | `GenerateBindingRedirectsOutputType=true` — impide sobreescribir binding redirect manual de SQLite. Referencia `System.Speech` para el RAAS |

---


## RAAS y guía de rodaje (v0.9.14–v0.9.15)

Avisos de rodaje tipo RAAS —con voz— y guía giro a giro por la ruta que elige el piloto. Todo el
cálculo vive en dos helpers puros; el coordinador solo aporta los hechos y reparte la salida.

**Flujo**

```
luz de taxi ON  ─┐
                 ├─► RequestTaxiRoutePrompt (una vez por vuelo, si raas_enabled)
fase → TaxiOut  ─┘        │
                          └─► Task.Run: pistas del aeropuerto (NavDataClient.GetRunways)
                              + ruta sugerida (TaxiGraph.Suggest desde la posición actual
                                al umbral de la pista por defecto, la del OFP)
                              → MainForm muestra TaxiRouteForm (pista, ruta editable,
                                RAAS/voz/volumen) → StartTaxiGuidance(...)

freno puesto en fase Pushback ─┐
                               ├─► RequestTaxiRoutePrompt("after pushback"), una vez por vuelo
fase → TaxiOut (sin pushback) ─┘        │
                                        └─► recalcula desde la posición actual y **solo** abre
                                            el popup si el grafo cambia de idea
                                            (TaxiRoutePlan.SameRoute contra la propuesta anterior)

cada frame de telemetría, 1 Hz y solo en fases de rodaje (GS ≤ 60 kt):
    FindNearestTaxiway  → calle actual
    FindRunwayEntry     → ¿estoy en pista?
    FindHoldingPoint    → hold-short más cercano + distancia + ¿voy hacia él?
    RaasAdvisor.ResolveGuidance → próxima calle, distancia al cruce, lado
    RaasAdvisor.Evaluate        → un aviso o ninguno (antirrebote 20 s, re-armado al cesar)
        → log (Theme.Taxi) + OSD (Info) + RaasVoice.Speak(texto i18n)
```

**Umbrales** (`RaasAdvisor`): hold-short a 150 m (aviso) y 40 m (insistencia); giro a 250 m y 60 m;
antirrebote de 20 s por situación. La distancia al giro es la recta al cruce, no el arco por el eje
de la calle: el dataset corta las calles en tramos de ~30 m y para decir «en 120 m» sobra.

**Fuera de ruta (v0.9.15)**: no basta con que la calle actual no esté en la lista — hay que
**insistir 15 s** (`OffRoutePersistSec`) **sin acercarse** a la pista al menos 50 m
(`OffRouteProgressM`) respecto al punto más cercano del episodio. La distancia recta al umbral de
la pista elegida entra como un hecho más (`Inputs.DistanceToRunwayM`, resuelto una vez al empezar
la guía) y **sin dato el aviso se decide solo por insistencia**. El motivo está medido en el
replay: la ruta del grafo y la de ATC llevan al mismo sitio por calles distintas. **`RUTA DE
RODAJE COMPLETA`** es haber entrado **en la pista** (`OnRunway` con guía activa) y se anuncia una
sola vez por guía; antes se disparaba al agotar la lista de calles.

**Grafo** (`Helpers/TaxiGraph.cs`): los extremos de segmento a ≤45 m se fusionan en un nodo —más
ajustado y un aeropuerto real queda desconectado, porque los datasets no comparten exactamente el
punto de unión—, cada segmento es una arista con su longitud, y un Dijkstra hasta el nodo más
cercano al umbral da la secuencia de calles. `TryFindJunction` cruza dos calles por el par de
extremos más próximos y exige que la distancia sea ≤2 × snap (si no, no se tocan y el «cruce» solo
produciría un giro falso).

**Voz**: `Services/RaasVoice.cs` con SAPI. Se eligió SAPI para la primera versión porque no obliga a
grabar ni distribuir una librería de frases; sus pegas quedan asumidas: depende de que Windows tenga
voz del idioma y el timbre cambia entre equipos. La síntesis va en un hilo propio con cola FIFO, así
que el hilo de telemetría nunca se bloquea; si no hay voces, se degrada en silencio y lo dice una vez
en el log. El texto sale de las mismas claves i18n que el log y el OSD.

**El caso G74 → A3 de la 14L (SKBO): el límite del grafo, medido** (v0.9.16). El mantenedor —que
vuela ese aeropuerto— corrigió la ruta que propone el grafo, y el caso quedó montado como fixture
(`vmsOpenAcars.Tests/TaxiRouteCaseTests.cs` + `Fixtures/SKBO-taxi-2026-09-29.csv`, 237 segmentos
reales de las calles que intervienen, con **precisión completa a propósito**: este nudo del apron se
decide al centímetro entre rutas casi empatadas, y redondear a 6 decimales cambia la ruta elegida).

| Variante | Distancia | Ruta |
|---|---|---|
| El grafo, hoy | 1.869 m | `F E X A B5 A A3` |
| Sin `X` | 1.930 m | `F E M A B5 A A3` |
| Sin `B5` | 2.051 m | `F E M S A A3` |
| Sin `X` ni `B5` | 2.051 m | `F E M S A A3` |
| **Lo que se hace** (según el piloto) | — | **`F E M A A3`** |

**Ninguna de las cuatro variantes produce la ruta del piloto**, así que esto no se arregla afinando el
optimizador. Las dos reglas que faltan no están en ningún dataset público: `B5` es un desvío a la
izquierda en el que **no se entra para continuar** —está bien formada, une dos puntos de `A` y ahorra
metros, por eso el Dijkstra la usa— y `X` **no forma parte de la ruta** aunque sea un conector más
corto que `M`. La topología tampoco ayuda: el hold-short «A3» resultó ser (NavData lo confirmó el
29/09/2026) un **cruce de cuatro calles** —`taxiways: ["A1","A2","A3","E"]`—, así que los cuatro
nombres son ciertos y su `taxiway` sugerida sale `A2` (la más perpendicular), no «A3»: el nombre del
punto de espera se toma de la lista y cotejado con la calle por la que llega el avión
(`Helpers/HoldShortSelector.cs`). Y apuntando al **umbral** en vez de al punto de espera la ruta añade
una calle de más (`F E X A B5 A A3 E`), porque el grafo va al umbral y ATC dice «a A3».

**El punto de espera que NavData publica: sobre-generación medida (29/09/2026).** Para la 14L de SKBO
publica **14 puntos**; por distancia perpendicular al eje, solo **2** son accesos —`E` a 40 m y el
cruce `A1/A2/A3/E` a 74 m— y los otros **12 son nodos de las paralelas `A`, `A1`, `A2` y `L`, a
139–254 m del eje**. Como el avión rueda *sobre* esas calles, el radio de 200 m y el filtro de «no de
través» no los descartan, y rodando hacia la 14R se avisaba «espera antes de pista **14L**». NavData
lo reconoce y va a publicar **un punto por acceso**; mientras tanto `HoldShortSelector` filtra por la
**pista de destino declarada** (sin pista declarada no filtra, para no silenciar un aviso legítimo).
El caso de la *misma* pista solo lo arregla su lado. Y el mismo dato trae el otro arreglo pendiente de
nuestro lado: **`node_id` en `/taxiways/`**, que borra el umbral de 45 m — medido, **318 de los 569
segmentos de SKBO (56%) están por debajo** (mediana 39,8 m, mínimo 2,1 m), así que la fusión por
proximidad afectaba a más de medio grafo.

Consecuencia: la ruta acostumbrada es **conocimiento que solo tienen los pilotos**, y es el punto de
partida de la base de rutas reales (ver "Próximas áreas" de `CLAUDE.md`).

**Por qué 1 Hz sobre telemetría cruda y no sobre el envío de posiciones**: el intervalo de rodaje
hacia phpVMS es de 30 s (`update_interval_taxi`); a 15 kt son ~230 m entre muestras, demasiado para
avisar a 150 m de un hold-short.

**Estado de la guía**: se crea al arrancar el rodaje y se borra en `Reset()` (vuelo nuevo) y no se
reactiva en vuelo; el piloto puede pararla no activándola en el popup.

**Segundo aviso, ya en el punto de inicio (v0.9.15)**: el popup puede salir dos veces por vuelo. El
segundo se pide al **poner el freno de parqueo en fase `Pushback`** —el fin del empuje, con el avión
parado— o, si no hubo pushback, **al entrar en `TaxiOut`**, que es lo que cubre los puestos remotos:
la máquina de fases pasa de `Boarding` a `TaxiOut` por movimiento sostenido (`GroundSpeed > 5 kt`
durante 2 s) sin exigir pushback, beacon ni motores estabilizados, así que no hace falta una
heurística nueva de «rodaje directo». Antes de abrir la ventana se recalcula la propuesta desde la
posición actual y se compara con la anterior (`TaxiRoutePlan.SameRoute`): si el grafo no cambia de
idea, no hay nada que contar y no aparece nada. Medido en el rodaje real del `MNjR664PBAr25RbD`:

| Desde | Propuesta del grafo |
|---|---|
| puesto G49 (`BST` 21:45:47) | `C P G N H M K K2 K1` (4 010 m) |
| fin del pushback (`freno` 21:52:39) | `C P G N H M K K2 K1` (4 021 m) — **la misma** |
| arranque del rodaje (`── TAXI OUT ──` 21:55:54) | `C P G N H M K K2 K1` — **la misma** |
| primer `TXI` (21:56:18), ya en `B9` | `B9 C P G N H M K K2 K1` — **otra, y peor**: manda volver a `C` |

De ahí las dos decisiones: el recálculo va **en el punto de inicio** (rodando, el grafo propone
volver atrás) y **solo se avisa si la propuesta cambia** (reabrir el popup para proponer lo mismo
sería fricción con el avión ya en movimiento).

### Replay del rodaje real (`RaasReplayTests`)

Pedido del mantenedor: «con los datos del pirep, haz un test y muéstrame los mensajes que saldrían
en el rodaje, desde el pushback hasta el takeoff roll». El test mete la traza real del
`MNjR664PBAr25RbD` (SKBO, 14R) por el mismo camino que la app —569 segmentos de calle, 35
hold-shorts, 4 pistas, las **72 líneas `SCH` del log completo** y las 42 posiciones del pushback,
el rodaje y la entrada en pista— y vuelca la secuencia a `%TEMP%\raas_replay_MNjR664.txt` (78
líneas). Las filas `CHK` de scoring se dejan fuera a propósito: no son posiciones nuevas —van
pegadas a un `TXI` o un `PBT`— y la app evalúa sobre telemetría cruda a 1 Hz, no sobre lo que se
envía a phpVMS.

El test no solo vuelca: **exige la secuencia de avisos**. Con los arreglos de v0.9.15 son cinco, en
este orden —`TurnAhead` (la K2 a 220 m), `HoldShortApproaching`, `HoldShortStop`, `HoldShortStop`
(la insistencia al reanudar tras 135 s de espera) y `RouteComplete`— y ni uno más.

Lo que sale, con la ruta que el grafo propuso (`C P G N H M K K2 K1`):

| Hora | Aviso | Realidad |
|---|---|---|
| 21:56:18–21:59:18 | `FUERA DE RUTA, VUELVE A CALLE B` ×8 | el avión rodaba por `B`, que no está en la ruta sugerida |
| 22:07:48 | `CALLE K2 A LA DERECHA EN 220 METROS` | correcto: el avión siguió por `K1` |
| 22:08:19 | `APROXIMANDO PISTA 14R` | correcto |
| 22:08:49 | `ESPERA ANTES DE PISTA 14R` | el freno se puso 14 s después y estuvo **135 s** |
| 22:09:19 | `RUTA DE RODAJE COMPLETA` | **prematuro**: faltaba entrar en pista |
| 22:11:49 | `ESPERA ANTES DE PISTA 14R` | repetido al reanudar, correcto |
| 22:12:19 | `RUTA DE RODAJE COMPLETA` | otra vez antes de `ENTRANDO PISTA 14R` (22:12:32) |

Esos dos fallos —el desvío que no era desvío y el «ruta completa» antes de la pista— están
**corregidos en v0.9.15** y el propio test los vigila:

1. **La ruta sugerida es la más corta por grafo, no la de ATC.** El grafo propuso `C P G N H M K K2
   K1` y el piloto hizo `C B9 B M K K1 V`: el mismo destino por otras calles. La comparación por
   nombre sigue siendo la única señal disponible, así que lo que cambió es **cuándo se avisa**:
   fuera de ruta 15 s sin acercarse a la pista. En el rodaje real el avión se acercaba todo el
   tiempo, así que ahora no dice nada, y el test lo exige (`Assert.IsFalse(... FUERA DE RUTA)`).
2. **`RUTA DE RODAJE COMPLETA` significa «estoy dentro de la pista»** (`OnRunway`), una sola vez
   por guía. En el volcado corregido sale a las 22:12:50 —el primer muestreo dentro de la pista,
   que en la app a 1 Hz es el mismo momento del `ENTRANDO PISTA 14R` de 22:12:32—.

Con los dos arreglos, la secuencia de avisos del rodaje real queda en **cinco avisos de cuatro
situaciones**: `CALLE K2 A LA DERECHA EN 220 METROS`, `APROXIMANDO PISTA 14R`, `ESPERA ANTES DE
PISTA 14R` (×2, antes y después de la espera de 135 s) y `RUTA DE RODAJE COMPLETA` al entrar en
pista. El `RUTA DE RODAJE COMPLETA` sale a las 22:12:50, que es el primer muestreo dentro de la
pista: el log marca `ENTRANDO PISTA 14R por CALLE V` a las 22:12:32 y en la app, que evalúa a
1 Hz, el aviso habría sonado en ese mismo momento.

Cautela al leer el volcado: la app evalúa a **1 Hz**, la traza solo tiene una posición cada 30 s (y
ninguna durante el pushback, porque `EmitTaxiPosition` no se llama en esa fase). El orden de los
avisos es el real; las horas son más gruesas que en vuelo.

## Aeronave del simulador vs. la del OFP (v0.9.16)

Aviso de discrepancia al arrancar el vuelo, y el popup que lo enseña.

**Origen del dato.** El cliente lee tres cosas del simulador, de tres offsets distintos:

| Dato | Offset | Propiedad | Ejemplo real (PMDG 777) |
|---|---|---|---|
| Nombre/título de la aeronave | `0x3D00` (256 B) | `AircraftTitle` | `777-200LR` |
| Modelo ATC (`atc_model`) | `0x0618` (16 B) | `AircraftIcao` | `B777` |
| Modelo | `0x0B26` (32 B) | `AircraftModel` | (complementario del título) |

**La pintura no se busca en el disco.** Se evaluó (v0.9.16) resolver el nombre de la pintura
—`Vholar (N673VH)`, que el simulador enseña pero **no publica por FSUIPC**— leyendo la matrícula
(`0x3138`) y buscando su `livery.cfg`/`aircraft.cfg` en la carpeta de paquetes del simulador, y se
**retiró por decisión del mantenedor**: «no quiero que escanee mi carpeta de community. Si no se
puede por FSUIPC, prefiero no tener esa exactitud». El ACARS no recorre el disco del piloto para un
dato cosmético. Consecuencia asumida: un avión cuyo título solo publica el modelo no muestra
pintura.

`AircraftIcao` es de **familia** (`B777`, `B737`, `B747`, `B787`) y `AircraftModel`/`AircraftTitle`
traen la **variante** (`777-200LR`). SimBrief publica en `aircraft.icao_code` el **designador ICAO
de tipo**, que también es de variante: `B77L`, `B77W`, `B738`, `B748`, `B789`. La comparación era
`simType == planType`, así que el avión correcto salía como discrepancia y el popup bloqueaba el
START. Reportado por el mantenedor con un PMDG 777-200LR en MSFS 2024:

> «el acars lo detecta como B777 … me dice que el simulador reporta B777, y el OFP es un B77L»
>
> «observando el log, veo que efectivamente detecta el 777-200LR (¿en qué offset?), eso se podría
> tomar como referencia y no hacer válido cualquier 777 para planes de diferentes versiones»

**Regla** (`Helpers/AircraftTypeMatch.cs`), en dos niveles: usar el dato más preciso que haya y
degradar solo cuando falte.

1. **Variante exacta si se puede resolver.** `VariantFromText` busca el modelo en el texto
   (tabla ordenada de **más específico a más genérico**, para que `777-200LR` gane a `777-200` y
   `737-800` a `737-8`) y `ResolveVariant` mira modelo → título → modelo ATC (por si ya viniera como
   `B77L`). Si el OFP trae un designador de variante, se comparan **exactos**: `B77W` contra `B77L`
   **avisa**. Eso es lo que pidió el mantenedor: dos versiones del 777 no son el mismo avión.
2. **Familia cuando falta la variante.** Si el addon solo publica `B777`, o su modelo no está en la
   tabla, coinciden los **tres primeros caracteres**. La tabla incompleta nunca produce un aviso
   equivocado: cae aquí. Un avión de otra familia (A320 contra B738) avisa en los dos niveles.

**Dónde se aplica.** `MainViewModel.ValidateAircraftTypeAsync` (al pulsar START) y el advisory de
`SetActivePlan` (al cargar el plan). **`FlightPlannerForm` compara contra el tipo del vuelo
licitado**, no contra el simulador (`_selectedAircraft.Type`), y desde la 1.0.4 usa el mismo
`MatchesAny` contra los cuatro identificadores del OFP: el plan tiene que ser el del avión asignado,
pero SimBrief puede publicarlo con otro de sus nombres.

### La notación del tipo: `MD11F` contra `MD11` (v1.0.9)

**El caso, con el XML real del 30/11/2026.** La 1.0.4 arregló el B77F aceptando cualquiera de los
cuatro identificadores del plan, pero con **igualdad exacta** (`Trim` + `OrdinalIgnoreCase`). El B77F
se salvó porque SimBrief publica `base_type = B77F` además del `icao_code = B77L`. Un MD-11F carguero
recién generado publica, literal:

```
icaocode    = MD11      base_type   = MD1F
icao_code   = MD11      list_type   = MD1F      internal_id = MD1F
name = MD-11F   reg = N116SB   max_passengers = 25   supports_tlr = 2
```

**La hipótesis de la que partió la 1.0.9 era falsa**: no es que el MD-11 publique `MD11` en los
cuatro campos. `MD11` es el designador ICAO del tipo —en pasajeros **y** en carga—, y **`MD1F`**
(un solo `1`) es el código **propio de SimBrief** para el subtipo de carga; no es un código ICAO.
`MD11F` tampoco lo es: es la convención de la aerolínea o del addon. Con igualdad exacta, una
licitación `MD11F` no casa con `MD11` ni con `MD1F`, y el OFP correcto se rechaza.

**La generalización que explica los dos casos**: SimBrief publica el **designador ICAO del tipo** en
`icao_code`/`icaocode`, y un **código propio de subtipo** en `base_type`/`list_type`/`internal_id`.
Para el 777F el subtipo es `B77F`; para el MD-11F es `MD1F`. Que en un caso el subtipo coincida con
la familia que licita la aerolínea y en el otro no es una casualidad del catálogo de SimBrief, no una
regla: por eso `MatchesAny` compara contra los cinco y por eso el caso del MD-11F se resuelve por
`icao_code`, no por `base_type`.

**La regla** (`Helpers/AircraftTypeMatch.Canonical`, usada por `MatchesAny`): se compara `A == B`
**o** `canonical(A) == canonical(B)`, donde la forma canónica es el designador **sin nada que no sea
letra o dígito** —guiones, espacios, puntos— y **sin una `F` final** de carga. `MD11F`, `MD-11F` y
`MD11` canonizan los tres a `MD11`, así que casan; `MD1F` canoniza a `MD1`, que **no** se equipara
con `MD11` (igualarlas exigiría quitar dígitos, y eso sí sería un comodín peligroso). La `F`
**solo** se quita al final: `A3F20` conserva la suya y no colisiona con `A320`.

**La guarda que no se puede romper** es la del 777: `B77F` canoniza a `B77`, y `B77` **no** es
`B77L` ni `B77W`, así que un **B77W** contra un OFP de **B77L/B77F** **sigue avisando** —el aviso que
pidió el mantenedor en la 1.0.4—. Tampoco es un comodín de familia: `B772` contra `B77W`/`B77L`,
`A20N` contra `A21N` y `B738` contra `B739` siguen en `false`. Los tests
`B77W_ContraB77L_B77F_SigueAvisando`, `B772_ContraB77W_B77L_SigueAvisando` y
`LaCanonicalizacionNoEsUnComodin` lo fijan. Sin dato (`null`, vacío, `????`) se sigue degradando a
`false`: como `????` no tiene letras ni dígitos, su forma canónica sería la cadena vacía y dos
desconocidos se darían por iguales, así que `MatchesAny` filtra con `IsKnown`.

**El diagnóstico.** `FlightPlannerForm`, en el rechazo, escribe en el log de ACARS y en el cuadro de
la ventana el tipo de la licitación y los cuatro códigos del OFP (más `aircraft`):

```
⛔ OFP MISMATCH — licitación: MD11F | OFP: icao_code=MD11, base_type=MD1F, list_type=MD1F, internal_id=MD1F, aircraft=MD11
```

El diálogo no cambia —tocarlo obligaría a claves nuevas en los dos `.json`—; lo que hacía falta es
que el registro diga **los dos lados**, porque el reporte del 30/11/2026 no traía ninguno. El
`UIService` ya se pasaba al formulario y hasta la 1.0.8 no se guardaba.

**No reproducido por nosotros en vivo**: la cuenta de desarrollo (`pilotopobre`) tiene como último
plan un BE58, así que el `.exe` no se probó contra ese OFP. El XML del MD-11F lo generó el mantenedor
el 30/11/2026 y es el que fija el test con sus cinco valores literales; lo demás es la regla y la
suite.

## X-Plane no publica el tipo: se lee del `.acf` del avión (v0.9.49)

**El síntoma que lo destapó.** Con el ToLiss A320neo cargado, el log del ACARS decía:

```
✈️ Aeronave: ToLissA320_V1p2p1
📋 ICAO: A320
```

y el piloto —que volaba un A320neo, OFP de `A20N`— veía un aviso de discrepancia contra su propio
avión. La tentación es buscar la versión en la que «se rompió»; **no la hay**: la comparación por
igualdad exacta existe desde v0.7.1 y el designador se deducía del título desde v0.2.x. Lo que cambió
en v0.9.36 fue el **log**, que empezó a publicar el `ICAO` en un renglón propio en vez de dentro de
«✈️ A320 [ToLiss]», y por eso el dato —que siempre estuvo mal— se hizo visible.

**Lo medido, en vivo, el 20/10/2026** (X-Plane 12.4.3, XPUIPC 2.0.3.8, ToLiss A320 NEO v1.2.1, sonda
propia contra los offsets con el avión cargado):

| Offset | Qué es | Lo que devuelve X-Plane |
|---|---|---|
| `0x3D00` | «título» | `ToLissA320_V1p2p1 ` — el nombre de la **carpeta**, con su espacio final |
| `0x0618` | modelo ATC | **vacío** |
| `0x0600` / `0x0630` | tipo / aerolínea ATC | **vacío** |
| `0x09D2` / `0x0B26` | fabricante / modelo | **vacío** |
| `0x3138` | matrícula | **vacío** |

Y no es que XPUIPC lo publique en otro sitio: su binario **no referencia el dataref `acf_ICAO`** en
ninguna parte (sí `acf_descrip` y `acf_livery_path`, de donde sale ese `0x3D00`). El `.cfg` de XPUIPC
tampoco sirve de puente: sus expresiones son numéricas y no pueden volcar una cadena. O sea que
**ningún offset puede traer el tipo**.

Quedaba `ExtractIcaoFromTitle("ToLissA320_V1p2p1")` → `A320`, por contener la subcadena, y el avión es
un **A20N**. El dato de verdad está en el fichero del avión:

```
P acf/_ICAO A20N          (a320.acf, línea 63.505 de 2,3 MB)
```

y los **cuatro** `.acf` del paquete coinciden (`a320`, `a320_StdDef`, `a320_XP11`,
`a320_XP11_StdDef`) — el que carga X-Plane depende de la versión, así que se leen todos y solo se
acepta el designador si coinciden.

**La cadena que lo lee** (`Helpers/XPlaneAcfIdentity.cs` puro + `FsuipcService` para el disco):

1. La **carpeta** sale del `0x3D00` (recortado y sin separadores finales).
2. La **raíz** sale del proceso del simulador (`X-Plane.exe` → su carpeta), que es lo único que la da:
   X-Plane no la registra en ningún sitio consultable.
3. Se prueban dos rutas construidas con ese nombre —`<raíz>\Aircraft\<carpeta>` y, si el nombre llegó
   con la ruta relativa, su último tramo— y **nada más**: no se recorre la carpeta de aviones ni, por
   supuesto, la de community. Es la diferencia con la pintura, que sí se descartó en v0.9.16.
4. De cada `.acf` se lee **la línea de la clave** y se comparan; si discrepan o a alguno le falta, la
   respuesta es «no lo sé».

**El origen del designador es un dato, no un detalle** (`Helpers/AircraftTypeSource.cs`):

| Origen | Qué es | Cómo se compara |
|---|---|---|
| `AtcModel` | lo publicó el simulador en `0x0618` (MSFS/P3D) | como siempre: la variante del modelo/título afina la familia |
| `AcfFile` | `_ICAO` del `.acf` cargado (X-Plane) | **manda tal cual**; el título no lo afina |
| `TitleGuess` | no lo publica y lo deducimos del título | **solo por familia**, nunca exacto |

Sin esa distinción, el `.acf` daba `A20N` y el título `A320`, y `ResolveVariant` —que mira modelo →
título → modelo ATC— se quedaba con el título: el avión correcto seguía avisando. Con `AcfFile` el
título no participa (`DesignatorFor`), y con `TitleGuess` se apaga la comparación exacta: un `A320`
deducido de una carpeta no distingue un CEO de un NEO, así que no puede acusar a ninguno de los dos.

**La familia de Airbus, que era la otra trampa.** `IsSameFamily` comparaba los tres primeros
caracteres, y el CEO y el NEO **no comparten prefijo**: `A320` → `A32`, `A20N` → `A20` (y `A319` →
`A31`, `A321` → `A32`, `A19N` → `A19`, `A21N` → `A21`). O sea que la degradación honesta no
funcionaba justo en el caso que la motivó. `FamilyKey` agrupa `A19`/`A20`/`A21`/`A31`/`A32` en la
familia A320; **no relaja el aviso de verdad**, porque cuando las dos partes traen designador de
variante se comparan exactos (`A20N` contra un plan de `A320` sigue avisando).

**Dónde se ve.** El log de inicio (`📋 ICAO: A20N  (del .acf del avión)` y, sin `.acf`,
`Log_IcaoDeduced`), la línea `✈️ A20N  [ToLiss]`, la validación del START y la cabecera del gráfico
del flare — para lo último el origen se **persiste** en `flights.aircraft_type_source`, porque el
título solo existe mientras el avión está cargado y sin él la ventana volvía a resolver la variante
con la carpeta (`A320`).

**Verificado** contra el simulador real: los cuatro `.acf` del ToLiss, el nombre de carpeta que
publica XPUIPC y la raíz del proceso dan `A20N` con el código ya compilado; y con ese `A20N` la
comparación acepta el OFP de `A20N`, rechaza el de `A320` (CEO) y rechaza otro avión. **Sin
verificar**: una sesión completa de la app nueva contra X-Plane (la que corría era la 0.9.48) y el
detector en MSFS, que no se ha tocado.

## Popup de confirmación: mensaje y botones no comparten caja (v0.9.16)

`EcamDialog` es el diálogo de confirmación de toda la aplicación (`OnShowConfirmation`, avisos de
combustible, OFP, vuelos activos, reanudar vuelo…). Construía el mensaje con `Location` absoluta y
`AutoSize` dentro del mismo panel que los botones —que van en un `FlowLayoutPanel` con
`Dock.Bottom`—, y el `Label` se añadía **antes** que el panel de botones: con el orden de z-order de
WinForms eso lo deja pintado **encima**. Como el `AutoSize` crece hacia abajo, en cuanto el texto
pasaba de unas ocho líneas el mensaje tapaba los botones. El aviso de discrepancia de aeronave son
~10 líneas, y el mantenedor lo reportó así: «el espacio para el mensaje queda encima de los botones.
No es posible ver el botón de CANCEL».

Arreglo estructural, no de medidas: el mensaje vive en un `Panel` con `AutoScroll` y `Dock.Fill`, y
los botones en `Dock.Bottom`; así el docking reparte el alto y **no pueden solaparse** crezca lo que
crezca el texto. Encima de eso, `FitToMessage()` ajusta el alto de la ventana a lo que ocupan el
título, el mensaje ya envuelto al ancho disponible y la fila de botones (con tope en el área de
trabajo de la pantalla); el ancho del texto se calcula por aritmética y no leyendo el `ClientSize`
de los paneles, porque al construir el layout todavía no ha corrido. `EcamDialogTests` mide las dos
invariantes sin enseñar la ventana.

## La revisión de la ruta antes de despegar (v0.9.73)

**El problema, medido por phpVMS el 16/11/2026.** La ruta la genera SimBrief y el piloto la acepta
sin mirarla. El vuelo **863 (SKBO–KATL)** entró en **SKR11 / BARRANQUILLA** —restringida,
**GND–FL999**, permanente— porque el plan pasaba por dentro. El ACARS lo detectó **en vuelo**, a las
**17:30:55**, con el «AHEAD» dos minutos antes; al presentar el PIREP ya no había nada que corregir.
El momento bueno es el **prefile**, no el envío: ahí el piloto todavía está en tierra.

### El contrato

El cliente manda **`simbrief_id`** en `POST /api/pireps/prefile` — el **`params.request_id`** del
OFP de SimBrief (`193836077` en el plan real de ese día; `params.static_id` venía **vacío**, y
además identifica una ruta guardada que se repite entre planes distintos, así que no sirve para
«el OFP de este vuelo»). Es el único dato que faltaba: phpVMS ya recibía `route`, y con el id
descarga el OFP y lee su `navlog` para comprobar la ruta **por segmentos**. Sin el campo no hay
aviso, y el prefile funciona igual.

En el recurso del PIREP vuelve **`route_warning`**, que es **`null`** cuando no hay nada que avisar
(ruta limpia, sin OFP, o área de tipo **`Danger`**, que es advertencia):

```json
"route_warning": { "area": "SKR11 / BARRANQUILLA", "limits": "GND–FL999",
                   "leg": "GIKPU–PADUD", "action": "revisar_ruta" }
```

Si el piloto acepta, el PIREP lleva **`fields.route_ack = 1`** —«fue advertido»—, que **no** es lo
mismo que una marca de revisión: dice lo que el piloto sabía antes de despegar. `PirepFields`
compone las dos cosas en el mismo `fields` y omite cada una cuando no toca.

**Y el cliente manda además el `navlog`** (`route_navlog` + `route_navlog_version`,
`Helpers/RouteNavlogPayload`), porque el camino del `simbrief_id` **no funciona** (ver «Lo que se
midió»): `IDENT,lat,lon,alt_ft;…` con 6 decimales y punto decimal siempre, tope de **200** puntos y
**1.402 bytes** en un SKBO→KATL de 44 tramos. Con eso el servidor intersecta segmentos **sin bajar el
OFP ni tocar credenciales de SimBrief**, y la **altitud** —que el `navlog` trae— es lo que evita los
falsos positivos por sobrevuelo. Degrada sin datos: sin plan (vuelo retomado), con un punto sin
coordenadas o por encima del tope no se manda nada y el prefile viaja igual; **nunca media ruta**, que
sería describir un plan que no existe. El prefile con el campo dentro se probó el 16/11/2026:
**HTTP 200** y el servidor lo ignora (los campos desconocidos no rompen el prefile), así que puede
viajar antes de que phpVMS lo lea.

### Qué hace el cliente

1. **Parseo defensivo** (`Helpers/RouteWarningParser`): objeto, lista, `{}`, campos en blanco o un
   texto ⇒ lo que se pueda leer o `null`. **Nunca lanza**: el aviso no puede romper un prefile, igual
   que en el servidor no puede impedirlo. `ApiService.PrefileFlight` devuelve `PrefileResult`
   (id + hora del servidor + aviso).
2. **El aviso, antes de conectar, y solo como aviso.** `MainViewModel.StartFlight` hace el prefile y,
   si hay aviso, abre el `EcamDialog` de la compuerta con **rótulos propios**: «RUTA REVISADA»
   (continúa y acusa) y «CORREGIR PLAN» (no inicia el vuelo y cancela el prefile de ese intento).
   `RouteReviewAnswer` tiene **cuatro** valores: aceptar, corregir, `Dismissed` (lo cerró con la ✕ ⇒
   sigue **sin acuse**) y `Unavailable` (no se pudo preguntar ⇒ sigue **sin acuse**). Solo el botón
   «CORREGIR PLAN» detiene el vuelo, y lo decide el piloto: **el aviso nunca bloquea**. El texto lo
   dice en la propia ventana.
3. **La comprobación del cliente, por segmentos** (`Helpers/RouteAirspaceCheck`, puro): los tramos
   del `navlog` contra los polígonos que `AirspaceMonitorService` ya cargó para la ruta. Es la
   respuesta al recordatorio de phpVMS —«vuestra comprobación de ruta usa 15 muestras»—: muestrear
   la ruta deja pasar zonas enteras. Los números reales del caso: **SKR11 mide 72 × 53 nm** y la
   pierna publicada `DIBA1A` (`DIBAM → EGOKU`, **153,7 nm**, 12.000 → 6.000 ft) la cruza **con los
   dos extremos fuera de la zona**; el muestreo de los fixes no ve nada y el segmento sí.

Detalles de la geometría, que son los que se prueban:

- Plano local por tramo, anclado en el punto de salida (`GeoMath.ToMeters`): el error de la
  proyección flat-earth crece con la distancia al ancla y aquí el ancla es un extremo del segmento.
- Intersección **propia** (orientación por productos cruzados): rozar un vértice no es entrar.
- Un tramo **que empieza dentro** de la zona también cuenta (salir de una restringida es igual de
  malo que entrar).
- **La altitud manda**: si la banda del tramo (`min`/`max` de sus dos fixes) no se solapa con los
  límites de la zona, no hay aviso — sobrevolar no es invadir. Con datos reales: `SKR17/CARTAGENA`
  topa a **2.000 ft MSL** y `SVR2508` a **3.000**, y el mismo tramo que entra en SKR11 pasa por
  encima de las dos. **Sin altitud** (`AltFt == 0`, que es «no sé» en el `navlog`) **no se
  descarta** el aviso: en la duda se avisa.
- **`Danger` no participa** (`AirspaceViolationPolicy`), una zona se avisa **una vez** aunque la ruta
  la cruce dos veces, y la ruta real del OFP del piloto (SEQM→KMIA, 27 fix contra **30** zonas
  restringidas/prohibidas) **no avisa** — el control que impide que esto avise de todo.

**Qué se enseña cuando hay dos avisos.** Manda el del servidor: si `route_warning` trae algo, ese es
el que se pinta. El de la comprobación local solo se usa cuando el servidor no avisó —sin
`simbrief_id`, o porque no pudo bajar el OFP—, y el diálogo dice **de dónde sale cada uno**
(«el servidor, con el OFP de SimBrief» / «la comprobación local del cliente»). Atribuirle al
servidor un aviso nuestro confundiría la auditoría de los PIREP.

### `Danger` deja de mandar el PIREP a revisión

phpVMS lo dijo en el mismo mensaje: **solo cuentan `Prohibited` y `Restricted`**, y de los **10
PIREP** que el cliente había marcado, **2 eran `Danger`**. La regla vive en
`Helpers/AirspaceViolationPolicy` (con test) y se comprueba **dos veces**: en `MainViewModel`, que es
quien anota la invasión al recibir la alerta, y en `FlightManager.RegisterAirspaceViolation`, para que
cualquier camino nuevo herede la decisión. El aviso en el log y en el OSD de una `Danger` **se sigue
pintando**: lo que no se hace es mandar el vuelo a revisión.

### Lo que se midió: el aviso no sale porque el servidor no resuelve el id

El recurso real **ya publica** `route_warning`, y el **prefile con `simbrief_id` está probado** el
16/11/2026 con dos PIREP de prueba cancelados: HTTP 200, `route_warning: null` en ruta limpia, el
campo no rompe nada. El prefile tarda lo mismo con id que sin id (**414 ms contra 476 ms**) y su
`simbrief` vuelve `null`: no hay descarga del OFP ni comprobación de espacios.

**La prueba decisiva llegó con una ruta que sí cruza.** El piloto despachó en SimBrief el
**SKBO/14L → KATL/09R** del caso (`request_id` **193868184**, 44 tramos, A21N) y el tramo
**KAGEM → EVPIP** a **FL340** entra en **SKR11 / BARRANQUILLA** —comprobado con la geometría del
cliente y con una implementación independiente, la misma de los tests—. Prefile con ese id:
**HTTP 200, 609 ms, `route_warning: null`**.

Y la sonda que lo cerró: mandar `simbrief_id` como **objeto** devuelve un 503 con el stack trace del
servidor —

```
SimBriefService::attachSimbriefToPirep(): Argument #2 ($simBrief) must be of type
App\Models\SimBrief, Illuminate\Database\Eloquent\Collection given,
called in /var/www/phpvms/app/Services/PirepService.php on line 196
```

— que es el **`SimBrief::find($attrs['simbrief_id'])` de serie**: su prefile resuelve `simbrief_id`
contra la **tabla `simbriefs` de phpVMS**, no contra SimBrief. Con un `request_id` de SimBrief
`find()` devuelve `null`, el `attach` no ocurre (`simbrief: null` en el recurso, siempre) y el
`AirspaceService` —colgado de ahí— **no se ejecuta**. Para un cliente que despacha en SimBrief y no
por la web de phpVMS, **`route_warning` es `null` siempre**, por restringida que sea la ruta. Para que
funcione, phpVMS tiene que descargar el OFP con el `request_id` (necesita su usuario/`userid` de
SimBrief: `?request_id=` solo responde `Error: Unknown UserID`) y **crear o resolver la fila** antes
de llamar a `attachSimbriefToPirep`, o comprobar la ruta sin pasar por ella. **Del lado del cliente no
hay nada que cambiar**: el campo es el que pidieron y se manda tal cual.

Queda por verificar solo el `fields.route_ack` de vuelta, que depende de que el aviso llegue.

Los datos vivos de los tests están en
`vmsOpenACars.Tests/Fixtures/route-airspace-2026-11-16.json` (capturado el 16/11/2026): polígono real
de SKR11, piernas reales que la cruzan, límites reales de SKR17 y SVR2508 y la ruta real del OFP.

Los datos vivos de los tests están en
`vmsOpenACars.Tests/Fixtures/route-airspace-2026-11-16.json` (capturado el 16/11/2026): polígono real
de SKR11, piernas reales que la cruzan, límites reales de SKR17 y SVR2508 y la ruta real del OFP.

## El corredor del procedimiento planificado (v1.1.3)

**Caso que lo motiva — PIREP `NnBoVyqDoQrenRwO`** (VHR5555, SKCG→SKCC del 26/12/2026, `vmsOpenACars/1.1.2`):
la STAR `DIMI2F` (RWY 16) de SKCC la sirve NavData con DIMIL **13.000 `+`**, CC805 10.000 `+`, CC804
8.000 `+`, CC803 6.000 `+`, CC422 5.000 `+`, CC808 4.500 `+`, CC801 3.600 `+` y CC415 3.200 `+`
(`+` = en o por encima de, columna *ALTITUD +/AT/-* del AIP). El piloto la voló y el PIREP quedó
`RESTRICTED SKR50`.

**Lo que dicen los datos reales.** SKR50, street-restricted de Aerocivil (ENR 6.2, carta
reglamentaria SKR50 SKCC/CUC), es **GND / 18.000 ft**, con el polígono de once puntos que sirve
NavData `aip-skr50` (idéntico al AIP y a la lista DoD AP1A, «To 18000', CONT., COLOMBIAN AIR FORCE»).
La STAR se solapa con él:

| Punto | Posición | Dentro de SKR50 | Distancia al borde |
|---|---|---|---|
| DIMIL | 8.412778,-73.138611 | sí | **7,67 NM** (12,2 km) |
| CC805 | 8.353183,-72.905892 | no | 1,68 NM fuera |
| CC804 | 8.313369,-72.750767 | no | 5,93 NM fuera |
| CC803 | 8.273017,-72.593794 | sí | 0,12 NM |
| CC422/808/801/415 | — | no | 1,97 / 4,71 / 7,47 / 7,60 NM fuera |

La pierna DIMIL→CC805 sale del polígono al **82 %** del tramo (8.3639,-72.9476). Es decir: volar la
STAR con sus mínimos obliga a bajar de 18.000 ft dentro de la zona (a DIMIL le quedan 13.000 ft de
mínimo y CC805 pide 10.000 `+` solo 2,4 NM después del borde). La autorización es de ATC —APP Cúcuta
119.9, coordinada con la consola militar URANO 126.3 MHz— y el ACARS no la ve.

**Lo que hizo el avión (posiciones del ACARS):** entró en el polígono a las 16:08:01 a 22.323 ft; cruzó
18.000 ft dentro a las ~16:10:05 (8.5135,-73.2702, sobre la pierna de entrada **ELB→DIMIL**); salió a
las ~16:13:39 (8.3636,-72.9465) a ~11.244 ft → **3 min 35 s** dentro por debajo del techo. Paso por los
fixes comparado con el mínimo `+`: DIMIL 14.993 (+1.993), CC805 10.611 (+611), CC804 8.905 (+905),
CC803 6.024 (+24), CC422 4.991 (−9, ruido de muestreo), CC808 4.503 (+3), CC801 3.728 (+128), CC415
3.280 (+80). El piloto no bajó de los mínimos. El prefile ya había avisado (`route_warning`: SKR50 /
CUCUTA, GND–18000ft AGL, pierna CC804–CC803) y el piloto lo acusó (`route_ack = 1`). La marca en vuelo
se produce en `AirspaceMonitorService.CheckPosition` → `OnAirspaceAlert` → `LogBoundedAirspace` →
`FlightManager.RegisterAirspaceViolation`.

**La regla (`Helpers/ProcedureCorridor`).**

- `Trail(waypoints, procedureFixes)`: traza del procedimiento en el navlog = el **ancla de entrada**
  (el waypoint anterior al primer fix; en la STAR, la pierna que entra —ELB→DIMIL—; en el SID el
  aeródromo de salida) seguida de los fixes consecutivos del procedimiento. Se corta al primer
  waypoint que no es del procedimiento: la aerovía o la aproximación no entran.
- `IsInsideTrail(trail, lat, lon, corridorNm = 5.0)`: distancia mínima (tramos) ≤ 5 NM —el mismo
  ancho que `RouteCorridor.ArrivalCorridorNm`—.
- `ResolveProcedure(planIdents, procedures, runwayHint)`: pista (o `ALL`) y más fixes coincidentes;
  es el que ya usaba `ProcedureRestrictionTracker` (ahora compartido).
- `IsInsidePlannedProcedure(plan, lat, lon)`: resuelve SID y STAR desde la caché de NavData
  (`GetSids`/`GetStars`, ya cargados por el tracker) y prueba ambas trazas. **Sin plan, sin navlog o
  sin procedimiento devuelve `false`**: degradar sin datos; no se suprime una invasión por suposición.
- Integración: `MainViewModel.LogBoundedAirspace` evalúa la posición de `_fsuipc` en el momento del
  aviso; dentro del corredor **sigue el registro y el OSD** (con el sufijo `— inside planned procedure`
  en el log) y **no llama a `RegisterAirspaceViolation`**. Fuera del corredor, el comportamiento es el
  de siempre. Sigue sin ser una invasión `Danger` (`AirspaceViolationPolicy`).

**El prefile (phpVMS, respuesta 33 §3).** El servidor no cambia el `route_warning` (es un hecho
geométrico y lo consumen otros clientes); aceptó que el **cliente** muestre el aviso como informativo
si el cruce cae dentro del corredor del procedimiento. `ProcedureCorridor.IsWarningInProcedure(plan,
warning, airspaces)` localiza el tramo del aviso (`Leg`, `CC804–CC803`) en el navlog, toma la zona
cuyo `Name` coincide con `warning.Area` (solo `Prohibited`/`Restricted`), y muestrea el tramo a
≤0,15 NM: si **algún punto del tramo que está dentro del polígono** cae a ≤5 NM de la traza del
SID/STAR, el aviso es informativo. En ese caso `MainViewModel.ReviewRouteBeforeConnectAsync` registra
`Log_RouteWarningInProcedure` y continúa **sin ventana de «RUTA REVISADA» ni `route_ack`**; fuera del
corredor, la ventana bloqueante de siempre; sin plan/zona/tramo/waypoints degrada a `false` (comportamiento
de siempre). El campo `route_warning` del servidor se guarda igual, así que el contrato y el informe
del servidor no cambian. En VHR5555 el aviso era `CC804–CC803` (CC803 a 0,12 NM dentro) y pasa a ser
informativo. En `NnBoVyqDoQrenRwO` phpVMS confirmó (33 §1) que `restricted_airspace` fuerza PENDING sin
tocar la nota y que el PIREP ya se aceptó el 26/12 (VHR035, 17:15:11 UTC).

**Tests (`ProcedureCorridorTests`, 9):** traza real de DIMI2F con ELB como ancla; traza del SID
`BIVI1B` del navlog SKRG→SKBQ; seis posiciones reales del vuelo dentro de SKR50 (a ≤0,1 NM de la
traza); VULNO (11,77 NM), CC423 (6,83) y SKCC (7,54) fuera del corredor; degradación sin datos; y la
resolución por pista/fixes. Suite: **1.480**.

## API phpVMS — endpoints verificados

Comprobado en vivo contra la instalación de producción, no deducido de la documentación.

| Endpoint | Estado | Notas |
|---|---|---|
| `GET api/pireps/{id}` | 200 | Ficha del PIREP, incluye `state`, `arr_airport_id`, `diversion-airport` |
| `GET api/pireps/{id}/acars` | **404** | `The route api/pireps/{id}/acars could not be found`. La documentación de phpVMS lo menciona, esta instalación no lo tiene |
| `GET api/pireps/{id}/acars/position` | **200** | La traza completa. Con el PIREP `MNjR664PBAr25RbD` (SKBO→MMGL, ya fileado, `state=2`): **967 entradas / 1,8 MB en ~2 s**, con lat/lon, rumbo, GS, MSL, VS, IAS, fase y `status` |
| `POST api/pireps/{id}/acars/position` | — | Es el que usa el cliente para enviar cada posición |
| `PUT api/pireps/{id}` | 200 | Aceptado mientras el PIREP está `state=0`; un PIREP `Accepted` (`state=2`) lo rechaza con 503 |
| `PUT/DELETE api/pireps/{id}/cancel` | — | Cancelación |
| `POST api/pireps/{id}/file` | — | Fileado; `diversion-airport` solo se procesa si la clave **está presente** |
| `api/airports/nearest` | **404** | No existe en esta instalación; el fallback que lo usaba se eliminó en v0.9.8 |
| `PUT api/user` | **405** | No soportado: phpVMS reubica al piloto por su cuenta al procesar `diversion-airport` |

**`status` de las entradas ACARS** (códigos que envía el cliente, mapeados en
`Helpers/FlightPhaseHelper.cs`): `INI` inicial, `BST` boarded, `SCH` apunte de log, `PBT`
pushback, `TXI` rodaje, `TOF` despegue, `ICL` ascenso inicial, `ENR` crucero, `APR` aproximación,
`FIN` final, `LDG` aterrizaje, `ARR` aparcado, `CHK` checkpoint de scoring (`SC:ov=…,ts=…`, cada
60 s, y es el que el "resume" usa para restaurar penalizaciones).

**El historial NO llega ordenado.** `/acars/position` entrega primero todos los `CHK` y después las
posiciones, y dentro de cada grupo tampoco respeta la hora. Lo que asuma "el más nuevo al final"
tiene que ordenar por `created_at`; se hace en `ApiService.GetPirepAcarsAsync`, en la frontera de la
API, desde v0.9.13 — antes de eso el resume restauraba el checkpoint de las 22:43 en vez del de las
02:52.
## Requisitos de Instalación

1. **Simulador**: ver tabla de compatibilidad

| Simulador | Plugin requerido |
|---|---|
| MSFS 2020 / 2024 | FSUIPC 7 |
| Prepar3D v5 / v6 | FSUIPC 6 |
| Prepar3D v4 | FSUIPC 5 o 6 |
| Prepar3D v1 / v2 / v3 | FSUIPC 4 |
| FSX / FSX: Steam Edition | FSUIPC 4 |
| X-Plane 11 / 12 | XUIPC (plugin para X-Plane) |

2. **pdfium.dll** (x64): incluido en el build (`PdfiumViewer.Native.x86_64.no_v8-no_xfa`)
3. **Plataforma destino**: x64 (`Prefer32Bit=false` en el proyecto)
4. **.NET Framework 4.8** en el sistema

---

## Notas de Build

- Configuración **Release**: `<AppConfig></AppConfig>` en el PropertyGroup de Release evita que MSBuild copie `App.config` sobre `vmsOpenAcars.exe.config`. El `App.Release.config` de producción en `bin\Release\` queda intacto.
- `pdfium.dll` se copia siempre al directorio de salida (`CopyToOutputDirectory=Always`)
- `Languages/*.json` se copian con `PreserveNewest`
- **No hay código de simulación.** `Services/MockSimulator.cs` y `LandingLogService.SeedMockData()`
  (con su botón SEED DEMO DATA en el LOGBOOK) se retiraron en v0.9.8: el binario distribuible no
  contiene datos de vuelo falsos ni rutas de prueba.

#### Credenciales: dev vs. distribución (v0.9.3)
Los dos archivos de configuración tienen roles **distintos y deliberados**:

| Archivo | Rol | ¿Lleva credenciales? |
|---|---|---|
| `App.config` | Configuración local del desarrollador. MSBuild la copia al `exe.config` de Debug. | **Sí** — es el entorno propio, para no reconfigurar la app en cada compilación |
| `App.Release.config` | Plantilla de la **configuración por defecto que el piloto descarga una sola vez** desde la web (`Docs/PRIMEROS_PASOS.md` §3.2), **aparte** del cliente. **No viaja en el zip.** | **No** — solo placeholders |

`App.Release.config` **no se aplica automáticamente** en ningún build (`<AppConfig></AppConfig>`
en Release impide que `App.config` lo pise).

**El paquete del cliente NUNCA lleva `vmsOpenACars.exe.config`** (decisión del mantenedor, y la razón
está en el propio `Updater`): copia **fichero a fichero** lo que trae el paquete y **no borra nada** que
no venga dentro (`Updater/Program.cs`, `File.Copy(..., overwrite: true)`), así que el config del piloto
—sus ajustes, su aerolínea, sus datos— **sobrevive a cada actualización precisamente porque no viaja**.
Meterlo en el zip lo pisaría en cada update, y además arrastraría lo que hubiera en el equipo que
construyó el paquete: **`bin\Release\vmsOpenACars.exe.config` tiene la `vms_api_key` real del
desarrollador**, así que **zipear `bin\Release` en bloque filtra la clave**. Se excluye a mano, y por eso
el `.config` no aparece en ningún paquete publicado (comprobado en los de 0.9.42 y 0.9.43: los dos con
**68 ficheros** y sin él).

Por eso `Helpers/AppConfig.cs` **no** debe tener credenciales
como valor por defecto: un default en código sobrevive aunque el despliegue limpie su `.config`.

### El actualizador: esperar de verdad y renombrar la DLL en uso (v0.9.69)

`Updater/Program.cs` es una consola **aparte** que copia el paquete sobre la instalación cuando el
cliente ya se ha cerrado. Su uso no ha cambiado: `Updater.exe <origen> <destino> <app.exe>`, con el
orden que fija `MainForm.DownloadAndUpdate`. Dos fallos encadenados producían el error real de un
piloto con la instalación en `F:\FS\vmsOpenAcars`:

```
Error durante la actualización: The process cannot access the file
'F:\FS\vmsOpenAcars\fsuipcClient.dll' because it is being used by another process.
```

1. **Se esperaba a la app sin mirar el resultado.** `p.WaitForExit(30000)` descartaba el valor de
   retorno y el `foreach` esperaba **30 s por proceso**: con dos instancias abiertas podía tardar un
   minuto y aun así copiar con la app viva. Ahora `WaitForAppToClose` sondea cada 500 ms con un
   presupuesto **total** de 30 s y, si al agotarse queda alguna instancia, **aborta sin copiar**,
   diciendo nombre y PID y que se cierre desde el Administrador de tareas.
2. **`File.Copy(..., overwrite: true)` no puede sustituir una DLL cargada.** `fsuipcClient.dll`
   está **mapeada como imagen** en el proceso: Windows no permite reemplazar la imagen de un módulo
   en uso (de ahí la *sharing violation*, que los dos reintentos de 500 ms no curan). **Una DLL
   mapeada no se puede sobrescribir, pero sí renombrar**: el cargador abre las imágenes con
   `FILE_SHARE_DELETE`. El bucle de copia intenta la copia normal y, si falla con `IOException` /
   `UnauthorizedAccessException`, mueve el destino a `<nombre>.old` (con contador si ya existía) y
   copia otra vez; si tampoco puede renombrar, el error nombra el archivo, el motivo y el proceso
   sospechoso.

Detalles que importan:

- **La app se reconoce por su carpeta, no solo por el nombre.** El `.exe` se busca por
  `GetProcessesByName`, pero además se pide la ruta de cada proceso con
  `QueryFullProcessImageName`: una copia renombrada del cliente (o cualquier proceso lanzado desde
  la carpeta de instalación) también mantiene mapeadas sus DLL. **No se usa `Process.MainModule`**
  porque este actualizador es de 32 bits (`AnyCPU` con `Prefer32Bit` por defecto) y `MainModule`
  falla al leer procesos de 64 bits —incluido el cliente—, que es la mayoría de la máquina.
- **Los `.old` se limpian al arrancar** y otra vez antes de copiar; un borrado que falla se ignora
  en silencio (la DLL puede seguir mapeada). Al terminar se listan los `.old` pendientes. Un `.old`
  no se puede borrar mientras el proceso siga vivo, por eso el renombrado usa un contador y la
  limpieza es oportunista.
- La verificación (DLL nativa mapeada de verdad, `Updater.exe` de Release, aborto con proceso vivo)
  está contada en `Docs/CHANGELOG.md` → `[0.9.69]`.

### Binding Redirects y SQLite (v0.6.3)

El `.csproj` tiene `<AutoGenerateBindingRedirects>true</AutoGenerateBindingRedirects>`, que hace que MSBuild genere redirects automáticamente analizando el árbol de dependencias. El problema: si el equipo del desarrollador no tiene `System.Data.SQLite` en su GAC, el auto-generador no produce ninguna entrada para SQLite y, al volcar el resultado sobre el `exe.config` de salida, elimina el redirect manual que sí estaba en `App.config`.

La solución (añadida en v0.6.3) es `<GenerateBindingRedirectsOutputType>true</GenerateBindingRedirectsOutputType>` en el mismo `<PropertyGroup>`. Con esta flag, los redirects auto-generados se escriben como un tipo de output separado y no sobreescriben el contenido manual del `App.config`, preservando el redirect de SQLite en todos los builds.

El redirect manual en `App.config` es:

```xml
<dependentAssembly>
  <assemblyIdentity name="System.Data.SQLite" publicKeyToken="db937bc2d44ff139" culture="neutral" />
  <bindingRedirect oldVersion="0.0.0.0-1.0.119.0" newVersion="1.0.119.0" />
</dependentAssembly>
```

Cubre cualquier versión anterior de SQLite que pueda estar registrada en el GAC del usuario (p. ej. 1.0.115.5 instalada por Visual Studio o SQL Server Tools) y la redirige a la 1.0.119.0 que se distribuye con vmsOpenAcars.

### Tests (v0.9.16)

`vmsOpenAcars.Tests/` — proyecto MSTest hermano de `vmsOpenAcars`, incluido en
`vmsOpenAcars.sln`. **261 tests** en once suites:

| Suite | Cubre |
|---|---|
| `ScoringServiceTests` | Los 17 criterios con sus umbrales en **ambos lados**, el bonus de single-engine, el suelo de 0 y los casos de "sin datos de aterrizaje" |
| `PirepStateTests` | La clasificación de estado de PIREP (`Pirep.IsActiveState`), que decide el fallback de `FilePirep()` cuando phpVMS archiva el PIREP pero devuelve un código no-2xx |
| `GeoMathTests` | Geometría flat-earth compartida (incluida `DistanceToSegmentNm` y su recorte en los extremos), el respaldo regional de TA/TL y la lectura de `NavAirportInfo` (v0.9.8, v0.9.9) |
| `AtcPanelTests` | Orden de presentación de las posiciones ATC (v0.9.8) |
| `ApproachThresholdTests` | "Está en final" (`SelectApproachThreshold`), el cono angular (`IsWithinFinalCone`), el gradiente de descenso (`IsPlausibleDiversionDescent`) y la regla de distancia (`IsPlausibleDiversionDistance`), con las coordenadas y altitudes exactas de dos vuelos reales: el falso SKTL, el SKCG legítimo y los tres falsos de la aproximación a KBOS (v0.9.9) |
| `RouteCorridorTests` | El corredor de la llegada planificada sobre el navlog real de SimBrief de un SKRG→SKBQ, incluido que la llegada son los últimos tramos **por distancia** y no los marcados `is_sid_star` (v0.9.9) |
| `RaasTests` | RAAS y guía de rodaje sobre **106 segmentos reales de SKBO** y el rodaje del `MNjR664PBAr25RbD`: ruta por grafo hasta la 14R, parseo de la ruta editable, próximo giro y su lado, los cinco puntos reales frente al hold-short, y las reglas de «fuera de ruta» (insistencia + acercarse a la pista) y «ruta completa» (solo dentro de la pista, una vez) de v0.9.15 |
| `RaasReplayTests` | **Reproducción completa del rodaje real** del `MNjR664PBAr25RbD` (SKBO, 14R): 569 segmentos, 35 hold-shorts, 4 pistas, el log `SCH` completo y las 42 posiciones muestreadas del pushback al takeoff roll, alimentadas al mismo `Evaluate` que usa la app a 1 Hz. Vuelca la **secuencia de avisos** a `%TEMP%\raas_replay_MNjR664.txt` y exige que sean los cinco correctos. Además fija la ruta que propone el grafo desde el puesto, el fin del pushback, el arranque del rodaje y el primer `TXI`, que es lo que decide si el popup vuelve a salir (v0.9.14, v0.9.15) |
| `AircraftTypeMatchTests` | La comparación entre la aeronave del simulador y la del OFP, en sus dos niveles: variante resuelta desde `AircraftModel`/`AircraftTitle` (`777-200LR` → `B77L`, `737 MAX 8` → `B38M`, `A320neo` → `A20N`) comparada **exacta** —un plan de B77W en un B77L sí avisa—, y **familia** cuando el simulador solo da el modelo ATC (`B777` contra `B77L`, sin falso positivo). Y que **sí** sigue avisando con otro avión (A320/B738, B77L/A333, B738/AT76, B772/B38M) y que sin dato no bloquea (v0.9.16) |
| `AircraftLiveryTests` | La pintura por título: el del mantenedor (`777-200LR`) **no** produce pintura —antes imprimía «Pintura: 777»—, los títulos con aerolínea sí (`PMDG 777-200LR British Airways` → `British`) y un código alfabético se conserva (`B738 AAL` → `AAL`), mientras dos modelos juntos no son pintura (v0.9.16) |
| `EcamDialogTests` | El reparto de espacio del popup de confirmación, medido sin enseñar la ventana: con el mensaje real de discrepancia de aeronave el panel del mensaje no invade el de botones, los botones caben y el texto entra sin desplazarse; un aviso de una línea no agranda la ventana. Es el único test del proyecto que toca WinForms (v0.9.16) |

`InternalsVisibleTo("vmsOpenAcars.Tests")` en `Properties/AssemblyInfo.cs` da acceso a los
tipos `internal` (los helpers) sin tener que hacerlos públicos solo para probarlos.

```bash
msbuild vmsOpenAcars.sln /p:Configuration=Debug
vstest.console.exe vmsOpenAcars.Tests\bin\Debug\vmsOpenAcars.Tests.dll
```

`ScoringService` vive en un `WinExe`, así que el proyecto de tests lo enlaza de dos formas:

| Mecanismo | Propósito |
|---|---|
| `ProjectReference` con `ReferenceOutputAssembly=false` | Solo fuerza el **orden** de compilación: la app debe estar construida antes que los tests |
| `<Reference>` a `..\vmsOpenAcars\bin\$(Configuration)\vmsOpenAcars.exe` con `Private=true` | Copia el assembly al output de tests para que el host de test lo resuelva **en runtime** |

En **Release** el proyecto de tests no se compila: la solución mapea su configuración
Release a `ActiveCfg = Debug` sin `Build.0`, de modo que nunca entra en el paquete
distribuible.

Convenciones:

- Cada frontera se comprueba en sus **dos lados** (`≤150` penaliza 0 y `151` penaliza 5):
  es donde un cambio de `<` por `<=` pasa desapercibido.
- Cada test parte de un vuelo perfecto (score 100, cero deducciones) y añade **una sola**
  violación, para que la deducción observada sea atribuible a ese criterio.
- `AllCriteria_AreIndividuallyAttributable` exige 17 líneas de desglose únicas: es el test
  de regresión del bug de contador compartido entre STD y QNH.

Al añadir un criterio a `ScoringService` hay que tocar cuatro sitios: el cálculo, su test,
`PirepBuilder._critKeyMap` y la clave `Score_Crit*` en `Languages/{en,es}.json`.

---

## El orden de la copia de las trazas (v0.9.34)

Movido aquí desde `CLAUDE.md` el 11/10/2026, cuando ese archivo llegó a **5 bytes** de su techo de
instrucciones; allí queda el resumen y el puntero a esta sección.

**Las dos trazas se copian antes del `await`, y no es cosmético.** El reset del vuelo corre
`ClearFlareBuffer()` y el guardado va **después**, así que leer el buffer del flare en vivo dejaba
`flare_track` con **0 filas en todos los vuelos** desde que existe la tabla —medido: **196 muestras
capturadas en el vuelo 42 y cero filas en la base**—. El buffer de aproximación se libraba porque
`Reset()` no lo vacía, y por eso el fallo parecía selectivo.

`flights.flare_capture_armed` guarda «la captura se armó», leído también antes del reset: **no** es
«hay filas en `flare_track`», y es lo que distingue una captura perdida de un vuelo anterior a la
traza.

## El grafo de rodaje: identidad por `node_id`, empalmes y las mediciones del 29/09/2026

> Movido aquí desde `CLAUDE.md` el 29/09/2026. El bloque creció con las mediciones del día hasta
> pasar los **65.536 bytes** del fichero de instrucciones, y el harness **truncó en silencio**: se
> perdió el final de *Próximas áreas*. En `CLAUDE.md` queda el resumen con puntero. Ojo: contiene
> las cifras **antiguas** con sus correcciones fechadas; las válidas son las últimas de cada serie.

  **La identidad por id está implementada pero DESACTIVADA** (`Suggest(..., useNodeIds = false)`) porque
  medirla dio esto, sobre los 237 segmentos reales y el caso `G74 → A3` de la 14L:
  **proximidad → `F E X A B5 A A3`; con ids → `E F E X A B5 A A3`** — añade una calle, y el prefijo `E`
  **no está explicado**. `TaxiRouteCaseTests` fija esas dos cifras, y **la medición sobre el corpus real
  ya está hecha** (`TaxiCorpusMeasurementTests`, 37 PIREPs de 8 pilotos y 14 aeropuertos en
  `Fixtures/taxi-corpus-*.csv` y `Fixtures/taxi-networks-*.csv`): 36 medibles, ruta con proximidad **30**
  y con ids **29**, **14 iguales y 15 distintas**, **1 solo con proximidad y 0 solo con ids**, y la de
  ids **349 m más larga de media (+15%)**. La fusión por proximidad puentea huecos reales del escenario
  (por eso se pierde una ruta y se alargan quince) y a la vez inventa uniones (con ids desaparecen idas y
  vueltas como `A4 E A4` o `B E B`): **el interruptor sigue apagado** y se enciende con los empalmes
  curados delante. La tabla sale a `%TEMP%\\taxi_corpus_measurement.txt`; el fixture del caso SKBO
  (`Fixtures/SKBO-taxi-2026-09-29.csv`) pasó a 7 columnas con los ids emparejados uno a uno contra la
  API en vivo (237/237, ninguna fila inventada).
  **CORREGIDO el mismo día**: esos números salían de un corpus mal cortado (33 de 37 vuelos no
  tienen fila `TOF`, así que el destino acababa en el aeropuerto de llegada). Los válidos son **13
  idénticas, 16 distintas, 1 solo con proximidad, 0 solo con ids, +303 m (+14%)**, y KMIA es el caso
  más claro contra el interruptor: con `node_id` no hay ruta del puesto a la entrada de la 08R.
  **Y comprobado en los 37**: la línea `Status: TOF` está en el log de todos (el cliente la escribe
  en cada transición de fase); lo que no hay es **fila de posición** con ese estado. Las dos
  fronteras eligen la misma muestra, así que las cifras corregidas son firmes. **Regla: la
  frontera de fase se lee en los logs, no en las posiciones.**
  **Medición repetida con los empalmes ya desplegados por NavData** (mismo día): el fixture pasó de
  **1 empalme a 25** —SKBO 14, MMGL 2, SKSM 2, y 1 en CYUL/SEGU/SKBQ/SKCG/SKCL/SKLT/SKPE; KBOS y KMIA 0
  porque el criterio los rechaza bien (KBOS es 1 solo componente; en KMIA el par más cercano está a 2,8 m
  con giro de 179,6° **sobre la pista**)— y el resultado es **14 idénticas / 16 distintas / 1 solo prox /
  0 solo ids, +307 m, cobertura 31 prox / 30 ids**: **MMGL pasa de «sin ruta» a idénticas** (era el de 5 componentes, y el
  `component_bridge` ha hecho lo que prometía). El interruptor sigue apagado, y el bloqueo **no son los
  empalmes: es el destino** — donde falla, el punto de destino cae en el componente de los muñones del
  eje de pista. `stats.components` permite detectarlo y el arreglo es nuestro: enrutar al nodo de
  plataforma más cercano, en el mismo componente que el avión.
  **Destino consciente del componente** (mismo día, ya implementado): si el destino no es alcanzable,
  el grafo enruta al **nodo alcanzable más cercano** —el borde de plataforma, tope 500 m— y lo dice
  (`GoalMoved`). Con eso **no queda ningún vuelo donde una política encuentre ruta y la otra no:
  31/31**, 14 idénticas y 17 distintas. El interruptor sigue apagado: las de ids son **+329 m** (+15%).
  Y el **umbral de confianza en dos niveles** (0,5) ya está en el grafo: primero sin los empalmes flojos y,
  solo si sin ellos no hay ruta, con todos (`UsedLowConfidence`) — descartarlos sin más partiría CYUL, cuyo
  único empalme tiene 0,14.


### La base de rutas de rodaje de NavData (v0.9.16)

- **La base de rutas de rodaje está en producción y vacía (v0.9.16).** Al leerla encontramos **dos
  incoherencias entre endpoints** —la consulta por par devolvía `total: 0` mientras la lista publicaba
  3 observaciones de `F E M A A3`—; NavData las arregló: eran **sus filas de prueba** y la **caché de
  24 h no se invalidaba con un borrado por `shell`**. Ahora cualquier escritura la invalida.
  **Ojo con la lectura fácil**: esas 3 filas **no** eran «el caso ya en la base»; la primera
  observación real será la del mantenedor. Sin datos: `200` + `customary: null`, nunca 503.
  **No enviar observaciones sintéticas** para cruzar el umbral. Y **`K1`/`V` es el único punto de
  espera de la 14R**, a 58 m del umbral: los puntos que daba la geometría no eran nodos del escenario,
  lo que explica que en el rodaje real la parada de 135 s fuese 65–170 m antes del `HSND`.
- **Umbrales acordados de la base**: `total ≥ 5` y `confidence ≥ 0.6` para publicar `customary`;
  ventana de 3 años con semivida de 18 meses; `customary: null` (nunca 503) por debajo; validación de
  las calles contra el dataset vigente en ingesta **y** en lectura; moderación experta
  (`source: "curated"`, que gana sobre la votación sin ocultar el apoyo). Límites: 200 observaciones
  por POST, 64 KB, 60 POST/min, 5.000/día por clave, `observed_at` hasta 90 días atrás, un POST por
  rodaje de salida. La fuente buena de la observación es el **texto que el piloto escribe o edita en
  el popup** (la autorización de ATC tal como la entiende, más limpio que la traza), con `source`
  distinguiendo `typed` de `traced` (**peso doble** para `typed` en la agregación de NavData).
- **Cómo leer los datos de phpVMS (aclarado por su equipo, 29/09/2026).** En `acars`, **la fase va en
  `status`** (códigos `INI`/`BST`/`PBT`/`TXI`/`TOF`/`ICL`/`ENR`/`APR`/`FIN`/`LDG`/`ARR`/`CHK`) y
  **`phase` está vacía en el 100% de las filas** — leer `phase` hace creer que un vuelo no tiene
  rodaje cuando sí lo tiene. En `pireps`, **`state` es la moderación** (`0 IN_PROGRESS`, `1 PENDING`,
  `2 ACCEPTED`, `3 CANCELLED`, `4 DELETED`, `5 DRAFT`, `6 REJECTED`, `7 PAUSED`) y el estado de vuelo
  es `status`/`status_text`. `TXI` **agrupa rodaje de salida y de llegada** (se distingue por la
  posición en el vuelo: antes del `TOF` o después del `LDG`). Auth: **`X-API-KEY`** (`Bearer` da 401).
  Corpus real disponible: **39 PIREPs con rodaje, 18 aeropuertos, 8 pilotos**, recuperables con
  `?source_name=vmsOpenACars` + `?id=<piloto>` + `limit` (sin tope) — la receta está en
  `Docs/RESPUESTA-PHPVMS-PRUEBAS-2026-09-29.md`. Y el desglose del score que enviamos en las `CHK`
  (`SC:ov=…`) **también queda en el servidor**: la puntuación de un vuelo es auditable desde el PIREP.

### El punto de espera: geometría vs los tipos de nodo del escenario (v0.9.16)

- **El punto de espera: del dato del escenario, filtrado por pista (v0.9.16).** Hasta el 29/09/2026
  NavData publicaba los puntos **por geometría** y sobre-generaba: **14 para la 14L de SKBO**, de los
  que solo **2** eran accesos (a 40 y 74 m del eje) y **12 eran nodos de las paralelas**, a **139–254 m
  del eje** — el avión rueda *sobre* ellas, así que el radio de 200 m y el filtro de «no de través» no
  los descartaban y el piloto oía «espera antes de pista **14L**» yendo a la 14R. **Ya está arreglado en
  su lado**: los puntos salen de los **tipos de nodo del escenario** (`HSND`/`IHSND`) y SKBO pasa a
  **26 puntos, 6 de la 14L y 1 de la 14R** (25 `hold_short` + 1 `ils_hold_short`), fijado en un test de
  inventario. `Helpers/HoldShortSelector.cs` (puro) sigue siendo la red de seguridad y decide: filtra
  por la **pista de destino declarada** —**preguntando a `runway_names`, la pareja física**, no a
  `runway_name`: un punto etiquetado `32L` sirve para la 14R porque su pareja es `14R/32L`— y nombra el
  punto con **la calle por la que llega el avión si está en `taxiways`** —en el cruce los cuatro nombres
  son ciertos: NavData sugiere `A1` y el piloto dice `A3`—, con la sugerida como respaldo y el muestreo
  geométrico como último recurso. Sin pista declarada **no se filtra**.
- **El banco de pruebas del rodaje real cambió de secuencia con el dato del escenario, y a mejor**: el
  aviso de punto de espera prematuro **se comía el aviso de giro** (a las 22:08:19 el avión estaba a
  <200 m de un nodo de la paralela y yendo hacia él), y el episodio del hold-short salía dos veces. Con
  los puntos nuevos: `TurnAhead · TurnNow · HoldShortApproaching · HoldShortStop · RouteComplete` —
  cinco avisos, sin ruido—. **El banco usa `HoldShortSelector`, no una copia de la regla**: si vuelve a
  divergir, el test lo dice.
- **La calle `V` de la 14R ya no se publica: era un muñón de entrada** (29/09/2026). Es **un segmento
  de 54 m** del eje de la pista al punto de espera, un nombre que las cartas no rotulan (misma clase:
  `B13`, `B8`, `H4`, `J1`). El punto de la 14R pasa a `taxiways: ["K1"]`; los recuentos no cambian.
  **Y el dataset del escenario está incompleto**: `K2` es perpendicular y desemboca en `K1` en la
  carta, pero **el escenario no las une** (76 m entre nodos, sin segmento de ningún tipo). Medido en
  SKBO: **515 nodos, 100 extremos sueltos, mediana 35,3 m al más cercano, 36 huecos de 45–200 m**…
  y **567 pares de nodos distintos a menos de 45 m**, que es lo que la fusión por proximidad
  **inventa** hoy. Es decir: **pasar a `node_id` cambia el grafo mucho más que quitar un umbral** —
  medir el caso `G74 → A3` y el rodaje real **antes y después**, no darlo por hecho. NavData ofrece
  publicar esos empalmes como **conocimiento curado**.

### Dos fuentes de coordenadas, y las cruzamos (v0.9.16)

- **Dos fuentes de coordenadas, y las cruzamos (v0.9.16).** `/runways/`, `/ils/`, `/approaches/`,
  `/sids/`, `/stars/` son de **Navigraph**; `/taxiways/`, `/holdshort/`, `/parkings/` son del
  **escenario de MSFS**; **los umbrales no coinciden** (mediana 33 m en SKBO, 59 m en LEMD con máximo
  **163 m**). `TaxiGraph` enrutaba al **umbral de `/runways/`** (Navigraph) sobre una red MSFS: en
  SKBO 14L ese umbral está a **75 m** del punto de espera y **los nodos MSFS más cercanos a él son de
  la calle `E`** — de ahí la `E` de más de `F E X A B5 A A3 E`, que no es una calle que ATC diga.
  **Al rehacer el grafo: enrutar al punto de espera de la pista de destino** (misma fuente que la red,
  lo que dice ATC y el `entry_taxiway` de la base), no al umbral.

### Empalmes curados y `node_id` de 52 bits (29/09/2026)

- **Empalmes curados: `GET /airport/{icao}/taxiway-joins/`** (29/09/2026), con `node_a`/`node_b`,
  `taxiway`, `gap_m`, `source: "curated"` e `invalid[]`. Publicado el `K2`→`K1` de SKBO (76,0 m). Es lo
  que puentea los huecos que el escenario no modela **sin volver a una heurística de proximidad**, y lo
  que hace que la base de conocimiento (secuencias de calles, no caminos de nodos) no dependa del grafo.
- **`node_id` en `/taxiways/` (52 bits, `long?`)**: mapeado, **todavía sin usar**. Es lo que permite
  borrar el umbral de 45 m del grafo, que afectaba a **318 de los 569 segmentos de SKBO** (56%).
  NavData lo corrigió de 64 a 52 bits para que quepa en `long` y sea entero seguro en JavaScript.

### El caso G74 → A3 de la 14L y el `FindHoldingPoint` que filtraba por el eje de la pista

- **El caso G74 → A3 de la 14L (SKBO) está montado como fixture**: `TaxiRouteCaseTests` +
  `Fixtures/SKBO-taxi-2026-09-29.csv` (237 segmentos reales, precisión completa). El grafo propone
  `F E X A B5 A A3` y el mantenedor dice que la ruta normal es **`F E M A A3`**, con dos reglas que no
  están en ningún dataset: **a `B5` no se entra para continuar** y **`X` no forma parte de la ruta**.
  Medido: **ninguna de las cuatro variantes** (con todo, sin `X`, sin `B5`, sin las dos) produce la
  ruta del piloto, así que no se arregla afinando el optimizador. Es el punto de partida de la base de
  rutas reales (en "Próximas áreas" de `CLAUDE.md`). La tabla de las cuatro variantes con sus
  distancias (1.869 / 1.930 / 2.051 / 2.051 m) está arriba, en «RAAS y guía de rodaje».
- **Bug corregido de paso**: `FindHoldingPoint` filtraba por el `heading` del hold-short, que es el
  **eje de la pista**. Con el avión rodando perpendicular —267–270° reales contra 136° del eje en
  SKBO— descartaba justo los hold-shorts que tenía delante; ahora exige ir **hacia** el punto.

## El analisis del aterrizaje y el flare

*(Movido aqui desde `CLAUDE.md` el 12/10/2026 para liberar presupuesto de instrucciones del agente; alli queda un resumen con puntero. La deuda de verificacion vive en `Docs/ESTADO-FLARE-2026-10-08.md`.)*

**Y desde v0.9.32 hay traza fina del flare**: `approach_track` es de **2 s** (≈550 ft a 148 kt), asi que una captura dedicada **a 10 Hz nominales** (~8 reales, v0.9.37) **se arma a 1.500 ft del umbral y se desarma 2 s tras el toque** (`Helpers/FlareCapturePolicy.cs`), con cap de 400 muestras, a la tabla nueva **`flare_track`**, y se ve en una **ventana propia** (`FlareAnalysisForm`, boton FLARE) con altitud, IAS, pitch, la pista, el umbral, las bandas de la TDZ y el punto de toque. El **eje X del closeup** va en pies enteros con marca THR (`Helpers/CloseupAxis.cs`) y **la Y se autoescala** al tramo visible (`Helpers/CloseupVerticalAxis.cs`: recorrido minimo 100 ft, cero del terreno dentro, pasos 25/50/100/250/500). **El closeup pinta la traza fina del flare cuando existe** (`flare_track`, 10 Hz, con escala extra de +-1.000 ft) y **si no la hay, la de 2 s es el fallback**, avisando de cual usa (`Helpers/CloseupTrackSource.cs`) — v0.9.33. **Y desde v0.9.35 se analizan tambien los FLAPS y la POTENCIA**: los flaps guardados son el **porcentaje del recorrido del mando** (`0x0BDC`), que **no es un detent** —la etiqueta se deduce por bandas de familia, solo si el valor cae claro en una, y va marcada aproximada (`~FLAPS 30`); familia desconocida o dudosa → porcentaje sin etiqueta—, y **desde 0.9.35 se persiste el detent real** (`flare_track.flaps_index`, de `0x0BFC`, que se leia y se tiraba), que da la etiqueta **sin** el `~`; la **potencia por N1** (`0x2000`/`0x2100`, en por ciento) da el **corte** como la primera caida sostenida >=5 puntos durante >=0,3 s, **relativa al pico** de la aproximacion y en segundos antes de la toma. **Un grafico no puede reventar al pintarse** (`Helpers/ChartAxisSafety.cs`: area sin datos = marco fijo + rotulo SIN DATOS; el automatico se respeta cuando hay datos), porque `DrawToBitmap` sobre un `Chart` pasa por `WM_PRINTCLIENT` y lanza `Axis Object - Auto interval does not have proper value`: las sondas de PNG usan **`Chart.SaveImage`**. **Y desde v0.9.36 la ventana del FLARE lleva una CABECERA DE DATOS para compartir el grafico** (aeronave, fabricante deducido del ICAO, LTOW, vuelo, toma, flaps, corte, viento y version) mas un boton **PNG** (`SaveFileDialog` + `Chart.SaveImage`); LTOW es una **lectura medida** (`PayloadServices.GrossWeightLbs`, lb, `RefreshData()` una vez por vuelo) y sin lectura va `NULL` sin derivarla del plan. La **identidad de aeronave es una sola** (`AircraftIdentity.Resolve/Compose/LogLine`, v0.9.36): hasta entonces el log publicaba la **familia** ATC y el grafico la **variante** (con un PMDG 777 el log decia `B777 [PMDG]` y el grafico `B77L`; en los pilotos que publican la variante coincidian, por eso estaba latente). **Y desde v0.9.37 las dos trazas comparten un solo cero** (`FlareDistanceFt` suma `OffsetThresholdFt`: **496 ft** de desfase en la 17 de SKBG) **y el tramo en tierra ya no colapsa a `dist_ft = 0`**; lo verificado y lo que falta, en `Docs/ESTADO-FLARE-2026-10-08.md`. **Y el análisis se sube a phpVMS** (`POST /pireps/{id}/landing`, tras filear, con el `pirep_id` copiado **antes** del `await`): lo arma `Helpers/LandingUploadPayload`, con `null` donde no hay medida, mas `offset_threshold_ft` (`0` mide; **no** es el desplazamiento a aplicar: la traza de 0.9.37 ya viene alineada), `vref_kt` y `trace_stop_reason` (v0.9.38). **Y `TimestampUtc` tiene que volver en UTC**: el lector devolvia hora local y el cuerpo la reetiquetaba (5 h), y no lo veia nadie porque todos los consumidores usan diferencias. **Y el toque se congela al copiar el registro** (`FreezeTouchdownForReport`): payload y puntuacion leen esa lectura y no la viva, asi que el logbook no puede discrepar del PIREP (vuelo 20: `+156` contra `-155`).

---

## El falso «TAKEOFF ROLL» durante el rodaje — v0.9.2

*(Movido aqui desde `CLAUDE.md` el 14/10/2026 para liberar presupuesto de instrucciones del agente; alli queda la regla —el debounce de 5 s— con un puntero. La causa raiz y las cifras estan tambien en `Docs/CHANGELOG.md` -> 0.9.2.)*

PIREP real (`E7DK47e88XdabzoL`, SKRG rwy01->SKBQ) revelo que un pico breve de velocidad en tierra
durante el rodaje (GS>30 kt por 1-2 s en la calle A, paralela a la pista 01/19) disparaba
`FlightPhase.TakeoffRoll` — la unica transicion de `FlightPhaseStateMachine.cs` sin debounce (todas
las demas usan el patron "temporizador pendiente, confirmar tras N s sostenidos"). La fase revertia a
`TaxiOut` segundos despues (GS volvia a caer bajo 30 kt), pero para entonces
`FlightManager.CheckProcedureAtPhaseEntry` ya habia disparado, de forma **irreversible**,
penalizaciones pensadas para un despegue real: luces strobe/landing apagadas
(`ApproachValidator.CheckPhaseEntryLights`, caso `TakeoffRoll`) y el QNH de salida
(`ApproachValidator.CheckQnhAsync`) — ninguna es razonable mientras el avion sigue rodando, aun sin
autorizacion a pista.

Evidencia adicional del mismo bug: `NavDataService.ProjectOnRunway` (usada por
`FindTakeoffRunway`/`FindTouchdownRunway`) seleccionaba la pista "mas cercana" solo por **rumbo**
(tolerancia 45 grados, sin validar posicion) y, si ninguna pista pasaba `WithinFootprint`, devolvia
igual el mejor candidato por rumbo en vez de `null` — por eso el log mostro
`PISTA 19 | ALINEACION: 6325 ft desde umbral | CL: 614 ft de desviacion`, un resultado
geometricamente imposible (614 ft de desviacion excede varias veces el ancho real de cualquier pista)
que delataba que el avion estaba en la calle paralela, no en la pista.

**Fix, tres partes:**

1. `FlightPhaseStateMachine.cs` — `TaxiOut -> TakeoffRoll` ahora exige `GS>30 kt` sostenido **5 s**
   (`_takeoffRollStart`/`TakeoffRollConfirmSec`), mismo patron que
   `_climbStableStart`/`_stepClimbStart`/`_descentStart`.
2. `NavDataService.ProjectOnRunway` — si ninguna pista pasa `WithinFootprint` tras la desambiguacion
   de pistas paralelas, retorna `null` (antes devolvia el mejor match por rumbo sin validar
   posicion) — mismo criterio que ya usaba `GetRunwayThreshold` para el caso analogo. Los callers
   (`TelemetryCoordinator.LookupRunwayData`/`LookupTakeoffRunwayData`) ya manejan `null`.
3. **Defensa en profundidad** — ni el QNH de salida ni las luces de `TakeoffRoll` tenian guard de
   "ya evaluado este vuelo" (a diferencia del STD de climb `_originQnhChecked` o el QNH de llegada
   `_destQnhChecked`/`_arrivalQnhFinalized`): un rebote repetido de fase, o un rechazo de despegue
   real seguido de un segundo intento, habria penalizado dos veces. Nuevos
   `ApproachValidator._departureQnhChecked`/`_takeoffLightsChecked` (reset en `Reset()`, un solo
   intento por vuelo).

No se agrego heuristica de posicion/pista al propio state machine — es "pure state machine" por
diseno, sin acceso a NavData; el debounce de 5 s resuelve el caso real sin ese acoplamiento.

---

## Los anuncios de cabina: grabación si existe, voz de Windows si no (v0.9.48)

### El problema real

La librería de anuncios de NavData son **siete clips** servidos por `/briefing/check/` +
`/briefing/download/`: `boarding`, `taxi_out`, `on_runway`, `cruise`, `top_of_descent`, `approach` y
`taxi_in`. **No habrá más.** Contra el calendario de una tripulación de verdad, ese repertorio tiene
dos agujeros distintos:

1. **Faltan momentos.** Puerta cerrada al empujar, «ya pueden usar sus dispositivos» al dejar los
   10 000 ft, **desarmar toboganes y chequeo cruzado** al dejar la pista y la llegada a puesto son PA
   de manual y no tienen grabación.
2. **Si el briefing no responde, no hay nada.** Un `503`, una clave caducada o volar sin red dejaban
   las siete fases **en silencio**, con el piloto esperando un anuncio que no llega y sin una línea
   de diagnóstico.

La decisión fue **no reemplazar** los clips: una locución grabada es mejor que una sintética. Lo que
se añadió es la pieza que faltaba debajo —`Services/CabinVoice`, SAPI por `System.Speech`, que ya
viaja con .NET Framework porque el RAAS lo usa— y un orden explícito: **grabación si existe, voz si
no**.

### Cómo se decide qué suena

`CabinAnnouncementService` ya no encola rutas de fichero, sino **fases**; la resolución ocurre en el
hilo de anuncios, y eso resuelve tres cosas de una vez:

- **Carrera con la descarga.** Si el prefetch aún está bajando clips, no se puede saber si habrá
  grabación. La cola espera hasta **5 s** al prefetch antes de decidir (`PrefetchWaitMs`). Sin eso,
  un enlace lento hacía sonar la voz y medio minuto después el clip del mismo anuncio.
- **Meteo fresca.** `top_of_descent` y `taxi_in` hablan de la temperatura en el destino. En un vuelo
  de diez horas la que se leyó al pulsar START ya no vale, así que antes de locutar se refresca el
  METAR del destino con una espera máxima de **3 s** (`WeatherWaitMs`); si no llega, **la frase se
  omite**. Leer una temperatura falsa es peor que no leer ninguna.
- **Un solo FIFO.** Chime → clip(s) → o texto locutado, en el mismo hilo de fondo: es lo que impide
  que un clip se monte encima de la voz. Por eso `CabinVoice.SpeakSync` **bloquea** a quien lo llama
  hasta que termina de hablar (con techo de 120 s), en vez de encolar en otro hilo.

### Por qué un sintetizador propio y no el del RAAS

`RaasVoice` y `CabinVoice` no comparten instancia, y no es duplicación:

| | RAAS | Cabina |
|---|---|---|
| Ritmo | `Rate = 1` (un RAAS habla rápido) | `Rate = 0` |
| Volumen | el de los avisos de cabina de vuelo | el slider de anuncios |
| Bloqueo | nunca bloquea a telemetría | **bloquea** al hilo de anuncios (FIFO) |

Compartir sintetizador habría obligado a mezclar las tres políticas en un solo objeto.

### El idioma lo decide la voz instalada, no la aerolínea

`Helpers/SapiVoicePolicy` (puro) recibe el idioma pedido —el que sale de `Pilot.AirlineCountry`— y
**la lista de voces instaladas**, y devuelve el idioma en el que se va a locutar de verdad. La regla:
si hay voz del idioma pedido, se usa; si no, se cambia **el texto** al otro idioma que sí tenga voz;
si no hay ninguna de los dos, se locuta el pedido con la voz por defecto y se avisa una vez en el log.

La razón es concreta: con solo voz inglesa, pedir `es` hacía que `SelectVoiceByHints(es-ES)` fallara
y la voz por defecto leyera **texto español con fonética inglesa**. En un RAAS es una palabra mal
dicha; en un anuncio de quince segundos no se sostiene.

**Medido en el equipo de desarrollo** (sin tarjeta de sonido, sintetizando a fichero): 8 voces
instaladas —`es-MX` *Sabina Desktop* y *Raul*, `en-US` *Zira*, *David* y *Mark*— y la bienvenida
completa a 8,1 s de audio (357 604 bytes de WAV). Además, `SelectVoiceByHints(CultureInfo("es-ES"))`
partiendo de *Zira* (`en-US`) **sí** cambia a *Sabina* (`es-MX`): SAPI casa por **idioma**, no por
cultura exacta, y por eso basta con pedir `es-ES` aunque en el equipo solo haya `es-MX`.

### Las frases: datos opcionales, nada de huecos

`Helpers/CabinAnnouncementScript` (puro, con test) tiene las **trece fases** en español e inglés.
Todos los datos son opcionales por diseño —el aeropuerto puede no estar en la caché de NavData, el
METAR puede no responder— y cada cláusula desaparece cuando falta su dato. El defecto clásico de
estas plantillas es «con destino .»; un test recorre las diez fases × dos idiomas × tres contextos
buscando doble espacio, espacio antes de punto, `null` y marcadores sin sustituir.

Se lee como se habla, no como se escribe:

- **Número de vuelo**: si es todo dígitos se deletrea dígito a dígito (`1234` → `1 2 3 4`), porque
  «mil doscientos treinta y cuatro» no es un vuelo. Con letras se deja tal cual: las voces leen bien
  una secuencia corta en mayúsculas (`55CH`).
- **Temperatura**: `1 grado` en singular y `menos 3 grados` en negativo; el guion no se lee.
- **Condición del METAR**: se busca por token (`rain`/`lluvia`, `overcast`/`nublado`…) y **lo que no
  se reconoce se omite**, para no oír «con volcanic ash».
- **Destino**: la ciudad (`NavAirportInfo.City`); si el aeropuerto no está cacheado, el código
  deletreado letra a letra.

El texto **no** vive en `Languages/*.json` a propósito: no es interfaz. Son dos locuciones completas
por fase, y la que suena la decide la voz instalada, no el idioma de la UI.

### El destino por su nombre, y la hora local

Los campos `name`/`city` de NavData llegan **abreviados y sin tildes**. Medido en la caché real
(`bin\Release\NavData_cache.sqlite`, 15/10/2026):

| ICAO | `name` | `city` |
|---|---|---|
| SKBO | `El Dorado Intl` | `Bogota` |
| SKCL | `Alfonso Bonilla Aragon Intl` | `Cali` |
| SKBG | `Palonegro` | `Bucaramanga` |
| SKRG | `Jose Maria Cordova` | `Medellín` |

Decir «con destino Bogotá» era perder la mitad de la información, así que
`CabinAnnouncementScript.AirportPhrase` arma el nombre completo: expande la abreviatura (`Intl` →
Internacional), **reordena a la construcción española** («Aeropuerto Internacional El Dorado», no
«El Dorado Internacional») y añade la ciudad si el nombre no la lleva ya → **«Aeropuerto
Internacional El Dorado de Bogota»**. Un sufijo desconocido no se toca («Aeropuerto El Dorado Air
Base»), la ciudad sola da «Aeropuerto de Cali» y sin nada queda el código deletreado. La frase va
**sin artículo** porque el artículo lo pone la plantilla: «con destino **al** …», «hemos aterrizado
**en el** …», «hacia **el** …».

La **hora local** no existe en ningún dato —NavData publica `lat`/`lon`, no una base de tiempos, y el
METAR tampoco la lleva—, así que `Helpers/LocalTimeOfDay` la deduce de la **longitud** (15° por
hora). Se midió el error con las coordenadas reales: SKBO −74,1469 → −5 h y SBGR −46,47 → −3 h
aciertan (países sin horario de verano); LEMD −3,59 → 0 h se queda una hora corta en verano. El
mantenedor lo aceptó explícitamente. La hora se dice **como la diría la tripulación**, no como un
reloj de 24 h: un pasajero no entiende «las catorce cuarenta y dos», entiende «las dos de la tarde
con cuarenta y dos minutos». Reloj de 12 h con franja del día —antes de las 05:00 **madrugada**,
hasta las 11:59 **mañana**, las 12 **mediodía**, hasta las 19:59 **tarde**, de 20:00 en adelante
**noche**— y con la concordancia resuelta, que es lo que delata a una máquina cuando se escribe
sola: **«Es la una»**, no «Son la una».

### Los cuatro momentos nuevos

| Fase | Disparo | Por qué |
|---|---|---|
| `pushback` | cinco señales, la primera que llegue (`CabinPushbackPolicy`, v0.9.66) | es el «cabin crew, doors for departure» real y tiene que sonar **antes** de moverse |
| `after_takeoff` | 10 000 ft AGL en `Climb` o `Enroute`, una vez | donde deja de haber restricción de dispositivos; **no** se espera al crucero, entre los 10 000 ft y el nivel de crucero pueden pasar veinte minutos |
| `slides_disarm` | **freno de parqueo puesto en `TaxiIn`**, solo si ya hubo aterrizaje (`CabinArrivalPolicy`, v0.9.66) | la orden del comandante **a la tripulación**, no un PA a los pasajeros: «desarmen los toboganes y realicen el chequeo cruzado». En el puesto y no en la pista |
| `on_block` | entrada en `FlightPhase.OnBlock` | el PA de desembarco |

Cada anuncio deja línea en el log de vuelo —`🔊 PA taxi_in (grabación)`, `🔊 PA pushback (voz es)`,
`🔇 PA cruise: no hay voz de Windows disponible`—, que es lo que permite auditar después si sonó y
en qué modo.

### El pushback y el desarme, medidos contra el PIREP `3b0oBlXD5ZolKPM4` (v0.9.66)

El vuelo real (AT76, SKUC→SKBO, 05/11/2026) dejó las dos marcas que mandan sobre estas dos reglas:

```
01:57:06  Parking Brake: RELEASED
01:57:09  🔊 PA pushback (voz es)        ← +3,0 s; 2,93 s eran el chime
01:57:19  BEACON ON  ·  ── PUSHBACK ──   ← 13 s después del freno
01:57:51  Parking Brake: SET             ← fin del empuje, fase Pushback
...
03:24:43  TOUCHDOWN
03:25:29  ── TAXI IN ──
03:25:31  ↩️ BACKTRACK RWY 32R           ← sigue en pista, retrocediendo
03:25:37  🔊 PA slides_disarm
03:25:39  ↳ TWY A6                       ← aquí sale de verdad
03:28:57  Parking Brake: SET             ← el puesto: el desarme correcto
```

**El chime.** `CabinChimePolicy` (puro) deja el PA de pushback **sin** el aviso previo de
`chime_warning.wav`; los demás lo conservan. En este vuelo la voz habría empezado en el 01:57:06 en
vez de tres segundos después. No hay clave nueva en los `.json`: es una decisión de código.

**Los cinco disparadores del pushback**, por orden y una sola vez por vuelo:

1. **Puertas cerradas** (`0x3367`): se arma al **ver** una salida abierta y dispara cuando están todas
   cerradas. El offset **no se ha podido verificar en simulador**; si el addon no lo publica y devuelve
   siempre el mismo valor, el disparador no se arma (0 constante) o no llega nunca a «todas cerradas»
   (constante distinta de 0), y **deciden los otros cuatro**. Un cierre inventado anunciaría un
   pushback que no existe.
2. **Beacon ON con el freno de parqueo puesto** — requisito del mantenedor: si el piloto enciende el
   beacon antes de soltar el freno, eso ya anuncia el cierre de puertas.
3. **Beacon ON**, la señal clásica.
4. **Freno liberado**, exigiendo haberlo visto **puesto** antes: así un addon que no publica `0x0BC8`
   (0 constante) no se lee como «recién liberado» en el primer tick de `Boarding`.
5. **Entrada en `Pushback`**, la red para el vuelo que empieza con el empuje ya en curso.

**El desarme de toboganes** ya no cuelga de `CabinRunwayExitPolicy`. Esa política declara «fuera de
pista» con `NavDataService.FindRunwayEntry == null`, que es **sensible al rumbo**: en el retroceso el
avión giró a 158° contra los 127° de la 14L, salió del rectángulo y se declaró libre **con la pista
por delante**. La señal nueva es operativa: **freno de parqueo puesto con la fase `TaxiIn` y un
aterrizaje previo** (`CabinArrivalPolicy`). `taxi_in` no cambia: sigue saliendo al despejar la pista
con `CabinRunwayExitPolicy`, con su propia bandera de «ya anunciado». El freno de las 01:57:51 no
dispara la llegada porque su fase es `Pushback`; hay un test con ese instante.

Los dos dispatchers viven en `ViewModels/TelemetryCoordinator.cs`: `TickCabinPushback` (cada tick
crudo, porque las puertas no tienen evento propio) y `OnParkingBrakeChanged` → `TryAnnounceSlidesDisarm`.

### Turbulencia: se mide, no se lee el letrero

Los anuncios de turbulencia —`turbulence_on` y `turbulence_off`— no son momentos del vuelo, son
**eventos**: pueden ocurrir en cualquier punto en el aire, así que no los dispara la máquina de fases
sino `Helpers/TurbulenceAdvisor`, que es puro y con estado (reloj inyectado).

**No se usa la señal de cinturones de la cabina**, y es una decisión, no un olvido: ese offset no se
lee hoy en `FsuipcService` —afirmar en el texto que «el comandante ha encendido la señal» sería
inventar— y, en los aviones que la publican, el piloto suele dejarla puesta **todo el vuelo**, con lo
que como disparador no distingue una zona de turbulencia de un vuelo tranquilo con el letrero puesto.
Se detecta la turbulencia misma con el **factor de carga** (`0x11BA` / 625, hoy en
`RawTelemetryData.GForce`), que es lo que el pasajero siente, y **la tasa vertical ya no participa**.

**Lo que la turbulencia tiene de turbulencia es la oscilación, no el desvío (v0.9.50).** Este es el
error que costó un aviso falso en el PIREP real **`5ow69vzDNW5ZMayB`** (KSEA→SKRG, 21/10/2026):
`turbulence_on` a las 13:17:54 y `turbulence_off` —el aviso que libera a los pasajeros— a las
13:19:12, **2 min después del despegue y a 5 200 ft subiendo a 1 800 fpm**. En el disparo, el avión
marcaba **`g 0,83`** y **`VS 5221 fpm`**.

La versión anterior contaba muestras con `|g − 1| ≥ 0,15` y reversos de VS en 6 s. En un ascenso
acelerando g se queda **por debajo de 1 de forma sostenida**, así que *todas* las muestras de la
ventana (120 a 20 Hz) estaban «desviadas»: el detector declaraba turbulencia permanente mientras
duró la subida, y la «superó» cuando g volvió a 1. Los reversos de VS encajaban por lo mismo —el
perfil real salta entre **717 y 5 536 fpm**—. Un `level-off`, una aceleración o un cambio de empuje
dan exactamente la misma firma: **con un desvío estático no se distingue un bache de una maniobra**.

Ahora se cuentan **oscilaciones**: el estado pasa a «por encima» con `g ≥ 1,10`, a «por debajo» con
`g ≤ 0,90`, y una oscilación es **cruzar de una banda a la otra**; hacen falta **3 cruces en 6 s**
—media oscilación por segundo, lo que hace el aire turbulento y lo que no hace ninguna maniobra—.
Un ascenso deja dos cruces en un minuto como mucho, un golpe aislado ninguno. Sin dato de g (addon
que no escribe `0x11BA`) no hay oscilación y **no se anuncia nada**: se calla en vez de suponer.

El resto de reglas:

- **60 s sin oscilar** para anunciar el final: una tregua de diez segundos no es el final de nada.
- **10 min de enfriamiento** entre anuncios de entrada: una zona de media hora no se anuncia seis veces.
- **AGL mínimo 1 000 ft** y avión en el aire, medido contra el terreno (`0x0020`): en la final se
  vuela, no se anuncia.
- **El aviso de fin solo se da en crucero** (`Helpers/CabinCalloutPolicy`): «pueden moverse por la
  cabina» es un permiso y en subida o descenso es falso —en descenso la cabina dice justo lo
  contrario—. En el resto de fases el estado se cierra igual (para que una zona posterior pueda
  anunciarse) pero no se habla. La **entrada** no se filtra: una salida turbulenta se anuncia en
  cualquier fase en el aire.

El texto no dice «el comandante ha encendido la señal» —no se sabe—, dice lo que se acaba de medir:
«estamos atravesando una zona de turbulencia». Y el final no da barra libre: «pueden moverse por la
cabina, **mantengan el cinturón abrochado** mientras estén sentados».

### Deuda pendiente

- **La señal de cinturones del avión no se lee.** Si algún día se lee su offset, el letrero puede ser
  un segundo disparo del anuncio de turbulencia (y permitiría decir «el comandante ha encendido la
  señal»), pero verificarlo exige una sesión con simulador. Hoy el disparador es la turbulencia
  medida, que es lo que el pasajero nota.
- **`slides_arm`** (armar toboganes al cerrar puertas) tampoco: caería en el mismo instante que el PA
  de `pushback` y los dos saldrían por el mismo altavoz, uno detrás del otro. Necesita un canal de
  «intercom» separado o un disparador distinto; es una decisión de diseño, no un olvido.
- **Los nombres sin tildes se acentúan a la manera de la voz.** `name`/`city` vienen en ASCII
  («Bogota», «Jose Maria Cordova»), así que la sílaba tónica puede caer mal: «Bogota» se lee llana.
  Arreglarlo en general exige un diccionario de pronunciación; queda como deuda.
- **El chime sigue siendo `chime_warning.wav`**, el mismo del aviso crítico del OSD; un dos-tonos
  propio necesita un WAV que no existe.
- **La caché de clips se borra en cada `Reset()`**: un piloto de la misma aerolínea vuelve a
  descargar 7–14 ficheros por vuelo. Con la voz duele menos, pero sigue siendo red evitable.
- **No se ha escuchado en vuelo con simulador**: la lógica está probada en seco (33 tests, la
  síntesis a fichero y el texto leído del `.exe` compilado por reflexión); los disparadores nuevos, no.

---

## Detección de fases: gracia de entrada, el tope del pushback y el panel (v0.9.40–v0.9.55)

*(Movido aquí desde `CLAUDE.md` el 12/10/2026 para liberar el presupuesto de instrucciones del agente;
allí queda la tabla de umbrales —que es la regla— con un puntero a esta sección. El texto está copiado
literal.)*

**Gracia de entrada de fase (v0.9.40).** El −5 de «Luces TAXI APAGADAS durante el rodaje» del PIREP
real `XPNkY9jDneZ6ByGQ` se cobró a las 01:58:56, en el mismo tick en que se declaró el (falso) rodaje
con el avión aún **remolcado** y los motores apagados: al ser una entrada de fase, era irreversible.
Desde v0.9.40 `ApproachValidator.CheckPhaseEntryLights(TaxiOut)` **no evalúa: arma**
(`ArmTaxiOutLightsCheck`), y `TickDeferredTaxiOutLights` —desde el ciclo de telemetría— decide
`TaxiOutLightsGraceSec = 5` s después, con el estado de luces **vivo**; si la fase dejó de ser
`TaxiOut`, se cancela sin cobrar. El **−5 de IVAO se difiere con la misma gracia**
(`MainViewModel.CheckIvaoAtBlocksOffWithGrace`). Rodar >5 s con el taxi light apagado **sigue
penalizando**. El helper puro es `Helpers/PhaseEntryGrace.cs` (reloj inyectable, con test).
**El tope de `PushbackMaxSec` son 300 s desde v0.9.41, no 90** (con 90 s se disparaba a mitad de todos los
empujes: **142 s** y **148 s**): es el rescate, no la puerta habitual. La normal es el **freno de parqueo**, y
desde v0.9.55 hay una **tercera** (`Helpers/PushbackTaxiGate`): **GS ≥ 8 kt sostenidos 15 s** (**62 m**)
**con motor**, porque el freno solo avisa del **cambio** y `rMBVEKj5PZzx0pX9` arrancó con él ya liberado
(rodó **110 s** fuera de fase; cierra **95 s** antes del rescate). Un tug va a **4-6 kt**; el rodaje, a **9-24**.
**El estado de motores no decide por sí solo el fin del empuje**: «cero motores» y «el addon no lo publica» son
indistinguibles, así que solo entra **dentro** de la puerta de rodaje; sin ese dato no se abre y deciden las otras.

Umbrales elevados evitan falsas transiciones por cambios de QNH o turbulencia leve (~100 fpm). **Tren y spoilers** pasan por `Helpers/StateChangeGate` (2,5 s; la 1.ª muestra siembra): el spoiler se leía como booleano y **`0x0BD8` es posición 0–16383** —se despliega al **10 %** (`Helpers/SpoilersPosition`) y `0x0BCC` es armado, no despliegue—. **Reversas**: al desplegarse (`FirstDetection`, 10 %), no en el tick del toque. **Panel (0.9.51/0.9.52)**: el AP se decide con las banderas `0x07BC`/`0x07C4..0x0804` (`AutopilotPanel`) y **nunca con `0x07CC` —es el rumbo del bug—**; autobrake `0x2F80` y carteles `0x341C`/`0x341D`, solo válidos si el valor **cambia**. **En PMDG eso no existe**: su bloque SDK (`Helpers/PmdgSdk`) se lee si está; si no, `---` — **ninguna función puede depender de que el piloto edite archivos del simulador**.

---

## Lo que se puntúa del toque: el G, la escala de flaps, los spoilers y el aviso del RAAS (v0.9.70)

Cuatro defectos del PIREP real **`D0Wy9Pa7GNB5pYEo`** (AT76, MSFS 2024, SKPE→SKMD, cliente
v0.9.67) que comparten una misma forma: **el mismo dato leído por dos caminos**. El contraste es el
vuelo anterior `nROPdk4GxYY5AOy1`.

### El G del toque

```
01:36:32  G-Force: 1.32g (Normal)                 ← 0x11BA / 625
01:36:32  Landing recorded: -346 fpm, 1.85 G …    ← FlightManager.CalculateGForce(vs)
01:43:04  −15 pts: G-Force (1.85g at touchdown)
```

`CalculateGForce` era una tabla del descenso: `vs <= 350 → 1,85 g`, de 1,00 g a 30 fpm hasta 2,50 g.
El valor que **se veía** en la línea del bloque ACCURATE TOUCHDOWN DATA era el del acelerómetro, y el
que **se puntuaba** el de la tabla. `−346 fpm` con `1,85 g` es físicamente incoherente; con `1,32 g`
encaja, y el escalón `≤1.5g` del scoring son **0 puntos**, no 15. La tabla también explica el
`1,05 G` sin penalización de `nROPdk4GxYY5AOy1` (`vs <= 90`).

`Helpers/TouchdownGForceWindow` guarda las lecturas de `0x11BA` **solo con el avión en el aire** y
devuelve el máximo de la **ventana de 1 s** que termina en el contacto. Dos decisiones:

- **No el pico de todo el vuelo.** `_peakGforceApproach` se reiniciaba en el aterrizaje, así que
  «el pico del toque» era el del vuelo entero: una racha en el ascenso decidía la nota.
- **No después del contacto.** Lo que sigue al primer contacto es el rebote. El frame del contacto sí
  entra, con `Math.Max(ventana, CurrentGForce)`, porque la bandera de suelo ya está puesta cuando se
  confirma (`GroundContactGate` exige 3 frames).

El valor se publica una vez (`FsuipcService.TouchdownGForce` → `RawTelemetryData.TouchdownGForce`) y
lo consumen `TouchdownData.GForcePeak` (log y OSD) y `FlightManager.RegisterTouchdown` (scoring).
**0 = no medido** → el criterio se omite y la línea imprime `—`.

### La escala de flaps

```
01:36:32  Flaps: 40% | Spoilers: 0%        ← DecodeFlaps(0x0BDC): grados de Boeing
01:36:32  … FLAPS 100%                     ← 0x0BDC / 16383 × 100
```

Los dos leían el **mismo offset**. `DecodeFlaps` devolvía {0,1,2,5,10,15,25,30,40} y se imprimía con
un `%`; en el ATR (posiciones 15 % y 30 %) eso da 25 y 40 —la secuencia «hacia atrás» de las
01:32:15/01:32:20/01:32:37.

La escala única es `raw / 16383 × 100` (`Helpers/FlapsScale`): es lo único que el offset mide y ya
está normalizada contra el recorrido real de cada avión, porque el addon declara su fondo de escala
en esos 16 383. **El umbral del 50 % no se mueve** (`FlapsScale.StabilizedMinPercent`, usado por
`FlightManager.IsApproachStabilized` y por `ApproachValidator`): a 1 000 ft el ATR llevaba el mando a
fondo (100 %) y la puerta dijo `STABILIZED` con razón. El evento del log se cuantiza por bandas
(`FlapsScale.BandKey`, las mismas de antes) para no escribir una línea por punto porcentual.

### Los spoilers del ATR

Seis pares `DEPLOYED`/`RETRACTED` entre 14 500 y 8 300 ft (`01:27:23→01:27:39`, `01:27:53→01:28:13`,
`01:29:11→01:30:23`, `01:31:18→01:31:28`, `01:31:37→01:32:09`, `01:32:28→01:32:36`) con el avión
limpio, y `Spoilers: 0%` en el toque. El ATR no tiene spoilers y su addon deja `0x0BD8` oscilando
alrededor del 10 % que `SpoilersPosition` exige.

`Helpers/SpoilerlessAircraft` es una **lista de tipos** —AT43/AT45/AT46/AT72/AT75/AT76 y la familia
`AT4x`/`AT7x`—, igual que `BeaconStrobeSharedAircraft` con el DH8D, y fuerza la fracción a 0. Un tipo
fuera de la lista se comporta como antes: la regla degrada sin datos, no adivina.

### El aviso del RAAS

```
01:03:09  RAAS: APPROACHING RUNWAY 26
01:03:09  🛫 APPROACHING RUNWAY 26
```

`UIService.AddLog` espeja al PIREP **todo** el log local (`POST /acars/position`, `type = 2`)
mientras hay vuelo abierto, y `FlightManager.LogRaasCallout` manda el mismo aviso por
`/acars/logs` con el prefijo `RAAS:` que phpVMS distingue de las filas `CHK`. El que sobra es el
espejo: `Helpers/AcarsLogMirror` no reenvía la línea que empieza por `🎙️ RAAS:`. El audio no se
duplicaba —una sola llamada a `RaasVoice.Speak` por aviso—; era solo el registro.

---

## Las suites de tests y sus casos reales

*(Movido aquí desde `CLAUDE.md` el 12/10/2026 para liberar el presupuesto de instrucciones del agente;
allí quedan el recuento —**1035 tests**, 1 se omite sola—, cómo se corre, `InternalsVisibleTo` y el
`ProjectReference`, con un puntero a esta sección. El texto está copiado literal.)*

`ScoringService` (17 criterios, umbrales en ambos lados, bonus de single-engine, suelo de 0,
casos de "sin datos de aterrizaje"), la clasificación de estado de PIREP
(`Pirep.IsActiveState`, que decide el fallback de `FilePirep()`), la geometría flat-earth y
el respaldo regional de TA/TL, el orden de posiciones ATC, la definición de "está en final"
(`SelectApproachThreshold` + `IsWithinFinalCone` + `IsPlausibleDiversionDescent` +
`IsPlausibleDiversionDistance`), el corredor de la llegada planificada (`RouteCorridor`), la puerta
de la consulta de aeropuerto de aproximación (`DiversionQueryGateTests`, con el caso real
`wk0896ajpxKalPrp`) y la cadena que decide el desvío en ese mismo vuelo
(`SkrmRealDiversionChainTests`: los cuatro filtros geométricos reproducibles offline, el cono que
para a SKCZ y el corredor ULQ4E a 285 NM; el filtro 5 —`along ≤ 0`, pediría las pistas de SKMR— y el
6 —persistencia, privada— no se pueden re-ejecutar sin red), la
comparación entre la aeronave del simulador y la del OFP (`AircraftTypeMatchTests`), la pintura del
título (`AircraftLiveryTests`), la URL de teselas de CARTO con su clave (`CartoTileUrlTests`), el
muestreo de la ruta para espacios aéreos (`AirspaceRouteSamplerTests`, con el SKCG→KBOS real), el
crédito de las teselas por proveedor (`MapAttributionTests`), el punto de espera del rodaje
(`HoldShortSelectorTests`, con los 26 puntos reales de SKBO y el inventario fijado), el reparto de
espacio del popup de confirmación (`EcamDialogTests`, el único que mide un formulario WinForms: por
eso el proyecto de tests referencia `System.Windows.Forms`) y el
RAAS con la guía de rodaje (`RaasTests`: grafo, ruta editable y avisos; `RaasReplayTests`: el
rodaje real del `MNjR664PBAr25RbD` entero contra el motor de avisos, volcado a
`%TEMP%\raas_replay_MNjR664.txt`; `TaxiRouteCaseTests`: el caso G74 → A3 de la 14L con 237 segmentos
reales de SKBO en `Fixtures/SKBO-taxi-2026-09-29.csv`).
Y desde v0.9.43, las reglas de la fase con el avión en el suelo y del motor único:
`TouchAndGoTests` (la carrera de aterrizaje del BE58 contra la máquina), `AirPhaseRescueTests`,
`GroundContactGateTests`, `StuckAirPhasePolicyTests`, `SampleClockTests`,
`SingleEngineTaxiPolicyTests` (el 46 % real, el umbral exacto, el truncado y la propiedad de que la
suma no puede aprobar lo que una fase no apruebe), `TerrainReferenceTests` (**264 ft** fantasma contra
**3 ft** reales), `ManualOnBlockTests` y `MainButtonBarTests`.
Y desde v0.9.70, `TouchdownGForceWindowTests` (1,32 g medidos contra los 1,85 g que daba la tabla en
`D0Wy9Pa7GNB5pYEo`), `FlapsScaleTests` (la escala única y el 50 % fijado), `SpoilerlessAircraftTests`
(el ATR y la degradación) y `AcarsLogMirrorTests` (los cuatro avisos reales, una sola vez).
Los casos centrales usan **coordenadas, altitudes y navlogs de vuelos reales**, no geometría
inventada: el falso SKTL, el SKCG legítimo, los tres falsos de KBOS y el rodaje completo del
`MNjR664PBAr25RbD` (106 segmentos reales de SKBO y las posiciones del pushback y del rodaje).
---

## Los defectos del PIREP `ez9OqzRnYxbnGLR8` — v0.9.74

El vuelo: **B738 del PMDG en MSFS 2024, SKBO→SKBG**, toque a **−236 fpm**, G medido **1,72 g**,
`FLAPS 25` (**75 %** del recorrido del mando), peso **138.492 lb**. Los cuatro defectos salen del
mismo registro y se arreglan con un helper puro por regla.

### 1. Dos tablas para el mismo G

```
TelemetryCoordinator  < 1,3 → «Perfecto» · < 1,8 → «Normal» · < 2,5 → «Dura» · resto «Choque»
ScoringService        ≤ 1,5 → 0 pts     · ≤ 1,7 → 7 pts     · > 1,7 → 15 pts
```

`1,72 g` caía en «Normal» por la tabla del rótulo y en la banda máxima por la del scoring: la misma
medida contada de dos maneras. El umbral bueno es **1,7** (lo confirmó el mantenedor) y las bandas
del scoring **no se mueven**. `Helpers/GForceBands` las convierte en la **única** fuente: `Classify`
decide la banda, `Deduction` los puntos y `LabelKey` la palabra. La banda máxima se parte en dos
**rótulos** —`Hard` hasta 2,5 g, `Crash` por encima— que comparten los mismos 15 puntos: el corte de
2,5 g **solo elige la palabra**, así que no hay un segundo umbral de puntuación que pueda separarse.
`GForceBandsTests` fija las dos cifras reales (**1,72 → 15/Dura**, **1,65 → 7/Normal**), las
fronteras (1,50 / 1,51 / 1,70 / 1,71 / 2,50 / 2,51) y un barrido de 0,90 a 3,50 g que exige que la
pareja «puntos + rótulo» sea siempre una de las permitidas.

### 2. `APPROACHING RWY 14L` rodando en paralelo

```
01:47:45  APPROACHING RWY 14L
01:48:04  HOLD SHORT RWY 14L          ← el avión iba por A→P
01:51:37  APPROACHING RWY 14L
01:54:02  APPROACHING RWY 14L
01:54:18  HOLD SHORT RWY 14L          ← el bueno
01:54:47  ENTERING RWY 14L
```

El aviso ya tenía una condición de rumbo (`RaasAdvisor.Inputs.HeadingTowardHoldShort`), pero
**nunca se evaluaba**: `NavDataService.FindHoldingPoint` rellenaba `HeadingToward = true` fijo. Y el
filtro que sí existía, en `HoldShortSelector.Select`, toleraba **90°**: con eso, «va hacia el punto»
significaba solamente «no lo tiene detrás», y un nodo de espera de la 14L que queda de través al
rodar por la **A2** —que corre paralela a la pista— entraba. En SKBO esto se ve en los propios datos:
los nodos de la 14L sobre la calle `D` están a **176 m** del eje de la pista, y el avión rueda *sobre*
la calle que los contiene.

La regla que queda: **rumbo real** al punto (`HoldShortSelector.IsToward`, con
`TowardToleranceDeg = 45°`) **y** distancia al punto dentro de su banda (150 m / 40 m, sin cambios).
45° es el cono de morro: para llegar al punto hay que torcer menos de eso, y absorbe la curva de
entrada desde una calle que dobla; un hold-short real está a menos de 20°. Sin rumbo (`NaN`) no
bloquea, que es la regla de la casa para los filtros de plausibilidad.

El test usa el nodo real del cruce `A1/A2/A3/E` junto al umbral de la 14L (`4.712803, −74.152382`) y
las dos posiciones del log: a **140 m** y **70° del morro** (de través) no hay aviso ni selección; a
**30 m** y rumbo **352°** —la posición real de la traza de A3 que ya usa otro test— sale `HOLD SHORT`.
La traza de `ez9OqzRnYxbnGLR8` no está en el repositorio, así que la primera posición se construye con
la geometría de esos nodos, no con la muestra del vuelo.

### 3. Reversa al 100 % en el rodaje

```
02:26:15  Reversa: desplegada   ENG1 11%  ENG2 2%               ← el toque
02:26:37  Reversa: máximo del rodaje ENG1 100.0% ENG2 100.0%    ← 22 s después, ya rodando
          — cool-down 180s requeridos
```

`ThrustReverserMonitor` solo sabía de umbrales (10 % para «usada», 0,5 % para «el addon publica el
dato»), no de **plausibilidad física**: cualquier lectura por encima del 10 % subía el máximo y
armaba el cool-down. `Helpers/ReverserPlausibility` añade las dos puertas que faltaban —**GS ≥ 40 kt**
y **≤ 30 s desde el toque**— y el llamante (`FlightManager.Telemetry`) deja de alimentar el monitor
cuando no se cumplen: la lectura se ignora entera. El despliegue real del toque (`11 % / 2 %`, a
~140 kt) sigue valiendo; lo que se descarta es el 100 % a velocidad de rodaje.

### 4. `ON BLOCK` 87 s tarde

```
02:37:45  Parking Brake: SET
02:38:09  Engines shutdown
02:39:12  ON BLOCK
```

`FlightPhaseStateMachine.HandleTaxiIn` exigía **90 s parado** con los motores apagados (o hotel mode)
y **no miraba el freno**, así que el cierre llegaba por reloj. Con el freno de parqueo puesto y todos
los motores parados no queda nada que medir: `Helpers/OnBlockPolicy` baja el plazo a **5 s**
(`ParkedSeconds`), mantiene los **90 s** cuando falta el freno o hay hotel mode y **no cierra nunca**
con un motor en marcha. Los otros dos caminos —`FlightManager.ForceOnBlock` manual y el rescate de
`StuckAirPhasePolicy`— no pasan por aquí y quedan como estaban. `OnBlockPolicyTests` conduce la
máquina de fases de verdad con las tres horas del log y reloj inyectado: con los motores en marcha no
se cierra, y al apagarlos el `OnBlock` cae en **0 s** (≤ 5 s pedidos).

### 5. El Vref del plan no es el del avión

Con el `Vref` del plan en **139 kt**, el registro publicaba `Vapp 144` (139 + 5 del suelo de la
fórmula) mientras el FMC del avión daba **150**. La cuenta descarta el peso: `150/139 = 1,079` en
velocidad implicaría **×1,16 en peso** (~160.000 lb) con **138.492 lb** reales; lo que cuadra es la
configuración de flaps, porque se aterrizó con **FLAPS 25** y no con la del plan.

- **La Vapp no se publica por debajo del Vref de referencia y dice su origen**:
  `ApproachSpeedWindow.VappText(vappKt, vrefKt, vrefFromPlan)` devuelve `Vapp 144 kt (del plan)` y
  clampea al Vref con `Math.Max`. Si el Vref vino del avión (`ApproachValidator.VrefFromAircraft`),
  manda ese y no se marca nada.
- **La velocidad no se penaliza cuando el Vref del plan no aplica**: con `IAS ≥ Vref_plan + 8` y
  fuera de la ventana, el −5 se omite y el veredicto lo dice. El **8** es la diferencia entre dos
  configuraciones de flaps de un 737; por debajo, el exceso sigue siendo del piloto. **El lado lento
  no se relaja**: `131 kt` con `Vref 139` se penaliza igual. Los umbrales del scoring y el criterio
  de flaps **no cambian**.

### 6. Los tres cosméticos

- **`FLAPS FLAPS 25 (75 %)`**: la línea se componía como *rótulo + `FlapSetting.Text`*, y la etiqueta
  de la compuerta **ya nombra** FLAPS (`FLAPS 25`). `LandingHeader.FlapsWithHeader` decide una sola
  vez para los dos sitios que pintan la línea (registro del vuelo y cabecera del gráfico), compara
  ignorando el «≈» y devuelve `—` sin dato en vez de `FLAPS —`.
- **`↩️ BACKTRACK RWY 17` dos veces** (02:26:15 y 02:26:39): las dos ramas de
  `HandleTaxiPositionUpdate` —entrada en pista y llegada— llevaban su propia bandera, y al pasar la
  fase a `TaxiIn` con el avión todavía en la pista la segunda veía una entrada nueva.
  `Helpers/BacktrackCallout` es un estado único que se re-arma **saliendo de la pista**.
- **`· Desvío a SKSG descartado`**: el `· ` del principio sobraba en las seis claves
  `Lnm_DiversionRejected*` de los dos idiomas.

### Lo que no se pudo verificar

El PIREP `ez9OqzRnYxbnGLR8` **no está en el repositorio**: la traza no se pudo reproducir y el
fragmento del log que llegó no incluye la GS de los dos instantes de reversa. Por eso: el suelo de
**40 kt** está justificado por la carrera de frenada de un 737 (~140 kt al toque, ~40–60 kt con las
reversas ya guardadas) y no por una lectura de ese vuelo, y las dos posiciones del test de hold-short
se construyen sobre los **nodos reales de SKBO** que publica NavData. Los tres puntos de tiempo del
`ON BLOCK` y los de los avisos de pista sí son los del log.

---

## El filtro de las líneas de depuración del log (v0.9.77)

**El problema, medido en `ez9OqzRnYxbnGLR8`.** El log del vuelo mezclaba dos cosas: los eventos que
el piloto tiene que leer (fases, toque, combustible, penalizaciones, avisos del RAAS) y los volcados
que el cliente escribe para diagnosticar los addons. El chatter del rodaje —`↳ TWY A, Next B4`— salió
**decenas de veces** en un solo vuelo y el panel del PMDG volcó su estado dos veces (`🛠 Enroute: …` y
`🛠 Approach: …`), entre los diagnósticos de la reversa y el de ralentí de los motores. El resultado
es que lo importante se pierde de vista.

**La decisión de diseño: se filtra solo la línea visible.** `UIService.AddLog` hace dos cosas: pinta
la línea en el log de pantalla y la espeja al PIREP (`POST /acars/position`, `type = 2`) cuando hay
vuelo abierto. El filtro se aplica **solo a lo primero**: el espejo al PIREP y las notificaciones
siguen recibiendo todo. El motivo es que esos volcados son los que permiten diagnosticar: la línea
`🛠` del panel del PMDG sirvió para encontrar los fallos de la 0.9.74, y una vez ocultos en pantalla
son lo único que queda para reconstruir lo que hacía el addon.

**La clasificación (`Helpers/DebugLogPolicy`).** `IsDebug` decide por el texto con una lista cerrada
de prefijos; `ShouldDisplay(showDebug, message)` devuelve `true` salvo que la línea sea de depuración y
el ajuste esté apagado; sin texto devuelve `true` para no ocultar por accidente. La lista es:

| Prefijo | Qué es | Por qué no vale para el piloto |
|---|---|---|
| `🛠` | Volcado del panel del addon (`FlightManager.LogPanelDiagnostics`) | Banderas del AP, carteles y autobrake: diagnóstico, no evento |
| `↳ ` | Chatter del «Next» del rodaje (`Lnm_TaxiPosition`/`Lnm_TaxiwayChange`) | Decenas por vuelo; cambia con cada intersección |
| `Reversa: monitoreando` | Aviso de que se vigila el despliegue post-aterrizaje | Es una promesa de trabajo interno |
| `Reversa: no detectada` | El addon no publica el offset | No hay acción del piloto posible |
| `Reversa: máximo del rodaje` | El máximo medido después del toque | En `ez9OqzRnYxbnGLR8` publicó un 100 %/100 % falso |
| `Motor: ` | Tiempos de ralentí y OAT al entrar en pista | Los eventos de motor van aparte, con `⚠️` |
| `📊 PIREP Status: ` | Código de estado que devuelve phpVMS | No es accionable |

**La regla de oro, escrita en el helper:** si el piloto no puede actuar sobre la línea y no describe
un evento del vuelo, es depuración. Antes de mirar la lista, `IsDebug` se niega a clasificar cualquier
línea que empiece por `⚠️`, `✅`, `──`, `🛬`, `⛽`, `🎙️`, `🎯` o `🅿️`, y también cualquier línea sin
letras ni dígitos (un separador). `Reversa: desplegada  ENG1 11% ENG2 2%` es el despliegue real del
toque y **se queda**: cuenta un evento, no un diagnóstico.

**El ajuste.** `debug_log` se lee en `AppConfig.DebugLogEnabled` con un campo estático y setter, así
que la casilla de `SettingsForm` aplica **en el acto**: `UIService.AddLog` lo consulta en cada línea,
no hay reinicio ni espera al Guardar. **Ausente = apagado** (el `.config` ya instalado no trae la
clave) y no se escribe en `App.config` ni en `App.Release.config`.

**La casilla, sin gastar una fila.** La rejilla derecha de `SettingsForm` está justa (13 filas de
35 px + 28 de estado) y una fila nueva costaría 35 px y obligaría a subir la ventana. La casilla
*Show debug lines* comparte la celda de la guía de rodaje en un `FlowLayoutPanel`; para que el rótulo
español («Mostrar líneas de depuración», 235 px a Consolas 10) quepa junto a «Activo», la columna de
controles pasa de 65 % a 73 % y la de rótulos a 27 % (el rótulo más largo, «Taxi guidance», mide
112 px). La ventana sigue en 920×590 y `MinimumSize` no se toca. Esto no da error si se recorta, así
que `SettingsFormLayoutTests` comprueba el ancho real del panel y que la casilla nace desmarcada.

**La bandera del PIREP: `[DBG] `.** En el PIREP y en la tabla `acars` va **todo**, pero las líneas de
depuración llevan delante el literal estable `[DBG] ` para que phpVMS pueda filtrarlas después
(`LIKE '[DBG] %'`) sin depender del idioma. No se añaden campos al cuerpo del POST: phpVMS podría
rechazar propiedades desconocidas con un 422 y no hay forma de verificar ese contrato desde el
cliente. La bandera la compone un solo sitio, `DebugLogPolicy.ForPirep`, que es idempotente y se aplica
en `AcarsLogMirror.MessageForPirep`; la copia de pantalla nunca la lleva.

**Tests.** `DebugLogPolicyTests` usa las líneas literales del vuelo (los tres volcados del briefing,
la lista cerrada completa, las ocho líneas de evento que no pueden ocultarse y el log completo de 14
líneas con sus 7 volcados), la bandera `[DBG] ` sin duplicarse y el setter en caliente.
`SettingsFormLayoutTests` añade la comprobación de la celda compartida y del ancho.

---

## La marca explícita de depuración (v0.9.78)

**El problema.** El mantenedor arrancó el cliente de la 0.9.77 y seguía viendo **ocho líneas de
diagnóstico**: el aviso del enlace con el simulador, la excepción cruda de FSUIPC, el inventario de
nativas, la bitness y las tres líneas de equipo (GPU, CPU, sistema). La clasificación de la 0.9.77 es
una **lista cerrada de prefijos** y ninguna de esas líneas comparte prefijo con los volcados del
vuelo. El aviso del enlace es el caso imposible: está **traducido** («The connection to the
simulator…» / «No se pudo abrir la conexión…») y su texto cambia con la plantilla, así que **no se
puede casar por prefijo en ninguno de los dos idiomas**.

**La decisión: marcar en el punto de llamada.** `UIService` gana `AddLogDebug(message, color)`, que
llama al mismo punto de decisión privado que `AddLog`. No hay dos filtros: `DebugLogPolicy.IsDebug(
markedExplicitly, message)` decide una vez y el resultado se usa para la pantalla
(`ShouldDisplay(showDebug, isDebug)`) y para la bandera del espejo
(`AcarsLogMirror.MessageForPirep(isDebug, message)`). `AddLog` pasa `false`; `AddLogDebug`, `true`.
Así se conserva lo de la 0.9.77 sin duplicarlo: solo se filtra la línea visible, el espejo al PIREP
sigue recibiendo todo con `[DBG] ` delante y `debug_log` manda en caliente.

**La clasificación por texto no se toca.** Las cinco familias de la 0.9.77 (`🛠`, `↳ `,
`Reversa: monitoreando/no detectada/máximo del rodaje`, `Motor: `, `📊 PIREP Status: `) se siguen
reconociendo con `IsDebug(message)`, que ahora delega en `IsDebug(false, message)`. La marca es
**otra vía de entrada**, no un reemplazo.

**La guarda de «nunca ocultar» se aplica a las dos vías.** `IsDebug` comprueba primero los prefijos
protegidos (`⚠️ ✅ ── 🛬 ⛽ 🎙️ 🎯 🅿️ 🛫 🔄 ✖️ ❌ ⛔ ℹ️`) y descarta las líneas sin letras ni
dígitos, **antes** de mirar la marca. Una línea marcada por error que empiece por `⚠️` no se oculta
ni se prefija en el PIREP, y el test lo fija: es la defensa contra tapar una penalización.

**Los siete puntos de llamada** (siete líneas; la octava del arranque del mantenedor es la variante
española del aviso del enlace):

| Punto | Dónde | Qué es |
|---|---|---|
| `SimLink_Unavailable` | `TelemetryCoordinator.OnFsuipcConnectionFailed` | El aviso traducido del enlace |
| `Log_SimLinkFailed` | misma función | La excepción cruda (tipo y mensaje) |
| `Log_Natives` | `MainForm` (constructor) | Inventario de pdfium/SQLite.Interop x86/x64 |
| `Log_Bitness` | `MainForm` | Proceso, Windows y elevación |
| `OsSummary` / `CpuSummary` / `GpuSummary` | `MainForm` | Informe de equipo del arranque |

El aviso de **acceso denegado** (`SimLink_AccessDenied`) **no se marca**: es la única línea
accionable del enlace (elevar el ACARS o abrir el simulador sin elevación) y el piloto tiene que
poder leerla. Y el batch de `StartFlight` que manda CPU/GPU/OS a phpVMS **no se toca**: lo que se
oculta es la copia visible, no el dato que viaja al servidor.

**Arranque frente a vuelo.** El espejo al PIREP exige PIREP activo: `UIService.AddLog` solo llama a
`SendLogToAcars` cuando `!string.IsNullOrEmpty(_flightManager?.ActivePirepId)` y
`AcarsLogMirror.ShouldMirror(message)` (que solo descarta el aviso del RAAS). Por eso las líneas de
**arranque** con `debug_log` apagado no se guardan en ningún sitio —ni pantalla ni PIREP—; con la
casilla encendida se ven y, si ya hubiera PIREP, se espejan con `[DBG] `. Las de **vuelo** sí llegan
al PIREP con la bandera. Es la contrapartida de tener el arranque limpio y está en el CHANGELOG.

**El aviso que se pierde en pantalla.** Sin la línea `SimLink_Unavailable`, un piloto que arranca
sin el simulador abierto no ve ninguna explicación en el log (decisión del mantenedor). El estado
de conexión del simulador sigue visible en la interfaz, y la información sigue en el PIREP con
`[DBG] ` cuando el fallo ocurre con un vuelo abierto.

**Tests.** `DebugLogPolicyTests` añade: las ocho líneas de arranque ocultas con el ajuste apagado y
visibles con él encendido (y que **por prefijo no se reconocían**); que la marca explícita también
prefija el espejo con `[DBG] ` y no duplica la bandera; que la guarda manda sobre la marca (con
`⚠️` y con los catorce prefijos protegidos); y la regresión de la 0.9.77 (cinco familias por texto y
ocho eventos visibles). El total queda en **1.240 tests** (1 se omite sola).



## Los cuatro defectos del PIREP `l5QVxBEmJ4yOaY2O` (v0.9.79)

El PIREP real (B738 SSW, MSFS 2024, SKRG→MPTO, v0.9.78) dejó cuatro defectos medidos. Los cuatro se
corrigen con un helper puro y su test, y ninguno cambia el scoring.

### El portero de flaps (`Helpers/FlapTransitionGate`)

**Síntoma.** La aproximación escribió siete transiciones en seis segundos (62 % ↔ 75 % ↔ 87 %) y el
despegue doce en quince, con un solo movimiento del piloto. `FsuipcService.DetectFlapsChange` ya
agrupaba por bandas (`FlapsScale.BandKey`, la escala única de la 0.9.70), pero
`TelemetryCoordinator.OnFlapsChanged` escribía la línea **en cuanto** llegaba el evento: el temblor
del addon era una transición.

**Diseño.** El portero es un `internal sealed` con estado y sin red ni WinForms. Cada ciclo de 20 Hz
se le pasa `CurrentFlapsPercent` y el instante; devuelve `FlapTransition?` solo cuando se cumplen
las dos condiciones:

1. el valor lleva **`SettleSeconds` = 1,5 s** en el mismo detente (`BandKey`, no porcentaje);
2. ese detente es **distinto del último anunciado**.

La primera lectura siembra el estado (no es un cambio que contarle al piloto) y el «desde» de la
primera transición es el último valor asentado. Si el detente asentado es el mismo que el último
anunciado, no hay línea pero se actualiza el porcentaje de referencia, para que un cambio posterior
dentro de la misma banda no arrastre un valor viejo.

**Por qué 1,5 s.** En la secuencia de aproximación los falsos sostenidos duran entre 0,5 y 2 s; el
tramo de 75 % del 01:49:29–01:49:31 es el único que supera 1,5 s y, al caer en la banda 6 (la misma
del 62 % ya anunciado), no escribe. Queda **una** línea, el 87 % final. En el despegue, el 13 % que
se sostiene entre 00:59:49 y 00:59:53 sí pasa el umbral y deja una línea intermedia; el 38 % final
deja la segunda: **dos**, no doce. Un umbral de 1 s volvería a escribir el temblor de la
aproximación; uno de 2 s retrasaría un cambio real de detente sin ganar nada.

**Dónde se integra.** En `FsuipcService.DetectFlapsChange`, que es el único sitio que ve la lectura
cruda en cada ciclo. `TelemetryCoordinator.OnFlapsChanged` sigue siendo el que pinta la línea, ahora
con transiciones ya asentadas (el «desde» es el último valor asentado, no el pico anterior). El
detector antiguo (`FLAPS_DEBOUNCE_MS` de 500 ms + histéresis de 1 %) se retira: el asentamiento lo
subsume.

**Tests** (`FlapTransitionGateTests`): las dos secuencias literales del PIREP (una y dos líneas),
un cambio real 38→50 sostenido (se anuncia a los 1,5 s con el «desde» correcto), un temblor dentro
de la misma banda (no) y un pico que no se asienta (no).

### Los detentes del 777 y la banda 8 (v1.0.23)

**Síntoma.** En el PIREP `37GLbJaaaar1OLZY` (VHR649, B777F `N676VH`, MSFS 2024, v1.0.21) el
registro decía `Flaps: 0% → 17% → 33% → 50% → 67% → 83% → 100%`: son porcentajes del recorrido del
mando (`0x0BDC`), no las marcas del 777 (UP/1/5/15/20/25/30; 17 %, 33 %, 50 %, 67 %, 83 % y
100 % son los sextos). El `notes` y el aterrizaje decían `FLAPS 100%` en vez de `FLAPS 30`, y
entre `67% → 83%` (02:39:41) y el toque (02:41:26, `Flaps: 100%`) **no había línea
`83% → 100%`** (25→30).

**Tres causas y tres arreglos.**

1. **El registro no usaba la marca**: `OnFlapsChanged` recibía solo porcentajes; se le añaden las
   etiquetas (`FlapsLabel` y la última anunciada). `Log_FlapsChanged` pasa a `{0} → {1}`;
   `Log_TakeoffFlaps` y `Log_TouchdownFlapsSpoilers` usan `FlapsLabel`. Si la familia no se
   reconoce, `FlapsLabel` ya es `17%` y la línea sigue mostrando el porcentaje.
2. **La banda 7 se comía el 25→30**: `FlapsScale.BandKey` iba de 78 % a 100 %; el detente 25 del
   777 está en 83,3 % y el 30 en 100 %. Se añade la banda 8 con corte en 92 %; 83,3 y 87,5 (30 del
   737) quedan en la 7 y el 100 % pasa a la 8. La banda del temblor (62/75 % en la 6) no cambia, y
   el 737 gana también el 30→40.
3. **La familia no se resolvía**: la landing traía `flaps_index: 6` (30) y `flaps_label: null`. El
   tipo ATC (`0x0618`) era `????` y el título `777F` no encajaba en el extractor (solo `777-`). El
   panel sí resolvía `Boeing777` por el título; `FlapSetting` no. `FlapSetting.ResolveFamily` usa
   `AircraftTypeMatch.VariantFromText` como respaldo (`777F` → `B77F`), y lo usan
   `FlapTrackSummary`, `LandingUploadPayload`, `AcarsReporter` y las ventanas de flare/aterrizaje.
   `notes` y `flaps_label` pasan a `FLAPS 30`.

**No cambia la nota** (99 = 100 − 3 línea central − 3 zona de toque + 5 motor único): los flaps no
puntúan en la puerta de 1.000 ft; lo que cambia es lo que se lee. **Tests**: `FlapsScaleTests`,
`FlapTransitionGateTests`, `FlapSettingTests`, `FlapTrackSummaryTests` con los valores reales del
PIREP (83,3/100 y `flaps_index` 6).

### Los falsos positivos de VHR640 (v1.0.24)

El PIREP `MKal0Z40olvm8ayq` (VHR640, MPTO→SKBO, B777F, `vmsOpenACars/1.0.23`, 16/12/2026) dejó tres
señales que no eran lo que parecían.

1. **`Flaps: 5 → 15` sin haber llegado a 15.** A las 11:40:51 `0 → 5` y a las 11:41:03
   `5 → 15`. `FlapsLabel` se decidía con `DecodeFlapsByFamily` sobre el **porcentaje** del mando
   (`0x0BDC`): el detente 5 del 777 queda junto al umbral `5460/16383` (33,3 %) y el addon lo
   publicó justo por encima, así que se etiquetó 15. El detente real `0x0BFC` era 2. Ahora
   `FlapSetting.ShortLabelForDetent` da el rótulo a partir del notch y `ReadFlaps` lo usa antes
   del decoder por porcentaje; si el notch no es válido o la familia no tiene tabla, se conserva
   el porcentaje. El rótulo corto quita `FLAPS ` / `CONF ` (`UP`, `1`, `5`, `15`, `1+F`, `FULL`).
   El portero por bandas puede disparar dentro del mismo detente; `FlapChangePolicy` solo anuncia
   si el rótulo cambia, para que no escriba `5 → 5`.
2. **Cuatro/cinco pares `Spoilers: DEPLOYED` en el ascenso sin speedbrake.** El cliente leía
   solo la superficie derecha (`0x0BD8`) y llamaba desplegado a partir del 10 %. El 777 usa los
   flight spoilers para el alabeo y los eventos caían en virajes. `SpoilersPosition.IsDeployed`
   ahora recibe **mando** (`0x0BD0`), **izquierda** (`0x0BD4`) y **derecha** (`0x0BD8`): es
   despliegue si el mando pasa del 10 %, si **las dos** superficies pasan del 10 % o si la
   derecha va al **90 %** o más (el automático de la toma va al 100 %, y así se conserva aunque
   el addon no publique el mando). Una sola superficie por debajo de 90 % es alabeo, no
   speedbrake. `CurrentSpoilersPosition` sigue saliendo de la derecha para el porcentaje del
   toque, y `SpoilerlessAircraft` sigue forzando cero en el ATR.
3. **STD a ~17.500 ft y −5 a 19.000 ft.** A las 11:56:31 el registro dijo
   `STD | Avión: 1007 hPa  STD: 1013 hPa  Δ6 hPa`; el piloto había pasado a STD, pero `0x0330`
   seguía publicando el QNH de MPTO. `StandardPressure.IsApplied` compara la **lectura del
   altímetro** (`0x3324`, indicada) con la **altitud de presión** (`0x34B0`, doble en metros):
   en STD coinciden; con QNH 1007 la indicada va ~180 ft por encima de la de presión. Se admite
   una diferencia de 60 ft (los 2 hPa que el criterio ya permite); si coincide, `CheckStdPressure`
   registra éxito con `(STD por altitud de presión)`. Sin dato no se afirma nada: manda el
   Kohlsman. La penalización ya grabada en el PIREP VHR640 no se retira.

### Marca visible FDA-ACARS y nombre técnico (v1.1.0)

La marca visible es **`FDA-ACARS`** (`AppInfo.Name`): títulos de ventana, bandeja, login, diálogos de
error/salida/actualización, SimLink, OSD, log de arranque, cabecera del aterrizaje, notas del PIREP
y los valores de idioma. `MainTitle` ya era `FDA-ACARS`; el resto seguía mezclando `vmsOpenAcars` y
`ACARS` a secas. El nombre **técnico** sigue siendo `vmsOpenAcars`: repo, solución, proyectos,
namespaces, `vmsOpenAcars.exe`, `vmsOpenACars.exe.config`, `App.Release.config`,
`%APPDATA%\vmsOpenACars`, mutex/evento, temporales, recursos, URL de actualización y asset del zip.

**Lo que no se renombra aunque aparezca en texto**, porque no es marca sino contrato técnico:

- `source_name` del PIREP/landing (`vmsOpenACars/<versión>`): es la marca de procedencia que phpVMS
  usa para distinguir un aterrizaje volado de uno rellenado. Para cambiarlo hay que coordinarlo con
  el servidor.
- `source` de posiciones/logs y `TaxiRouteObservation.name`: metadatos técnicos, no pantalla.
- `User-Agent` de NavData (`vmsOpenACars/<versión>`): phpVMS lo pide para auditar quién solicita el
  sobre.
- Salt/AAD de `NavDataCipher` (`vmsopenacars/navdata/v1`): cambiarlo rompe el descifrado de la clave.
- Nombre real del archivo de configuración en el aviso de arranque (`vmsOpenACars.exe.config`):
  el piloto tiene que poder encontrarlo.

La release puede titularse `FDA-ACARS v1.1.0`; repo, etiqueta, url de actualización y asset
(`vmsOpenACars.zip`) se quedan técnicos. `AssemblyTitle`/`AssemblyProduct` son `FDA-ACARS`;
`AssemblyCompany` sigue `vmsOpenACars` por decisión del mantenedor.

### La DA de la aproximación (`Helpers/DecisionAltitude`)

**Síntoma.** `01:51:46 ⚠️ BELOW MINIMUMS: 49 ft MSL < DA 50 ft`. Los 50 ft eran el TCH
(`glideslope.altitude_ft` de NavData → `IlsData.GlideslopeAltFt`), no una DA: el umbral de MPTO
está a **134 ft**, así que 49 ft MSL es una altitud bajo tierra. `ApproachValidator.SetApproachData`
prefería ese campo sobre la rama correcta (`ThresholdElevFt + 200`).

**Qué publica NavData.** Se revisaron `NavIls` (ident, frecuencia, `loc_true_heading`, glideslope con
`pitch_deg`/`altitude_ft`/lat/lon) y `NavApproach` (tipo, sufijo, pista, fixes, guía vertical, legs y
transiciones): **no hay mínimos de carta** (`da_ft`, `dh_ft`, RVR). El TCH derivado (`tch_ft`) es una
altura sobre el umbral y **no** es una DA. No se inventa un mínimo: la DA es la **CAT I estándar**,
umbral + **200 ft**, que ya era la rama de respaldo.

**Reglas.** `DecisionAltitude.FromThresholdElevation` devuelve `null` sin elevación utilizable (0,
negativa o `NaN`): sin dato no se compara, no se marca y el criterio queda omitido. Además, una
altitud **por debajo de la elevación del umbral** no es una bajada de mínimos en el aire (es el
datum de un avión ya en tierra): tampoco se compara. En MPTO la DA es **334 ft MSL**; 49 ft MSL no
avisa, 333 ft sí. La línea del aviso pasa a `… < DA 334 ft (umbral 134 ft + 200)` para que se pueda
auditar sin reconstruir la política.

**Tests** (`DecisionAltitudeTests` + `ApproachValidatorMinimumsTests`): 134/50 → 334 (no 50), sin
elevación no hay DA, MPTO real (49 no avisa, 333 sí) y sin umbral no hay comparación.

### La pintura (`Helpers/AircraftLivery`)

**Síntoma.** `737-800 PAX SSW HD` → «🎨 Pintura: PAX». Tercera vez el mismo fallo: `777-200LR` →
`777` (v0.9.16) y `ATR 72-600 Passenger` → `ATR` (v0.9.67). La heurística devolvía «el primer token
plausible» y cada addon nuevo exigía otra lista de exclusión.

**Regla.** Solo se pinta un nombre de aerolínea **reconocible y presente en el título** (la lista
`Airlines`), o el código de aerolínea del plan (`SimbriefPlan.Airline`) **si el título también lo
contiene como token** (comparación por token, no por subcadena: `AVA` no casa dentro de `Avanti`).
Si no hay evidencia, `Unknown` y no se pinta la línea. Desaparecen la lista de fabricantes, la regla
de «sin dígitos» y el escaneo de tokens: ya no hay nada que excluir porque no hay nada que adivinar.
La livery por matrícula sigue retirada desde la 0.9.16 (decisión del mantenedor).

**Tests** (`AircraftLiveryTests`): los tres títulos reales no pintan; las aerolíneas de la lista sí;
`B738 AAL` sin el código en el plan no es pintura; el código del plan solo cuenta si el título lo
escribe.

### El aviso del NavMap (`TelemetryCoordinator.LookupRunwayData`)

**Síntoma.** `⚠️ NavMap: runway not found for MPTO (heading 0°)`. El emisor **sí existía**: al no
resolver la pista en el fallback de aeropuertos del toque, se escribía `Lnm_RunwayNotFound` con
`Theme.Warning`. Es el camino **LittleNavMap**, retirado: `lnm_db_path` está deprecated, los campos
de `FlightScoreData` son «optional — populated when LNM DB is configured» y `ScoringService` solo
puntúa la zona de toque si `CenterlineDeviationFt > 0`; el `heading 0°` delata que se llamaba sin
rumbo.

**Arreglo.** La línea pasa a `_cb.LogDebug` con `Theme.SecondaryText`: no se pinta con `debug_log`
apagado, no es un `⚠️` accionable y, si ocurre con un PIREP activo, sigue llegando al servidor con
`[DBG] ` (la marca explícita de la 0.9.78). No se elimina el emisor: sigue siendo útil para
diagnosticar la resolución de pista cuando se enciende el log de depuración.
## Los cuatro defectos del PIREP `YxzZxO92Qnbxlqla` (v0.9.80)

B738 SSW, MSFS 2024, MPTO→SKCG, cliente v0.9.79. Los dos primeros son criterios que disparan con el
ruido de los instrumentos; el tercero es un texto que se contradice; el cuarto, un origen mal
guardado en el log de flaps.

### Las dos bandas de tolerancia

**Síntoma.** Dos avisos en el mismo vuelo, los dos por resolución de instrumento:

```
03:38:53  ⚠️ BELOW MINIMUMS: 206 ft MSL < DA 207 ft (threshold 7 ft + 200)   ← 1 ft
03:24:14  ⚠️ APPROACH GATE: Excessive descent -1007 fpm (−5)                ← 7 fpm
```

La DA de 207 ft es el umbral de 7 ft + 200 CAT I; 206 ft son **1 ft** por debajo, o sea un escalón
del altímetro (~10 ft), y habría saltado en todos los aterrizajes. El descenso de −1.007 fpm son
**7 fpm** sobre el umbral nominal de −1.000 y costó **5 puntos**; el piloto frustró la aproximación
después, pero el disparo no era legítimo por sí mismo.

**Regla.** `Helpers/MinimumsTolerance`: la altitud se marca solo si está **más de 15 ft por debajo**
de la DA (1,5 pasos de cuantización de ~10 ft). `Helpers/ExcessiveDescentTolerance`: el umbral
nominal de −1.000 fpm no se mueve y el **efectivo es −1.050 fpm** (50 de margen). Los dos helpers
son `internal static` puros y comparan con `<` estricto: el borde exacto no cuenta.

**Qué deja de penalizar.** *Minimums Compliance*: una altura como 206 ft contra 207 ft deja de
marcar; 185 ft (22 por debajo) sigue marcando. *Stabilized Approach*: los VS entre **−1.001 y
−1.050 fpm** dejan de cobrar los 5 puntos; −1.200 sigue cobrando. **Nada más se relaja**: velocidad,
bank, pitch, gear y flaps conservan sus umbrales.

**Mensajes.** Los dos publican el umbral efectivo (`DA − 15 ft` y `−1050 fpm`) para que el registro
diga por qué cuenta o no.

**Tests.** `ApproachToleranceTests` fija los dos casos reales, una bajada real y los dos bordes; el
caso MPTO de `ApproachValidatorMinimumsTests` cambia su aserción: 333 ft contra 334 ft ya no avisa y
318 ft sí (umbral efectivo 319).

### El `⚠️` que anulaba la marca de depuración del NavMap

**Síntoma.** `03:39:12 ⚠️ NavMap: runway not found for SKCG (heading 0°)` seguía en el PIREP pese a
que la 0.9.79 había pasado `LookupRunwayData` a `_cb.LogDebug`.

**Causa raíz.** `DebugLogPolicy.IsDebug` comprueba los **prefijos protegidos** (`⚠️`, `✅`, …)
*antes* de mirar la marca explícita, a propósito: una marca mal puesta no puede tapar una
penalización. Como el texto de `Lnm_RunwayNotFound` empezaba por `⚠️`, la marca era inútil.

**Arreglo.** Los dos textos de «pista no encontrada» pierden el `⚠️` (la clave no cambia) y los dos
llamadores van a `_cb.LogDebug` con `Theme.SecondaryText`:

| Clave | Llamador | Estado |
|---|---|---|
| `Lnm_RunwayNotFound` | `TelemetryCoordinator.LookupRunwayData` (toque) | ya `LogDebug` en 0.9.79; ahora el texto sin `⚠️` deja que funcione |
| `Lnm_TakeoffRunwayNotFound` | `TelemetryCoordinator.LookupTakeoffRunwayData` (despegue) | pasa a `LogDebug` en 0.9.80 y texto sin `⚠️` |

**Los demás `Lnm_*` con `⚠️` se quedan.** `Lnm_ArrivalAirportMismatch` y `Lnm_DiversionDetected` son
eventos del vuelo; `Lnm_DistanceMismatch` marca la llegada para revisión. `Lnm_Available`,
`Lnm_NotConfigured` y `Lnm_NotFound` son información de arranque (`🗺️`) y no son de pista.

**Test.** `DebugLogPolicyTests.LosDosAvisosDePistaNoEncontrada_SeOcultanComoDepuracion` lee los dos
`.json` del repositorio: si alguien repone el `⚠️`, la prueba falla.

### El texto del Vref

**Síntoma.** `Speed 172 kts NOT evaluated — the plan's Vref (148 kt) does not look like the
aircraft's (Vref 148 kt, …)`: decía que no se parecían y enseñaba el mismo número. La omisión es
correcta —`ApproachSpeedWindow.PlanVrefExplainsSpeed`: 172 ≥ 148 + 8, otra configuración de flaps—;
el texto era el que mentía.

**Arreglo.** Texto nuevo en los dos `.json`, misma clave y mismo comportamiento: 24 kt por encima del
Vref del plan, lo que corresponde a otra configuración de flaps, y por eso no se evalúa. La
diferencia se calcula en el punto de llamada (`ctx.IAS − VrefKt`), no se escribe a mano.

### El «desde» del log de flaps

**Síntoma.** `03:36:39 75% → 87%` cuando lo último anunciado era el **62 %**, y
`03:40:47 62% → 50%` cuando lo último anunciado era el **75 %**.

**Causa raíz.** `FlapTransitionGate` guardaba el porcentaje exacto al asentarse un valor en el
**mismo detente ya anunciado**, y ese valor pasaba a ser el «desde» del cambio siguiente. 62 % y
75 % caen en la misma banda 6, así que el 75 exacto que nunca se publicó contaminaba el origen.

**Regla.** `_lastAnnouncedPercent` solo cambia al **sembrar** y al **anunciar**; el valor exacto del
candidato solo puede afinar el **destino**. Las dos líneas pasan a `62% → 87%` y `75% → 50%`. Tests
nuevos en `FlapTransitionGateTests` con las dos secuencias.

### Lo que NO se toca

**Los eventos de tren** de ese PIREP (`Gear: DOWN` a 61 ft AGL, con la palanca física en `gear up` y
el avión en tierra antes de despegar) son **comportamiento esperado**: el log publica la posición de
la palanca, y el avión ya había despegado cuando se reportó el evento. No es un fallo y no se
«arregla».

### Lo que no se pudo verificar

Los valores de las dos bandas (15 ft y 50 fpm) son una **decisión del mantenedor** tomada con la
resolución de los instrumentos y las cifras de este PIREP; no se midió una distribución de errores
sobre varios vuelos ni se re-voló el caso en vivo. El cambio de puntuación se documenta aquí y en el
CHANGELOG para que quede auditado.

---

## Instancia única, escrituras atómicas y SQLite con WAL (v1.0.8)

**El problema.** El cliente no tenía ningún `Mutex`: un segundo doble clic abría otra instancia y los
dos procesos compartían FSUIPC, `landing_log.sqlite`, `vmsOpenACars.exe.config`, `api_key.bin`, el OSD
y las voces. Los cuatro daños, en orden de gravedad: dos vuelos activos y **dos PIREP del mismo
toque**; el **registro del aterrizaje perdido en silencio** (`LandingLogService` abría sin
`busy_timeout` ni WAL y `SaveFlight` tragaba `database is locked` en el `catch` de la línea 400); la
**configuración borrada** por `ConfigBootstrap.InstallIfMissing` al copiar la plantilla en el hueco
entre el `File.Delete(config)` y el `File.Move(temp, config)` de `ConfigFileWriter` (mismo patrón en
`ApiKeyStore` sobre `api_key.bin`); y dos OSD y dos voces a la vez.

### El orden de `Program.Main`

El mutex se adquiere **lo primero**, antes de `Application.EnableVisualStyles` y sobre todo antes de
`ConfigBootstrap.InstallIfMissing`. La razón es de escritura: el perdedor no puede tocar el `.config`
ni la plantilla. Solo después, y solo si el mutex es nuestro, se crea el `EventWaitHandle` de
activación y se sigue con el arranque de siempre (configuración → login → `MainForm`).

`Helpers/SingleInstance` envuelve un `Mutex` con nombre `Local\vmsOpenACars.instance`:

- `Local\` = **sesión de Windows**, no máquina. Dos pilotos con cuentas distintas en el mismo PC
  pueden volar a la vez; el guard solo impide duplicar dentro de la misma sesión.
- `TryAcquire(TimeSpan wait, out bool acquired)` **nunca lanza**. Si no puede crear el mutex devuelve
  `false` con `acquired=false`; `Program` decide el *fail-open*.
- `AbandonedMutexException` se trata como **adquirido**: el dueño anterior murió sin `Release` y
  Windows entrega el mutex al que espera. Sin esa rama, un cuelgue sucio bloquearía todos los
  arranques siguientes.
- El mutex **no se libera a mano antes de tiempo**: Windows lo suelta al morir el proceso. `Release()`
  existe para el test y para el `finally` del cierre ordenado.

### Los dos plazos: doble clic normal y reinicio de Ajustes

`SingleInstancePolicy` separa la decisión del mutex para poder probarla sin ventanas:

| Arranque | Espera | Si no adquiere |
|---|---|---|
| Doble clic normal | **1,5 s** (`NormalWait`) | avisa a la instancia existente y **sale** |
| `--restart` (Ajustes) | **15 s** (`RestartWait`) | **arranca igual** (*fail-open*) |

La espera larga existe por una trampa verificada en `UI/Forms/SettingsForm.cs:1028-1036`: el reinicio
hacía `Process.Start(Application.ExecutablePath)` y **después** `Environment.Exit(0)`. El proceso nuevo
nace mientras el viejo todavía tiene el mutex; un «si ya existe, me voy» inmediato cerraría el proceso
nuevo y el guardado de Ajustes no se aplicaría. Ahora `SettingsForm` pasa **`--restart`** y el proceso
nuevo espera a que el viejo haga `Exit`. Si aun así se agotan los 15 s, arranca: es peor perder los
ajustes recién guardados que quedarse sin ACARS. El `Updater` relanza el `.exe` **sin argumentos**
después de matar el proceso viejo; con la espera corta sobra y no se tocó.

### Activar la ventana que ya está abierta

La primera instancia crea un `EventWaitHandle` con nombre, `Local\vmsOpenACars.activate`. Un hilo de
**fondo** de `MainForm` (`ListenForInstanceActivation`) espera el `Set()` de la segunda y hace
`BeginInvoke` sobre `RestoreFromTray`: `Show()`, `WindowState = Normal`, `Activate()`. Así la ventana
vuelve al frente incluso si estaba oculta en la bandeja. La segunda instancia solo hace `Set()` y sale.
No se usa `FindWindow` por título porque el título lleva la versión (`vmsOpenAcars v1.0.8`) y dejaría
de encontrarla en cada actualización. Todo va en `try/catch`: si el aviso falla, la segunda sale igual.

El hilo espera a que exista el handle de la ventana (`HandleCreated`) antes de `BeginInvoke`, porque se
lanza antes de `Application.Run`; y termina en `ObjectDisposedException`/`InvalidOperationException`
cuando el formulario se cierra.

### Escrituras atómicas (`Helpers/AtomicFile`)

El patrón viejo era `WriteAllText(temp)` → `File.Delete(destino)` → `File.Move(temp, destino)`. Entre
el `Delete` y el `Move` **el fichero no existe**, y eso es una ventana real para que
`ConfigBootstrap.InstallIfMissing` (que copia la plantilla solo si falta el config) pise la
configuración del piloto. `AtomicFile` centraliza la regla:

- **Destino existe** → `File.Replace(temp, destino, null)`: reemplazo atómico del sistema de ficheros,
  el destino nunca falta y conserva su identidad.
- **Destino no existe** → `File.Move(temp, destino)`.
- El temporal se escribe en la **misma carpeta** (File.Replace no cruza volúmenes) y se borra si la
  operación falla.

`ConfigFileWriter` serializa el XML a un `MemoryStream` y llama a `AtomicFile.WriteAllBytes`;
`ApiKeyStore` llama a `AtomicFile.WriteAllBytes` con el ciphertext DPAPI. Ya no hay ningún
`Delete` + `Move` en esos dos caminos.

### SQLite: `busy_timeout` y WAL (`Helpers/SqlitePragma`)

`LandingLogService.OpenConn()` y `NavDataCache.Open()` delegan en `SqlitePragma.Open`:

- La cadena lleva **`BusyTimeout=5000`**. Se comprobó con System.Data.SQLite **1.0.119** que la acepta
  (abrir una conexión y leer `PRAGMA busy_timeout` devuelve 5000); además se reafirma con
  **`PRAGMA busy_timeout=5000`** justo después de abrir, que funciona en cualquier versión.
- **`PRAGMA journal_mode=WAL`** se pide **una vez por ruta de fichero** (WAL es persistente en el
  fichero) y se recuerda en un `HashSet` con lock. El valor que devuelve el PRAGMA es el que manda.
- **Degradación sin lanzar**: en una unidad de red o sincronizada el WAL puede rechazarse; si el
  PRAGMA falla o devuelve otro modo, no se propaga ninguna excepción y la base se sigue usando con el
  modo que tenga. El registro del aterrizaje no puede perderse por intentar activar un modo que el
  sistema de ficheros no soporta.

El resultado: el segundo escritor espera hasta 5 s en vez de recibir `database is locked` al instante,
y el `catch` mudo de `SaveFlight` deja de ser la única salida.

### Tests

- `SingleInstanceTests` (5): nombre `Local\`, dos **hilos** con mutex real (el mutex de Windows es del
  hilo, un doble en memoria no probaría nada), liberación dentro del plazo, *fail-open* al agotarse
  —con plazos de milisegundos, no los 15 s reales— y `AbandonedMutexException`.
- `AtomicFileTests` (4): destino nuevo, reemplazo sin `.tmp` ni restos del viejo, bytes y UTF-8 sin
  BOM.
- `SqlitePragmaTests` (3): `journal_mode` = `wal`, `busy_timeout` = 5000, cableado real de
  `LandingLogService` y degradación en `:memory:` sin lanzar.

**Lo que no se verificó en vivo**: no se abrieron dos instancias reales del `.exe` ni se probó el
reinicio de Ajustes con la ventana abierta. La comprobación es de compilación y de tests con mutex,
ficheros y SQLite reales; el comportamiento de Windows al traer al frente una ventana de otro proceso
(`Activate`) queda pendiente de una prueba manual.

## Coordenadas del aeropuerto para validar la posición: NavData delante, phpVMS de respaldo (v1.0.22)

**El aviso.** El piloto **id 17** (X-Plane 12, 15/12/2026) veía en el ACARS
`YOU SHOULD BE AT SVTM (5.4 NM)` con el avión en **SVTM**. Las coordenadas reales del avión eran
`7.252886295, -61.523136139`; el umbral de `PositionValidator` es
`Constants.MaxValidationDistanceNM = 2.7`.

### Las dos fichas

| Fuente | `lat` | `lon` | Distancia al avión |
|---|---|---|---|
| **NavData** (`GET /airport/SVTM/`) | `7.248888969421387` | `-61.52888870239258` | **0.42 NM** |
| **phpVMS** (`GET /api/airports/SVTM`) | `7.25` | `-61.43333` | **5.35 NM** |

NavData coincide con OurAirports (7.24938, -61.52893) y Wikipedia (7.25, -61.52639): la ficha está
bien. La de phpVMS tiene una **errata de longitud** de **0.0956°** (5.69 NM de NavData) y también la
elevación mal (345 ft frente a 597 de NavData / 581 de Wikipedia). El umbral de 2.7 NM convierte una
sola cifra mala en un aviso falso.

### El viaje de ida y vuelta del dato

`ApiService.GetPilotData` → `LoadAirportCoordinates` leía `GET /api/airports/{icao}` y guardaba
`Pilot.CurrentAirportLat/Lon`. `FlightManager.ValidateSimulatorPosition` (llamada en cada actualización
de telemetría, **20 Hz**) pasaba esas coordenadas a `PositionCheckPolicy.Resolve` y de ahí a
`PositionValidator.ValidatePosition`. `NavDataClient.GetAirportInfo` ya traía `lat`/`lon` en
`NavAirportInfo`, pero se usaba para mapa, espacios aéreos, elevación y distancia de desvío, **no**
para esta validación.

### La corrección

- **`Helpers/PositionCheckPolicy.PreferBaseCoordinates`** (puro, con test): elige las coordenadas de
  NavData si son usables (`lat ∈ [-90, 90]`, `lon ∈ [-180, 180]`, no `(0, 0)`); si no, las de phpVMS;
  si ninguna, `null`. `(0, 0)` es el default de un JSON que no vino. El helper no sabe de red ni de
  WinForms.
- **`Services/NavDataClient.TryGetAirportInfo`**: lee la ficha **solo si la tarea de `_cache` ya está
  cargada** (`TaskStatus.RanToCompletion`, sin crear la tarea) y devuelve `null` si falta o falló.
  `GetAirportInfo` **espera** la carga con `GetAwaiter().GetResult()`; llamarlo desde la telemetría
  bloquearía el hilo a 20 Hz. `GetAirportInfo` se dejó como estaba.
- **`FlightManager.ValidateSimulatorPosition`**: antes de `Resolve` combina `TryGetAirportInfo` con
  `Pilot.CurrentAirportLat/Lon` mediante `PreferBaseCoordinates` y pasa a `Resolve` las elegidas como
  base. La rama del **ancla de llegada** (`_arrivalPosition`, la posición del toque) y
  `PositionValidator` no se tocan. Sin ficha cargada se comporta como antes (phpVMS).
- **`MainViewModel.Login`**: tras `SetActivePilot`, arranca `NavDataClient.PrefetchAirport` y, **solo
  con el simulador conectado**, espera como máximo ~2 s (`Task.WhenAny(Task.Run(() =>
  NavDataClient.GetAirportInfo(...)), Task.Delay(2000))`) antes de la primera validación. Si agota,
  phpVMS respalda y las actualizaciones posteriores revalidan con NavData en cuanto llegue; un
  `try/catch` impide que NavData caído tumbe o cuelgue el login. El objetivo es que la primera línea
  del registro no sea el falso `5.4 NM` del caso SVTM.
- **No se borra** la consulta a phpVMS `/api/airports/{icao}`: es el respaldo.

### El arreglo es del cliente

La ficha `GET /api/airports/SVTM` de phpVMS **sigue devolviendo -61.43333**. El ACARS ya no la usa
para validar la posición mientras NavData tenga la ficha; la ficha de phpVMS sigue siendo el respaldo
y el servidor no se ha corregido.

### Tests

`PositionCheckPolicyTests` (+6) con los datos reales del caso: NavData manda sobre phpVMS, con las
elegidas la distancia es ~0.42 NM ≤ 2.7 y con las de phpVMS ~5.35 NM > 2.7; respaldo con NavData
ausente, `(0, 0)`, fuera de rango y `null` sin ninguna coordenada usable.

**Lo que no se verificó en vivo**: el primer arranque real del piloto en SVTM con la 1.0.22 y que la
primera línea del registro deje de ser el falso `5.4 NM`; el comportamiento con NavData caído o sin
clave; y la rama de espera de 2 s de `Login` (no tiene test automatizado). La cifra 0.42/5.35 está
comprobada con los datos reales en el test, no en un vuelo nuevo.

---

## Avisos de la aerolínea (`company_notams`) — v1.1.4

**El contrato (VHOLAR, respuesta 34, 28/12/2026).** `POST /api/auth/login` (200) añade
`company_notams` con el mismo documento y el mismo orden que `GET /api/acars/company-notams`:
`version`, `generated_at`, `count` y `data[]` (`id`, `reference`, `title`, `body`, `severity`,
`starts_at`, `ends_at`, `updated_at`). El servidor filtra (`is_active`, fechas y audiencia: un aviso
«ocultar a certificados» se omite al piloto con certificación OM-A vigente de la revisión actual) y
ordena crítico → precaución → información, y dentro de cada severidad inicio más reciente primero.
El campo es **aditivo**: los clientes anteriores lo ignoran.

**Lado cliente.** `Helpers/CompanyNotamsContract` es puro y nunca lanza: `Parse`/`FromToken`,
`SeverityKey` y `VisibleAt`. El login lee el campo con su propio `try` (`AuthLoginContract.ReadCompanyNotams`):
si falta o no es un objeto válido, `CompanyNotams` queda `null` y el login sigue siendo bueno.
`CompanyNotamsService` recuerda lo que trajo el login (`RememberFromLogin`, llamado desde
`AuthService`), guarda la última copia en `%APPDATA%\vmsOpenACars\company_notams.json` y, en
arranques sin login, consulta `GET /api/acars/company-notams` con `x-api-key` (timeout 10 s). Si la
red falla, reutiliza la copia **quitando los avisos caducados**; la audiencia no se decide en el
cliente. El orden recibido no se toca y el `count` se recalcula con los avisos que de verdad hay.

**UI.** `MainForm.Shown` llama a `MainViewModel.LoadCompanyNotamsAsync()` antes de Ajustes y de las
actualizaciones, y `CompanyNotamsForm` pinta un modal con una tarjeta por aviso (severidad coloreada,
referencia, vigencia/actualización en UTC y cuerpo con desplazamiento); si la copia viene de caché,
una línea ámbar lo dice. Es lectura, no una puerta: no bloquea ningún vuelo. Además, cada aviso queda
**registrado en la pantalla del log** (`Helpers/CompanyNotamsText.LogBlock`): cabecera
`📢 [SEVERIDAD] TÍTULO`, referencia, vigencia, actualización y cuerpo. Como `UIService.AddLog` inserta
al principio del `RichTextBox`, se recorren al revés para que el resumen quede arriba y los avisos
mantengan el orden del servidor; el color sigue la severidad y la copia sin conexión va en ámbar.

**Verificación.** El 28/12/2026, `GET https://vholar.co/api/acars/company-notams` con la clave de
`App.config` respondió **200** con `version: "v1"`, `count: 1` y el aviso `OM-A REV 7 TRNG COURSE`.
El 200 del login con el campo nuevo **no** se ha ejercitado contra el servidor (hace falta la
contraseña del piloto); queda fijado con el ejemplo literal de la respuesta 34 en
`CompanyNotamsContractTests` (12 tests, con el cuerpo real del `GET` en
`Fixtures/company-notams-2026-12-28.json`). Las claves `Notams_*`/`Log_CompanyNotams*` están en los dos
idiomas (625 claves cada uno).

---

## Las dos tarjetas de la ventana (v1.1.5)

El panel **Flight Information** (fila 2, 220 px) y la tarjeta superior **OFP / FLIGHT STATUS** (fila 1,
100 px) son dos controles propios que dibujan en `OnPaint`, opacos y con doble búfer. Nada de
`BackColor = Transparent` sobre superficie pintada (misma regla que `McduKeyRenderer`).

### `Controls/FlightInfoPanel.cs`

- Cinco bloques en dos bandas (58 % / 42 %): **ENGINES**, **FLIGHT** y **FUEL** arriba; **PROGRESS**
  y **STATUS** abajo. Los anchos son proporciones del control (32/39/28 % arriba, 42/58 % abajo), sin
  coordenadas fijas.
- El arco de los relojes mide 270°: 0 % en 225°, 50 % en 360° y 100 % en 495° (`ArcAngleDeg`,
  `ArcSweepFor` de `Helpers/InstrumentGeometry`, puro y con test). La escala del motor es N1/N2 en
  jet, par % en turbohélice o RPM en pistón; el color del arco es verde estable, ámbar en marcha sin
  estabilizar y gris parado.
- Las cintas de IAS y ALT usan `TapeOffsetPx(value, centro, semiescala, semialto)`; el centro es el
  valor actual. La escala de VS aplica el mismo desplazamiento con semiescala ±2000 fpm.
- La barra de combustible pinta FOB/INI con `FuelNow/FuelInit` y marca 1000 kg (ámbar) y 500 kg
  (rojo) en la unidad del plan (en lbs se convierte el umbral).
- La escala de flaps sale de `FlapSetting.DetentLabels(familia)`/`DetentEnds(familia)`: la misma
  tabla `BandsFor` que `FlapSetting.Interpret`, sin copia (A320 `0/1+F/2/3/FULL`; 737
  `UP/1/2/5/10/15/25/30/40`; 747 y 777 `UP/1/5/10/20/25/30`). El valor va en la línea de FLAPS y la
  aguja sin texto encima. Si la familia no tiene tabla no se inventa escala: se pinta el porcentaje.
- La telemetría no da EGT, ni fuel flow, ni lectura por pata de tren: el panel no los finge; N2 y
  reversa sí, la barra de combustible es total y los tres cuadrados de tren comparten `IsGearDown`.
- **AGL en FLIGHT (aviso de landing lights)**: la fila `AGL` de la columna derecha se resalta con
  fondo **rojo** cuando hay penalización (AGL < 9.500 ft con `Landing` apagada, en cualquier fase),
  **ámbar** en descenso con AGL ≤ 10.500 ft y luces apagadas (el recordatorio del OSD), y **ámbar
  en `Enroute`** por encima de 10.000 ft con las luces todavía puestas mientras las apaga; con las
  luces encendidas en descenso o aproximación vuelve al verde normal. El texto pasa a
  `LcdBackground` sobre el resaltado. La regla es
  `Helpers/LandingLightsAglAlert.Evaluate(agl, landingLightOn, onGround, isDescent, isCruise)`
  (puro, con test) y sus constantes (`ReminderAglFt = 10.500`, `PenaltyAglFt = 9.500`,
  `CruiseAglFt = 10.000`) son las que usa `ApproachValidator`: el aviso de *scoring* y el del panel
  no pueden separarse. En tierra, sin simulador (`MainForm` pasa `onGround || !HasSimulatorData`) o
  con AGL ≤ 0 / NaN no pinta nada.

### `Controls/FlightStatusPanel.cs`

- `FlightStatusSnapshot` lleva los textos que compone `Helpers/FlightStatusCard` (puro, con test):
  `FlightLabel`, `IdentityTail`, `OriginDest`, `Procedures` y `OfpLine`; y el estado: fase,
  aire/tierra y la fila 3 (cuenta atrás o viento/OAT/ISA).
- La **cuenta atrás de salida** es la de la 1.1.4 (`_lblDepartureCdw`): visible en `Idle`/`Boarding`
  con `ScheduledOutTime`/`ScheduledOffTime`; formato `MM:SS`/`H:MM`/`+MM:SS` y semáforo ±5/±10 min en
  `FormatCountdown` y `CountdownSeverityFor`.
- `STATE` lee `fm.IsOnGround` directamente (`GROUND` ámbar / `AIRBORNE` verde / `---` sin sim).
- `WIND`, `OAT` e `ISA` salen de `RawTelemetryData`; la desviación ISA es `OAT − (15 − 0,001981 × alt)`
  con la tropopausa en 36089 ft (constantes de `GetMachString`).
- `UIService.UpdatePhase`/`UpdateAirStatus` (cableados a `OnPhaseChanged`/`OnAirStatusChanged`) piden
  `UpdateFlightInfoPanel()`, que rehace la foto y repinta; ya no tocan etiquetas.

### Ventana y filas

`mainLayout`: cabecera 46, tarjeta 100, panel de vuelo 220, Incoming porcentual (294 px en 1024×728),
botones 42 y estado 26. `Helpers/WindowFit.Fit` recorta el alto al área de trabajo (en 1366×768 son
728 px con la barra de tareas) y `ScreenFor`/`CenterInScreen` recolocan la ventana.
