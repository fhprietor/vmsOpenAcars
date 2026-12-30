# CHANGELOG — vmsOpenAcars

---

## Documentación (sin versión) — 29/12/2026

**`Docs/SETUP-ENTORNO.md` reescrito para retomar el desarrollo en otro PC con el estado real
(v1.1.6).** La versión anterior hablaba de v0.9.37 y de 688 tests. Ahora recoge: qué viaja por git
y qué no (`App.config` y `Updater/App.config`, **MSB3249** si faltan; 31 paquetes de
`packages/`), toolchain localizado con `vswhere` (VS2017 puede estar en `D:`), comandos exactos de
build Debug/Release y suite (1528/1527/1 con vstest de VS2017, 1484/1483/1 en el runner de CI),
los tres agentes con sus archivos (Codex → `AGENTS.md` raíz, Claude Code y `dsh` →
`vmsOpenACars/CLAUDE.md`), techo de 65.218 bytes, `App.config` con sus claves reales y el
`Updater/App.config` mínimo, CI de GitHub Actions, receta de captura de un panel por reflexión +
`DrawToBitmap`, flujo de commit/push (`git add -A`), publicación (`PUBLICA-RELEASE.md`) y qué
hacer al volver al equipo viejo. Se actualizan el índice `Docs/README.md` y el puntero de
`CLAUDE.md`. Añadida la sección de **Hermes Agent** en el portátil: carga `AGENTS.md` de la
raíz (`cwd` only, cap de 20.000 caracteres), `HERMES_HOME` en `%LOCALAPPDATA%\hermes`, copiar
`skills/` y credenciales por canal privado.

- Sin cambio de código ni de versión.

---

## CI (sin versión) — 29/12/2026

**Integración continua en GitHub Actions** (`.github/workflows/ci.yml`): en cada push a `master`,
PR o lanzamiento manual, en `windows-latest` con MSBuild de Visual Studio y `nuget restore
vmsOpenACars.sln` (el proyecto es `packages.config`, no SDK): crea `vmsOpenAcars/App.config` desde
`App.Release.config` y el `Updater/App.config` mínimo —sin esos dos ficheros MSBuild falla con
**MSB3249**, porque están en `.gitignore` y no viajan en el repo—, compila **Debug y Release**
(`/p:Platform="Any CPU"`, el proyecto de tests no se compila en Release) y pasa la suite con el
`vstest.console.exe` del Visual Studio del runner (se localiza con `vswhere`; rutas
`Common7\IDE\Extensions\TestPlatform` o `Common7\IDE\CommonExtensions\Microsoft\TestWindow`).
Verificado en el run [52652013931]: verde en 1m25s. El `vstest.console` del runner (VS18) cuenta
**1484 tests, 1483 passed, 1 skipped**, frente a los **1528 / 1527 / 1** del `vstest.console` de
VS2017 local: la plataforma de test nueva numera 44 casos menos (mismo resultado verde); el código
de salida decide el job. Actions en sus versiones actuales (`checkout@v7`, `setup-msbuild@v3`,
`setup-nuget@v4`, Node 24): sin los avisos de deprecación de Node 20.

- Sin cambio de código ni de versión: solo el workflow y esta entrada.

---

## Limpieza (sin versión) — 29/12/2026

**Fuera los residuos que no eran código ni reglas.** El repo trackeaba `vmsOpenAcars.txt` (540 KB
de volcado generado del código, desactualizado y con el usuario de SimBrief dentro) y
`vmsOpenAcars/.claude/settings.local.json` (allowlist de permisos de la etapa Claude Code, con
rutas de la máquina del mantenedor). Los dos se eliminan del árbol; `.gitignore` ignora desde ahora
`.claude/settings.local.json` y `.dsh-write-probe.tmp` (sonda del harness `dsh`), que se separan
de `acl-recovery/` y `dsh-acl-reports/` (ya ignorados).

- **`packages/` pasa de 41 a 33 carpetas** (unos 116 MB liberados) al borrar las que ningún
  `.csproj` referencia ni figura en `packages.config`: `EntityFramework.6.4.4` (34 MB),
  `System.Data.SqlClient.4.8.3` (36 MB), `Stub.System.Data.SQLite.Core.NetFramework.1.0.115.5`
  (32 MB), `Newtonsoft.Json.13.0.1` (11 MB), `System.Data.SQLite.EF6`/`Linq` 1.0.115.5 (1,3 MB
  cada uno) y `System.Data.SQLite`/`Core` 1.0.115.5. Las 33 restantes son las 31 entradas de
  `packages.config` más `System.Data.SQLite.Core.1.0.119.0` (56 KB homónimo del paquete de la
  config; se conserva). `packages/` no viaja en git: el cambio es de la máquina.
- Build Debug y Release y suite completa tras la limpieza: **1528 tests, 1527 pass, 0 fail,
  1 skipped** (sin cambios). Sin cambio de versión ni de binario publicado.
- `CLAUDE.md`, `Docs/SETUP-ENTORNO.md` y `Docs/DEUDA-Y-DECISIONES.md` dejan de listar
  `vmsOpenAcars.txt` como pendiente.

---

## [1.1.6] — 29/12/2026

**El AGL del panel Flight Information avisa de las landing lights con las cifras del OSD y del
scoring, no con otras.** La primera versión de este cambio usaba 1.000/1.500 ft; la regla real del
cliente está a 10.000 ft: el recordatorio del OSD salta en descenso a ≤ 10.500 ft AGL con las luces
apagadas (`ApproachValidator`) y la penalización se cobra por debajo de 9.500 ft. La fila `AGL` del
bloque FLIGHT se enciende así:

- **Rojo** (penalización): AGL < 9.500 ft con `Landing` apagada, en cualquier fase —el scoring
  cobra también en cualquier fase, `CheckViolations` no mira la fase.
- **Ámbar** (recordatorio): en descenso (`Descent`) con AGL ≤ 10.500 ft y luces apagadas, el mismo
  instante en que el OSD pide encenderlas. Al encenderlas vuelve al verde normal.
- **Ámbar en crucero**: en `Enroute` por encima de 10.000 ft AGL con las luces todavía puestas,
  mientras las apaga; apagadas se queda en normal. En ascenso no se pide apagarlas.
- Texto `LcdBackground` sobre el resaltado (contraste 9,2:1 en ámbar y 6,6:1 en rojo).

- **La regla es pura y con test**: `Helpers/LandingLightsAglAlert.Evaluate(aglFt, landingLightOn,
  onGround, isDescent, isCruise)` (puro) devuelve `None`/`Caution`/`Warning`. Sus constantes
  (`ReminderAglFt = 10.500`, `PenaltyAglFt = 9.500`, `CruiseAglFt = 10.000`) son las que usa ahora
  `ApproachValidator`, para que el panel y el scoring no puedan separarse. En tierra, sin simulador
  (`MainForm` pasa `onGround || !HasSimulatorData`), con AGL ≤ 0 o NaN → `None`.
- `MainForm.UpdateFlightInfoPanel` rellena `snap.AglAlert` con la fase (`Descent`/`Enroute`); el
  panel pinta el resaltado con `LcdAmber`/`LcdRed`.
- 7 tests en `LandingLightsAglAlertTests`: las bandas, la vuelta al normal con luces encendidas, el
  crucero, la degradación sin dato y 1 de pintado real del panel (`DrawToBitmap`: el píxel de la
  fila AGL es fondo, ámbar o rojo según el nivel).

---

## Documentación (sin versión) — 29/12/2026

**`CLAUDE.md` pasa a ser la guía de los tres agentes (Codex, Claude Code y DeepSeek Harness).**
La sección nueva «Agentes» fija quién lee qué archivo —`CLAUDE.md` para Claude Code y `dsh`,
`AGENTS.md` en la raíz para Codex, con un `CLAUDE.md` en la raíz que importa el de `vmsOpenACars/`—
y que los punteros no son fuente de verdad. Las tres reglas que ningún agente se salta (no commitear
sin que lo pidan, no commitear `App.config`, build Debug+Release y suite antes de terminar) se
repiten en `AGENTS.md`, que es lo único que Codex ve al arrancar.

- **Para hacer sitio se recortó la sección «Revisión de la ruta antes del despegue — v0.9.73»** a un
  puntero a `Docs/architecture.md`: el archivo estaba exactamente en el techo de **65.218 bytes**
  (queda en 63461 con la sección nueva, medido con `wc -c`), y pasarse trunca en silencio por el final,
  que es «Próximas áreas». El contrato (`route_warning`, `route_navlog`, `route_ack`), las cifras y
  los casos (SKR11, vuelo 863) siguen completos en `Docs/architecture.md`.
- Sin cambios de código ni de versión.

---

## [1.1.5] — 29/12/2026

**Las dos tarjetas de la ventana se pintan a mano y enseñan lo que el piloto necesita en vuelo.**
El panel Flight Information eran 30 etiquetas de texto en dos bandas (40 %/60 %) y la tarjeta superior
tres líneas de volcado del OFP con una columna de estado que compartía sitio con el cartel del
simulador. La 1.1.5 las sustituye por dos controles propios (`Controls/FlightInfoPanel` y
`Controls/FlightStatusPanel`) dibujados en `OnPaint`, opacos y con doble búfer —la piel no admite
`BackColor = Transparent` sobre superficie pintada— y devuelve altura útil a los mensajes.

- **Panel Flight Information (`Controls/FlightInfoPanel`, 220 px)**: cinco bloques en dos bandas —
  **ENGINES** (dos arcos de 270° con aguja y valor digital: N1 en jet, par % en turbohélice, RPM en
  pistón; N2 y reversa debajo), **FLIGHT** (cintas de IAS y ALT, escala de VS y GS/MACH/AGL/QNH/CRZ/A-P),
  **FUEL** (barra de nivel con marcas de 1000 kg ámbar y 500 kg rojo, FOB/USO/INI), **PROGRESS**
  (barra de ruta con SKBO→SKRG, DIST/REST/ETA/T/A) y **STATUS** (tren con 3 cuadrados, **escala de
  flaps según la familia del avión**, SPOIL/A-BRK y 5 luces como LEDs). El A/P sale **una sola vez**
  (en FLIGHT), no duplicado bajo los flaps.
  - **La escala de flaps sale de la familia del avión** (`FlapSetting.DetentLabels`/`DetentEnds`, del
    mismo `BandsFor` que ya usaba el cliente): A320 `0/1+F/2/3/FULL`, 737 `UP/1/2/5/10/15/25/30/40`,
    747 `UP/1/5/10/20/25/30`, 777 `UP/1/5/15/20/25/30`. El valor va en la línea de FLAPS (`FLAPS 3`) y
    la aguja sin texto encima: antes, con flaps a 0, «0 %» caía encima de «FLAPS» (solape visto en la
    captura de prueba).
  - La geometría (arco de 270°: 0 % a 225°, 50 % en 360°, 100 % en 495°) vive en
    `Helpers/InstrumentGeometry`, puro y con test.
  - Se retiraron las 26 etiquetas y los 252 renglones de helpers de tarjetas que quedaban muertos.
- **Tarjeta superior `OFP / FLIGHT STATUS` (`Controls/FlightStatusPanel`, fila 118 → 100 px)**:
  - Izquierda: identidad `VHR9247 · A20N · HK-5002 · CI 20`; ruta `SKBO 09 → SKRG 27   SID ARSK2B
    STAR MQU3A   ALTN SKAR`; OFP `BLOCK 6800 kg   TRIP 5100 kg   ZFW 61.0 t   Vref 138 kt
    AVG WIND 270/045`. Las pistas, SID/STAR, alterno, ZFW y Vref existían en el plan y no se veían
    en la ventana (solo se usaban para el mapa o el PIREP).
  - Derecha: `PHASE` (sin PIREP, SIM READY / NO SIM como antes), `STATE` (GROUND / AIRBORNE leído de
    `IsOnGround`), y fila 3: `WIND 210/12  OAT 12°C  ISA +3` en vuelo o la **cuenta atrás de salida
    de la 1.1.4** (`ETD 05:20`) en `Idle`/`Boarding`, con los mismos umbrales de color (±5 y ±10 min).
  - La desviación ISA se calcula con la atmósfera estándar del propio proyecto (15 °C y 0,001981 °C/ft,
    tropopausa 36089 ft; constantes de `GetMachString`). Formato de líneas, unidades kg/lb, ZFW en
    toneladas y cuenta atrás en `Helpers/FlightStatusCard` (puro, con test).
  - Los 10 campos viejos (`lblPhase`, `lblAir`, `_lblFmaPlanLine1..3`, `_lblDepartureCdw`,
    `_lastRenderedPlan` y los muertos `_lblFlightNo`/`_lblDepArr`/`_lblAircraft`) se retiraron.
    `UIService.UpdatePhase`/`UpdateAirStatus` siguen cableados a `OnPhaseChanged`/`OnAirStatusChanged`
    y ahora piden refresco de la tarjeta. **Errata de la propuesta**: el «GROUND» no estaba fijo —
    lo movía `UIService` por fase—; el control nuevo lee `IsOnGround` directamente.
- **Ventana más alta para el piloto en pantallas de 768 px** (`Helpers/WindowFit`): la ventana pedía
  768 px de alto en un escritorio de 1366×768 cuya área de trabajo es 728 px (barra de tareas de
  ~40 px) y la barra de estado quedaba **oculta bajo la tarea**. `WindowFit.Fit` recorta el tamaño al
  área de trabajo (nunca por debajo del mínimo) y recoloca; `ScreenFor` elige la pantalla con más
  solape para las bounds restauradas.
- **Cabecera y barra de botones más compactas**: cabecera 60 → 46 px (logo 40 → 32, título 16 → 12 pt,
  subtítulo 12 → 9 pt, teclas 40 → 32, padding 10 → 6) y barra 50 → 42 px (`ButtonHeight` 34 → 30).
  Fijas: 46 + 100 + 220 + 42 + 26 = **434 px**; los 18 px que devuelve la tarjeta superior y los 14+8
  de cabecera/barra van a `INCOMING MSG`, que pasa de 276 a **294 px** en la ventana de 1024×728.
- **Tests**: 29 nuevos — `InstrumentGeometryTests` (6), `FlapDetentScaleTests` (5), `WindowFitTests` (7)
  y `FlightStatusCardTests` (11): 1492 → **1521** (1520 + 1 omitida). Build y suite en verde; el panel
  de vuelo y la tarjeta se verificaron con arneses de render temporales (imágenes fuera del repo).

## [1.1.4] — 28/12/2026

**Avisos de la aerolínea (`company_notams`) desde el servidor (VHOLAR, respuesta 34 del
28/12/2026).** El login exitoso (`POST /api/auth/login`, 200) añade el documento `company_notams`
—el mismo que `GET /api/acars/company-notams`: `version`, `generated_at`, `count`, `data`— y el
cliente lo recibe, lo pinta y lo reutiliza sin conexión. Antes de esta versión el cliente **no
leía** el campo ni consultaba el endpoint: los avisos de la aerolínea se perdían.

- **Lectura aditiva en el login.** `AuthLoginContract` lee `company_notams` con su propio `try`:
  si el campo falta (servidor anterior), no es un objeto o llega ilegible, `CompanyNotams = null` y
  el login sigue siendo bueno. Un aviso nunca puede dejar al piloto sin entrar.
- **Contrato puro** (`Helpers/CompanyNotamsContract`): `Parse`/`FromToken`, fechas a UTC con el
  `Z` del contrato, `count` recalculado con los avisos que de verdad hay, y
  `SeverityKey` (`critical` → `Notams_SeverityCritical`, `warning`/`caution` →
  `Notams_SeverityWarning`, resto → `Notams_SeverityInfo`). **No reordena**: el orden
  crítico → precaución → información y, dentro de cada severidad, inicio más reciente primero lo
  garantiza el servidor y se conserva tal cual.
- **Arranques sin login** (`Services/CompanyNotamsService`): `GET /api/acars/company-notams` con
  `x-api-key`, timeout 10 s, **nunca lanza**. Si no contesta, reutiliza la última copia guardada en
  `%APPDATA%\vmsOpenAcars\company_notams.json` y le quita los avisos caducados (`starts_at` vacío o
  cumplido, `ends_at` vacío o futuro). La audiencia «ocultar a certificados» no se decide en el
  cliente: se consulta al servidor en cada arranque y la copia es solo el respaldo sin red.
- **Lo que trajo el login manda en ese arranque** (`CompanyNotamsService.RememberFromLogin` desde
  `AuthService`): el servidor acaba de aplicar filtro y orden y no se vuelve a preguntar lo mismo.
  La copia se guarda también para el siguiente arranque.
- **Ventana** (`UI/Forms/CompanyNotamsForm`): un único modal al arrancar la ventana principal (antes
  de Ajustes y de las actualizaciones), con cabecera de severidad por color, referencia, vigencia y
  actualización en UTC, cuerpo con desplazamiento y botón de cierre; si es copia de caché, un aviso
  ámbar lo dice. **Con la piel de la aplicación**: barra de título propia y arrastrable (sin la
  barra gris de Windows), contenido en una pantalla `McduDisplayPanel` y el cierre en una tecla
  `McduKeyButton`, como el `EcamDialog`. No bloquea ni condiciona ningún vuelo: es lectura, no una
  puerta.
- **También en la pantalla del log** (`Helpers/CompanyNotamsText` y `MainViewModel`): cada aviso se
  registra completo en el log visible —cabecera `📢 [SEVERIDAD] TÍTULO`, referencia, vigencia,
  actualización y cuerpo—, no solo el contador. Se inserta en orden inverso porque
  `UIService.AddLog` escribe al principio del `RichTextBox`: el resultado final queda con el resumen
  arriba y los avisos en el orden del servidor (crítico → precaución → información). El color de la
  línea sigue la severidad y la copia sin conexión va en ámbar. Así el piloto puede releer los avisos
  sin el modal delante y el registro conserva el texto recibido.
- **Verificado en vivo el 28/12/2026**: `GET https://vholar.co/api/acars/company-notams` con la
  clave de `App.config` devolvió **200**, `version: "v1"`, `count: 1`, aviso `OM-A REV 7 TRNG
  COURSE` (severity `info`, `ends_at: 2027-03-31T23:59:00Z`). **No verificado**: el 200 del login
  con el campo nuevo (hace falta la contraseña del piloto; queda fijado por los tests del contrato
  con el ejemplo literal de la respuesta 34).
- **Idiomas**: claves nuevas `Notams_*` y `Log_CompanyNotam*` en `es.json`/`en.json` (625 claves
  cada uno). Tests nuevos: `CompanyNotamsContractTests` (12), que incluyen el login con y sin el
  campo, el cuerpo real del `GET` del 28/12/2026 (`Fixtures/company-notams-2026-12-28.json`) y el
  bloque que se registra en el log. Suite: **1.492** (1 omitido).

## [1.1.3] — 27/12/2026

**Marca de espacio aéreo restringido dentro del procedimiento planificado (PIREP `NnBoVyqDoQrenRwO`,
VHR5555 SKCG→SKCC del 26/12/2026).** El piloto voló la STAR `DIMI2F` (RWY 16) a los mínimos
publicados y el PIREP quedó marcado `RESTRICTED SKR50`. NavData no está mal —SKR50 es GND–18.000 ft
y su polígono es el del AIP— y el piloto no bajó de más: la STAR nace **7,67 NM dentro** de SKR50 y
cruza su borde al **82 %** de la pierna DIMIL→CC805 (8.3639,-72.9476). Reproducido con las posiciones
del ACARS y la cache NavData:

- **La marca en vuelo.** El ACARS entró en el polígono a las 16:08:01 a 22.323 ft, cruzó 18.000 ft
  dentro a las ~16:10:05 (8.5135,-73.2702, sobre la pierna de entrada ELB→DIMIL) y salió a las
  ~16:13:39 (8.3636,-72.9465) a ~11.244 ft: **3 min 35 s** en SKR50 por debajo del techo. En los
  fixes: DIMIL 14.993 (+13.000 como mínimo), CC805 10.611 (+10.000), CC804 8.905 (+8.000),
  CC803 6.024 (+6.000), CC422 4.991, CC808 4.503, CC801 3.728, CC415 3.280 — en o por encima de los
  mínimos `+` de la carta. El prefile ya había avisado: `route_warning` SKR50, GND–18000ft AGL,
  tramo CC804–CC803, y el piloto lo acusó (`route_ack = 1`).
- **La regla nueva (`Helpers/ProcedureCorridor`).** Si el punto cae a **≤ 5 NM** de la traza del SID
  o de la STAR del navlog (`Trail` = fixes del procedimiento + el fix de entrada; el SID arranca en
  el aeródromo), `LogBoundedAirspace` **sigue avisando** (registro y OSD) pero **no llama a
  `RegisterAirspaceViolation`**: el PIREP no se manda a revisión por una entrada que el procedimiento
  manda sobrevolar. Fuera del corredor se marca igual (VULNO, a 11,77 NM, y CC423, a 6,83, siguen
  marcando). Sin plan, sin navlog o sin procedimiento resuelto no se suprime nada.
- **Resolución del procedimiento.** `ProcedureCorridor.ResolveProcedure` es la que usaba
  `ProcedureRestrictionTracker` (pista o `ALL`, más fixes coincidentes): se comparte, no se duplica.
  La comprobación usa `_flightManager.ActivePlan` y la posición de `_fsuipc` en el momento del aviso.
- **Lo que no cambia**: el aviso de ruta del prefile y `route_ack`; el aviso en OSD y registro; la
  puntuación (los 17 criterios no incluyen espacio aéreo; el 74 del PIREP era de landing rate −485
  y el resto); y la regla de `Danger`.
- **El prefile también usa el corredor (phpVMS, respuesta 33 §3).** Si el cruce que denuncia el aviso
  de ruta cae dentro del corredor del SID/STAR planificado —el tramo del aviso localizado en el navlog
  y alguna de sus muestras dentro de la zona a ≤ 5 NM de la traza—, `ReviewRouteBeforeConnectAsync`
  registra `Log_RouteWarningInProcedure` y **sigue sin la ventana de «RUTA REVISADA» ni `route_ack`**.
  Fuera del corredor, la ventana bloqueante de siempre. El campo `route_warning` del servidor sigue
  igual y sigue siendo verdad (phpVMS no lo toca). En VHR5555 el aviso era `CC804–CC803` (CC803 a
  0,12 NM dentro) y ahora es informativo. La localización gana la clave `Log_RouteWarningInProcedure`
  (es/en, 610 claves); `IsWarningInProcedure`/`IsWarningInTrails` degradan a `false` sin plan, zona,
  tramo o waypoints (comportamiento de siempre).
- **Respuesta de phpVMS (33, 27/12/2026) guardada**: `restricted_airspace` manda el PIREP a PENDING
  sin tocar la nota, el PIREP `NnBoVyqDoQrenRwO` ya se aceptó el 26/12 (VHR035), y la etiqueta
  `AGL` de SKR50 y el ciclo 2612 vencido los trasladan a NavData. Doc en `Docs/RESPUESTA-PHPVMS-33-…`.

Tests: `ProcedureCorridorTests` (6, datos reales de SkCC y del navlog de SKRG→SKBQ). Suite: **1.477**.
Detalle de la regla en `Docs/architecture.md` → "El corredor del procedimiento planificado".

## [1.1.2] — 19/12/2026

**Guía de rodaje: cuatro avisos falsos en el rodaje real de VHR4908 (SKBO, PIREP `MYbdxdJ5NGnWNbOQ`,
20/12/2026 00:22–00:34 UTC, 117 muestras de `TXI`).** El piloto oyó «aproximando pista 14L» rodando
por `N` antes de cruzar `A`, «gire a la izquierda» hacia `A3` —que está a la derecha—, el hold-short de
`A3` solo al sobrepasarlo y «fuera de ruta, vuelve a K» cuando el ATC lo mandó a `N` con el plan
`K P A A3`. Reproducido sobre los **segmentos y puntos de espera reales de SKBO** (caché NavData
AIRAC 2612) y las posiciones/rumbos del ACARS:

- **Hold-short de otra calle (00:27:36).** El avión iba por `N` (4.70391,-74.14438, rumbo 38°) hacia
  el cruce con `A`; el nodo `D` de la 14L (4.704394,-74.143143, **204 m del eje** de la 14L/32R y
  **1,4 km del umbral**) entraba en el cono de morro a **147 m** con el filtro de pista, el radio de
  200 m y los 45°: `HoldShortSelector.Select` no miraba si el punto estaba en la calle del avión.
  Ahora `Select` recibe la calle activa y las calles (`NavTaxiway`) y exige que el nodo esté **a
  ≤ 45 m del eje de la calle activa** (`TouchesTaxiway`). No se usa el nombre de `taxiways` porque el
  `K1` de la 14R lista `K1` y el avión llega por `V`, que toca el nodo (4.710662,-74.168892): el test
  `OnV_ArrivingTo14R_TheK1HoldShort_IsNotLost` lo protege. Sin calle activa/calles no se filtra
  (degradar sin datos), así que la repetición de `MNjR664PBAr25RbD` en `RaasReplayTests` no cambia.
- **Lado del giro (00:31:20).** `TaxiGraph.SegmentBearing` devuelve la orientación en la que NavData
  guardó el tramo, no la marcha: el tramo de `A` que llega al cruce con `A3` (4.710883,-74.152122)
  está en **127,5°** y el avión subía en **306,8°**; `A3` está en **338,3°**. El cálculo salía −149°
  (izquierda) y el giro real es +32° (derecha). `SegmentBearingToward` (tramo de la calle en el avión,
  orientado al cruce) y `SegmentBearingAway` (tramo que toca el cruce, orientado al salir) sustituyen
  a `SegmentBearing` en `RaasAdvisor.ResolveGuidance`.
- **La banda «aproximando» se guarda por punto de espera, no por pista (00:31:36–00:32:58).** La
  clave de `_holdShortStage` era `hs:14L`, así que el «aproximando» del nodo `D` (misma pista) gastaba
  la banda del nodo del umbral `A3`: al llegar a A3 ya no sonaba «aproximando» y solo quedaba el
  «alto» a 40 m —el piloto paró a **87 m** del nodo y no oyó nada parado—. `Inputs.HoldShortKey`
  (lat,lon, lo pone `NavDataService.FindHoldingPoint` en `HoldingPoint.Key`) identifica el nodo; con
  la clave por pista el aviso del nodo A3 quedaba silenciado.
- **«Fuera de ruta» nombra la calle siguiente del plan (00:26:53).** `ResolveGuidance` apuntaba
  siempre a `plan.Names[0]`: con el plan `K P A A3` y el avión en `N` a 4.70255,-74.14543 el aviso
  mandaba a `K` —la salida, a más de 600 m— cuando la siguiente calle del plan era `A` (el cruce N/A
  a 340 m; su tramo más cercano, a 98 m). Ahora recibe `lastOnRouteIndex` (última calle del plan por
  la que estuvo el avión; lo mantiene `TelemetryCoordinator._raasLastRouteIndex`) y nombra la
  siguiente; sin progreso conocido se queda la primera, como fijaba el caso LMML.

Tests: `TaxiGuidanceVhr4908Tests` (7, con los segmentos, nodos y posiciones reales del vuelo).
Suite **1.471** (1.470 pasan, 1 se omite sola); build Debug y Release. No cambia el scoring; el PIREP
de VHR4908 ya presentado no se modifica.

---

## [1.1.1] — 19/12/2026

**Aproximación circular y proxy móvil local (fase 1).** La aproximación circular deja de medirse con
la compuerta de recta; además, el ACARS estrena el proxy local de solo lectura para la app Android
**FDA-ACARS Mobile** y su prototipo. phpVMS publicó en la revisión `2026-12-19.1` los cinco campos
del modo circular en `stabilized.params` (Respuesta 32), verificados en el cable el 19/12/2026
(`GET /api/acars/parameters` 200, 3.056 bytes, 16 claves; 400 / 30 / 30 / 1500 / 10). El servidor ya
está listo; esto es el lado del cliente.

En una circular/visual el avión se aproxima a una pista y aterriza otra: al cruzar la compuerta de
recta (1.000 ft jets / 500 ligeros) puede llevar más de 30° fuera del eje de la pista de aterrizaje y
estar todavía maniobrando. El criterio anterior aplicaba ahí velocidad, descenso y alabeo de final
(15° en jets), tres cosas que no describen un círculo; la referencia (AC 120-71B) admite 30° de
alabeo y ni la velocidad ni la tasa de descenso tienen una ventana de final para esa maniobra.

- **Detección**: más de `circling_axis_deg` (30°) entre el rumbo verdadero del avión y el eje
  verdadero de la **pista de aterrizaje del OFP** (`DestinationRunway`; sin pista no se detecta).
  Se mide en la banda de `circling_detect_agl_ft` (1.500 ft) a la compuerta de recta, la desviación
  debe sostenerse `circling_detect_dwell_s` (10 s) y se **confirma al cruzar** la compuerta de recta:
  si ya alineó (procedure turn, vector) sigue siendo una recta.
- **Veto**: solo si el METAR del destino (el de `MetarService`, el mismo que pinta la UI) es
  explícitamente `IMC`; `MVMC` y `Unknown` no vetan. Si el avión va a un aeropuerto distinto del
  planificado (desvío) no se concede: el eje del OFP no significa nada allí.
- **Efecto**: compuerta `gate_agl_circling_ft` (**400 ft**), alabeo máximo `circling_bank_max_deg`
  (**30°**) para todas las clases y **aunque no haya ILS**; se evalúan cabeceo, tren y flaps con sus
  límites actuales. **No** se evalúan velocidad ni tasa de descenso. Reset en go-around.
- **Parámetros**: `AcarsParamsPolicy.Stabilized` lee los cinco campos (los defaults de compilación
  son 400 / 30 / 30 / 1500 / 10) y degrada valores absurdos; `AcarsParameters.KnownParams` los
  conoce, así que una revisión sin ellos (la fixture `2026-12-07`) sigue usando los defaults.
- **Log**: entrada `🔄 COMPUERTA: MODO CIRCULAR` con ángulo, pista, altura, METAR y compuerta; veredicto
  propio que dice que velocidad y descenso no se evaluaron. El log de banqueo publica el límite
  aplicado (antes decía siempre «> 7°», que no era el de ninguna clase).
- **Implementación**: `Helpers/CirclingApproachGate.cs` (helper puro y tracker con reloj inyectado),
  `ApproachValidator.CheckStabilizedApproachGate` (confirma en la compuerta de recta y evalúa a 400),
  `FlightManager.SyncPlannedLandingRunway` + `NavDataClient.TryGetRunways` (eje sin bloquear la
  telemetría) y `MainViewModel.DestinationMetarCondition`.
- **Verificación**: fixture nueva `Fixtures/acars-parameters-2026-12-19.json` (cuerpo literal del
  cable), `CirclingApproachGateTests`, `CirclingApproachValidatorTests` y los nuevos casos de
  `AcarsParamsPolicyTests`. Suite **1.464** (1.463 pasan, 1 se omite sola); build Debug y Release.
  La compuerta de recta no cambia.

**Proxy móvil local (fase 1) y prototipo Android.** El ACARS puede exponer en la LAN, **solo si el
piloto lo enciende en Ajustes**, un servidor HTTPS/WSS de solo lectura para la app Android
`FdaAcarsMobile`: `health`, `pair`, `status`, `telemetry`, `flight` y `stream` WebSocket. El
emparejamiento es con QR de un solo uso (caduca a los 5 minutos) y huella SHA-256 del certificado;
el certificado autofirmado se genera por instalación y el `device_token` se guarda solo como hash y
se puede revocar. Apagado por defecto y ausente del `.config`; no se expone `vms_api_key`, ni rutas
locales, ni `landing_log.sqlite`; no hay comandos ni escritura. El servidor y los adaptadores viven
en `Services/MobileProxy` y `Models/Mobile`, el formulario en `MobileProxyForm` y el prototipo
Android en `Android/FdaAcarsMobile`; añade QRCoder 1.4.3. Probado en un teléfono Android 17 el
18/12/2026; falta guardar una traza de vuelo real para el replay (fase 2 pendiente: `plan`, logs,
iOS). Tests: `MobileProxyServerTests` y `MobileTelemetryContractTests` con la captura real de VHR640.

---

## [1.1.0] — 18/12/2026

**La aplicación se presenta como `FDA-ACARS`.** La marca visible se separa del nombre técnico:
`MainTitle` ya decía `FDA-ACARS` desde hace tiempo, pero el resto de pantallas, diálogos y registros
seguía mezclando `vmsOpenAcars`/`vmsOpenACars` y `ACARS` a secas.

- **Visible**: títulos de `MainForm` (`FDA-ACARS — Flight Deck`), `MapForm` (`FDA-ACARS — MAP`),
  `FlightPlannerForm` (`FDA-ACARS — Flight Planner`) y `ProgressForm` (`Actualizando FDA-ACARS`);
  bandeja y globo; login; confirmación de salida; diálogos de error, SQLite, mapa, OFP, SimLink y
  actualización; `AcarsStatus`/`AcarsCore`; nota de scoring del OSD; cabecera del aterrizaje; log de
  arranque (`FDA-ACARS v1.1.0`), OSD (`FDA-ACARS ACTIVE`) y `PirepBuilder` (`FDA-ACARS Report`). Se
  cambian unos 17 valores por idioma y ~20 literales de código; las claves de idioma no se renombran.
- **Metadatos**: `AssemblyTitle`, `AssemblyProduct` y `AssemblyDescription` pasan a `FDA-ACARS`;
  `AssemblyCompany` se queda en `vmsOpenAcars` por decisión del mantenedor.
- **Se conserva el nombre técnico**: repo/solución/proyectos, namespaces, `vmsOpenAcars.exe`,
  `vmsOpenACars.exe.config`, `App.Release.config`, `%APPDATA%\vmsOpenACars`, mutex/evento de
  instancia única, carpetas temporales, nombres de recursos, URL de actualización y asset del zip.
  El aviso de configuración menciona el nombre real del archivo (`vmsOpenACars.exe.config`).
- **No se toca lo que phpVMS usa como procedencia/auditoría**: `source_name` del PIREP/landing
  (`vmsOpenACars/<versión>`), `source` de posiciones/logs, `User-Agent` de NavData (phpVMS lo pide
  para auditar quién solicita el sobre), el salt/AAD de `NavDataCipher` y `TaxiRouteObservation.name`.
  La URL del repo en el mensaje de actualización sigue siendo `github.com/fhprietor/vmsOpenACars`.
- **Documentación vigente**: `BRIEFING.md`, `PRIMEROS_PASOS.md`, `GUIA-PILOTO-PRIMEROS-PASOS.md`,
  `PRESENTACION-PILOTOS.md`, `ADMIN-PARAMETROS-PANTALLAS.md`, `PUBLICA-RELEASE.md` (título de la
  release) y `README.md` pasan a `FDA-ACARS`. Los changelogs anteriores, `architecture.md` (salvo
  la sección nueva), las notas históricas y las respuestas ya enviadas **no se reescriben**: ahí
  `vmsOpenAcars` es el nombre técnico o el registro de esa fecha.
- **Sin cambios de scoring ni de telemetría**; suite **1423** (1422 pasan, 1 se omite sola).

---

## [1.0.24] — 16/12/2026

**Tres falsos positivos del vuelo real VHR640 (`MKal0Z40olvm8ayq`, B777F, MPTO→SKBO,
`vmsOpenACars/1.0.23`)**: un flap 15 que no existió, spoilers de alabeo anunciados como
speedbrake y una penalización de STD con el avión ya en STD.

- **`Flaps: 5 → 15` sin llegar a 15.** A las 11:40:51 el registro dijo `0 → 5` y a las 11:41:03
  `5 → 15`, pero el mando solo llegó a 5. `FlapsLabel` se decidía con `DecodeFlapsByFamily` sobre
  el **porcentaje** del mando (`0x0BDC`): el detente 5 del 777 cae junto al umbral 5460/16383
  (33,3 %) y el addon lo publicó por encima, así que se llamó 15. El detente real (`0x0BFC`,
  notch 2) ya se leía. **`FlapSetting.ShortLabelForDetent`** dando prioridad al notch y
  `ReadFlaps` usándolo; sin notch válido o sin tabla para la familia se conserva el decoder por
  porcentaje. Y `FlapChangePolicy` impide que el portero por bandas anuncie el mismo rótulo dos
   veces cuando cruza una frontera sin cambiar de detente (`5 → 5`); con el notch 2 del 777, el
   mando en 5 es el mismo detente antes y después. La 1.0.23 no creó el fallo: lo hizo visible al
   publicar la etiqueta.
- **Cuatro `Spoilers: DEPLOYED` en el ascenso sin tocar el speedbrake.** El cliente leía solo la
  superficie **derecha** (`0x0BD8`) y llamaba desplegado a todo lo que pasara del 10 %; el 777
  usa los flight spoilers para el alabeo y los eventos caían en virajes. Ahora
  `SpoilersPosition.IsDeployed(handle, left, right)` exige el **mando** (`0x0BD0`), **las dos
  superficies** o que la derecha vaya al **90 %** (el automático de la toma, que va al 100 %);
  una sola superficie por debajo de ese 90 % ya no es un despliegue. El porcentaje del bloque del
  toque sigue saliendo de `0x0BD8`. `SpoilerlessAircraft` sigue forzando cero en el ATR.
- **STD a ~17.500 ft y −5 a 19.000 ft.** La línea de las 11:56:31 fue
  `STD | Avión: 1007 hPa  STD: 1013 hPa  Δ6 hPa`; el avión ya iba en STD, pero `0x0330`
  (Kohlsman) seguía publicando el QNH de MPTO. `StandardPressure.IsApplied` compara la **lectura
  del altímetro** (`0x3324`, indicada) con la **altitud de presión** (`0x34B0`, doble en metros):
  en STD coinciden; con QNH 1007 la indicada va ~180 ft por encima de la de presión. Se admite
  hasta 60 ft (los 2 hPa del criterio) y `CheckStdPressure` registra el éxito con
  `(STD por altitud de presión)` en vez de cobrar. Sin dato (`0`/`NaN`/infinito) no se afirma
  nada y manda el Kohlsman de siempre. La penalización ya grabada en el PIREP VHR640 no se
  retira.
- **Tests**: `FlapSettingTests` (rótulo corto del notch), `SpoilersPositionTests` (alabeo de una
  superficie, mando del speedbrake y automático de la toma) y `StandardPressureTests`
  (indicada = presión, QNH 1007 y sin dato). Suite **1423** (1422 pasan, 1 se omite sola).

---

## [1.0.23] — 15/12/2026

**Los detentes del 777 no salían en el registro y el paso 25→30 se perdía.** El PIREP real
`37GLbJaaaar1OLZY` (VHR649, SKCL→MPTO, B777F `N676VH`, MSFS 2024, `vmsOpenACars/1.0.21`, nota 99)
mostraba `Flaps: 0% → 17% → 33% → 50% → 67% → 83% → 100%`. Las marcas del 777 son UP/1/5/15/20/25/30
y el mapeo es correcto, pero el registro publica el porcentaje del mando (sextos del recorrido) y no
la marca. Además, la secuencia de aproximación termina en `67% → 83%` (20→25) y la siguiente
referencia es el toque con `Flaps: 100%` (30): **falta `83% → 100%`**.

- **Por qué no salía la marca**: `TelemetryCoordinator.OnFlapsChanged` recibía solo porcentajes y
  `Log_FlapsChanged` era `{0}% → {1}%`. `FlapsLabel` (el rótulo del panel) ya se decodifica por
  familia, pero el registro no lo usaba.
- **Por qué se perdía el 25→30**: `FlapTransitionGate` agrupa con `FlapsScale.BandKey`. La última
  banda iba de 78 % a 100 %: **83,3 % y 100 % caían en la misma** (banda 7). Se añade la **banda 8**
  (corte en 92 %): 83,3 y 87,5 quedan en la 7 y el 100 % pasa a la 8. La banda del temblor no se
  toca (62/75 % siguen juntas en la 6). Corrige también el 30→40 del 737.
- **Por qué el aterrizaje decía `FLAPS 100%`**: los datos del aterrizaje traían `flaps_index: 6`
  (el detente real, 30) pero `flaps_label: null`. `FlapSetting` recibía la familia de
  `AircraftIcao`, que en este vuelo quedó en `????` (el log de arranque no tiene línea `📋 ICAO`,
  solo `✈️ 777F`): el simulador no publicó el tipo ATC y el extractor de identidad no reconocía
  `777F` (solo buscaba `777-`). El panel resolvía `Boeing777` por el título; `FlapSetting` no.
  `FlapSetting.ResolveFamily` resuelve ahora con respaldo en `AircraftTypeMatch.VariantFromText`
  (`777F` → `B77F`) y `FlapTrackSummary`/`LandingUploadPayload`/las ventanas lo usan. El `notes` y
  `flaps_label` pasan a `FLAPS 30`.
- **Líneas de flaps**: `Log_FlapsChanged` pasa a `{0} → {1}` con las marcas (`1 → 5`, `25 → 30`);
  `Log_TakeoffFlaps` y `Log_TouchdownFlapsSpoilers` usan `FlapsLabel`. Con familia desconocida se
  sigue viendo el porcentaje con `%`.
- **No cambia la nota**: 99 = 100 − 3 (línea central) − 3 (zona de toque) + 5 (motor único); los
  flaps no puntúan en la puerta de 1.000 ft.
- **Tests**: `FlapsScaleTests` (banda 8), `FlapTransitionGateTests` (83,3→100 se anuncia),
  `FlapSettingTests` (título `777F` y detente 6 → `FLAPS 30`), `FlapTrackSummaryTests` (toma 30 con
  familia del título). Suite **1413** (1412 pasan, 1 se omite sola).

---

## [1.0.22] — 15/12/2026

**El aviso falso `YOU SHOULD BE AT SVTM (5.4 NM)` con el avión en el campo venía de la ficha de
phpVMS, no del avión.** La validación de posición usaba las coordenadas que da
`GET /api/airports/SVTM`; NavData ya tenía la ficha correcta y se ignoraba para esa comprobación.

- **Causa raíz y cifras** (piloto **id 17**, X-Plane 12, 15/12/2026): el avión estaba en
  `7.252886295, -61.523136139`. **phpVMS** publicaba `lat = 7.25, lon = -61.43333` → **5.35 NM**
  del avión; **NavData** (`GET /airport/SVTM/`) publicaba
  `7.248888969421387, -61.52888870239258` → **0.42 NM**, coherente con OurAirports y Wikipedia
  (7.24938/-61.52893 y 7.25/-61.52639). La longitud de phpVMS está desfasada **0.0956°** (5.69 NM
  de NavData); su elevación también (345 ft frente a 597 de NavData / 581 de Wikipedia). El umbral
  es `MaxValidationDistanceNM = 2.7`, así que una sola cifra mala dispara el aviso.
- **El dato va y vuelve**: el ACARS pedía la ficha a phpVMS (`ApiService.LoadAirportCoordinates`,
  dentro de `GetPilotData`) y guardaba `Pilot.CurrentAirportLat/Lon`; `FlightManager.ValidateSimulatorPosition`
  las pasaba a `PositionCheckPolicy.Resolve` → `PositionValidator.ValidatePosition`. NavData traía
  `lat`/`lon` en `NavAirportInfo` pero solo se usaba para mapa, espacios aéreos, elevación y
  distancia de desvío.
- **NavData como origen, phpVMS como respaldo**: `PositionCheckPolicy.PreferBaseCoordinates`
  (helper puro con test) elige las coordenadas de NavData si son usables (lat [-90,90], lon
  [-180,180], no `(0,0)`) y si no las de phpVMS; `(0,0)` es el default de un JSON que no vino.
  `NavDataClient.TryGetAirportInfo` lee la ficha **solo si la tarea ya está cargada** y nunca
  bloquea: la validación corre a **20 Hz** en la telemetría y `GetAirportInfo` esperaría la red.
  Sin ficha cargada se comporta como antes. La rama del ancla de llegada y `PositionValidator` no
  se tocan; la consulta a phpVMS `/api/airports/{icao}` se conserva como respaldo.
- **El primer aviso ya no sale falso**: tras `SetActivePilot`, `MainViewModel.Login` arranca
  `NavDataClient.PrefetchAirport` y, **solo con el simulador conectado**, espera como máximo ~2 s
  (`Task.WhenAny(GetAirportInfo, Task.Delay(2000))`) antes de la primera validación; si agota,
  phpVMS respalda y la telemetría posterior revalida con NavData en cuanto llegue. El login no
  falla ni se cuelga si NavData no está (try/catch).
- **El arreglo es del cliente**: la ficha `GET /api/airports/SVTM` de phpVMS sigue devolviendo
  -61.43333; el ACARS ya no la usa para validar mientras NavData tenga la ficha.
- **Tests** (`PositionCheckPolicyTests`, +6): el caso SVTM con los datos reales —NavData manda,
  0.42 NM válida frente a 5.35 NM con phpVMS—, respaldo con NavData ausente, `(0,0)`, fuera de
  rango, y `null` sin ninguna coordenada.
- **Suite**: 1.410 tests, 1.409 pasan, 1 omitida.

---


## [1.0.21] — 09/12/2026

**Las dos piezas que el hilo del dump del ACARS dejó de nuestro lado** (VHOLAR, respuestas 29 y 30): cada
línea del registro lleva su fase, y la política de puntuación del vuelo queda también en el PIREP.

- **Cada log con su fase** (`Helpers/AcarsLogStatus`): hasta la 1.0.20 se mandaban **todas** con
  `status: "SCH"`, así que la fase de cada línea se perdía en el servidor. Medido en el dump del
  VHR672 (`m2k3Nlla6KXje4Vo`, 08/12/2026): **213 de 213 con `SCH`**, mientras las posiciones del mismo
  vuelo sí llevaban BST/TXI/ICL/ENR/APR/FIN/LDG/ARR. phpVMS **no valida** el campo (lo confirmaron el
  09/12/2026), así que ahora se manda la fase con `FlightPhaseHelper.GetStatusCode`, **el mismo helper
  que las posiciones**, para que log y posición no puedan desincronizarse al añadir una fase; `SCH`
  solo cuando no hay vuelo. `AcarsLogStatusTests` (3).
- **La política de puntuación llega al PIREP**: la línea de `LoadParametersAsync` se emite al cargar el
  plan, cuando el PIREP todavía no existe, y el espejo solo manda con PIREP activo; por eso el VHR672
  no tenía la línea en `logs` aunque su `notes` sí llevaba `| Parámetros 2026-12-07.3`. Se repite al
  iniciar el vuelo: `📋 Política de puntuación del vuelo: <revisión>`.
- **Fixture de parámetros a la `2026-12-07.3`** (2.920 B, cuerpo literal del cable): la `.1` con la que
  trabajábamos se quedó atrás y la `.3` bajó `qnh.max` de 10 a **5** —la política acordada—. Sin cambio
  de comportamiento: el cliente ya topaba en 5 con documento y sin él. `ElDocumentoReal_SeLeeYValida`
  fija la revisión para que cada subida obligue a mirar el delta.
- **Suite**: 1.404 tests, 1.403 pasan, 1 omitida.

---
## [1.0.20] — 07/12/2026

**Dos ajustes pequeños: el tope de QNH del respaldo y una línea del registro que dice de dónde salen
los parámetros.**

**El tope de QNH baja a 5 también en el respaldo de compilación.** Decisión del mantenedor del
07/12/2026, al revisar la respuesta del servidor: un altímetro mal puesto es **un** problema de
presión, salga en la comprobación de salida, en la de llegada o en las dos.

- **Qué había**: con el documento activo el tope ya era 5, porque sus bandas son `≤2 → 0` / `>2 → 5`
  y nunca llegan al `max: 10` del documento (campo informativo, no alcanzable por sus bandas). Pero
  **sin documento** —servidor caído, o `acars_parameters_enabled = false`— el respaldo de compilación
  seguía cobrando **5 por comprobación fallida hasta 10**.
- **Qué cambia**: `MaxQnhDeduction` pasa de 10 a 5. Con documento no cambia nada; sin documento, un
  vuelo con la salida y la llegada malas cobra 5 y no 10, o sea lo mismo que con el servidor.
- **Tests**: `Qnh_Thresholds` (2 y 3 infracciones → 5, no 10) y
  `StdPressure_IsIndependentOfQnhViolations` (QNH 5 + STD 5 = 10 de total, no 15).
- **El registro dice de dónde salen**: `✅ parámetros recibidos del servidor — <revisión> (17 criterios)`
  en vez de `✅ parámetros del ACARS …`, y un rechazo también lo dice
  (`⚠️ parámetros recibidos del servidor pero rechazados — <revisión>: …`), que es un caso distinto
  del servidor caído. Es la línea que el PIREP espeja y la que acompaña al `| Parámetros <revisión>`
  del `notes`.
- **El contrato documenta por fin la magnitud de cada banda** (`CONTRATO-PARAMETROS-ACARS.md` **§2.4**):
  qué número se compara por criterio —`qnh` el Δ, `on_time` los minutos, `lights` el número de
  infracciones—, que la tabla de `lights` necesita su `up_to: 0` explícito y que el tope de `qnh` es 5.
  Era el hueco que permitió que los dos se engancharan mal sin que nada lo delatara. El índice de
  `Docs/README.md` deja de llamar «borrador» al contrato y el ejemplo del JSON avisa de que la
  `revision` no es fija.
- **El prefile ya no puede tumbar el vuelo** (`ApiService.ParsePrefileResponse`). El 07/12/2026 el
  piloto del **VHR07CA (KMEM→KMSP, MD11)** no pudo empezar: el servidor contestó con el **cuerpo
  vacío** y `JObject.Parse("")` lanzó `JsonReaderException` **desde `StartFlight`**, así que el
  registro solo decía «error inesperado de JSON» y no qué había contestado el servidor. Ahora un
  cuerpo que no es un objeto JSON devuelve un resultado **sin id** —lo que `StartFlight` ya trataba
  (`Server did not return a PIREP ID`) sin inventarse un vuelo huérfano— y el motivo va al registro
  (`Prefile: el servidor respondió 201 sin JSON utilizable (cuerpo vacío)`). Igual en el camino de
  error: un `500` con cuerpo vacío se cuenta como **`HTTP 500`** (`DescribePrefileError`) y no como
  fallo de JSON, que es lo que tapaba el código. `PrefileResponseTests` (8).
  **Lo que no se toca**: las demás lecturas de `ApiService` (bids, PIREPs activos, datos del piloto,
  ACARS de un PIREP) siguen con `JObject.Parse`; fallan antes de volar y con el error a la vista.
- **Publicada el 07/12/2026** como **1.0.20**, con `bin\Release` reconstruido (`ProductVersion`
  1.0.20) y el zip del Release verificado por sha256.

---


## [1.0.19] — 07/12/2026

**Cinco criterios del documento del servidor estaban mal enganchados, y uno de ellos cobraba a todo el
mundo.** El primer vuelo con la política encendida para la flota entera (PIREP `EqmeaAlOvVO2zmnB`,
B738, SKBG→SKCC, `vmsOpenACars/1.0.18`) trajo el registro literal
`−5 pts: Lights Compliance (0 violation(s))`: **cinco puntos por cero infracciones**.

- **`lights`, causa raíz**: la tabla del documento no tiene banda de cero —la primera es
  `up_to: 1 → 5`, al contrario que `overspeed`, que sí publica `up_to: 0 → 0`— y el evaluador devuelve
  la primera banda que **contiene** la magnitud, que con 0 es esa. El criterio cuenta infracciones: a
  cero está cumplido. Se corta en el cliente (`if (violations <= 0) return 0`) y **se ha pedido a
  VHOLAR la banda `up_to: 0`**, igual que la de `overspeed`. Afectaba a **todo vuelo limpio** desde
  que la política está encendida.
- **`qnh`, magnitud equivocada**: sus bandas son «dentro de 2 hPa → 0» y «fuera → 5», o sea que la
  magnitud es el **Δ en hPa**; el cliente le pasaba el **número de comprobaciones falladas**, así que
  1 y 2 infracciones caían en la banda de cero y **un QNH equivocado no costaba nada**. Ahora
  `ApproachValidator` acumula el mayor Δ (`QnhMaxDeltaHpa`) y el scoring lo usa; el respaldo sin
  documento sigue cobrando 5 por comprobación hasta 10.
- **`on_time`, `std_pressure` e `ivao` no estaban cableados**: se puntuaban con las constantes del
  cliente (5/5/5) aunque el documento publica su tolerancia y su resta. Ahora `on_time` usa la banda
  sobre los **minutos de desvío** (`DepartureDelayMinutes`, nuevo) y las otras dos su `resta`. Hoy los
  valores coinciden con los de compilación: el enganche se nota el día que la aerolínea los cambie.
- **`minimums.resta` tampoco**: la tolerancia de la DA sí venía del servidor desde la 1.0.16, pero los
  puntos eran una constante. Ahora también.
- **Lo que NO cambia**: el reparto de alabeo por clase, la ventana del localizador y los puntos por
  desviación siguen siendo del cliente porque el contrato no los publica.
- **Verificado el 07/12/2026 contra la revisión `2026-12-07.1`** (VHOLAR, `effective_at`
  02:11Z): **`lights` ya trae la banda `up_to: 0 → 0`** que pedimos, y **`qnh` sigue igual**
  (`≤2 → 0`, `>2 → 5`, con un `max: 10` que sus bandas todavía no alcanzan). El resto del documento es
  idéntico: mismo `version`, mismos 17 `id`, mismo bonus, `fleet`, `timing` y `ui`. La fixture de los
  tests pasa a ser el cuerpo literal de esa revisión
  (`Fixtures/acars-parameters-2026-12-07.json`), y el test de luces conserva un caso con la tabla
  **sin** banda de cero para probar que la guarda del cliente no dependía del arreglo del servidor.
- **Verificado en vuelo lo de la 1.0.18**: el umbral del descenso se publica ya **negativo**
  (`effective threshold -1050 fpm`) y la pista se resuelve —`RWY 16 | TD: 1352 ft from threshold`, y en
  la base `runway_length_ft 7362`, `tch_ft 70.5`, `glide_slope_deg 3.0`— frente a los tres vuelos
  anteriores, que llegaron con la Capa 2 entera a `null`.
- Tests: 1393 (1388 + 5), uno por enganche, con la fixture del cable y sustituciones deliberadas para
  que se note si el servidor manda.

---


## [1.0.18] — 06/12/2026

**Los parámetros del ACARS desde el servidor pasan a ser la política de toda la flota.** Se retira la
beta por id de piloto de la 1.0.17: el vuelo de prueba del piloto 41 (`JQZxdGR0vNamkZ9p`, A320
SKBO→SKAR, 06/12/2026) aplicó la revisión `2026-12-05.2` —viajó al PIREP en el `notes` y los umbrales
del servidor se leen en el registro— y el mantenedor decidió ese día que **no se prueba más**.

- **El interruptor pasa a `ausente = encendido`** (`AppConfig.AcarsParametersEnabled`), como
  `techlog_enabled`: el `.config` que ya tienen los pilotos **no trae la clave** y el `Updater` no lo
  pisa, así que el valor por defecto del binario es lo único que puede decidirlo. Una aerolínea que
  quiera volver a las tablas de compilación pone `acars_parameters_enabled = false`.
- **La beta sale del binario**: fuera `AcarsParametersBetaPilots = "41"`, `AcarsParametersPilotList` y
  `AcarsParametersEnabledFor(pilotId)`, y fuera la línea `🧪 parámetros del ACARS: prueba piloto (id 41)`.
  Un solo interruptor y un solo camino, sin código de prueba viviendo en la release.
- **Encendido no ata la nota al servidor**: sin documento válido mandan los valores de compilación y se
  dice en el registro (`⚠️ parámetros: rechazados…`), que es la regla del contrato desde la 1.0.16.
- **Tests de la beta → uno solo**, el que fija la regla nueva
  (`SinLaClaveEnElConfig_LosParametrosVanParaTodos`). Los dos de la lista por id se van con ella.

**El descenso excesivo de la compuerta de 1.000 ft leía el umbral del servidor con el signo cambiado y
restaba 5 puntos en todos los vuelos.** El documento publica `sink_max_fpm: 1000` como **magnitud**
(«hasta 1.000 fpm de hundimiento») y la tasa vertical del simulador es **negativa al descender**; la
1.0.16 comparaba `ctx.VS < 1000 + 50`, o sea contra **+1.050 fpm**, y como cualquier descenso —y hasta
el vuelo nivelado— es menor que +1.050, el criterio disparaba **siempre**. La conversión de signo pasa
a `ExcessiveDescentTolerance.IsExcessive(vs, nominal)` y el mensaje vuelve a publicar el efectivo
negativo (−1.050 fpm).

- **Caso medido, el vuelo de prueba de la beta** (PIREP `JQZxdGR0vNamkZ9p`, A320 HK6255, SKBO→SKAR,
  06/12/2026, `vmsOpenACars/1.0.17`): **−809 fpm** en la compuerta —la senda de 3° de un A320— restó
  sus 5 puntos con el registro `Excessive descent -809 fpm (effective threshold 1050 fpm)`. El umbral
  publicado **positivo** es la firma del error; el vuelo quedó en **90** cuando le correspondía **95**.
- **Afectaba a toda la flota desde la 1.0.16**, no solo al piloto 41, y no lo cazó la suite: la
  sobrecarga con el nominal del servidor **no tenía test**; solo estaba cubierta la de constantes
  (`IsExcessive(vs)`), que usa el −1.050 correcto. Tres tests nuevos: el −809 del PIREP, el borde en
  −1.050 y el caso de que el servidor suba el nominal a 1.250 (efectivo −1.300).
- **De paso se capea el otro lado**: al dispararse siempre la rama alta, el criterio «sin descenso»
  (`sink_min_fpm`) era **inalcanzable**.

**La pista de la toma no se resolvía nunca, y phpVMS lo avisaba en cada vuelo.** Su módulo de análisis
publicaba «*Pista sin resolver: el cliente no envió ni el umbral desplazado ni la longitud de la pista
[…] el eje es «distancia en la traza»*». No era que el cliente no enviara esos campos: llegaban `null`
porque `LookupRunwayData` **no encontraba la pista**, y con ella se perdían umbral desplazado, longitud,
rumbo verdadero, elevaciones, TCH y senda.

- **Causa raíz, y es de orden, no de datos**: `OnPollingTick` llama `DetectEvents()` **antes** de
  `EmitRawData()`. El evento de toque sale de `DetectEvents` → `HandleTouchdown`, y es `EmitRawData` →
  `ApplyRawData` → máquina de fases el que llama `RegisterTouchdown` y **captura** posición y rumbo. En
  el instante del evento la captura aún no existe, así que la sustitución que introdujo la 0.9.76
  —«usa `TouchdownLat`/`Lon`/`HeadingDeg`, no la posición del evento»— copiaba **ceros** encima de la
  posición y el rumbo **buenos**. `FindTouchdownRunway` buscaba entonces en (0, 0) con rumbo 0°, fuera
  del cono de ±15° de cualquier pista, y devolvía `null` siempre.
- **Medido en tres vuelos seguidos** (06/12/2026): `JQZxdGR0vNamkZ9p` (SKAR 20), `x4bm4zvZLN45jOPL`
  (MMMX 05R) y `aXe8zaopRMv5x6bn` (SKBO 14R). Los tres con la pista conocida por la aproximación
  (`📡 APPROACH CAPTURE: RWY 20`) y el mismo registro literal: `NavMap: runway not found for SKAR
  (heading 0°)`. **3 de 3** con la Capa 2 entera a `null` en el payload almacenado. El «heading 0°» que
  la 0.9.79 leyó como ruido de un flujo retirado **era el defecto**: se creía que la línea venía del
  NavMap muerto y venía de este método, que está vivo.
- **El arreglo**: la sustitución solo se aplica **si hay captura** (`TouchdownDataCaptured`). Cuando el
  evento llega tarde —el caso que motivó la 0.9.76, 33 s en `nELjXrV8mvZg2PZK`— la captura existe y
  manda ella; cuando llega a tiempo, manda el evento, que en ese mismo ciclo acaba de leer posición y
  rumbo del simulador.
- **Y se deja de mentir con `touchdown_dist_ft`**: el `0` de `TouchdownState.DistanceFt` significaba dos
  cosas —«tocó en el umbral» y «no hay geometría»—, y viajaba siempre como si fuera una medida. Sin
  pista resuelta ahora va `null`, que es lo que hace que el respaldo de phpVMS («distancia en la
  traza») acierte en vez de dibujar el toque encima del umbral. `runway_name` **sigue viajando**, porque
  lo resuelve la aproximación y no el toque.
- **Sin test unitario la guarda de orden** (vive en el ciclo de sondeo, con WinForms de por medio): se
  verifica en el siguiente vuelo real, mirando que el registro deje de decir `heading 0°` y que el
  payload traiga `runway_length_ft`. Lo que sí queda cubierto por test es la regla del payload
  (`SinPistaResuelta_LaDistanciaDeTomaEsUnHuecoNoUnCero`).
- Tests: 1388 (base 1385 − 2 de la beta + 3 del descenso + 1 del payload + 1 del interruptor).

---


## [1.0.17] — 05/12/2026

**La beta de los parámetros del servidor se enciende por id de piloto.** El piloto 41 se ofreció a probar
y no tiene por qué editar un `.config`, así que el interruptor deja de ser solo una clave de
configuración: `AppConfig.AcarsParametersEnabledFor(pilotId)` lo enciende si la aerolínea lo activó
(`acars_parameters_enabled`) **o** si el `Pilot.Id` está en la lista de pruebas.

- **Lista de pruebas**: `AcarsParametersBetaPilots = "41"` en el código, y la clave
  `acars_parameters_pilots` del `.config` la **sustituye** para añadir o quitar pilotos sin publicar
  otra build. Vaciar esa clave apaga la beta sin tocar el binario.
- **El registro dice por qué está encendido**: `🧪 parámetros del ACARS: prueba piloto (id 41)` antes de
  la línea con la revisión. Sin eso, un piloto de pruebas no puede distinguir «funciona» de «no se
  enteró».
- **Para el resto de pilotos no cambia nada**: sin interruptor global y sin estar en la lista, el cliente
  no consulta el endpoint y se comporta como la 1.0.16, que se comporta como la 1.0.15.
- **Es deuda con fecha**: cuando el vuelo de prueba valide que la nota no cambia, la beta se retira y
  decide solo el interruptor de la aerolínea. Está escrito en el propio `AppConfig`.
- **Tests**: 1385 (1383 + 2). Los dos nuevos fijan que el 41 lo tiene encendido sin configurar nada y que
  ningún otro id lo tiene.

---

## [1.0.16] — 05/12/2026

**La puntuación puede venir del servidor: el ACARS pregunta sus umbrales antes de prefilar.** Los
diecisiete criterios y el bonus se leen de `GET /api/acars/parameters` (v1) cuando la aerolínea lo
publica; sin documento válido se usan los valores de compilación, que son los de la 1.0.15. **El
interruptor `acars_parameters_enabled` viene APAGADO**: con el `.config` tal cual, esta build se comporta
exactamente como la anterior.

- **Documento y validación** (`Helpers/AcarsParameters`): los siete pasos de
  `CONTRATO-PARAMETROS-ACARS.md` §4.2, con las dos reglas cerradas con VHOLAR el 05/12/2026: un `params`
  desconocido **se ignora y se anota** (v1 es aditivo) y un `id` **que falta rechaza el conjunto entero**
  (aplicar media tabla produce una nota que no se puede explicar en el PIREP).
- **Los 17 criterios y el bonus leen del documento**: los 7 de bandas y `pitch`/`centreline` en
  `ScoringService`; `stabilized` (gate, descenso, actitud, tren, flaps), `localizer` y `minimums` en
  `ApproachValidator`; `tdz` en `TouchdownZonePolicy`; `engine_stab` en `EngineStartMonitor` (N2 y
  aceite, con `oil_min_c` sin efecto cuando el avión no publica temperatura, como el 777F del PMDG); y
  `procedure_speed` y el bonus de motor único en el scoring.
- **El bonus necesita el porcentaje, no un bool**: `FlightScoreData.SingleEngineTaxiPercent` nuevo,
  rellenado en `BuildScoreData` con el mayor de los dos veredictos, y comparado contra el
  `threshold_pct` del documento.
- **La revisión va al PIREP**: el `notes` lleva `| Parámetros 2026-12-05.2`. Es lo que permite explicar
  una nota días después sin abrir el hilo con la aerolínea.
- **Los rótulos del motor usan el umbral aplicado**, no la constante de compilación: era el pendiente
  que dejaba el número pintado distinto del aplicado (el bug de G-Force de v0.9.74, otra vez).
- **`localizer` y `minimums` conservan su ventana del cliente** (500-50 ft AGL): el contrato no la
  publica. Y el **reparto de alabeo por clase** no se sustituye por el `bank_max_deg` único del
  documento: aplicar 7° a todos endurecería el criterio de los ligeros sin que nadie lo pidiera.
- **Tests: 1383** (1 459 antes de la poda de filas, ver 1.0.15). Los nuevos usan la fixture del
  documento **real** `2026-12-05.2` capturado del cable y prueban que el enganche cambia la nota: se
  altera una banda y el toque de −450 fpm pasa de 15 a 30.

---

## [1.0.15] — 05/12/2026

**La penalización por Landing Rate se relaja: de 0 a −300 fpm no se deduce nada.** Política nueva de
VHOLAR (05/12/2026): un aterrizaje firme no es un error —es la técnica correcta en pista corta o con
pendiente, como SKFL o SKSM— y penalizarlo empuja a flotar y a perseguir el «butter».

- **Tabla nueva**: `≤300 = 0` · `≤400 = 5` · `≤500 = 15` · `≤650 = 25` · `>650 = 40`. El techo sigue en 40.
- **Y las tasas positivas puntúan 0**: con `Math.Abs` un **+150 fpm** en SKFL se cobraba como un −150.
  Una tasa ≥ 0 no es una tasa de descenso, es un artefacto de pendiente o de medición.
- **`Helpers/LandingRateBands`** (puro, con test): la tabla estaba **duplicada** entre
  `ScoringService.CalcLandingRateDeduction` y `GetLandingRating`, así que el rótulo y los puntos podían
  divergir —la misma trampa que este repo cerró para G-Force en v0.9.74—. Ahora los dos métodos
  delegan en una sola tabla. Hay **seis rótulos para cinco cortes**: el «butter» sigue en 150 fpm.
- **Lo que no cambia**: el resto de criterios, y el máximo del criterio sigue siendo −40.
- Tests: **1 359** (1 358 + la que se omite). El recuento **baja** porque la banda de 150–300 deja de
  ser una fila de datos propia: es cobertura distinta, no menos.

---
## [1.0.14] — 05/12/2026

**Los cuatro botones que esperan al servidor ya avisan de que están trabajando.** Reportado con el VPS
lento: pulsar y no ver nada —ni el botón se deshabilita, ni cambia el cursor, ni hay mensaje— se percibe
como un cliente colgado aunque la petición esté en curso.

- **`ENTRAR`**: cursor de espera, restaurado en su `finally` junto al botón.
- **`DESPACHO`**: `BusyScope` alrededor de la comprobación de PIREPs abiertos, con «Comprobando PIREPs
  abiertos…» en el estado.
- **`INICIAR`**: `BusyScope` con «Iniciando vuelo…». Es la espera más larga de todas: arrastra prefile y
  conexión.
- **`OBTENER OFP`**: ya deshabilitaba el botón; se le añade el cursor, que faltaba.
- Reparto completo: `Helpers/BusyScope` (1.0.13) más los cinco puntos que lo usan —la consulta del
  estado, `OBTENER OFP`, `ENTRAR`, `DESPACHO` e `INICIAR`—. `TECLOG` no lo necesita: su formulario tiene
  su propio «Enviando…».
- Documentación nueva: `Docs/GUIA-PILOTOS-NO-GO-Y-TECLOG.md` (para pilotos) y
  `Docs/RESPUESTA-A-VHOLAR-TECHLOG.md` (respuesta al contrato, con las dos respuestas de VHOLAR del
  05/12/2026 y la corrección de `health_pct`).
- Suite: **1 369** (1 368 + la que se omite).

---
## [1.0.13] — 04/12/2026

**El estado del avión no aparecía en la fila del planificador, y el motivo se cortaba.** Reportado con
la captura de HK6247 en la 1.0.12: la fila decía `HK6247 (A21N)` a secas y la línea de estado se
quedaba en «NO DESPACHABLE — Avería de prueba para».

- **`ListBox.FormattingEnabled` vale `false` por defecto y con eso el evento `Format` no se dispara**:
  el sufijo se construía en el manejador y nunca se pintaba. Es el requisito del evento, no un adorno.
  Con él puesto, la fila dice `HK6247 (A21N)   🔴 NO DESPACHABLE`.
- **`lblStatus` medía 400×25**: una línea. Ahora 400×44 y el motivo del blocker se lee entero.
- **`Helpers/BusyScope`**: con el VPS lento, pulsar un botón no daba ninguna señal —ni se deshabilitaba,
  ni cambiaba el cursor, ni había mensaje— y se percibía como un cliente colgado. El ayudante pone las
  tres cosas y las deshace solo con un `using`, incluso si la petición falla. Aplicado a la consulta
  del estado y a `OBTENER OFP`; **queda pendiente** en `ENTRAR`, `DESPACHO`, `BITÁCORA`, `INICIAR` y
  `TECLOG`.
- Suite: **1 369** (1 368 + la que se omite).

---
## [1.0.12] — 04/12/2026

**TechLog v1: el cliente ya sabe si el avión es despachable, y el piloto puede reportar un defecto.**
Integración con el módulo de aeronavegabilidad de VHOLAR (`/api/techlog`, contrato v1), verificada
**contra el servicio real** antes de escribir código.

- **`Helpers/TechLogContract`** (puro, con los **cuerpos literales** del servicio como tests): estado
  verde/ámbar/rojo/sin datos, el `blockers[0].message` como motivo, el aviso de override y el mapeo de
  `401/400/403/404/429` **sin reintentos ciegos** (§5).
- **`Services/TechLogService`**: `GetAsync` con **caché de 60 s**, base de la aerolínea concatenada como
  `{base}api/techlog/…` —no `//api`—, la **clave resuelta** (`AppConfig.VmsApiKey`, la del login) y
  **nunca lanza** (§6). `ReportAsync` con validación previa y sin reenvío a ciegas.
- **Badge en el planificador**, junto a la matrícula: `HK6247 (A21N)  🔴 NO DESPACHABLE`, con el motivo
  completo en la línea de estado. Va en el evento `Format` de la lista, sin control nuevo ni cambio de
  disposición, y se consulta **al elegir avión** (§3).
- **`UI/Forms/TechLogReportForm`**: ATA (vacío → `"00"`), descripción con contador, **NO-GO con
  confirmación aparte** porque abre entrada inmediata y bloquea el despacho, y aviso de no reenviar si
  se pierde la respuesta.
- **`techlog_enabled` encendido por defecto** y **ausente = encendido**: el `.config` instalado no
  necesita tocarse.
- **Tecla `TECLOG` en la barra** (9.ª), con su clave `BtnTechLog` en los dos JSON (**584** claves,
  simétricos) y el **ancho mínimo de ventana de 910 a 1024**: la barra pide **1010** con nueve teclas y
  `MainButtonBarTests` lo comprueba contra el `MinimumSize` del formulario real. El `switch (spec.Name)`
  de `MainForm` no la tenía, así que el primer intento dejó una tecla que no hacía nada.
- **El OFP no se carga con un avión NO-GO**: `btnFetchOFP` queda deshabilitado cuando el badge es rojo.
  Lo reportó el mantenedor con HK6247: entró en SimBrief a mano, pulsó «Obtener OFP» y el plan se cargó
  igualmente, que es facilitar el paso que el servidor va a rechazar.
- **`bid` con `aircraft_id`**: `AssignFlightToPilot` enviaba `{flight_id, user_id}` y el servidor
  creaba una «reserva fantasma» sin aeronave —por eso una reserva sobre un avión **NO-GO** (HK6247,
  entrada **#5 TEST-NOGO**) se creó igualmente—. Ahora manda **el avión elegido** y no sale a la red
  sin él: phpVMS lo exige desde el 04/12/2026 (`400 aircraft-required`).
- **Verificado en vivo**: `GET` sano (N676VH, id 94, **200**) y con NO-GO (HK6247, id 4, **200** con
  `blockers` y `open_entries`); ajeno **403**; sin clave **401**; inexistente **404**; `POST` inválido
  **400** sin crear nada; `POST` válido **201** con `entry_id: null`.
- **Lo que el contrato no dice**: el `type` del techlog **no identifica el avión** (N676VH es `B77F` y
  su PIREP dice `B77L`, el caso de la 1.0.4) — se compara por `id`—; y `health_pct: 50` con 0 horas no
  es rojo.
- Suite: **1 369** (1 368 + la que se omite), 7 nuevos de contrato.

---
## [1.0.11] — 03/12/2026

**Un despegue que no ocurrió cobraba luces, y la corrección de la fase no devolvía el dinero.** Lo
reportó un piloto con un **777F** en SKBO: rodando por la calle **K**, el cliente declaró `TAKEOFF ROLL`
a **19 ft AGL** y **32 kt** —la elevación del campo—, cobró **−5 landing** y **−5 strobe**, y **ocho
segundos después volvió a `TAXI OUT`** al ver que seguía rodando. Su despegue de verdad fue por la
**14R cuatro minutos más tarde**, con las landing lights encendidas desde las 01:27:59.

- **`ApproachValidator` recuerda lo que cobró** en la entrada de `TakeoffRoll` (`_takeoffLightsCharged`)
  y lo **devuelve** con `RevokeTakeoffLights()` cuando la fase **revierte** a `TaxiOut`: el avión no
  despegó, solo rodó rápido por una calle. La comprobación **se re-arma**, así que el despegue real
  vuelve a evaluarse. El registro lo dice: «Luces de despegue devueltas…».
- **Lo que no se toca**: los strobes del caso siguen siendo legítimos —se encendieron a 1.995 ft AGL,
  después de entrar en pista—, así que de los −10 se anulan 5 y el vuelo pasa de 70 a 75.
- **Pendiente y decidido con el mantenedor**: exigir «en la pista y no en backtrack» antes de cobrar,
  usando `confirmedOnRunway` e `IsBacktrack`, que ya existen en `TelemetryCoordinator`. **No** se usa
  la velocidad: un backtrack por una pista larga puede ir a 50 kt **en dirección contraria** y sería
  otro falso despegue. Necesita el patrón de aplazamiento que ya tiene `TaxiOut`
  (`TickDeferredTaxiOutLights`), no un `if` en la entrada de fase.
- Sin cambios en la suite: **1 362** (1 361 + la que se omite).

---
## [1.0.10] — 01/12/2026

**El N2 se leía en un offset que no es N2, y un trimotor lo destapó.** El criterio `Engine
Stabilization` (−5 pts) comparaba `N2 ≥ 58 %` con lo que hubiera en `0x2220`/`0x2420`, leídos como
`DWORD 0–16384`. En el bloque FLOAT64 de FSUIPC esas direcciones **no son N2**: `0x2220` es el
**fuel flow corregido del motor 3** (`FLOAT64`, lb/h) y `0x2420` cae fuera de los cuatro bloques de
motor. El N2 es el `+0x08` de cada bloque —`0x2008`/`0x2108`, `FLOAT64` en %—, el mismo campo que en
un pistón es el RPM del eje.

- **Por qué nunca había saltado**: en un bimotor los motores 3 y 4 no existen, las dos direcciones
  devuelven 0 y la guarda de «sin dato» omitía el criterio **en silencio**. En un **trimotor** el
  motor 3 sí existe, la guarda se enganchaba con basura y el criterio se evaluaba de verdad contra
  ella. Los 1.354 tests y las decenas de PIREP anteriores no podían verlo: ninguno era de tres
  motores.
- **El caso real** —PIREP `Lqp1y7MRjlnnEWZb` (TFDi MD-11F, EIDW→BGSF, 01/12/2026, cliente 1.0.9)—:
  −5 pts y **95/100**. El log dejó `Motor: ENG1 idle 1174s [sin estabilizar]  ENG2 idle 1099s [sin
  estabilizar]` **sin un solo número**, así que la sanción no se podía ni discutir ni verificar.
- **La prueba está en el logbook del piloto** (`landing_log.sqlite`, vuelo 19, tabla `flare_track`,
  89 muestras): `eng1_n2_pct` entre **65.515,95 % y 13.025.521 %**, las 57 muestras no nulas todas
  distintas y cambiando cada 0,12 s; `eng2_n2_pct` **NULL en las 89**. Son los bits bajos de un
  `double` leídos como entero: `13.025.521 × 16.384 / 100 ≈ 2,13·10⁹`, el máximo de un `int32`. El
  N1 del mismo vuelo, en cambio, era correcto (48,02–70,00 %, los dos motores iguales).
- **El motor 2 fallaba siempre** (`0x2420` = 0): en un trimotor el −5 estaba garantizado en **todos**
  los vuelos y el motor 1 dependía del frame. Como el panel pinta la barra de **N1** con el veredicto
  de N2/aceite, el piloto veía «motor 2 en amarillo» y lo leía como una sanción por el N1.
- **Guarda por motor** (`EngineStartMonitor`): `_n2DataSeen`/`_oilDataSeen` eran globales, así que un
  addon que publica el dato de un motor y no del otro dejaba al segundo sancionado para siempre.
  Ahora son `_eng1N2Seen`/`_eng2N2Seen`/`_eng1OilSeen`/`_eng2OilSeen` y cada criterio se omite solo
  para el motor que no publica.
- **Traza del criterio**: la línea de la entrada en pista sale **siempre** y lleva cifra y umbral
  (`[STAB ✓ N2 59% · OIL 62°C/45PSI]` / `[N2 0% < 58%]`), y la penalización dice qué motor y por qué
  (`(ENG2 N2 0% < 58%)`). Con `s/d` cuando el addon no publica el campo, para no callar lo que no se
  midió. `DescribeState`/`DescribeFailure`/`DescribeEngine` son `internal` y los fija
  `EngineStartMonitorTests` (8 métodos).
- **Lo que el arreglo NO cambia**: el umbral del 58 %, que sigue igual. Al corregir el offset el
  criterio N2 pasa a evaluarse de verdad en **toda** la flota, y un jet a ralentí ronda ese valor:
  hay que medir dos o tres tipos antes de decidir si 58 % es el número.
- Tests: **1.362** (1.361 pasan, 1 se omite sola).

---


## [1.0.9] — 30/11/2026

**`OFP MISMATCH` con el MD-11 de carga correcto.** La 1.0.4 arregló el B77F aceptando cualquiera de
los cuatro identificadores del plan (`icao_code`, `base_type`, `list_type`, `internal_id`), pero con
**igualdad exacta** (`Trim` + `OrdinalIgnoreCase`). El B77F se salvó porque SimBrief publica
`base_type = B77F` además del `icao_code = B77L`. **El MD-11 no tiene esa suerte**, y no por lo que
supuso la primera hipótesis: el XML real de un MD-11F carguero (30/11/2026) publica
`icao_code = MD11` y el subtipo **`MD1F`** —un solo `1`— en `base_type`/`list_type`/`internal_id`.
`MD11` es el designador ICAO del tipo —pasajeros **y** carga—; `MD1F` es un código **propio de
SimBrief**, no ICAO; y `MD11F` tampoco es ICAO, es la convención de la aerolínea o del addon. Con
igualdad exacta, una licitación `MD11F` no casa con `MD11` ni con `MD1F` y el OFP correcto se rechaza.

- **La generalización que explica los dos casos**: SimBrief publica el **designador ICAO del tipo**
  en `icao_code`/`icaocode` y un **código propio de subtipo** en `base_type`/`list_type`/
  `internal_id`; para el 777F el subtipo es `B77F`, para el MD-11F es `MD1F`. Comparar los cuatro
  sigue siendo necesario, pero no basta con la igualdad.
- **Se compara por notación, no se relaja el criterio** (`Helpers/AircraftTypeMatch`, con
  `Canonical`): se quita todo lo que no sea letra o dígito (guiones, espacios, puntos) y **una `F`
  final** de carga. `MD11F`, `MD-11F` y `MD11` canonizan a `MD11` y casan; el caso real se resuelve
  por `icao_code = MD11`, **no** por `base_type`. **`MD1F` no se equipara con `MD11`**: sus canónicas
  son `MD1` y `MD11`, e igualarlas exigiría quitar dígitos, que es un comodín demasiado peligroso.
- **La guarda de la 1.0.4 sigue en pie**: `B77F` canoniza a `B77`, y `B77` **no** es `B77L` ni
  `B77W`. Un **B77W** contra un OFP de **B77L/B77F** **sigue avisando**, y
  `SimbriefAircraftMatchTests.B77W_ContraB77L_B77F_SigueAvisando` lo fija expresamente porque es
  justo lo que se puede perder al tocar la comparación. Tampoco basta el prefijo (`B772` contra
  `B77W`/`B77L` sigue en `false`) ni la canonicalización es un comodín (`A20N` ≠ `A21N`, `B738` ≠
  `B739`); la `F` **solo** se quita al final (`A3F20` no colisiona con `A320`).
- **Sin dato no se acepta** (`null`, vacío y `????`): con la canonicalización, dos `????` habrían
  quedado como dos cadenas vacías iguales, así que `MatchesAny` filtra por `IsKnown`.
- **El rechazo deja rastro en el log** (`UI/Forms/FlightPlannerForm.cs`): el «OFP MISMATCH» escribe
  el tipo de la licitación **y** los cuatro códigos del OFP (más `aircraft`) en el log de ACARS y en
  el cuadro de la ventana. El diálogo no cambia. Así el próximo reporte trae el dato dentro.
- Tests nuevos (9): `SimbriefAircraftMatchTests` pasa de 6 a 15 métodos, con el **caso literal** del
  MD-11F (`MD11F`/`MD11`/`MD-11F`/`MD1F` contra `MD11`/`MD1F`/`MD1F`/`MD1F`/`MD11`, y `MD11` contra
  `MD1F` en `false`) —el que fija por cuál identificador casa—, la dirección simétrica, la guarda del
  B77W, `B77F` contra `B77L/B77F`, `B772`, los dos negativos de comodín y la `F` solo al final.
  **La suite pasa de 1 345 a 1 354.**
- **No reproducido por nosotros en vivo**: la cuenta de desarrollo de SimBrief (`pilotopobre`) tiene
  como último plan un BE58, así que el cliente no se probó contra este OFP. El XML lo generó el
  mantenedor y es el que fija el test con sus valores literales; lo demás es la regla y la suite.

---

## [1.0.8] — 30/11/2026

**Dos instancias del ACARS a la vez corrompían datos, perdían el aterrizaje y podían borrar la
configuración.** No existía ningún `Mutex` en el proyecto. El piloto podía abrir el cliente dos veces
(otro doble clic) y los cuatro daños, en orden de gravedad:

1. **Dos vuelos activos y dos PIREP del mismo vuelo.** Las dos instancias leen el mismo FSUIPC,
   detectan el mismo toque y filean cada una el suyo. Es corrupción de datos de la aerolínea.
2. **El registro del aterrizaje se perdía en silencio.** `Services/LandingLogService.cs:922` abría con
   `Data Source={_dbPath};Version=3;` —**sin `busy_timeout` ni WAL**—; el segundo proceso recibía
   `database is locked` y `SaveFlight` lo tragaba en un `catch` mudo (línea 400). El piloto no veía
   nada y el toque desaparecía de `landing_log.sqlite`.
3. **La configuración podía borrarse sola.** `Helpers/ConfigFileWriter.cs` hacía
   `WriteAllText(temp)` → **`File.Delete(config)`** → `File.Move(temp, config)`. Entre el `Delete` y el
   `Move` **el fichero no existe**. `Helpers/ConfigBootstrap.InstallIfMissing` copia la plantilla
   **solo si no hay config**: si otra instancia guardaba Ajustes en ese hueco, la que arrancaba
   plantaba `App.Release.config` encima y el piloto perdía URL, aerolínea y claves.
   `Services/ApiKeyStore.cs:83-86` tenía **el mismo patrón** sobre `api_key.bin`.
4. **Dos OSD superpuestos y dos voces** (RAAS y anuncios de cabina) hablando a la vez.

**Instancia única** (`Helpers/SingleInstance`, con `SingleInstancePolicy` pura y tests): mutex
`Local\vmsOpenACars.instance`. El prefijo `Local\` lo deja en la **sesión** del usuario, así que dos
pilotos con cuentas distintas en el mismo PC **sí** pueden. Se adquiere **lo primero de `Program.Main`**,
antes de `ConfigBootstrap.InstallIfMissing`: el perdedor no puede escribir nada. `AbandonedMutexException`
se trata como **adquirido** —el proceso anterior murió sin liberar y no puede bloquear todos los
arranques siguientes—. El mutex se suelta solo al morir el proceso; `Release()` queda para el test y el
cierre ordenado.

**Los dos plazos y la trampa del reinicio.** `UI/Forms/SettingsForm.cs:1028-1036` reiniciaba con
`Process.Start(Application.ExecutablePath)` y **después** `Environment.Exit(0)`: el proceso nuevo nace
**mientras el viejo aún tiene el mutex**. Un «si ya existe, me voy» inmediato rompería el guardado de
Ajustes. Por eso: espera **corta de 1,5 s** en el arranque normal (doble clic); si no consigue el
mutex, avisa a la instancia existente y sale. Y espera **larga de 15 s** cuando el proceso se lanza
con **`--restart`** (ahora `SettingsForm` pasa ese argumento); si se agota, **arranca igual**
(*fail-open*: nunca dejar al piloto sin aplicación). El `Updater` relanza el `.exe` **sin argumentos**
tras matar el proceso viejo, así que con 1,5 s sobra; no se tocó.

**Activar la instancia existente.** La primera crea un `EventWaitHandle` con nombre
(`Local\vmsOpenACars.activate`); un hilo de fondo de `MainForm` lo espera y hace `BeginInvoke` sobre
`RestoreFromTray` (restaura de la bandeja, `Show`, `WindowState.Normal`, `Activate`). La segunda solo
hace `Set()` y sale. Nada de `FindWindow` por título: el título lleva la versión. Todo en `try/catch`:
si el aviso falla, se sale igual.

**Escrituras atómicas** (`Helpers/AtomicFile`, con test): `File.Replace` cuando el destino existe
—reemplazo atómico, el fichero **no falta** ni un instante— y `File.Move` cuando no. `ConfigFileWriter`
escribe el XML a un `MemoryStream` y llama a `AtomicFile.WriteAllBytes`; `ApiKeyStore` llama a
`AtomicFile.WriteAllBytes`. El `.tmp` se limpia si queda.

**SQLite sin bloqueos** (`Helpers/SqlitePragma`, con test): `LandingLogService.OpenConn()` y
`NavDataCache.Open()` abren con **`BusyTimeout=5000`** en la cadena —System.Data.SQLite 1.0.119 lo
acepta, comprobado leyendo `PRAGMA busy_timeout`— y con **`PRAGMA busy_timeout=5000`** en cada
apertura, que funciona en cualquier versión. **`PRAGMA journal_mode=WAL` se pide una vez por fichero**
(WAL es persistente). Si la unidad es de red o sincronizada y el modo se rechaza, **no se lanza**: se
sigue con el modo que devuelva el `PRAGMA`.

- Tests nuevos (12): `SingleInstanceTests` (mutex reales en dos hilos, liberación dentro del plazo,
  *fail-open* al agotarse y `AbandonedMutexException`), `AtomicFileTests` (destino nuevo, reemplazo sin
  `.tmp`, bytes y UTF-8 sin BOM) y `SqlitePragmaTests` (WAL, `busy_timeout`, cableado de
  `LandingLogService` y degradación sin lanzar). **La suite pasa de 1.333 a 1.345.**

**No verificado en vivo**: no se probaron dos instancias reales del `.exe` ni el reinicio de Ajustes
con la ventana abierta; la comprobación es de compilación y de tests con mutex y ficheros reales.

---


## [1.0.7] — 30/11/2026

**Arrancar motores sin beacon no penalizaba.** Lo reportó un piloto del BE58: «si enciendo el motor sin
las beacon ni las nav no penaliza». Era cierto, y por **dos** motivos a la vez:

- **Las infracciones solo se evaluaban en el aire**: `FlightManager` llamaba a `CheckViolations` dentro
  de `if (!data.IsOnGround)`. El beacon es la luz que se enciende **antes de arrancar**, así que la
  regla se miraba justo cuando ya no importaba.
- **El chequeo que sí existía miraba la transición** (`data.EnginesRunning && !_areEnginesOn`) y exigía
  PIREP activo. En el registro del 30/11/2026 los motores aparecen «**ENG1 pre-arrancado**»: ya
  estaban en marcha cuando el PIREP se activó, así que la transición se había consumido antes y **no
  se volvió a mirar nunca**.

**Ahora es una comprobación de estado** (`ApproachValidator.CheckGroundBeacon`, con la regla pura en
`Helpers/GroundBeaconPolicy`): en **cada** ciclo, con el PIREP activo, el avión en tierra y algún motor
en marcha, el beacon tiene que estar encendido. Se cobra **una vez** (`AddLightsViolation`, 5 puntos, el
criterio de luces capea en 10) y se re-arma al encenderlo. El bloque de transición se retiró para no
cobrar dos veces la misma maniobra.

**Exenciones, como las fijó el mantenedor:**

- **Hotel mode sí exime**: con el freno de hélice puesto el motor gira y el beacon puede estar apagado.
- **Liberar la hélice no exime**: salir del hotel mode con el motor en marcha vuelve a exigir beacon, y
  eso lo captura solo, porque `HotelMode` pasa a `false` en ese momento.
- **Switch único beacon/strobe** (`DH8D`): encender strobes apaga el beacon por hardware.

Queda un caso de doble cobro **asumido**: quien arranca sin beacon **y** despega sin él paga los 5 de
tierra y los 5 del chequeo de vuelo, que es el techo del criterio (10). Es el máximo que puede perder
por luces, no un importe ilimitado.

- Tests nuevos: `GroundBeaconPolicyTests` (9), con el caso real y la exención de hotel mode. **La suite
  pasa de 1.324 a 1.333.**

---
## [1.0.6] — 30/11/2026

**La aproximación estabilizada se juzgaba con el criterio de un jet, también en un avión liviano.**
Un piloto preguntó por qué su PIREP `XwyN6293E3jBqy89` —**BE58**, SKLC→SKSM— llevaba una sanción por
«aproximación desestabilizada». La compuerta estaba **fija en 1.000 ft AGL** y el alabeo en **7°**
para todo el mundo: eso es el criterio de la aviación comercial por instrumentos (AC 120-71B: 1.000 ft
en IMC, **500 ft en VMC**, alabeo máximo **30°**), aplicado a un bimotor ligero en un circuito visual.

- **Compuerta por clase** (`Helpers/StabilizedApproachGate`, puro y con test): **1.000 ft en jets** y
  **500 ft en pistones, turbohélices y helicópteros**, que es la compuerta real en VMC. La clase sale
  del `EngineCategory` que ya publica el simulador.
- **Alabeo por clase**: **15°** jet, **20°** turbohélice, **30°** pistón —el máximo del criterio real—.
  Un jet **no se afloja**: sigue con 15°, no con los 30° del máximo.
- **Sin categoría conocida no cambia nada**: 1.000 ft y 15°, exactamente como la 1.0.5. Nadie ve
  moverse su puntuación por un dato que el simulador no publicó.
- **Esto cambia puntuaciones, y es a propósito**: un avión ligero puede ahora acumular deducciones a
  500 ft —donde de verdad se mide— y deja de cobrarlas por 7° de alabeo en un viraje normal. El jet,
  que es para quien se escribió el criterio, queda igual.
- **La velocidad ya dependía del peso** (Vref del plan) y el descenso excesivo ya tenía su tolerancia:
  no se tocan. El registro sigue diciendo a qué altitud y con qué deducciones se evaluó.
- Tests nuevos: `StabilizedApproachGateTests` (6), incluido el caso que lo motivó. **La suite pasa de
  1.318 a 1.324.**

---
## [1.0.5] — 30/11/2026

**El actualizador no actualizaba: se quedaba con «Colección modificada».** El aviso era el mismo
texto que la 1.0.2 arregló al guardar Ajustes, y la causa también es la misma, en **otro sitio**:

- `DownloadAndUpdate` lanzaba el `Updater` y después llamaba a **`Application.Exit()`**, que enumera
  `Application.OpenForms`; `MainForm.OnFormClosing` **cierra el OSD** a mitad de esa enumeración y
  el framework lanza `InvalidOperationException`. El `catch` enseñaba el diálogo de error, **el
  cliente se quedaba abierto** y el Updater no podía sobrescribir un `.exe` en uso: la actualización
  **nunca se completaba**, por eso el aviso reaparecía en cada intento.
- Ahora se cierran **el OSD y el icono de la bandeja** y se sale con `Environment.Exit(0)`, sin
  recorrer ventanas. Es el patrón que la 1.0.2 ya usa para el reinicio desde Ajustes: **los dos
  caminos de salida dejan de depender de `Application.Exit`/`Restart`.**
- **Lo que no cambia**: el `Updater` se sigue lanzando **antes** de salir y sigue prefiriendo el del
  paquete, así que recibir correcciones del propio `Updater` sigue funcionando.
- Sin cambios en la suite: **1 318** (1 317 + la que se omite).

---
## [1.0.4] — 27/11/2026

**`OFP MISMATCH` con el avión correcto: el 777F.** Licitación por **B77F**, OFP de SimBrief con
`icaocode`/`icao_code` = **B77L** y `base_type`/`list_type`/`internal_id` = **B77F**. El cliente leía
**solo** `aircraft.icao_code` y comparaba con igualdad exacta, así que avisaba y **bloqueaba el vuelo**
con el avión bueno.

- **No era una contradicción del OFP**: el 777F comparte designador ICAO de serie con el 777-200LR
  (`B77L`), y la familia con la que SimBrief lo clasifica —y con la que la aerolínea lo licita— es
  `B77F`.
- **`SimbriefPlan` guarda ahora `base_type`, `list_type` e `internal_id`**, y la comparación pasa por
  `AircraftTypeMatch.MatchesAny`: se acepta **cualquiera** de los identificadores del plan.
- **Sin aflojar la comparación**: sigue siendo igualdad exacta contra cada uno, no por familia. Un
  **`B77W`** contra ese mismo OFP no comparte ninguno y **sigue avisando**, que es el aviso que
  importa (−300ER contra −200LR/F son aviones distintos).
- Tests nuevos: `SimbriefAircraftMatchTests`, con los cuatro identificadores del OFP real. Cubre el
  caso que fallaba, que `B77L` también entra, que `B77W`/`B738`/`A20N` siguen avisando, que no basta
  el prefijo `B77`, y que sin datos no se acepta. **La suite pasa de 1 312 a 1 318.**

---
## [1.0.3] — 27/11/2026

**El cliente mandaba al servidor el marcador `your_phpvms_apikey`.** En una instalación nueva, el
log salía así: `vmsOpenAcars v1.0.2`, el aviso del AIRAC, `🔑 INICIANDO SESIÓN` y
`❌ Error de login: Server Error (401 Unauthorized). Check URL: https://vholar.co/api/user`. La causa
no era el login nuevo ni el servidor: **dos caminos leían la clave de sitios distintos**.

- **`MainForm.InitializeViewModel` leía `ConfigurationManager.AppSettings["vms_api_key"]`, cruda.**
  Es decir, la del `.config`, **no** la que guarda el login en el almacén cifrado con DPAPI. En una
  instalación nueva la plantilla deja ahí `your_phpvms_apikey`, así que el cliente se presentaba con
  el marcador y **todo daba 401**. Ahora usa `AppConfig.VmsApiKey`, que **prefiere la clave del
  login** y trata un `your_*` como vacío.
- **Y `IsConfigured` sí leía el almacén**, así que el cliente se consideraba configurado, **no pedía
  login** y entraba directo a una sesión rota. Dos caminos, dos fuentes: uno veía la clave buena y el
  otro el marcador. Lo que se arregla es que **los dos lean lo mismo**.
- **`SettingsForm` tenía el mismo defecto** en los campos de la URL y la clave: enseñaba el valor
  crudo del `.config` y, al guardar, podía **escribir el marcador** encima. Ahora enseña también el
  valor resuelto.
- **Comprobado contra el servicio real**, antes de tocar nada: `GET /api/user` con la clave guardada y
  `X-API-KEY` → **200**; sin cabecera, con `Bearer` o con una clave inventada → **401**. Y
  `/api/pireps` sin clave → 401, así que el 200 anterior sí probaba que la clave es válida.
- Sin cambios en la suite: **1 312** (1 311 + la que se omite).

---
## [1.0.2] — 27/11/2026

**El «Error: Colección modificada» al guardar no era el guardado: era el reinicio.** La 1.0.1 lo
atribuyó a `ConfigurationManager.Save` y lo arregló ahí; **esa atribución era falsa** y el piloto
seguía viendo el error, esta vez **después** del aviso de «Configuración guardada», que es la pista
que lo delataba: para cuando el aviso sale, la escritura ya ha terminado.

- **La causa real: `Application.Restart()` enumera `Application.OpenForms` mientras
  `MainForm.OnFormClosing` cierra el OSD y desecha el `NotifyIcon`.** La colección cambia a mitad del
  recorrido y el framework lanza `InvalidOperationException` («Colección modificada; puede que no se
  ejecute la operación de enumeración»), que el `catch` de `BtnSave_Click` enseñaba como «Error:».
  Ahora, tras el aviso, se arranca la instancia nueva con `Process.Start(Application.ExecutablePath)`
  y se sale con `Environment.Exit(0)`: no hay enumeración de ventanas abiertas que se pueda romper.
- **Efecto asumido**: al salir por `Environment.Exit` **no corre `OnFormClosing`**, así que un
  reinicio desde Ajustes **no guarda la posición de la ventana** (en un cierre normal sí). Es menor y
  se prefiere a que el reinicio falle.
- **Lo que sí arregló la 1.0.1 y se queda**: la escritura del `.config` por XML
  (`Helpers/ConfigFileWriter`), que dejó de comerse los comentarios de la plantilla —de **7 692 a
  3 516 bytes** con la versión anterior— y devolvió el guardado a los nueve auto-guardados que
  fallaban en silencio. El diagnóstico estaba mal; el arreglo, no.
- **Y una aclaración sobre el primer arranque**: la clave del login se guarda **por usuario de
  Windows**, no por instalación (`%APPDATA%\vmsOpenACars\api_key.bin`). Descomprimir en otra carpeta
  **no** vuelve a pedir el login, porque el piloto es el mismo; sigue sin viajar a otro equipo, porque
  DPAPI la ata a la cuenta y a la máquina.
- Sin cambios en la suite: **1 312** (1 311 + la que se omite).

---
## [1.0.1] — 27/11/2026

**Guardar Ajustes daba «Error: Colección modificada», y el login estrenaba dos defectos de
disposición.** Los tres son de la 1.0.0, publicada el mismo día.

- **Guardar dejaba de funcionar: `ConfigurationManager.Save` fuera.** El botón Guardar llamaba a
  `OpenExeConfiguration(...).Save(...)`, que en la **app en marcha** lanza `InvalidOperationException`
  («Colección modificada; puede que no se ejecute la operación de enumeración») porque serializa
  secciones mientras el propio `ConfigurationManager` las tiene cargadas; el `catch` lo enseñaba como
  «Error:» y **no guardaba nada**. **No conseguí reproducirlo en frío** —con el `.config` copiado y un
  proceso aparte las nueve claves se escriben bien—, así que el arreglo ataca el mecanismo y no el
  síntoma: `Helpers/ConfigFileWriter` edita el **XML** y toca **solo las claves pedidas**. Ya no se
  llama a `Save` en ningún sitio del cliente.
- **Y de paso, un daño que no se veía: `Save` reescribía el fichero y se comía los comentarios.**
  Medido con la plantilla real: de **7 692 a 3 516 bytes** (los tres binding redirects y las cuatro
  secciones sobreviven). Los comentarios son la única documentación que el piloto tiene a mano, así
  que el escritor nuevo los deja intactos y hay un test que lo fija.
- **Los nueve auto-guardados llevaban tiempo fallando en silencio.** OSD, cabina, guía de rodaje y
  depuración escriben con el mismo `Save` desde sus manejadores, pero con un `catch { }` mudo: por eso
  el error solo se veía al pulsar Guardar. Ahora usan el mismo escritor.
- **El login tenía dos defectos de disposición** (los vio el mantenedor en la primera captura de la
  ventana): `SALIR` estaba en `x = 474` con 120 px de ancho en una ventana de **520**, así que se
  salía **74 px** y quedaba cortado; y la etiqueta de estado (y = 272-306) se solapaba con los botones
  (y = 296), de modo que **los mensajes de error quedaban debajo**. Ahora la ventana mide 520×372, el
  estado va en 266-310 y los botones en 330, dentro del ancho. Y el foco salta a la contraseña al
  abrir si ya hay usuario.
- **El marcador `your_simbrief_user` se veía en Ajustes** y se usaba como usuario de SimBrief en el
  planificador y en el reporte. `ConfigPlaceholders` lo trata como vacío en los tres sitios.
- Tests: `ConfigFileWriterTests` (cambiar una clave sin tocar las demás, añadir sin duplicar, que
  sobrevivan comentarios y redirects, ruta imposible sin lanzar, y crear el fichero si no existe).
  La suite pasa de **1 307 a 1 312**.

---
## [1.0.0] — 27/11/2026

**El cliente sale de beta.** La 1.0.0 es la **0.9.81 más la declaración de producción más una cosa
que sí cambia**, y esa cosa es para quien **instala por primera vez**: hasta v0.9.81 ese piloto se
quedaba sin `vmsOpenACars.exe.config` y dependía de bajarse la plantilla aparte, así que un cliente
recién instalado no podía conectarse a nada. Se **saltan** la 0.9.82–0.9.99: la decisión es del
mantenedor y es explícita, no un despiste de numeración.

Lo que respalda la declaración no es la versión, es lo acumulado: la suite pasa de **684 a 1 289
tests** desde la 0.9.38, el análisis del aterrizaje y el flare cierra el circuito entero —cliente,
contrato con phpVMS, ingesta, IA y gráfico—, y la revisión de ruta **antes** del despegue está
verificada contra el servidor con el caso real del vuelo 863 y SKR11.

- **El primer arranque se configura solo.** La plantilla `App.Release.config` viaja **en el zip**
  —hasta ahora era un `<None>` y el build no la copiaba a la salida, así que el paquete no la
  llevaba— y `Program.Main` la copia a `vmsOpenACars.exe.config` **solo si ese fichero no existe**,
  antes de construir la ventana. **Sin reinicio**: `ConfigurationManager` abre el fichero en el
  primer acceso, no al arrancar, así que basta copiarlo antes de que nadie lea la configuración —y
  eso evita el bucle si la escritura falla—. Con la plantilla recién puesta se abren **Ajustes**, que
  es donde el piloto mete su URL y su clave.
  - **La copia va byte a byte y por un temporal** (`File.Copy` + `File.Move`): si se corta a medias no
    deja un config corrupto en su sitio, que además ya contaría como «existe» y no se reintentaría nunca.
  - **Un config existente no se toca**, ni aunque esté vacío: es la misma regla que hace que el del
    piloto sobreviva a las actualizaciones (`Updater` copia sin borrar). El zip sigue **sin**
    `vmsOpenACars.exe.config`; lo que viaja es la plantilla, con su propio nombre.
  - **Los marcadores `your_*` dejan de ser datos** (`Helpers/ConfigPlaceholders`): sin esto, un piloto
    nuevo pasaba de no tener URL a tener `your_phpvms_url`, que es peor —`NavDataKeyProvider` intenta
    usarla al conectar—. `AppConfig` devuelve `""` para un marcador y `IsConfigured` dice la verdad.
  - **Y la plantilla estaba incompleta**: le faltaba el binding redirect de `System.Data.SQLite` que sí
    lleva el config generado por el build (**3** redirects contra **2**), así que una instalación limpia
    se lo perdía. Ahora las dos listas coinciden exactamente.
  - Tests nuevos: `ConfigBootstrapTests` (copia tal cual, no toca uno existente **ni de 0 bytes**, sin
    plantilla no escribe nada, sin directorio base no lanza) y `ConfigPlaceholdersTests` (`your_*` no es
    configuración; `yourserver.com` sí lo es). La suite pasa de **1289 a 1298** y los idiomas a **567**.
-\ \*\*Login\ por\ usuario\ y\ contraseña:\ la\ clave\ se\ pide,\ no\ se\ copia\.\*\*\ Hasta\ ahora\ el\ piloto\ tenía\ que\n\ \ sacar\ su\ `api_key`\ del\ perfil\ de\ phpVMS\ y\ pegarla\ en\ la\ configuración:\ en\ una\ instalación\ nueva\ eso\n\ \ es\ fricción\ y\ una\ fuente\ de\ errores\ \(clave\ mal\ copiada,\ caducada,\ regenerada\)\.\ Ahora,\ si\ no\ hay\n\ \ clave\ utilizable,\ el\ cliente\ pide\ \*\*usuario\ y\ contraseña\*\*\ \(`POST\ /api/auth/login`,\ implementado\ en\n\ \ phpVMS\ y\ \*\*verificado\ en\ vivo\ el\ 27/11/2026\*\*:\ un\ cuerpo\ vacío\ devuelve\ \*\*400\*\*,\ no\ 404\),\ y\ guarda\n\ \ la\ clave\ que\ recibe\.\ \*\*La\ contraseña\ no\ se\ guarda\ en\ ningún\ sitio\*\*,\ ni\ se\ registra,\ ni\ viaja\ en\ la\n\ \ URL;\ se\ borra\ del\ campo\ en\ cuanto\ el\ intento\ falla\.\n\ \ -\ \*\*La\ clave\ se\ guarda\ cifrada\ con\ DPAPI\*\*\ \(`Services/ApiKeyStore`,\ `%APPDATA%\\vmsOpenACars\\\n\ \ \ \ api_key\.bin`\):\ atada\ a\ la\ cuenta\ de\ Windows\ del\ piloto\ y\ a\ su\ máquina,\ no\ a\ un\ `\.config`\ de\ texto\n\ \ \ \ plano\ que\ acaba\ subido\ a\ los\ foros\.\ Lo\ guardado\ \*\*manda\*\*\ sobre\ la\ `vms_api_key`\ del\ `\.config`,\ que\n\ \ \ \ sigue\ valiendo\ como\ respaldo\ para\ quien\ ya\ la\ tenía\ puesta\ a\ mano\.\n\ \ -\ \*\*Solo\ HTTPS\*\*\ \(`AuthLoginContract\.IsSecureUrl`\):\ la\ respuesta\ entrega\ una\ credencial\ de\ larga\ vida\.\n\ \ -\ \*\*Los\ códigos\ se\ distinguen\*\*:\ `401`\ contraseña\ mal,\ `403`\ cuenta\ no\ activa,\ `429`\ demasiados\n\ \ \ \ intentos\ \(10\ fallos\ por\ cuenta\ en\ 15\ min,\ `throttle:10,1`\ por\ IP\)\.\ Un\ `429`\ convertido\ en\n\ \ \ \ «credenciales\ incorrectas»\ haría\ que\ el\ piloto\ insistiera\ y\ alargara\ el\ bloqueo,\ así\ que\ no\ se\n\ \ \ \ reintenta\ en\ bucle\.\n\ \ -\ \*\*`created`\*\*\ viene\ en\ la\ respuesta\ y\ se\ informa\ \(«se\ ha\ creado\ tu\ clave»\),\ sin\ deducirlo\ del\ `200`\.\n\ \ -\ La\ URL\ que\ el\ piloto\ escribe\ en\ el\ login\ vale\ \*\*ya\*\*\ en\ esa\ sesión\ \(`AppConfig\.SessionVmsApiUrl`,\n\ \ \ \ porque\ `ConfigurationManager`\ ya\ leyó\ el\ fichero\)\ y\ se\ guarda\ para\ los\ arranques\ siguientes\.\n\ \ -\ Tests:\ `AuthLoginContractTests`\ \(200\ con\ y\ sin\ `api_key`,\ los\ cinco\ códigos,\ cuerpo\ ilegible,\ HTTPS,\n\ \ \ \ el\ endpoint\ sin\ barra\ doble,\ el\ cuerpo\ con\ solo\ dos\ campos\)\.\ La\ suite\ pasa\ de\ \*\*1298\ a\ 1307\*\*\ y\ los\n\ \ \ \ idiomas\ a\ \*\*583\*\*\.
- **Plataformas soportadas: Windows de 64 y de 32 bits**, y se mantiene así a propósito. El `.exe` es
  `AnyCPU` con **`Prefer32Bit=false`**, así que el proceso va a 64 bits en un Windows de 64 y a 32 en
  uno de 32; `CorFlags` lo confirma (`ILONLY 1`, `32BITREQ 0`, `32BITPREF 0`). El zip lleva **las
  cuatro nativas** —`x86`/`x64` de `pdfium` y de `SQLite.Interop`— y por eso pesa **10,7 MB**:
  **5,4 MB son las de 32 bits** (`pdfium` 3 922 KB y `SQLite.Interop` 1 555 KB). **No se quitan «para
  optimizar» sin cambiar el `.exe` a `x64` o añadir una guarda de arranque**: sin ellas, un Windows de
  32 bits arranca y falla al usar SQLite o el PDF, con un mensaje de `NativeFailure` en vez de al
  empezar. Queda escrito aquí para que la próxima persona que vea ese peso sepa qué está pagando.
- **El paquete es el mismo que el de la 0.9.81**: mismo actualizador, mismo `Updater`, y el
  `.config` del piloto sigue sin viajar (el zip **no** lleva `vmsOpenACars.exe.config`, que es el que
  tiene la `vms_api_key`).
- **La deuda no desaparece con el número**: lo que queda pendiente —rotar las claves, `vmsOpenAcars.txt`,
  el grafo por `node_id`, `landing_rate = 0` frente a `null`, `route_ack` de ida y vuelta— sigue en
  `Docs/DEUDA-Y-DECISIONES.md`. La 1.0.0 dice que lo que hay es estable, no que no haya decisiones
  pendientes.

---

## [0.9.81] — 25/11/2026

**El OSD pasa al estilo de la tarjeta de referencia y a pintado propio.** Hasta v0.9.80 era un
`Label` centrado en **Consolas 17 Bold** sobre un rectángulo de **540×78**; el mantenedor pidió
la estética de otra tarjeta ACARS (fondo casi negro con tinte morado, esquinas redondeadas,
rótulos en versalitas con *tracking*, números enormes y una píldora de veredicto) y que **el
mensaje del toque** fuera esa tarjeta.

- **Sin tocar el texto de los mensajes existentes.** `"PENALTY  NAV LIGHTS  −5 PTS"`,
  `"OVERSPEED  250 KTS"`, `"TAXI OUT"` y compañía se siguen emitiendo igual; solo cambia cómo se
  pintan. La plantilla simple parte por el **separador doble**: la primera parte es la etiqueta y
  el resto el detalle, sin reinterpretar ninguna palabra.
- **Pintado propio con GDI+** (`UI/OsdCardRenderer`), fuera del `Label`. La tarjeta del toque es
  `ShowCard(OsdCardPayload)` —**720×200** lógicos, escalados con el `DeviceDpi` real— y la
  plantilla simple se ajusta al texto. **Segoe UI sustituye a Consolas** en todo el OSD; no se
  distribuye ninguna fuente.
- **Paleta y texto en helpers puros:** `Helpers/OsdStyle` (colores, familia, tamaños en puntos y
  *tracking*) y `Helpers/OsdCardText` (menos tipográfico **U+2212**, G con dos decimales, actitud
  con U+00B0, punto medio `·`, hora UTC `HH:mmz`). Sin dato la línea desaparece; el contador de
  toques **no se pinta** porque el cliente solo conserva el último touchdown.
- **La píldora de la tarjeta se eligió por severidad y no por la tabla única del G**, así que
  **1,21 g salía `Normal` en el OSD y `Perfect` en el registro** (el mismo defecto que cerró la
  v0.9.74). Se corrige dentro de la 0.9.81: `LandingBadge` solo recibe el **G medido** y devuelve
  `GForceBands.LabelKey`; el color también es el de la banda (`Smooth` verde, `Firm` verde suave,
  `Hard` ámbar, `Severe` coral). **Sin G no hay píldora**: no se inventa un veredicto.
- **Se conserva intacto** el click-through (`WM_NCHITTEST → HTTRANSPARENT`), `TopMost`, la
  animación de opacidad, el parpadeo de `Critical` y `osd_opacity`/`osd_duration_seconds`/
  `osd_screen_index`. Las esquinas se recortan con una `Region` redondeada —funciona con
  `Opacity`— y por eso el borde de la esquina no tiene antialias; el relleno y el texto sí.
- **Banco de pintado** `OsdCardRenderer.GeneratePreviewImages()`: dos PNG en
  `%TEMP%\osd-preview\` con el toque real de `YxzZxO92Qnbxlqla` (−219 fpm, 1.21 G, 138/141 kt,
  3.5°/0.0°) y con `PENALTY  NAV LIGHTS  −5 PTS`. No se commitean.

**Tests:** 1289 (1288 pasan, 1 se omite sola). Nuevos: `OsdStyleTests`, `OsdCardTextTests`,
`OsdCardPlacementTests` y `OsdCardRendererTests`; ninguno instancia el `Form` —el pintado se
comprueba sobre un `Bitmap`—. Los dos `.json` quedan simétricos en **565 claves**. Detalle en
`Docs/architecture.md` → "OSD: la tarjeta pintada (v0.9.81)".

---

## [0.9.80] — 24/11/2026

**Cuatro defectos medidos en el PIREP real `YxzZxO92Qnbxlqla`** (B738 SSW, MSFS 2024, MPTO→SKCG,
v0.9.79): dos criterios disparaban con el ruido de los instrumentos, el aviso del NavMap seguía
saliendo porque su texto llevaba `⚠️`, el mensaje del Vref se contradecía consigo mismo y el «desde»
del log de flaps no era el último porcentaje anunciado.

> **Esto cambia la puntuación.** La banda de 50 fpm del descenso excesivo deja de cobrar 5 puntos a
> los vuelos cuyo VS esté entre **−1.001 y −1.050 fpm**; los que estén por debajo de −1.050 siguen
> cobrando igual. Es una decisión del mantenedor, tomada con las cifras de este PIREP: −1.007 fpm
> son 7 sobre el umbral nominal y no una maniobra inestable. **No se relaja ningún otro criterio**
> de la compuerta (velocidad, bank, pitch, gear, flaps).

### 1. Los umbrales disparan con el ruido del instrumento

Dos avisos del mismo vuelo saltaron por resolución de instrumento, no por una violación:

```
03:38:53  ⚠️ BELOW MINIMUMS: 206 ft MSL < DA 207 ft (threshold 7 ft + 200)   ← 1 ft
03:24:14  ⚠️ APPROACH GATE: Excessive descent -1007 fpm (−5)                ← 7 fpm
```

El segundo costó **5 puntos**. El primero saltaría en todos los aterrizajes: el altímetro tiene una
resolución de ~10 ft.

- **`Helpers/MinimumsTolerance`** (puro, con test): la DA se compara con una banda de **15 ft** —1,5
  pasos de la cuantización de ~10 ft—. Para el caso real (DA 207 ft) el umbral efectivo es **192 ft**:
  los **206 ft no avisan**, y una bajada de **185 ft** (22 por debajo) sí. La igualdad en el borde
  (exactamente 15 ft) no cuenta: el criterio es «más de 15 ft».
- **`Helpers/ExcessiveDescentTolerance`** (puro, con test): el umbral nominal de −1.000 fpm se queda
  como referencia y el **efectivo pasa a −1.050 fpm** (50 de margen). **−1.007 no cuenta** y
  **−1.200 sigue contando**.
- Los dos mensajes publican el umbral efectivo para que el registro sea transparente:
  `… < DA 207 ft − 15 ft de tolerancia = 192 ft efectivo (umbral 7 ft + 200)` y
  `… Descenso excesivo -1007 fpm (umbral efectivo -1050 fpm) (−5)`.
- **Tests**: `ApproachToleranceTests` (6: los dos casos reales, la bajada de verdad y los dos bordes)
  y el caso MPTO de `ApproachValidatorMinimumsTests`, que pasa a fijar que **333 ft contra 334 ft ya
  no avisa** y que **318 ft sí** (334 − 15 = 319).

### 2. `NavMap` seguía saliendo: el `⚠️` anulaba la marca de depuración

El PIREP traía `03:39:12 ⚠️ NavMap: runway not found for SKCG (heading 0°)`. La 0.9.79 ya había
pasado el emisor del toque a `_cb.LogDebug`, pero la línea seguía pintándose: el texto de
`Lnm_RunwayNotFound` **empieza por `⚠️`**, y `DebugLogPolicy` protege ese prefijo **antes** de mirar
la marca explícita (la guarda de «nunca ocultar»). La marca no puede saltarse la guarda, así que el
arreglo estaba incompleto aunque la llamada fuese la correcta.

- **`TelemetryCoordinator.LookupTakeoffRunwayData`** (`Lnm_TakeoffRunwayNotFound`) pasa a
  `_cb.LogDebug` con `Theme.SecondaryText`: es la siguiente que hubiera salido en otro vuelo.
- **Los dos textos pierden el `⚠️`** en `es.json` y `en.json` (la clave no cambia): `NavMap: pista no
  encontrada…` y `NavMap: pista de despegue no encontrada…`. Así la marca explícita oculta la línea
  de la pantalla, la deja en el PIREP con `[DBG] ` y no la convierte en un aviso accionable.
- **Revisados todos los `Lnm_*` con `⚠️`**: `Lnm_RunwayNotFound` y `Lnm_TakeoffRunwayNotFound` son
  los dos únicos de «pista no encontrada» y quedan en depuración. `Lnm_ArrivalAirportMismatch`,
  `Lnm_DiversionDetected` y `Lnm_DistanceMismatch` **se quedan visibles** (son eventos del vuelo o
  marcan la llegada para revisión). `Lnm_Available`/`Lnm_NotConfigured`/`Lnm_NotFound` son
  información de arranque con `🗺️` y no se tocan.
- **Test**: `DebugLogPolicyTests.LosDosAvisosDePistaNoEncontrada_SeOcultanComoDepuracion` lee los dos
  `.json` y falla si alguien repone el `⚠️`.

### 3. El mensaje del Vref se contradecía

```
ℹ️ APPROACH GATE: Speed 172 kts NOT evaluated — the plan's Vref (148 kt) does not look
   like the aircraft's (Vref 148 kt, Vapp 153 kt (del plan), peso de planeo 143,069 lb)
```

Decía que el Vref del plan no se parecía al del avión y a continuación enseñaba **el mismo 148**. La
omisión del criterio es correcta (`ApproachSpeedWindow.PlanVrefExplainsSpeed`: 172 ≥ 148 + 8, otra
configuración de flaps); lo que estaba mal era el texto.

- Texto nuevo en los dos `.json`, **sin tocar la clave ni el comportamiento**: los 172 kt son **24
  por encima** del Vref del plan (148), lo que corresponde a otra configuración de flaps, y por eso
  el criterio de velocidad no aplica. El número de diferencia se calcula en el punto de llamada
  (`ctx.IAS − VrefKt`), no se escribe a mano.

### 4. El «desde» del log de flaps no era el último anunciado

Dos líneas reales del vuelo:

```
03:36:39  75% → 87%   ← lo último anunciado había sido 62%
03:40:47  62% → 50%   ← lo último anunciado había sido 75%
```

- **Causa raíz**: en `Helpers/FlapTransitionGate`, al asentarse un valor en el **mismo detente ya
  anunciado** se guardaba su porcentaje exacto como «desde» (la línea 92-108 de la 0.9.79). 62 % y
  75 % caen en la **misma banda 6**, así que el 75 exacto nunca publicado contaminaba el origen de la
  transición siguiente.
- **Arreglo**: el «desde» es `_lastAnnouncedPercent`, que solo cambia al **sembrar** y al **anunciar**;
  el valor exacto del candidato solo puede afinar el **destino**. Las dos líneas pasan a ser
  `62% → 87%` y `75% → 50%`.
- **Tests**: dos nuevos en `FlapTransitionGateTests` con las dos secuencias literales de porcentajes.

### Cifras

- **548 claves** en `es.json` y `en.json` (sin altas ni bajas; cambian los textos de
  `Log_ApproachGateVs`, `Log_BelowMinimums`, `Log_ApproachGateSpeedPlanVref`, `Lnm_RunwayNotFound` y
  `Lnm_TakeoffRunwayNotFound`).
- **1.260 tests** (1 se omite sola), **9 más** que en la 0.9.79: 6 de `ApproachToleranceTests`, 2 de
  `FlapTransitionGateTests` y 1 de `DebugLogPolicyTests`.
- Build **Debug** y **Release** limpios; `ProductVersion` de `bin\Release\vmsOpenACars.exe` =
  **0.9.80**.

---

## [0.9.79] — 24/11/2026

**Cuatro defectos medidos en el PIREP real `l5QVxBEmJ4yOaY2O`** (B738 SSW, MSFS 2024, SKRG→MPTO,
v0.9.78): el log de flaps escribía una transición por cada temblor del addon, el TCH se usaba como
altitud de decisión y producía un «BAJO MÍNIMOS» imposible, la pintura seguía inventándose a partir
de un token del título y el aviso del NavMap retirado seguía saliendo como si fuera accionable.

### 1. Los flaps escriben una línea por cada temblor

En la aproximación, **siete transiciones en seis segundos** entre 62 %, 75 % y 87 %:

```
01:49:27  62% → 87%
01:49:28  87% → 62%
01:49:29  62% → 87%
01:49:29  87% → 75%
01:49:31  75% → 87%
01:49:32  87% → 75%
01:49:33  75% → 87%
```

y en el despegue, **doce en quince segundos**, con saltos imposibles (`0 % → 38 %` y `38 % → 13 %`
en el mismo segundo): `00:59:43 0→25 · 00:59:44 25→38 · 00:59:44 38→13 · 00:59:45 13→0 ·
00:59:45 0→38 · 00:59:46 38→13 · 00:59:47 13→38 · 00:59:47 38→13 · 00:59:49 13→38 ·
00:59:49 38→13 · 00:59:53 13→25 · 00:59:57 25→38`. El piloto movió la palanca **una vez**.

- **Causa raíz**: `TelemetryCoordinator.OnFlapsChanged` escribía la línea **en cuanto** llegaba un
  cambio; el detector de FSUIPC ya agrupaba por bandas, pero no esperaba a que el valor se asentara.
- **`Helpers/FlapTransitionGate`**: portero puro con estado. Solo deja pasar un detente cuando el
  valor se queda **1,5 s** en el mismo `FlapsScale.BandKey` **y** ese detente es distinto del
  último anunciado. Se alimenta en cada ciclo de 20 Hz, así que el detente final se anuncia sin
  esperar a otro cambio.
- **Por qué 1,5 s**: los falsos sostenidos de las dos secuencias duran entre 0,5 y 2 s; el único que
  supera el umbral sin ser el detente ya publicado es el 75 % del 01:49:29–01:49:31, que cae en la
  misma banda que el 62 % anterior. Resultado: la secuencia de siete transiciones queda en **una**
  línea (el 87 % final) y la de doce en **dos** (el 13 % que se sostiene hasta 00:59:53 y el 38 %
  final), no en doce. Un umbral de 1 s volvería a escribir el temblor; uno de 2 s retrasaría un
  cambio real sin ganar nada.
- **Tests**: `FlapTransitionGateTests` con las dos secuencias literales (una línea / dos líneas), un
  cambio real 38→50 sostenido (sí se anuncia) y un temblor dentro de la misma banda (no).

### 2. El TCH se usaba como altitud de decisión

La línea real `01:51:46 ⚠️ BELOW MINIMUMS: 49 ft MSL < DA 50 ft` comparaba una altitud **MSL** con
una altura **sobre el umbral** en un campo con el umbral a **134 ft**: un avión a 49 ft MSL estaría
bajo tierra. Los 50 ft eran el **TCH** (`glideslope.altitude_ft` → `IlsData.GlideslopeAltFt`), que
`ApproachValidator.SetApproachData` prefería sobre la elevación del umbral.

- **NavData no publica mínimos de carta**: ni `NavIls` (ident, frecuencia, rumbo, glideslope) ni
  `NavApproach` (tipo, sufijo, pista, fixes, legs, transiciones) traen `da_ft`/`dh_ft`/RVR. No se
  inventa: `Helpers/DecisionAltitude` devuelve **umbral + 200 ft** (CAT I estándar) y **nada** si
  no hay elevación del umbral (> 0). Sin elevación no se compara, no se marca y no se penaliza.
- En MPTO la DA queda en **334 ft MSL** (134 + 200); 49 ft MSL no dispara el aviso (además está por
  debajo de la elevación del umbral, no es una bajada de mínimos en el aire) y 333 ft sí.
- La línea del aviso dice ahora de dónde sale la DA: `… < DA 334 ft (umbral 134 ft + 200)`.
- **Tests**: `DecisionAltitudeTests` (TCH ≠ DA, sin elevación no hay DA) y dos casos nuevos en
  `ApproachValidatorMinimumsTests` (MPTO real y umbral sin elevación). El scoring no cambia: el
  aterrizaje sigue limpiando la bandera (`ClearBelowMinimumsIfLanded`).

### 3. `🎨 Pintura: PAX` y la heurística del «primer token plausible»

Con el título real `737-800 PAX SSW HD` el log pintaba `PAX`. Es la **tercera vez** el mismo tipo de
fallo: `777-200LR` → `777` (v0.9.16), `ATR 72-600 Passenger` → `ATR` (v0.9.67) y ahora `PAX`.

- **Se retira la heurística**: `Helpers/AircraftLivery` ya no devuelve «el primer token que no sea
  fabricante y no lleve dígitos». **Solo** pinta un nombre de aerolínea reconocible escrito en el
  título, o el código de aerolínea del plan (`SimbriefPlan.Airline`) **si el título también lo
  contiene como token** (la pintura es lo que el avión dice llevar, no lo que el plan espera).
- `737-800 PAX SSW HD`, `777-200LR` y `ATR 72-600 Passenger` → **sin pintura**; `British Airways`,
  `Avianca`, `LATAM` o `Airbus A320neo VHR` siguen saliendo. `B738 AAL` sin el código en el plan ya
  no es pintura. Tests en `AircraftLiveryTests`.

### 4. `⚠️ NavMap: runway not found for MPTO (heading 0°)`

El emisor **sí existía** (`TelemetryCoordinator.LookupRunwayData`, al no resolver la pista con la
base LNM) y salía como `⚠️` de color `Warning`. Esa pista se buscaba por el camino **LittleNavMap**,
retirado (`lnm_db_path` deprecated; los campos de `FlightScoreData` son «optional — populated when
LNM DB is configured» y `ScoringService` solo puntúa si hay datos); el `heading 0°` delata que se
llamaba sin rumbo. Pasa a `_cb.LogDebug` con `Theme.SecondaryText`: **no se pinta por defecto**
(`debug_log`), **no** es un `⚠️` accionable y **sigue en el PIREP con `[DBG] `** si ocurre en vuelo.
Se documenta aquí y no se deja como aviso normal.

### Cifras

- **548 claves** en `es.json` y `en.json` (sin altas ni bajas; solo cambia el texto de
  `Log_BelowMinimums`, que ahora lleva el umbral).
- **1.251 tests** (1 se omite sola), **11 más** que en la 0.9.78: 5 de `FlapTransitionGate`, 3 de
  `DecisionAltitude`, 2 de mínimos con el MPTO real y 1 de pintura.
- Build **Debug** y **Release** limpios; `ProductVersion` de `bin\Release\vmsOpenACars.exe` =
  **0.9.79**.

---

## [0.9.78] — 19/11/2026

**El informe de arranque y el aviso del enlace con el simulador dejan de ensuciar el log, con una
marca explícita y sin adivinar por el texto.** El mantenedor arrancó su cliente y seguía viendo
**ocho líneas de diagnóstico**: el aviso del enlace (`The connection to the simulator could not be
opened…`), la excepción cruda de FSUIPC, el inventario de nativas, la bitness del proceso y las tres
líneas de equipo (GPU, CPU, sistema). La 0.9.77 las dejaba pasar porque su clasificación es una
**lista cerrada de prefijos** y estas líneas no tienen ninguno en común con los volcados del vuelo.
Y el aviso del enlace **no se puede casar por prefijo de ninguna manera**: está **traducido** y
empieza por «The connection to the simulator…» en inglés o por «No se pudo abrir la conexión…» en
español, y los dos textos cambian con la plantilla. De ahí la decisión: **marcar en el punto de
llamada, no clasificar por el contenido**.

### Added

- **`UIService.AddLogDebug(message, color)`** (v0.9.78): el camino explícito. `UIService.AddLog`
  conserva su firma y su comportamiento; las dos entradas desembocan en el **mismo punto de
  decisión** privado, que clasifica una sola vez y usa ese resultado para la pantalla y para el
  espejo. Siguen valiendo las reglas de la 0.9.77: **solo se filtra la línea visible**, el espejo
  al PIREP recibe todo con `[DBG] ` delante, y `debug_log` manda (apagado no se pinta, encendido sí,
  en caliente).
- **`DebugLogPolicy.IsDebug(bool markedExplicitly, string message)`** y `ForPirep`/`MessageForPirep`
  con la marca: la clasificación por texto se queda **tal cual** para las cinco familias de la
  0.9.77 (`🛠`, `↳ `, `Reversa:…`, `Motor: `, `📊 PIREP Status: `) y la marca es **otra vía de
  entrada**. El camino de la marca viaja por `TelemetryCallbacks.LogDebug` → `MainViewModel.OnLogDebug`
  → `UIService.AddLogDebug` (el aviso del enlace nace en `TelemetryCoordinator`).
- **Los siete puntos de llamada** (siete líneas de log; la octava es la variante española del aviso
  del enlace), todos marcados como depuración:
  - `SimLink_Unavailable` (`TelemetryCoordinator.OnFsuipcConnectionFailed`, el aviso traducido);
  - `Log_SimLinkFailed` (misma función, la excepción cruda con tipo y mensaje);
  - `Log_Natives` (`MainForm`, el inventario de las cuatro nativas);
  - `Log_Bitness` (`MainForm`, proceso/Windows/elevación);
  - `SystemInfoHelper.OsSummary`, `CpuSummary` y `GpuSummary` (`MainForm`, el informe de equipo).
  **No se toca** el batch de `StartFlight` que manda CPU/GPU/OS a phpVMS (`MainViewModel`): esos
  datos siguen viajando al servidor; lo que se oculta es **la copia visible**.
- **La guarda de «nunca ocultar» manda también sobre la marca.** `IsDebug` comprueba primero los
  prefijos protegidos (`⚠️ ✅ ── 🛬 ⛽ 🎙️ 🎯 🅿️ 🛫 🔄 ✖️ ❌ ⛔ ℹ️`) y una línea sin letras ni
  dígitos: una línea marcada por error que empiece por `⚠️` **no se oculta ni se prefija**. Lo fija
  `DebugLogPolicyTests`, para que una marca mal puesta no pueda tapar una penalización.
- **`Docs/architecture.md`**: la sección "La marca explícita de depuración (v0.9.78)".

### El aviso que el piloto deja de ver

Si se oculta `SimLink_Unavailable`, al arrancar **sin el simulador abierto el piloto no verá ninguna
explicación en el log**: es lo que pidió el mantenedor. La información **sigue en el PIREP con
`[DBG] `** si ocurre durante un vuelo, y **el estado de conexión del simulador sigue visible en la
interfaz** (`AWAITING SIM` / nombre del simulador y el indicador de ACARS). No se ha inventado un
texto corto nuevo.

**Arranque frente a vuelo (importante, y no es lo mismo).** El espejo al PIREP solo actúa con un
PIREP activo: la condición exacta es `!string.IsNullOrEmpty(_flightManager?.ActivePirepId)` **y**
`AcarsLogMirror.ShouldMirror(message)` (esta última solo descarta el aviso del RAAS). Por eso:
- Las líneas de **arranque** marcadas como depuración, con `debug_log` apagado, **no se guardan en
  ningún sitio**: ni en pantalla ni en el PIREP. Con la casilla encendida se ven en pantalla y, si
  ya hubiera PIREP, se espejan con `[DBG] `. **Ocultar el informe de arranque lo elimina del
  registro de esa sesión; no se conserva en el servidor.** Es la contrapartida de tenerlo limpio.
- Las líneas de depuración **durante el vuelo** (las cinco familias de la 0.9.77 y el
  `Log_SimLinkFailed` si ocurre en vuelo) sí se espejan al PIREP con su bandera.

### Cifras

- **548 claves** en `es.json` y `en.json` (sin claves nuevas: la marca no necesita traducción).
- **1.240 tests** (1 se omite sola), 4 más que en la 0.9.77.

---

## [0.9.77] — 19/11/2026

**El log del vuelo deja de enterrar los eventos bajo los volcados de diagnóstico, y el PIREP sigue
recibiendo todo.** El log de un vuelo normal mezclaba fases, toque, combustible y penalizaciones con
los volcados que el cliente escribe para diagnosticar los addons. En el PIREP real
`ez9OqzRnYxbnGLR8` el chatter del rodaje (`↳ TWY A, Next B4`) salió decenas de veces y el panel del
PMDG volcó su estado dos veces por vuelo, entre los diagnósticos de la reversa y el de ralentí. Ahora
esos volcados **se ocultan de la pantalla del piloto por defecto** (clave `debug_log`, **ausente =
apagado**), con una casilla en Settings que aplica **en el acto, sin reiniciar**. **Lo que se filtra
es solo la línea visible**: el log del PIREP y la tabla `acars` siguen recibiendo **todo**, con una
bandera en el texto para poder filtrarlo después. No se toca ningún campo del cuerpo del POST.

### Added

- **`Helpers/DebugLogPolicy`** (puro, `internal static`): clasifica una línea con una **lista cerrada
  de prefijos** y decide si se pinta. Sin texto devuelve `true` (no se oculta nada por accidente). La
  regla de oro —si el piloto no puede actuar sobre la línea y no describe un evento del vuelo, es
  depuración— está escrita en el propio helper: nada que empiece por `⚠️`, `✅`, `──`, `🛬`, `⛽`,
  `🎙️`, `🎯` o `🅿️` puede ocultarse, ni una línea de puntuación.
- **Ajuste `debug_log`** en `AppConfig` con campo estático (setter en caliente, como `McduLook` o los
  `_osd*`). **No se añade a `App.config` ni a `App.Release.config`**: ausente = `false`.
- **Casilla *Show debug lines*** en `SettingsForm`, en la columna derecha y **compartiendo la celda**
  con la guía de rodaje (no cabe una fila nueva de 35 px: la rejilla ya está justa). Para que el
  rótulo español («Mostrar líneas de depuración», 235 px) quepa junto al otro check, la columna de
  controles de la rejilla derecha pasa de 65 % a 73 %; la ventana y su `MinimumSize` **no cambian**
  (920×590). Dos claves nuevas, simétricas en `es.json`/`en.json` (**548** en cada uno).
- **`[DBG] ` en la copia que va al PIREP.** `AcarsLogMirror.MessageForPirep` antepone el literal
  exacto `[DBG] ` a las líneas de depuración; la constante vive en `DebugLogPolicy.DebugPrefix` y es
  el **único** sitio que compone la bandera (idempotente: no se duplica). Es constante y **sin
  traducir** para que phpVMS pueda filtrar con `LIKE '[DBG] %'` o un `starts_with` sin depender del
  idioma. La copia de pantalla **no** lleva la bandera.
- **`Docs/architecture.md`**: la sección "El filtro de las líneas de depuración del log (v0.9.77)" con
  la lista cerrada, el porqué del espejo intacto y la bandera.

### Lo que se oculta (lista cerrada, con una línea literal de cada tipo)

- **`🛠`** — el volcado crudo del panel del addon:
  `🛠 Enroute: PMDG: powered=1 cmd=10 cws=00 ap=00 fd=10 lnav=1 vnav=1 … · CAB cint=OFF nofum=AUTO publicado=si (SDK) · ABRK OFF act=0 publicado=si`
- **`↳ `** — el chatter del «Next» del rodaje, en los dos idiomas:
  `↳ TWY A, Next B4` · `↳ CALLE A2, Próximo a A1`
- **`Reversa: monitoreando`**, **`Reversa: no detectada`** y **`Reversa: máximo del rodaje`**:
  `Reversa: monitoreando despliegue post-aterrizaje (offset 0x207C/0x217C)` ·
  `Reversa: no detectada (offset 0x207C sin datos — addon puede no soportarlo)` ·
  `Reversa: máximo del rodaje  ENG1 100.0%  ENG2 100.0%  — cool-down 180s requeridos`
- **`Motor: `** — el volcado de ralentí y OAT al entrar en pista:
  `Motor: ENG1 idle 291s [STAB ✓]  ENG2 idle 942s [STAB ✓]  OAT 16°C`
- **`📊 PIREP Status: `** — el código de estado que devuelve phpVMS: `📊 PIREP Status: TXI`

**No se oculta** nada que cuente un evento o una penalización: `⚠️ PENALTY: …`, `── ON BLOCK ──`,
`🛬 Landing recorded: …`, `⛽ Taxi Out fuel: 271 kg`, `🎙️ RAAS: …`, `✅ Vuelo reportado…`,
`🎯 FLARE TRACK START: …`, `🅿️ Parking Brake: SET`, y `Reversa: desplegada  ENG1 11% ENG2 2%`, que
es el despliegue real del toque y no un diagnóstico.

### Tests

- **`DebugLogPolicyTests`** con las líneas **literales** de `ez9OqzRnYxbnGLR8`: los tres volcados del
  briefing ocultos con el ajuste apagado y visibles con él encendido; la lista cerrada completa; las
  ocho líneas que **no pueden ocultarse nunca**; el **log completo del vuelo** (14 líneas, 7 volcados)
  conservando todos los eventos; sin texto no se oculta; la bandera `[DBG] ` solo en el espejo y sin
  duplicarse; y el setter en caliente.
- **`SettingsFormLayoutTests.ElCheckDeDepuracionCabeJuntoAlDeLaGuiaYVieneApagado`**: la casilla existe
  desmarcada sin la clave, **cabe de verdad** en el ancho del panel (no solo compila) y la ventana
  sigue en 920×590.
- **1236 tests** (1 se omite sola).

---

## [0.9.76] — 19/11/2026

**La pista de la toma se resuelve con la posición del primer contacto, y la traza guarda el toque.**
El primer vuelo con la 0.9.75 (`nELjXrV8mvZg2PZK`, SKBO→SKBG 35, B738) llegó con `runway_name = "35"`
pero con **todos los campos de pista a `null`** y con `stopped:on-ground` sin una sola muestra en
tierra. Las dos cosas eran del cliente, y las dos están corregidas.

### Fixed

- **La geometría de la pista se resolvía con la posición del evento de FSUIPC, no con la del toque.**
  En ese vuelo el toque fue a las **02:40:53** y el evento `TouchdownDetected` llegó a las
  **02:41:26** —33 s de rodadura—, cuando la posición ACARS ya estaba **pasada el extremo** de la 35
  (02:41:29: 7,13766 / −73,18909; el extremo es 7,1364 / −73,1887). `FindTouchdownRunway` devolvía
  null (`⚠️ NavMap: pista no encontrada para SKBG (rumbo 330°)`), y `threshold_elevation_ft`,
  `end_elevation_ft`, `tch_ft`/`tch_source`/`tch_unavailable`, `glide_slope_deg`, `runway_length_ft`,
  `offset_threshold_ft`, `touchdown_dist_ft` y `centerline_dev_ft` se quedaban a null/0. Ahora
  `LookupRunwayData` usa `TouchdownLat`/`TouchdownLon`/`TouchdownHeadingDeg` del `TouchdownState`,
  capturados por `RegisterTouchdown` en el instante del toque. Con la posición de las 02:40:51
  (7,12213 / −73,18308, rumbo 339) la 35 está en el footprint y sus campos se copian: umbral 3.854,
  extremo 3.901, `displaced_threshold`, senda 3,0, longitud 7.811, offset 421 y distancia real.
- **`stopped:on-ground` sin ninguna muestra en tierra** (`FlareCapturePolicy`). El motivo de cierre
  era cierto —la primera muestra con `on_ground = true`—, pero la regla «la muestra del cierre no
  entra en la traza» la descartaba: la traza acababa en la última muestra en el aire (1,2 ft,
  `dist = −1.806`) y el consumidor no podía situar el toque (phpVMS lo inventaba 484 ft antes con su
  respaldo de `agl <= 0`). Ahora **la muestra del toque sí se guarda** para `stopped:on-ground` (la
  única excepción; `stopped:post-touchdown` sigue sin guardar la suya, que es la frenada): la traza
  termina con `on_ground = true`, `radio_alt_ft ≈ 0` y el `dist_ft` del toque.
- **El G del toque se perdía con el evento tardío.** La ventana de 1 s se evaluaba a las 02:41:26 y
  `TouchdownGForce` quedaba a 0: el log decía «— G» y el scoring omitía el criterio. `RegisterTouchdown`
  cae ahora a `LastRawData.GForce` (el G del frame del toque) cuando `TouchdownGForce` viene a 0; el
  log y el registro usan ese.

### Added

- **`Docs/VERIFICACION-0.9.75-nELjXrV8mvZg2PZK.md`**: la primera verificación con un vuelo real de la
  capa de altura —cero del B738 8,05, `radio` 400,08 = 408,14 − 8,05, 95 muestras, 39 con AGL legado
  negativo, ninguna `on_ground`— y el diagnóstico de los dos fallos de arriba. La traza de la 0.9.75
  **sí estaba alineada al umbral legal** (usa el offset del umbral de aproximación, 421); lo que
  faltaba era el **campo** `offset_threshold_ft`, que ahora llega.

### Tests

- `FlareCapturePolicyTests.EnTierraYPasadoElUmbral_TambienCierra` exige ahora `KeepSampling` y la
  muestra del toque contada; el cierre por `post-touchdown` sigue sin guardar la suya.
- **1223 tests** (1 se omite sola).

---

## [0.9.75] — 18/11/2026

**La capa de altura del aterrizaje acordada con phpVMS y NavData.** El `agl_ft` del cliente deja de
ser la única altura: viaja con **su referencia declarada**, la altura de **ruedas** del
radioaltímetro se publica con el **cero del addon**, y los cinco campos de pista (umbral, extremo,
TCH derivado y senda) llegan desde NavData. Lo que lo motiva, medido en las trazas reales:

- `ez9OqzRnYxbnGLR8` (SKBO→SKBG, 35): **64 de 99** muestras aéreas con `agl_ft < 0`, mínimo **−23 ft**;
  la referencia del plan era **3.901** y el umbral **3.854**, un desfase de **47 ft, no 23**. La
  «puerta de 10 ft» medía a **57 ft** sobre el plano del umbral.
- `9o45JZ5eAVZ11qAe`: el **+6.964** no era un AGL ni una consulta fallida; era un **vuelo retomado**
  a las 05:56:03 cuyo plan reconstruido tenía `DestinationElevation = 0`, así que el AGL era la MSL.
- `0aNnVLMo8pxpbNPq`: el **−1.076** era un **go-around**; la fase pasó a `Climb` a las 02:10:53 y la
  referencia saltó al origen (UAAA 2.238) estando sobre VIAR (756): **−1.471 ft en una muestra**,
  contra los 1.482 de diferencia entre los dos aeródromos.
- `Og9zwbrrmjob0MXv`: **111,4 ft** de desfase real (MPTO aeropuerto 135, umbral 03R 21), no ruido.

### Added

- **`alt_msl_ft` y `radio_alt_ft` en cada muestra del flare**, y **`radio_alt_zero_ft` en `metrics`**.
  `radar_alt_ft` se queda como **indicación cruda**; `radio_alt_ft` es la **altura de ruedas**
  (`max(0, radar − cero)`), porque el mismo A320 da **0,41 ft** en el ToLiss y **12,15** en el Fenix.
  El cero se mide una vez por vuelo como la **mediana de las muestras en tierra del principio**
  (`Helpers/RadioAltPolicy`, puro, con test). Sin cero (vuelo retomado en el aire) los dos van
  `null`, nunca la indicación cruda disfrazada.
- **Los cinco campos de pista** en `metrics`, desde el mismo `NavRunway` que ya daba
  `offset_threshold_ft`: `threshold_elevation_ft` (3.854 en SKBG 35), `end_elevation_ft` (la pista
  recíproca, 3.901; aproximación de pocos pies), `tch_ft` + `tch_source` + `tch_unavailable`
  (SKRG 01 **53,7 derivado**; SKBG 35 **null con `displaced_threshold`**), `glide_slope_deg` (3,0)
  y `tdz_elevation_ft` (`null`, NavData no la publica). El TCH **no se inventa**: si no viene, va
  `null` con su motivo.
- **`TraceAglFt`**: el AGL de la traza es **anulable** y no fuerza 0 al tocar. `SimbriefPlan` gana
  `HasDestinationElevation`/`HasOriginElevation` para distinguir «mide 0» (KIAH) de «no lo tengo»
  (licitación, retomado, OFP sin el campo); sin datum, `agl_ft` viaja `null`.

### Fixed

- **El go-around ya no devuelve la referencia al origen** (`_arrivalReferenceActive`): una vez que el
  vuelo entra en `Descent`/`Approach`, un `Approach → Climb` sigue siendo el **destino**. Cierra el
  salto de 395 a −1.076 ft de `0aNn…` y el `Climb` del PIREP `RBmrBApLOjWlYmO2`.
- **`ResumeFlight` y `LoadFlightFromBid` dejan de poner la elevación a 0**: sus planes no traen el
  dato y ahora el AGL de la traza es `null` en vez de un número que parecía medido. El `9o45…` es
  el caso real: 112 muestras en el aire, ninguna negativa, `agl − radar` = 6.871–6.963 (el terreno),
  umbral de SKRG 6.965.
- **El `agl_ft` de la traza no fuerza 0 en tierra**: el 0 del toque era un cierre, no una medida; el
  `on_ground` sigue diciendo dónde está el avión y la altura primaria es `radio_alt_ft`.
  **Cambio de semántica, no de presencia**: en tierra el AGL ya no es 0 (puede ser negativo, el
  desfase del datum); el consumidor que descartaba las muestras en tierra por ese 0 debe descartar
  solo `on_ground && agl == 0`, que es el cierre de las trazas **viejas**. phpVMS lo corrigió el
  18/11/2026; las anteriores a la 0.9.75 siguen llevando 0 en tierra y se descartan igual.

### Tests

- `RadioAltPolicyTests`: los ceros reales del Fenix (12,15) y del ToLiss (0,41), la resta, el
  `max(0, …)` del contacto y los `null` sin radar/cero.
- `LandingUploadPayloadTests`: la Capa 2 en el JSON (TCH nulo con `displaced_threshold`, TCH 53,7
  `derived`, `radio_alt_ft = 0` como medida, `agl_ft` nulo escrito).
- `ApproachThresholdTests`: el umbral, el extremo recíproco, el TCH y la senda salen del `NavRunway`
  elegido (SKBG 35 y SKRG 01).
- **1223 tests** (1 se omite sola).

---

## [0.9.74] — 17/11/2026

Los **cuatro defectos medidos en el PIREP real `ez9OqzRnYxbnGLR8`** (B738 PMDG, MSFS 2024,
SKBO→SKBG, toque a **−236 fpm**), los tres cosméticos que venían en el mismo registro y dos
consecuencias del **Vref del plan**. Cinco helpers puros nuevos, cada uno con su test.

### Fixed

- **El rótulo del G y el scoring ya no pueden divergir** (`Helpers/GForceBands`, puro). El registro
  del toque decía `Fuerza G: 1.72g (Normal)` —umbral propio del rótulo, `< 1,8`— y el scoring cobraba
  **los 15 puntos de la banda máxima** (`> 1,7`): el mismo valor en dos tablas distintas. El umbral
  bueno, confirmado por el mantenedor, es **1,7**, y las bandas del scoring (**≤1,5 / ≤1,7 / >1,7**)
  **no se mueven**; lo que cambia es que ahora son las únicas: `ScoringService.CalcGForceDeduction` y
  el rótulo de `TelemetryCoordinator` salen de la misma tabla. La banda de arriba se parte en dos
  **rótulos** (`Hard` / `Crash`, corte en 2,5 g) que **comparten la deducción de 15**, para no perder
  el aviso de un toque de 3 g sin abrir un segundo umbral de puntuación. Test con los dos contactos
  reales: **1,72 g → 15 pts y «Dura»** (nunca «Normal») y **1,65 g → 7 pts y «Normal»**, más un
  barrido de 0,90 a 3,50 g que fija que no exista un valor con rótulo de una banda y puntos de otra.
- **Los avisos de pista dejan de saltar rodando en paralelo al eje** (`HoldShortSelector`,
  `NavDataService.FindHoldingPoint`). En el vuelo real `APPROACHING RWY 14L` salió **tres veces**
  (01:47:45, 01:51:37, 01:54:02) y `HOLD SHORT RWY 14L` **dos** (01:48:04 y 01:54:18) rodando por la
  calle **A→P**, con la **A2 corriendo paralela a la 14L** en SKBO. La causa raíz no era la distancia:
  `FindHoldingPoint` devolvía **`HeadingToward = true` siempre**, así que la condición de rumbo que
  `RaasAdvisor` ya tenía (`HeadingTowardHoldShort`) no filtraba nada, y el filtro del selector
  aceptaba hasta **90°** —«no está detrás», o sea el través entra—. Ahora el rumbo se calcula
  (`HoldShortSelector.IsToward`) con el **cono de morro de 45°** (`TowardToleranceDeg`), y sin rumbo
  (`NaN`) no bloquea. El caso bueno del mismo log se conserva: `HOLD SHORT 14L` a las 01:54:18 y
  `ENTERING RWY 14L` a las 01:54:47.
- **Una reversa del 100 % rodando no es un despliegue** (`Helpers/ReverserPlausibility`, puro). El log
  del mismo vuelo: `02:26:15 Reversa: desplegada ENG1 11% ENG2 2%` (el toque, correcto) y
  `02:26:37 Reversa: máximo del rodaje ENG1 100.0% ENG2 100.0% — cool-down 180s requeridos`. Un 100 %
  **22 s después del toque y a velocidad de rodaje** es el offset del PMDG publicando otra cosa, y no
  es cosmético: entraba en el resumen del PIREP y arrastraba el cool-down. La lectura solo cuenta como
  despliegue con **GS ≥ 40 kt** y **≤ 30 s desde el toque**; fuera de eso se **ignora** (no marca
  usada, no sube el máximo, no informa de cool-down) y el `11 % / 2 %` del toque **sigue valiendo**.
  Sin dato (GS `NaN`, sin toque) **no bloquea**.
- **`ON BLOCK` en 5 s con el avión aparcado** (`Helpers/OnBlockPolicy`, puro). `02:37:45 Parking
  Brake: SET` · `02:38:09 Engines shutdown` · **`02:39:12 ON BLOCK`**: 87 s después del freno y 63 s
  después de apagar los motores, porque la regla exigía **90 s parado** y no miraba el freno. Con
  **freno de parqueo puesto y todos los motores parados** el vuelo está cerrado: el plazo pasa a
  **5 s**. Los 90 s siguen siendo el plazo cuando falta el freno o hay hotel mode, y con un motor en
  marcha no se cierra nunca. `ForceOnBlock` manual y el rescate de `StuckAirPhasePolicy` **no cambian**.
- **`FLAPS FLAPS 25 (75%)`** en la línea del registro del toque: `LandingHeader.FlapsWithHeader` no
  antepone el rótulo cuando la etiqueta de la compuerta ya lo lleva (`FLAPS 25`, con «≈» o sin él). Es
  el mismo helper para el registro del vuelo (`AcarsReporter`) y para la cabecera del gráfico
  (`LandingAnalysisForm`), y sin dato devuelve `—` en vez de `FLAPS —`.
- **`↩️ BACKTRACK RWY 17` dos veces** (02:26:15 y 02:26:39) para la misma maniobra:
  `Helpers/BacktrackCallout` es un estado único —las dos ramas del seguimiento de rodaje llevaban su
  propia bandera, y al pasar la fase a `TaxiIn` con el avión aún en pista la segunda veía «entrada
  nueva»— que se re-arma **saliendo de la pista**.
- **`· Desvío a SKSG descartado`**: sobraba el `· ` del principio. Se quita de las **seis** claves
  `Lnm_DiversionRejected*` en **los dos** `.json` (es/en).

### Changed

- **La Vapp publicada no puede ir por debajo del Vref de referencia y dice de dónde sale**
  (`ApproachSpeedWindow.VappText`): en el vuelo real el registro decía `Vapp 144` sobre un Vref de
  plan de **139** mientras el **FMC del avión calculaba 150**, y se aterrizó con **FLAPS 25** (75 %
  del mando), no con la configuración del plan. La línea pasa a `Vapp 144 kt (del plan)`; si algún día
  el Vref viene del avión (`ApproachValidator.VrefFromAircraft`), manda ese y no se marca nada.
- **El criterio de velocidad se omite cuando el Vref del plan no parece el del avión**
  (`ApproachSpeedWindow.PlanVrefExplainsSpeed`): con la velocidad **≥ `Vref_plan + 8 kt`** y **fuera
  de la ventana**, no se cobra el −5 y la línea del veredicto lo dice («velocidad no evaluada (Vref
  del plan no aplicable)», clave nueva `Log_ApproachGateSpeedPlanVref`/`…Note` en los dos idiomas). El
  **8** es la diferencia entre dos configuraciones de flaps de un 737: la cuenta del peso no lo
  explica (`150/139` en velocidad pediría ×1,16 en peso, ~160.000 lb, con **138.492 lb** reales). **El
  lado lento no se relaja**: por debajo de `Vref − 5` se penaliza como siempre, porque con un Vref real
  más alto ir lento es aún peor. Los umbrales del scoring y el criterio de flaps **no se tocan**.

### Added

- **Cuatro helpers puros con sus tests**: `Helpers/GForceBands.cs`, `Helpers/ReverserPlausibility.cs`,
  `Helpers/OnBlockPolicy.cs` y `Helpers/BacktrackCallout.cs` (+ `HoldShortSelector.IsToward` y
  `ApproachSpeedWindow.VappText`/`PlanVrefExplainsSpeed`), con `GForceBandsTests`,
  `ReverserPlausibilityTests` (`OnBlockPolicyTests` contra la máquina de fases y las **tres horas
  reales**), `BacktrackCalloutTests` y los casos nuevos de `HoldShortSelectorTests`,
  `ApproachSpeedWindowTests` y `LandingHeaderTests`.

### Verificación

- **1215 tests** (1214 pasan, 1 se omite sola): **+50** sobre los 1165 de v0.9.73.
- Build **Debug y Release** con el `MSBuild.exe` de VS2017: sin errores.
- `ProductVersion` de `bin\Release\vmsOpenACars.exe`: **0.9.74**.
- **No verificado con un vuelo real**: el PIREP `ez9OqzRnYxbnGLR8` no está en el repositorio y su traza
  no se pudo reproducir. Las dos posiciones del test de hold-short se construyen con la **geometría
  real de los nodos de SKBO** que publica NavData (el cruce `A1/A2/A3/E` de la 14L) y no con la traza
  del vuelo; la GS del toque tampoco viene en el fragmento del log, así que el suelo de 40 kt está
  justificado por la carrera de frenada de un 737 (~140 kt al toque, ~40–60 kt con las reversas
  guardadas), no por una lectura de ese vuelo.

## [0.9.73] — 16/11/2026

La **revisión de la ruta antes de despegar**, pedida por phpVMS el 16/11/2026, y las dos
correcciones que venían en el mismo mensaje.

### Added

- **`simbrief_id` en el prefile** (`SimbriefPlan.SimbriefId`, de `params.request_id`): es el único
  dato que le faltaba al servidor para poder revisar la ruta. Comprobado en vivo el 16/11/2026 con el
  OFP del piloto: `params.request_id = 193836077`, `params.static_id` **vacío** —por eso se manda el
  `request_id` y no el `static_id`, que identifica una ruta guardada y se repite entre planes
  distintos—. Se omite del cuerpo cuando no hay id: la ausencia es «no tengo OFP», no «aquí está
  vacío».
- **`route_warning` leído de la respuesta del prefile** (`Models/RouteWarning`,
  `Helpers/RouteWarningParser`, `Services/ApiService.PrefileFlight` → `PrefileResult`). El recurso
  real **ya publica la clave**: comprobado hoy con tres PIREP del piloto, `route_warning: null`. Su
  forma no nula es la del contrato (`area`, `limits`, `leg`, `action`) y se lee de forma
  **defensiva**: sin campos, en blanco, como lista o como texto ⇒ `null`, y **nunca lanza** —el
  prefile no puede romperse por el aviso, igual que en el servidor no falla por esto—.
- **El aviso visible antes de conectar**, con las dos salidas que pidieron: «RUTA REVISADA» sigue (y
  deja `fields.route_ack = 1` en el PIREP) y «CORREGIR PLAN» **no inicia el vuelo** y cancela el
  prefile de ese intento. Es el `EcamDialog` de la compuerta, con rótulos propios
  (`RouteReview_BtnAck`/`_BtnFix`) porque un SÍ/NO delante de un cruce de espacio aéreo no dice qué
  hace cada botón; `EcamDialog` gana rótulos opcionales y ensancha la ventana para que dos palabras
  por tecla quepan. El acuse viaja como `fields.route_ack = 1`, **convive** con la marca de revisión
  `restricted_airspace` y **no se manda** cuando no hubo aviso (nada de `route_ack = 0`). Si no se
  puede preguntar (ventana no disponible), el vuelo **sigue sin acuse**: no se apunta una aceptación
  que el piloto no dio.
- **La comprobación de ruta, por intersección de segmentos** (`Helpers/RouteAirspaceCheck`, puro y
  con test): los tramos del `navlog` contra los polígonos que NavData ya devolvió para la ruta. Es
  la respuesta a lo que faltaba de nuestro lado: **muestrear la ruta no ve una zona de este tamaño**.
  Con los datos reales de hoy: **SKR11 / BARRANQUILLA mide 72 × 53 nm** y la pierna publicada
  `DIBA1A` (`DIBAM → EGOKU`, **153,7 nm**, 12.000 → 6.000 ft) la cruza **con los dos extremos
  fuera** — el muestreo de los fixes no ve nada y el segmento sí. La altitud manda: sobrevolar no
  es invadir (los límites son los reales de cada zona; SKR17 topa a 2.000 ft MSL y SVR2508 a 3.000).
  Sin altitud en el `navlog` **no se descarta** el aviso. Una zona se avisa **una vez** aunque la
  ruta la cruce dos veces, y la ruta real del piloto (SEQM→KMIA, 27 fix contra **30** zonas
  restringidas/prohibidas) **no avisa**.
- **El `navlog` viaja en el prefile** (`route_navlog` + `route_navlog_version`, `Helpers/RouteNavlogPayload`):
  `IDENT,lat,lon,alt_ft;…`, 44 puntos y **1.402 bytes** en el caso del 863, cuerpo entero **2.156
  bytes**. Es el dato que el servidor necesita para verificar la ruta **sin bajar el OFP ni tocar
  credenciales de SimBrief** —el camino que sí funciona, porque el `simbrief_id` no: ver la causa
  abajo—. Degrada sin datos: sin `navlog` (vuelo retomado), con un punto sin coordenadas o con más de
  **200** puntos devuelve `null` y **no se manda media ruta**, porque una línea recortada describe un
  plan que no existe. Los decimales van con **punto** siempre (probado con la cultura en `es-CO`) y a
  6 decimales, la precisión del propio OFP. Medido el 16/11/2026: el prefile con este campo devuelve
  **HTTP 200** y el servidor lo ignora por ahora —el prefile **no falla** por un campo nuevo—, así
  que puede empezar a viajar antes de que phpVMS lo lea.

### Fixed

- **El aviso de ruta es un aviso, no una puerta.** Cerrar la ventana con la ✕ devolvía
  `DialogResult.Cancel`, que se interpretaba como «corregir el plan» y **cancelaba el vuelo**: un
  clic en el aspa detenía el prefile. Ahora solo el botón **«CORREGIR PLAN»** detiene el vuelo;
  cerrar la ventana **continúa sin acuse** (`RouteReviewAnswer.Dismissed`, con su línea en el
  registro) y el texto del aviso lo dice: «es solo un aviso previo: NO impide el vuelo ni bloquea la
  conexión».

- **`Danger` dejaba de ser una violación… y lo era.** `AirspaceViolationPolicy` (puro, con test):
  solo `Prohibited` y `Restricted` cuentan; `Danger` se registra y se pinta —sigue saliendo en el
  log y en el OSD— pero **no manda el PIREP a revisión**. Es el número que dieron ellos: de los
  **10 PIREP** que el cliente marcó, **2 eran `Danger`**. La regla vive en el helper y también se
  comprueba en `FlightManager.RegisterAirspaceViolation`, para que cualquier camino nuevo que anote
  una alerta herede la decisión.

### Notas de verificación

- **Verificado en vivo**: el recurso del PIREP publica `route_warning` (y vale `null` en tres vuelos
  limpios); `params.request_id` en el JSON de SimBrief; NavData sirve el polígono real de SKR11 y
  las piernas publicadas que lo cruzan (con lo que se prueban los tests).
- **Sin verificar**: el viaje de ida y vuelta de `fields.route_ack` en el servidor, que depende de que
  el aviso llegue — y hoy no llega (ver la causa, abajo). La forma del aviso se toma del mensaje y el
  lector es defensivo a propósito.
- **Prefile real probado el 16/11/2026** —`RPNrdD0mrDxA6LD3` y dos sondas de tiempo,
  `qwZWLNQOqa8VL1dA` (sin `simbrief_id`) y `kmK7mzgA280WvXPe` (con él), las tres **canceladas**
  después: el piloto quedó sin PIREP activo—. El campo **se acepta** (HTTP 200) y la respuesta trae
  `route_warning: null` en una ruta limpia. **Y un dato que hay que leer bien**: el prefile tarda lo
  mismo con id que sin id (**414 ms contra 476 ms**) y su `simbrief` vuelve `null`, así que con el
  `request_id` **no se ve ninguna descarga del OFP ni comprobación de espacios aéreos** —una ruta de
  27 tramos contra celdas de 0,25° no puede costar cero—.
- **La causa, confirmada con una ruta que SÍ cruza SKR11.** El piloto despachó en SimBrief el
  **SKBO/14L → KATL/09R** del caso (`request_id` **193868184**, 44 tramos): el tramo **KAGEM → EVPIP**
  a **FL340** entra en **SKR11 / BARRANQUILLA** (comprobado con la geometría del cliente y con una
  implementación independiente, la misma que usan los tests). Prefile con ese id: **HTTP 200,
  609 ms, `route_warning: null`**. Y una sonda con el campo como **objeto** sacó el stack trace del
  servidor, que lo dice todo:
  `SimBriefService::attachSimbriefToPirep(): Argument #2 ($simBrief) must be of type App\Models\SimBrief,
  Illuminate\Database\Eloquent\Collection given, called in /var/www/phpvms/app/Services/PirepService.php
  on line 196`.
  Eso es el **`SimBrief::find($attrs['simbrief_id'])` de phpVMS**, es decir: **su prefile resuelve
  `simbrief_id` contra la tabla `simbriefs` de phpVMS, no contra SimBrief**. Con un `request_id` de
  SimBrief `find()` devuelve `null`, el `attach` no ocurre (`simbrief: null` en el recurso, siempre) y
  su `AirspaceService` —colgado de ahí— **no llega a ejecutarse**. Para este cliente, que despacha en
  SimBrief y no por la web de phpVMS, **`route_warning` es `null` siempre**, por restringida que sea
  la ruta. Lo que phpVMS tiene que hacer es descargar el OFP con el `request_id` (necesita su
  usuario/`userid` de SimBrief: `?request_id=` solo responde `Error: Unknown UserID`) y **crear o
  resolver** la fila antes de llamar a `attachSimbriefToPirep`, o comprobar la ruta sin pasar por esa
  fila. Del lado del cliente no hay nada que cambiar: el campo es el que pidieron y se manda tal cual.
- **Sin verificar**: nada más del contrato salvo el `fields.route_ack` de vuelta, que depende de que
  el aviso llegue — y hoy no llega. La forma del aviso se toma del mensaje y el lector es defensivo a
  propósito.
- **Para phpVMS**: `request_id` **solo no basta** para descargar el OFP —medido:
  `?request_id=193836077` responde `Error: Unknown UserID` y `?username=…&request_id=…` responde—,
  así que su `AirspaceService` necesita, como es de suponer, el usuario/`userid` de SimBrief en su
  configuración.

- **Cerrado el 16/11/2026: phpVMS lo implementó y el aviso llega.** Prefile real con el `navlog` del
  863 —PIREP `aYZP527BrpMMkGAz`, cancelado después—: `route_warning` =
  `{"area":"SKR11 / BARRANQUILLA","limits":"GND–FL999","leg":"KAGEM–EVPIP","action":"revisar_ruta"}`,
  y el PIREP guardó `route_airspace`, `route_limits` y `route_leg` en `fields`. **Tarda 3,4 s frente a
  los 0,6 s** de cuando el campo se ignoraba: la comprobación ya se ejecuta. El tramo es
  **exactamente** el que predijo la geometría del cliente (`KAGEM → EVPIP`, FL340). Esa respuesta
  literal está en un test (`RouteWarningParserTests.ElAvisoRealQueDevolvioElServidorSeLeeEntero`).

- **1165 tests** (1164 pasan, 1 se omite sola): +38 —13 de la comprobación por segmentos con los
  datos reales del fixture, 4 de la política de violación, 5 del lector del aviso, 6 del acuse en el
  payload, 8 del navlog del prefile (6 del formato y 2 del cuerpo que se envía) , 1 con la respuesta REAL del servidor y 1 del diálogo con rótulos propios—.

## [0.9.72] — 11/11/2026

### Added

- **La Vapp informativa en la línea del veredicto** (`Helpers/ApproachSpeedWindow.Vapp`):
  **`Vref + clamp(round(viento en cara / 3), 5, 15)`**, la fórmula que fijó phpVMS el 11/11/2026. Con su
  caso real —ESSA→LIRF, A339, `vref_kt` 136, `wind_dir` 109,98 y `wind_speed` 8 contra `runway_true_deg`
  162,68 ⇒ **4,85 kt en cara**— da **Vapp 141**, y el piloto a 137 iba dentro de `[131–151]`.
  **No toca el criterio**: la ventana sigue siendo `[Vref − 5, Vref + 15]` y **no se mueve con la
  meteorología** —moverla haría que el mismo pilotaje puntuara distinto según el día, que es justo lo
  que no se puede auditar—; hay un comentario en el código que lo dice para que nadie lo «mejore»
  después. Detalles que se fijan con test: **redondeo alejándose del cero** (19,5 kt → 6,5 → **7**; el
  bancario daría 6), y el viento es el **del simulador en el ciclo de la compuerta**
  (`RawTelemetryData.WindDirDeg/WindSpeedKt`, nuevos) descompuesto contra el rumbo del avión. Sin viento
  o sin Vref, la línea **no se alarga**: queda como estaba.
- **`metrics.planned_landing_weight_lbs`**: el peso de planeo **al que pertenece `vref_kt`**
  (`tlr.landing.conditions.planned_weight`, en libras), **aparte** de `landing_weight_lbs` —el medido en
  el toque—. Aditivo: phpVMS lo guarda aparte y no sustituye al medido, y sirve para auditar la ventana
  sin depender del log y para comparar plan contra realidad. `null` sin TLR. Se persiste también en el
  log local (`flights.planned_landing_weight_lbs`, migración defensiva) para que la relectura y el
  relleno histórico lo lleven.

- **1127 tests** (1126 pasan, 1 se omite sola): +3 —la Vapp con el caso de ellos y los bordes del suelo
  (0 y 14,9 kt → +5) y del techo (45 y 90 kt → +15), el `null` sin Vref o sin viento, y el peso de
  planeo en el payload separado del medido— más las aserciones del peso añadidas al viaje de ida y
  vuelta del Vref y a la lista de columnas.

## [0.9.71] — 11/11/2026

### Fixed

- **La compuerta de 1.000 ft usaba una ventana fija por TIPO de avión y contradecía el Vref del propio
  cliente.** `GetApproachSpeedRange` es una tabla de categorías PANS-OPS y devuelve **[140–185] kt a
  cualquier wide-body**, sea un A339 a 400.000 lb o vacío. Pero el cliente ya publica el **Vref del
  plan** (`metrics.vref_kt`, del TLR de SimBrief) desde v0.9.38. Medido en el PIREP que lo destapó
  —reportado por el equipo de phpVMS el 11/10/2026—: ESSA→LIRF, **A339**, `vref_kt = 136`,
  `landing_weight_lbs = 400.100`, el piloto a **137 kt (Vref+1)** y −5 por «fuera de [140–185]». La
  ventana estaba **3 kt por encima de su propio Vref**: el avión no podía cumplirla sin volar por
  encima de su velocidad de referencia.
  **Fix:** `Helpers/ApproachSpeedWindow.cs` (puro, con test). Con un Vref usable la ventana es
  **[Vref − 5, Vref + 15]**, la que pidió phpVMS; **sin Vref** (plan sin TLR, vuelo retomado, que no
  tiene OFP) manda la tabla por tipo **exactamente como estaba**. Un Vref fuera de **60–200 kt** no es
  un Vref y también degrada a la tabla: no se construye una ventana `[0–20]` alrededor de un campo
  corrupto. El margen de +15 **no** se suma aparte al viento a propósito: absorbe la corrección de
  Vapp (1/3 del viento en cara) y mover la ventana con la meteo haría que el mismo pilotaje puntuara
  distinto según el día, que es lo que no se puede auditar. La **misma** fuente alimenta
  `FlightManager.IsApproachStabilized`, así que el STABLE/UNSTABLE del MCDU no puede separarse del −5.
- **La Vref y el peso con el que se juzgó, en la propia línea del veredicto.** El renglón del criterio
  pasa de `Velocidad 137 kts fuera de [131–151] kts (−5)` a
  `… fuera de [131–151] kts (Vref 136 kt, peso de planeo 400.100 lb) (−5)`, y la línea del veredicto
  cierra con `· Vref 136 kt, ventana 131–151 kt, peso de planeo 400.100 lb`. Sin Vref no se añade
  nada: las líneas quedan **literalmente** como estaban. El peso sale de
  `tlr.landing.conditions.planned_weight` (`SimbriefPlan.PlannedLandingWeightLbs`) y **se convierte**,
  no se etiqueta: el bloque TLR va en la unidad del plan y el dato medido —`247261` junto a la tabla
  del propio informe en `LDW 2400 → 146 · 2480 → 148 · 2560 → 151`— son **kg**; 247.261 lb serían 112 t
  y no casan con esos 240–256. Sin `params.units` se asume KG, el mismo defecto que el resto del mapeo.
- **`metrics` ya viaja en todos los PIREPs desde 0.9.38, y lo de «5 de 15 heavies sin fila» no es una
  regresión del cliente actual.** La subida (`POST /pireps/{id}/landing`) es incondicional al filear
  —`pirep_landing_analysis_enabled`, encendido por defecto— y no depende del log local. En los 60
  PIREPs más recientes del entorno de desarrollo hay clientes desde **0.9.1**, y la función nació en
  la **0.9.38** (11/10/2026): un vuelo anterior a esa versión no tiene fila. **Lo que sigue faltando
  sin traza del flare son los `flaps_*`** (salen de `FlapTrackSummary.Compute(trace)`), y `vref_kt`
  va `null` sin TLR —no se deriva del tipo, por decisión ya escrita en v0.9.38—. Queda pendiente
  mandar el ajuste de flaps del toque sin depender de la traza.

- **1124 tests** (1123 pasan, 1 se omite sola): +18 en `ApproachSpeedWindowTests` (el caso real
  137/Vref136, las dos fronteras en sus dos lados, el camino sin Vref, el Vref implausible y los
  bordes 60/200) y +3 en `SimbriefVrefTests` (el peso en kg→lb del TLR real, un plan en libras que
  **no** se convierte, y las formas de no tener peso).

## [0.9.70] — 11/11/2026

Cuatro defectos medidos en el PIREP real **`D0Wy9Pa7GNB5pYEo`** (AT76 en MSFS 2024,
**SKPE→SKMD**, cliente v0.9.67), con el vuelo anterior **`nROPdk4GxYY5AOy1`** (AT76, SKBO→SKPE)
como contraste. No se ha re-investigado ninguno: las horas y las cifras son las del log que
reportó el mantenedor.

> **Aviso al mantenedor — esto cambia puntuaciones pasadas.** Los puntos A y B tocan lo que se
> puntúa, así que **los PIREP ya fileados no se recalifican solos**: el mismo vuelo, con el cliente
> de esta versión, habría sacado otra nota. En `D0Wy9Pa7GNB5pYEo` el criterio de G-Force pasa de
> **−15** a **0** (1,85 g deducido → 1,32 g medido). El criterio de flaps **no cambia de valor**:
> el umbral sigue en el 50 %; lo que cambia es que ahora se compara y se imprime la misma escala.
> No se ha reenviado ni recalculado ningún PIREP.

### Fixed

**A) El G-Force que se puntuaba no era el que se medía.** Del log, en el mismo segundo:

```
01:36:32  G-Force: 1.32g (Normal)                 ← lectura del acelerómetro 0x11BA
01:36:32  Landing recorded: -346 fpm, 1.85 G …    ← tabla del descenso
01:43:04  −15 pts: G-Force (1.85g at touchdown)
```

Eran **dos números distintos del mismo toque**, y el que decidía la nota era el inventado.
`FlightManager.CalculateGForce` (borrado) convertía el descenso en g con una tabla —`vs <= 350 →
1,85 g`, de 1,00 g con 30 fpm a 2,50 g—, de ahí el 1,85 de un contacto de **−346 fpm**; el 1,32 era
`0x11BA`. La física está del lado del medido: −346 fpm es un firme normal y 1,85 g le correspondería
a uno mucho más duro. En `nROPdk4GxYY5AOy1` el registro decía **1,05 G** y no hubo penalización:
también salía de la tabla (`vs <= 90`).

- **`Helpers/TouchdownGForceWindow.cs`** (nuevo, puro y con test): el **pico del acelerómetro en la
  ventana de 1 segundo que termina en el contacto**. Ni el pico de todo el vuelo —lo que acumulaba
  `_peakGforceApproach`, que no se reiniciaba hasta aterrizar, así que una turbulencia del ascenso
  podía decidir la nota— ni el de después del contacto, que ya es el rebote. A 20 Hz son ~20 muestras.
- `FlightManager.RegisterTouchdown` ya no deduce nada: puntúa `RawTelemetryData.TouchdownGForce`,
  la misma lectura que publica `FsuipcService.HandleTouchdown` en `TouchdownData.GForcePeak`. **Un
  solo número** para el log, el OSD y el scoring.
- **Sin lectura no hay penalización**: 0 es «no medido» (un addon que no escriba `0x11BA`) y el
  criterio se omite, como ya hacía el scoring. La línea del aterrizaje imprime `—` en vez de `0.00 G`.

**B) Los flaps estaban en dos escalas contradictorias.** En el mismo segundo del toque:

```
01:36:32  Flaps: 40% | Spoilers: 0%        ← DecodeFlaps
01:36:32  … FLAPS 100%                     ← 0x0BDC / 16383 × 100
```

No era redondeo: eran **dos decodificadores del mismo offset**. `DecodeFlaps` devolvía
{0, 1, 2, 5, 10, 15, 25, 30, 40} —las compuertas de un **Boeing**— y el cliente lo imprimía con un
`%` detrás. En el ATR, cuyas únicas posiciones son **15 % y 30 %**, eso estiraba la escala: 15 → 25 y
30 → 40, que es exactamente la secuencia «hacia atrás» de la aproximación (`0% → 40%` a las
01:32:15, `40% → 25%` cinco segundos después, `25% → 40%` a las 01:32:37).

- **`Helpers/FlapsScale.cs`** (nuevo, puro y con test): **una sola escala**, la del offset
  (`raw / 16383 × 100`), que es lo único que el dato mide y que ya viene normalizada contra el
  **recorrido real de cada avión** (el addon declara su fondo de escala en esos 16 383). El ATR con
  el mando a fondo da **100 %**, no 40. **No hace falta ninguna tabla de «máximo por tipo»**, así
  que no hay ningún caso en que falte el dato: no se degrada nada.
- `FsuipcService.DecodeFlaps` **se retira**; `CurrentFlapsPercent` es ya el porcentaje del mando y
  no hay un segundo número. El rótulo de vuelo (`DecodeFlapsByFamily`) no se toca: nunca publicó un
  porcentaje.
- **El umbral del 50 % no se mueve** (`Helpers/FlapsScale.StabilizedMinPercent`, con test que lo
  fija). Y la puerta de estabilización **tenía razón**: a las 01:35:15, a 1 000 ft AGL, el avión
  llevaba el mando a fondo —100 % de recorrido— y dijo `STABILIZED — all criteria met`; el `40 %`
  que se imprimía al lado era el otro decodificador. En el ATR el detente de 30 vale 100 % y el de 15
  ronda la mitad, así que el 50 % sigue siendo alcanzable y no hay motivo para bajarlo.
- **La línea del log no escribe una línea por punto**: el mando se mueve en pasos de 0,006 % (1 de
  16 383), así que el evento se cuantiza por bandas —las mismas que ya usaba el detector— y publica
  el porcentaje real.

**C) Spoilers fantasma en el ATR — el avión no tiene spoilers.** Seis pares
`DEPLOYED`/`RETRACTED` en el descenso, entre 14 500 y 8 300 ft y con el avión limpio:
`01:27:23→01:27:39`, `01:27:53→01:28:13`, `01:29:11→01:30:23`, `01:31:18→01:31:28`,
`01:31:37→01:32:09` y `01:32:28→01:32:36`; en el toque, `Spoilers: 0%`. La lectura de `0x0BD8`
oscila alrededor del 10 % que `SpoilersPosition` exige para decir «desplegado».

- **`Helpers/SpoilerlessAircraft.cs`** (nuevo, puro y con test): lista de tipos sin spoilers
  —`AT43`, `AT45`, `AT46`, `AT72`, `AT75`, `AT76`, más la familia `AT4x`/`AT7x`— y
  `EffectiveFraction`, que fuerza la posición a 0. Es el mismo patrón que
  `BeaconStrobeSharedAircraft` con el DH8D: **una lista de tipos, no un detector genérico**.
- **Degrada sin datos**: un tipo que no esté en la lista se comporta exactamente como hoy. En el
  test, el mismo valor (1 900 de 16 383, el 11,6 %) sigue contando como despliegue en un 737.

**D) Cada aviso del RAAS se registraba dos veces.** Del log, en el mismo segundo:

```
01:03:09  RAAS: APPROACHING RUNWAY 26
01:03:09  🛫 APPROACHING RUNWAY 26
```

y lo mismo con los otros tres avisos (`HOLD SHORT`, `OFF ROUTE`, `TAXI ROUTE COMPLETE`). Eran
**dos caminos**: `UIService.AddLog` espeja al PIREP (`POST /acars/position`, `type = 2`) **toda**
línea del log mientras hay vuelo abierto, y `FlightManager.LogRaasCallout` manda el aviso por
`/acars/logs` con el prefijo `RAAS:` que phpVMS distingue de las filas `CHK`.

- **`Helpers/AcarsLogMirror.cs`** (nuevo, puro y con test): el espejo **no** reenvía la línea del
  aviso. La marca es el prefijo de la línea local, `🎙️ RAAS:`, que ahora se escribe así; el texto
  del aviso cambia con el idioma y con la plantilla, el prefijo no. Nada más se calla: la guía de
  rodaje, los anuncios de cabina y los avisos que no son un callout (`⚠️ RAAS: sin voz SAPI…`)
  siguen espejándose.
- **Era solo el registro, no el audio.** Hay **una sola** llamada a `RaasVoice.Speak` por aviso
  (`TelemetryCoordinator.EvaluateRaas`), así que no se locutaba dos veces. No verificable con un
  test —no hay tarjeta de sonido en la suite—: se comprobó leyendo el único punto de llamada.

### Tests

20 nuevos, sin red y sin ventanas, con las cifras reales de los dos vuelos:
`TouchdownGForceWindowTests` (5: 1,32 g contra el 1,85 de la tabla, la racha del ascenso que no es
el toque, el borde de la ventana, «sin muestras no hay medida» y el reset del despegue),
`FlapsScaleTests` (7: 0/100 %, el ATR al 100 % con el mando a fondo, la escala normalizada contra el
recorrido, el umbral del 50 % fijado, la cuantización del log y el recorte fuera de rango),
`SpoilerlessAircraftTests` (5: el ATR y su familia, los demás aviones, sin tipo, la posición
forzada a cero y la oscilación que ya no cruza el umbral) y `AcarsLogMirrorTests` (4: los cuatro
avisos reales, lo que sigue espejándose, el prefijo con espacios y la línea vacía). La suite pasa de
**1086** a **1106** (1 se omite sola).

### Verificación

- Build **Debug y Release** con el `MSBuild.exe` de VS2017: sin errores.
  `(Get-Item bin\Release\vmsOpenACars.exe).VersionInfo` → **ProductVersion 0.9.70**.
- Suite completa: **1106 tests, 1105 pasan, 1 se omite sola**.
- **No verificado**: no hay FSUIPC en este equipo, así que no se ha volado con el cliente nuevo; el
  G medido y la escala de flaps se han comprobado con las cifras del log, no con una toma real. El
  ATR del mantenedor es el único caso de `SpoilerlessAircraft` que está medido.

---

## [0.9.69] — 10/11/2026

La actualización se quedaba a medias con la aplicación todavía viva. El piloto vio, con la
instalación en **`F:\FS\vmsOpenAcars`**:

```
Esperando que la aplicación cierre...
Error durante la actualización: The process cannot access the file
'F:\FS\vmsOpenAcars\fsuipcClient.dll' because it is being used by another process.
```

Eran **dos** defectos encadenados en `Updater/Program.cs` (81 líneas antes de este cambio), y el
segundo es el que explica el mensaje exacto:

**A) Se esperaba a la app sin comprobar el resultado (`Updater/Program.cs:33`).** El bucle hacía
`p.WaitForExit(30000)` y **descartaba el valor de retorno**: si el cliente no había terminado en
30 s, el actualizador seguía adelante igual y empezaba a copiar con la aplicación en marcha. Peor
aún, el `foreach` esperaba **30 s por cada proceso con ese nombre**: con dos instancias abiertas
podía tardar un minuto y aun así no comprobaba si alguna seguía viva. El `Thread.Sleep(500)`
posterior (`L36`) no arregla nada, porque el bloqueo no es momentáneo.

**B) `File.Copy(file, destFile, overwrite: true)` (`Updater/Program.cs:60`) no puede sustituir una
DLL nativa cargada.** `fsuipcClient.dll` está **mapeada como imagen** en el proceso del cliente, y
Windows no permite reemplazar la imagen de un módulo en uso: devuelve *sharing violation*. Los dos
reintentos de 500 ms (`L63-65`) no ayudaban porque el bloqueo no caduca. **El dato clave: una DLL
mapeada no se puede sobrescribir, pero sí renombrar** — el cargador abre las imágenes con
`FILE_SHARE_DELETE`, así que mover el archivo de sitio deja libre el nombre que necesita la copia.

### Fixed

- **La espera se comprueba y, si no cierra, se aborta sin copiar nada.** `WaitForAppToClose` mira
  el estado cada 500 ms con un presupuesto **total** de 30 s (no 30 s por proceso) y solo deja
  continuar cuando no queda ninguna instancia. Si al agotarse el plazo sigue alguna viva, escribe
  qué proceso es (nombre y PID) y qué debe hacer el piloto —cerrarlo desde el Administrador de
  tareas, `Ctrl+Mayús+Esc` → pestaña *Detalles* → *Finalizar tarea*— y **no copia ni un archivo**.
- **La app se reconoce por su carpeta, no solo por el nombre.** Además de `GetProcessesByName`,
  se pide la ruta de cada proceso con `QueryFullProcessImageName` (el actualizador es de 32 bits y
  `Process.MainModule` falla al leer procesos de 64 bits, que es justo el cliente): una copia
  renombrada del `.exe` **también bloquea y también se nombra** en el mensaje. Un proceso con el
  nombre esperado pero sin ruta legible por permisos se trata como bloqueante para no copiar a
  ciegas.
- **Si el destino está bloqueado, se renombra y se vuelve a copiar.** En el bucle de copia: primero
  la copia normal con sus tres intentos de 500 ms; si falla por `IOException` /
  `UnauthorizedAccessException`, el destino se mueve a `<nombre>.old` (o `<nombre>.2.old`,
  `<nombre>.3.old`… si ya existía) y se copia otra vez. Si tampoco se puede renombrar, el error
  nombra el archivo, el motivo y el proceso sospechoso, en vez del mensaje genérico.
- **Los `.old` se limpian al arrancar** (y otra vez justo antes de copiar, por si la app aún tenía
  uno bloqueado): si un borrado falla, se ignora en silencio, porque una limpieza cosmética no
  puede impedir la actualización.
- **Mensajes útiles.** Se dice qué archivo se está copiando cuando algo falla, se avisa al
  renombrar (`Archivo en uso: fsuipcClient.dll → renombrado a fsuipcClient.dll.old`) y, al
  terminar, se listan los `.old` que quedaron pendientes y cómo eliminarlos. No se añaden rutas ni
  claves: las rutas son las que llegan por argumentos.

El uso no cambia: `Updater.exe <origen> <destino> <app.exe>`, el orden lo fija
`MainForm.DownloadAndUpdate`.

### Verificación

- Build **Debug y Release** con el `MSBuild.exe` de VS2017: sin errores, y `Updater.exe` sale en
  `vmsOpenACars\bin\Release`. El proyecto `Updater` no lleva versionado propio: su
  `AssemblyInfo` se queda en 1.0.0.0 y la versión de producto que se comprueba es la del cliente.
- **Renombrado probado de verdad, con una DLL nativa mapeada** (`LoadLibrary` sobre una copia de
  `version.dll`): la copia encima falla con el mensaje literal del piloto
  (`The process cannot access the file ... because it is being used by another process`) y el
  renombrado funciona. Después, con el `Updater.exe` compilado: renombra `fsuipcClient.dll` a
  `fsuipcClient.dll.old`, deja la versión nueva en su sitio (hash verificado), conserva el
  contenido viejo en el `.old`, copia el archivo nuevo y borra el `.old` de la ejecución anterior.
- **Aborto probado** con un proceso de prueba vivo en la carpeta destino y con otro nombre
  (`renombrada.exe`): a los 30 s aborta sin copiar, lo nombra por PID y no toca el paquete.
- **No verificado:** no hay FSUIPC en este equipo, así que no se ha reproducido con el
  `fsuipcClient.dll` real de `F:\FS\vmsOpenAcars` ni con el cliente de 64 bits real; la prueba es
  la misma situación (imagen mapeada) con una DLL nativa equivalente. La suite sigue en **1086**
  tests (1085 pasan, 1 se omite sola): el actualizador es un ejecutable aparte y no tiene tests.

---

## [0.9.68] — 10/11/2026

El METAR se quedaba en la observación anterior y el botón de refrescar no lo cambiaba. Medido hoy
contra el servicio en vivo (03:36 UTC), con las cabeceras `X-API-Key` y `X-Origin-Domain` (la clave
no se escribe en el repo):

- `GET https://navdata.vholar.co/api/v1/weather/SKRG/` →
  `METAR SKRG 100300Z VRB01KT 9999 NSC 14/12 Q1028`, con `"observed_at":"2026-11-10T03:00:00.000Z"`.
  SKBO y SKPE igual, también 0300Z.
- El cliente seguía sirviendo `METAR SKRG 100200Z VRB01KT 9999 NSC 14/12 Q1028`.

### Fixed

**A) El refresco no tenía por dónde entrar porque nadie invalida la caché.** `Services/NavDataClient.cs:64-66`
guardaba `_weatherCache` por ICAO con un **TTL de 5 minutos**, y la entrada solo caducaba por reloj
(`L355-356`: `DateTime.UtcNow - cached.FetchedAt < _weatherTtl`). **En todo el proyecto no existía
ningún `Clear`, `Invalidate` ni `ForceRefresh` de esa caché**, así que pulsar REFRESH volvía a entrar,
encontraba la entrada fresca y devolvía lo mismo **sin salir a la red**. Además
`Services/MetarService.cs:28` tenía `RefreshMs = 5 * 60 * 1000`, **el mismo periodo que el TTL**:
temporizador y caché caducaban a la vez y todo lo que cayera en esa ventana recibía la observación
vieja.

- **`GetWeatherAsync(icao, bool forceRefresh = false)`**: el refresco explícito se salta la caché y
  pide red. Lo usan el botón/REFRESH del piloto (`MainForm.BtnWeather_Click` →
  `TriggerMetarFetchAsync` → `FetchNowAsync`) y el temporizador de `MetarService`, que comparten el
  mismo camino (`FetchByIcaoAsync`, ahora con `forceRefresh: true`). Los consumidores que **no** son
  un refresco —`WeatherService` y `MainViewModel.RefreshCabinContextAsync`— se quedan en `false` y
  siguen beneficiándose del TTL.
- **Caducidad por observación** (`Helpers/WeatherCacheFreshness.cs`, puro y con test): una entrada
  está caducada si la hora del grupo `ddHHMMZ` del `raw_metar` es **anterior a la última hora en
  punto UTC**. A las 03:00:20 el de las `100200Z` ya no sirve aunque se trajera hace 40 s; el de las
  `100300Z` sí. El cambio de día/mes lo resuelve la comparación entre instantes completos
  (`MetarObservationTime` ancla el `dd` al mes de la captura), y **sin grupo de hora no se caduca
  por esta vía**: decide el TTL de 5 minutos, que se conserva como red.
- **El temporizador deja de coincidir con el TTL**: `MetarService.RefreshMs` baja a **3 minutos**.
  Se eligen las dos cosas a la vez —3 min **y** `forceRefresh` en cada tick— porque la caché no debe
  filtrar un refresco explícito, y los 3 min solo acotan cuánto puede tardar en verse un METAR
  horario recién publicado (el TTL de 5 min queda como respaldo para los demás consumidores).

**B) `"wind_dir":"VRB"` rompía el parseo del METAR.** La misma consulta real devuelve
`"wind_dir":"VRB"` —viento variable— en un campo que otros METAR traen como entero, y
`NavWeather.WindDir` era `int?`: Json.NET lanzaba
`Could not convert string to integer: VRB. Path 'wind_dir'` y `GetWeatherAsync` caía en su `catch`,
devolviendo la entrada vieja **sin llegar a guardar nunca la nueva**. Reproducido con el JSON real:
el parseo fallaba siempre. `Helpers/MetarWindDirection.cs` (puro, con test) lee el campo como texto:
`VRB` es «sin dirección fija» → `null` (no 0, que es norte), un valor no numérico tampoco inventa
rumbo y fuera de 0..360 se descarta. Sin esta segunda corrección, la caducidad por observación sola
no habría bastado: la entrada nueva no se podía ni deserializar.

### Tests

`WeatherCacheFreshnessTests` y `MetarWindDirectionTests` (12 nuevos, sin red y sin ventanas), con los
dos METAR reales de este caso (`100200Z` / `100300Z`, forma `VRB01KT 9999 NSC 14/12 Q1028`):
`CacheDeLas0200Z_PasadasLas0300_EstaCaducada`,
`CacheDeLas0200Z_40SegundosDespuesDeLas0300_SigueCaducada`, `CacheDeLas0300Z_A_Las0336_EsValida`,
`JustoAlas0300_ElMetarDeLas0300SigueValido`, `MetarSinGrupoDeHora_NoCaducaPorObservacion`,
`ForceRefresh_IgnoraUnaEntradaValida`, `CambioDeDia_UnaObservacionDeAyerEsCaducada`,
`Ttl_SigueSiendoLaRedDeSeguridad`, `Vrb_NoEsUnaDireccion`, `GradosComoTexto_SeLeeComoEntero`,
`ValorNoNumerico_NoInventaRumbo` y `PayloadRealDeNavData_SeDeserializaEntero`.

---

## [0.9.67] — 08/11/2026

Cuatro defectos medidos en el PIREP real **`nROPdk4GxYY5AOy1`** (AT76 en MSFS 2024,
**SKBO→SKPE**, cliente v0.9.66). No se ha re-investigado ninguno: las horas y las cifras son las
del log que reportó el mantenedor.

### Fixed

**A) Los avisos de la guía de rodaje se repetían cada 20 s mientras la condición siguiera.** Del log:
`TAXIWAY K1 TO THE RIGHT IN 80 METERS` **6 veces** (`02:15:09`, `02:15:30`, `02:15:50`, `02:16:11`,
`02:16:32`, `02:16:49`); `CONTINUE STRAIGHT ON TAXIWAY B11` **5** (`02:03:21`, `02:03:42`,
`02:04:03`, `02:04:23`, `02:04:44`); `APPROACHING RUNWAY 14R` **3** (`02:15:01`, `02:16:42`,
`02:16:56`); y a las `02:16:49`, a la vez, `K1 TO THE RIGHT` y `HOLDING SHORT RWY 14R at K1`. La
causa era el enfriamiento de **20 s con re-armado** de `Helpers/RaasAdvisor.cs`: al caducar el
tiempo y seguir la situación, el mismo aviso volvía a sonar.

- **Una vez por maniobra, sin reloj.** Se elimina `RepeatCooldownSec`. La maniobra se identifica por
  `Guidance.IndexOnRoute` + `NextTaxiway` (la clave `turn:índice:calle`) y se recuerda **hasta qué
  banda** se dijo (`1` = «en 250 m», `2` = «ahora»). El hold-short se identifica por **pista** y su
  banda máxima (`1` acercándose, `2` alto), así que acercarse después de parar no repite.
- **El re-armado lo decide un cambio de situación**, no el reloj: (i) **pasar el cruce** cambia el
  índice y la calle, y la maniobra siguiente suena; (ii) **cambiar de tramo o de pista** cambia la
  clave; (iii) **salir de la banda de distancia** (más de 250 m en un giro, más de 150 m en el
  hold-short) borra el estado y volver a entrar vuelve a avisar, que es lo legítimo: el avión se
  había alejado. `FUERA DE RUTA` se dice **una vez por calle activa** y solo se rearma al volver a
  la ruta.
- **El hold-short manda sobre el giro que lleva a él.** A las `02:16:49` con el avión a 22 m del
  hold-short de la 14R y el cruce de K1 a 80 m, `Evaluate` devuelve solo el aviso de espera; el
  giro no se cuela en el sondeo siguiente. La prioridad ya existía en `Decide`; ahora es estable.

**B) Aviso falso de base después de filear el PIREP.** Secuencia del log: `03:04:58 PIREP filed` →
`03:05:00 ⚠️ YOU SHOULD BE AT SKBO (95.4 NM)` → `03:05:03 VALID POSITION SKPE (0.2 NM)` →
`03:05:03 Home base updated: SKPE`. El vuelo era **SKBO→SKPE**: la comprobación comparaba con la
**base del piloto** (`Pilot.CurrentAirport`) y seguía viva después de terminar el vuelo, porque el
único guard era «no hay PIREP activo» y `ResetFlightState` deja la base intacta.

- **`Helpers/PositionCheckPolicy.cs`** (nuevo, puro y con test) decide la referencia: (1) **vuelo
  cerrado** (fileado o en bloque) → `null`, no se avisa; (2) **ya aterrizó** → el **aeropuerto de
  llegada**, con la **posición del toque** como ancla (el plan de SimBrief trae elevación pero no
  lat/lon, y la base de phpVMS tarda en moverse); (3) **antes de aterrizar** → la base, que es el
  campo asignado y lo que habilita el START. Sin coordenadas → `null` y no se avisa.
- `FlightManager` publica el ancla de llegada en `RegisterTouchdown` (`ArrivalPosition`, referencia
  inmutable y `volatile`) y la actualiza si el aeropuerto de llegada se confirma después
  (`SetEffectiveDestination`). `_pirepFiled` cierra la comprobación al filear y se limpia al empezar
  vuelo (`StartFlight`/`ResumeFlight`).
- `ValidateSimulatorPosition` ya no filtra por las coordenadas de la base y delega la decisión en la
  política.

**C) La pintura imprimía el fabricante.** El título real es `ATR 72-600 Passenger` y el log decía
`🎨 Livery: ATR`. Es la misma clase de fallo de la v0.9.16 (`Helpers/AircraftLivery.cs`, «una
pintura no lleva dígitos») que seguía viva para **fabricantes de 3–4 letras**: `ATR` no lleva
dígitos, así que pasaba el filtro.

- **Lista de tokens que nunca son pintura**: `ATR`, `BOEING`, `AIRBUS`, `EMBRAER`, `CESSNA`,
  `BEECHCRAFT`, `BOMBARDIER`, `DEHAVILLAND`, `PIPER`, `CIRRUS`, `DASSAULT`, `FOKKER`, `SAAB`,
  `SUKHOI`, `TUPOLEV`, `ANTONOV`, `COMAC`, `MITSUBISHI`, `LEARJET`, `GULFSTREAM`, `HAWKER`,
  `PIAGGIO`, `PILATUS`, `ROBINSON`, `MOONEY`, `SOCATA`, `AVIAT`, `EXTRA`.
- **También se rechaza el token que coincide con el modelo o con el designador ICAO del propio
  avión** (`72`, `600`, `738`, `AT76`): `FsuipcService.GetAircraftLivery` pasa ahora
  `AircraftModel` y `AircraftIcao` a `AircraftLivery.FromTitle`. Sin pintura creíble no se pinta la
  línea (`Unknown`).

**D) La pista se perdía al guardar el registro.** `03:04:58 Landing log: flight #51 saved (55
points, RWY )` con la pista **vacía**, aunque `02:56:46 APPROACH CAPTURE: RWY 08` y `02:58:27 FLARE
TRACK START: RWY 08` ya la conocían. La columna sale de `FlightRecord.RunwayName`, alimentado por
`FlightManager.TouchdownRunwayName`, que es la geometría que escribe `TelemetryCoordinator.
LookupRunwayData` en un `Task.Run` al detectar el toque: si `FindTouchdownRunway` no encuentra el
rectángulo de la pista, esa geometría **nunca se escribe** y el registro queda vacío, mientras la
pista resuelta por la aproximación solo vivía en `_approachThreshold`, que se suelta al salir de la
aproximación.

- **`Helpers/LandingRunway.cs`** (nuevo, puro y con test): la pista del toque si se resolvió; si no,
  la que ya conocía la aproximación; `""` si no hay ninguna —no se inventa—.
- `FlightManager.SetApproachRunway` publica la pista resuelta (`ReconfirmApproachRunway`) en un
  campo que sobrevive al reset de la aproximación; `AcarsReporter.SnapshotLandingRecord` usa
  `LandingRunway.ForRecord(fm.TouchdownRunwayName, fm.ApproachRunwayName)`.

### Tests

Nuevos, con los datos de este vuelo y sin abrir ventanas: en `RaasTests`,
`Advisor_TurnAhead_OnTheRealK1_IsSaidOnceWhileTheCrossingStaysInBand`,
`Advisor_TurnNowStraight_OnB11_IsSaidOnceWhileTheBandHolds`,
`Advisor_Turn_RearmsOnlyWhenTheSituationChanges_NotByClock`,
`Advisor_HoldingShortAndTurningAtTheSameCrossing_SaysOnlyTheHoldShort` y
`Advisor_ApproachingRunway_SeDiceUnaVezEnLaBanda_YSeRearmaAlSalirDeElla`; en
`AircraftLiveryTests`, `FromTitle_TheManufacturerIsNeverTheLivery`,
`FromTitle_TheModelOrTheIcaoDesignatorIsNotALivery` y
`FromTitle_WithAManufacturerAndAnAirline_ReturnsTheAirline`; en `PositionCheckPolicyTests`, cuatro
casos con SKBO/SKPE y el umbral real de 2,7 NM; en `LandingRunwayTests`, tres casos con la 08 del
log. La suite pasa de **1059 a 1074** (1 se omite sola).

### Pendiente (anotado, NO implementado)

- **El ATR no tiene spoilers.** Los `Spoilers: DEPLOYED/RETRACTED` del log son ruido de la lectura
  de `0x0BD8`, no un despliegue real. No se toca el detector en esta entrega.
- **En el ATR las únicas posiciones de flaps son 15 % y 30 %**, no 0/25/40/100 como imprime el log.
  Eso sugiere que la escala normalizada se está calculando mal para este avión y **afecta al
  criterio `flaps < 50 %` de la puerta de estabilización**: con 30 % real el avión se declara no
  estabilizado. Queda anotado **sin tocar el scoring** en esta entrega.

El extracto del log entregado **no trae la hora** de las líneas `Spoilers: …` ni de las de flaps,
ni la de la línea `🎨 Pintura`; no se inventan. Las horas de los otros tres puntos son las del
mismo extracto.

### Pendiente de verificación

Los cuatro arreglos están cubiertos por helpers puros y por la suite, pero **no se han podido
reproducir en vuelo**: exigen un rodaje real con guía activa (los avisos), un PIREP fileado con la
base desactualizada (la comprobación de posición) y un toque en el que `FindTouchdownRunway` no
resuelva el rectángulo (la pista del registro). Lo verificado es que compila en **Debug y Release**,
que `ProductVersion` es **0.9.67** y que la suite pasa (**1074**, 1 se omite sola). La línea de
`🎨 Livery` se probó con el título exacto del ATR, pero el extracto del log no trae su hora.

---

## [0.9.66] — 05/11/2026

### Fixed

**A) El PA de pushback sonaba con el avión ya moviéndose.** Medido en el PIREP real
`3b0oBlXD5ZolKPM4` (AT76, SKUC→SKBO, 05/11/2026): `Parking Brake: RELEASED` **01:57:06** →
`🔊 PA pushback (voz es)` **01:57:09** (+3,0 s) → `BEACON ON` y `── PUSHBACK ──` **01:57:19**, 13 s
después del freno. De esos 3,0 s, **2,93 s** eran el chime `Resources/Audio/chime_warning.wav` que
`SpeakFallbackAsync` reproducía antes de locutar: el anuncio existía pero llegaba con el empuje en
marcha. El disparo dependía solo del beacon y del freno liberado, y no se leían las puertas.

- **El PA de pushback se locuta sin chime** (`Helpers/CabinChimePolicy`, puro y con test). Los
  demás PA conservan el suyo; no hay clave nueva en los `.json`, se resuelve en código. En este
  vuelo la voz habría empezado a las **01:57:06** en vez de a las 01:57:09.
- **Cinco disparadores, el que llegue primero y una sola vez por vuelo** (`Helpers/CabinPushbackPolicy`,
  puro, con estado explícito y test): **(i) puertas cerradas**, **(ii) beacon ON con el freno de
  parqueo PUESTO** (requisito del mantenedor: encender el beacon antes de soltar el freno ya anuncia
  el cierre de puertas), **(iii) beacon ON**, **(iv) freno liberado** —exige haberlo visto puesto
  antes, para que un addon que no publica `0x0BC8` no se lea como «recién liberado»— y **(v) entrada
  en fase**, que sigue siendo la red del vuelo que empieza con el empuje ya en curso.
- **Puertas: offset `0x3367`** (8 bytes, uno por salida; 0 = cerrada). Se lee en
  `FsuipcService.ReadAllOffsets` solo con la conexión activa. **No se ha podido verificar en
  simulador**, así que el diseño degrada: el disparador **se arma al ver alguna puerta abierta** y
  dispara cuando están todas cerradas; si nunca se vio una abierta —o el addon no publica el offset
  y devuelve siempre el mismo valor— **no dispara jamás** y deciden los otros cuatro. Un cierre de
  puertas inventado anunciaría un pushback que no existe.

**B) `slides_disarm` sonaba aún en la pista.** En el mismo vuelo: `TOUCHDOWN` 03:24:43 ·
`── TAXI IN ──` 03:25:29 · `↩️ BACKTRACK RWY 32R` **03:25:31** (seguía en la pista, retrocediendo) ·
`🔊 PA slides_disarm` **03:25:37** · `↳ TWY A6` 03:25:39 (aquí salió de verdad). La causa raíz es
que `Helpers/CabinRunwayExitPolicy` daba por «fuera de pista» con `FindRunwayEntry == null`, y ese
detector es **sensible al rumbo**: al girar para el retroceso (158° contra los 127° de la 14L) la
posición salió del rectángulo y se declaró libre con la pista por delante.

- **`slides_disarm` pasa al puesto** (`Helpers/CabinArrivalPolicy`, puro y con test): se anuncia
  cuando el **freno de parqueo se pone** con la fase **`TaxiIn`** y **solo si ya hubo aterrizaje**.
  Deja de depender del rumbo y de `CabinRunwayExitPolicy`. En este vuelo: **03:28:57**.
- **El freno que se pone tras el pushback no lo dispara**: en este mismo vuelo fue a las
  **01:57:51**, en fase `Pushback`; la condición de fase es la que lo evita, y hay un test con ese
  instante.
- **`taxi_in` se queda como estaba**: al despejar la pista con su política actual, ahora con su
  propia bandera de «ya anunciado» separada de la del desarme.

### Tests

Nuevos, con los datos de este vuelo y sin abrir ventanas: en `CabinPushbackPolicyTests`,
`ElFrenoLiberadoDelVueloRealDisparaElAviso`, `ElBeaconConElFrenoPuestoDisparaElAvisoAntes`,
`LasPuertasAbiertasYCerradasDisparanElAviso`,
`SiNuncaSeVioUnaPuertaAbiertaElDisparadorDePuertasNoDispara`,
`ElAvisoDePushbackSoloSeDiceUnaVezPorVuelo` y `EnElRodajeYaNoSeAnunciaElPushback`; en
`CabinArrivalPolicyTests`, `ElFrenoPuestoEnTaxiInTrasAterrizarAnunciaDesarmarToboganes`,
`ElFrenoDelPushbackNoAnunciaDesarmarToboganes`, `ElDesarmeDeToboganesNoSeRepite` y
`SinAterrizajeNoSeAnuncia`; en `CabinChimePolicyTests`, `ElPushbackSeLocutaSinChime` y
`LosDemasAnunciosConservanElChime`. La suite pasa de **1047 a 1059** (1 se omite sola).

### Pendiente de verificación

**`0x3367` no se ha podido verificar en simulador** (ni su layout de un byte por salida ni qué
addons lo publican): el disparador de puertas solo se ha probado con el helper puro. Está diseñado
para no disparar si el offset no publica nada, y en ese caso el PA lo deciden beacon, freno y fase.
Lo verificado es que compila en **Debug y Release**, que `ProductVersion` es **0.9.66** y que la
suite pasa (**1059**, 1 se omite sola). Queda pendiente un pushback real en el que se vean las
puertas abrirse y cerrarse para confirmar el disparador (i).

---

## [0.9.65] — 03/11/2026

### Fixed

**«El cliente no detecta el simulador a menos que lo ejecute como administrador».** El síntoma es
del piloto y la causa no está en el simulador: el **simulador o FSUIPC7 corre elevado y el ACARS
no**. Windows (UIPI) impide abrir la tubería de FSUIPC entre procesos de **distinto nivel de
integridad** y devuelve **acceso denegado**, sin ningún aviso de UAC; al elevar el ACARS los dos
quedan al mismo nivel y funciona. El proyecto no tiene `app.manifest`, así que el cliente siempre
corre `asInvoker`.

El defecto de nuestro lado era el `catch`: `FSUIPCConnection.Open()` (`Services/FsuipcService.cs`)
solo ponía el estado en `Disconnected` y **tiraba la excepción**, así que el piloto veía «simulador
desconectado» sin poder distinguir «el sim no está abierto» de «Windows me bloquea».

- **La excepción ya no se pierde.** `TryConnect` captura `Exception ex`, la conserva en
  `LastConnectionFailure` y emite `ConnectionFailed` con el **tipo y el mensaje reales**. Se registra
  **una vez por causa distinta** (clave tipo+mensaje): el reintento tiene backoff de hasta 30 s y
  repetir la misma línea en cada intento no añadiría nada; un fallo nuevo, o reconectar y volver a
  fallar, sí se registra.
- **`Helpers/SimLinkFailure`** (nuevo, puro, sin red ni WinForms, con test):
  `internal static bool IsAccessDenied(Exception ex)` → `true` para `UnauthorizedAccessException` y
  para `IOException`/`Win32Exception` cuyo mensaje contenga «access is denied» o «acceso denegado»
  (el texto llega en el idioma del sistema; también se recorre `InnerException`); `null` devuelve
  `false` y no lanza. `internal static string MessageKeyFor(Exception ex)` → `SimLink_AccessDenied`
  o `SimLink_Unavailable`.
- **Aviso accionable al piloto**, en el log y en el OSD: el simulador/FSUIPC7 corre como
  administrador y el ACARS no; lo preferible es abrir el simulador **sin elevación**, y si la
  instalación lo exige, abrir el ACARS **como administrador** para igualar el nivel. **El vuelo no
  se bloquea**: el servicio sigue reintentando con backoff.
- **La línea de arranque dice si vamos elevados.** `Log_Bitness` pasa a
  `Proceso: 64 bits · Windows: 64 bits · elevado: no`; `SystemInfoHelper.ElevationLabel` usa
  `WindowsIdentity`/`WindowsPrincipal` (`WindowsBuiltInRole.Administrator`) con `try/catch` y
  **degrada a «?»** si no puede saberlo. Sin este dato, un reporte de «no detecta el sim» no permite
  ver si los dos procesos comparten nivel de integridad.
- **Textos es/en simétricos**, **526 claves** en cada uno: `Log_Yes`, `Log_No`, `Log_SimLinkFailed`,
  `SimLink_AccessDenied`, `SimLink_Unavailable` y `Osd_SimLinkAccessDenied`.
- Tests nuevos en `SimLinkFailureTests` (6): `UnauthorizedAccessException`, `IOException` con
  «Access is denied», `IOException` con «Acceso denegado», acceso denegado anidado en
  `InnerException`, `IOException` genérico (no se clasifica como permisos) y `null`. La suite pasa
  de **1041 a 1047** (1 se omite sola).

### Pendiente de verificación

No se puede reproducir aquí el escenario real (un simulador/FSUIPC7 elevado contra un ACARS sin
elevar): hace falta un Windows con ese desnivel de integridad y el simulador cargado. Lo verificado
es que compila en **Debug y Release**, que `ProductVersion` es **0.9.65**, que los dos idiomas siguen
simétricos y que la suite pasa (**1047**, 1 se omite sola). Queda pendiente un arranque real en ese
escenario para ver el aviso y la línea `elevado: sí/no`.

---

## [0.9.64] — 03/11/2026

### Fixed

**El `0x8007000B` que tumbaba el mapa no era pdfium: era `SQLite.Interop.dll`, y el diagnóstico
mentía por asumir pdfium.** El manejador global de la 0.9.63 capturó esta traza real de un piloto:

```
System.BadImageFormatException: … (Excepción de HRESULT: 0x8007000B)
   en System.Data.SQLite.UnsafeNativeMethods.sqlite3_libversion()
   en GMap.NET.CacheProviders.SQLitePureImageCache.Ping()
   en GMap.NET.WindowsForms.GMapControl..cctor()
```

El módulo que no cargó fue **`SQLite.Interop.dll`**, no `pdfium.dll`. El disparador es el
**constructor estático de `GMapControl`**, que llama a `SQLitePureImageCache.Ping()` porque GMap usa
SQLite para su caché de teselas; el `try` de `OFPViewerForm` no cubría ese camino. El paquete **no**
lleva `SQLite.Interop.dll` en la raíz: solo `x86\` (**1.592.504 B**) y `x64\` (**2.005.688 B**). Una
copia de 32 bits suelta en la raíz de la instalación explica el `0x8007000B` en un proceso de 64 bits.
El aviso, además, decía `pdfium expected: … (exists)` porque `Helpers/PdfNativeFailure.DescribeFailure`
**asumía** pdfium: indujo a error al diagnosticar y se retira.

- **`MapForm`: el `try` envuelve la creación entera del control**, no solo su uso, igual que el
  arreglo de `OFPViewerForm` en la 0.9.63. `new GMapControl` (línea de `BuildLayout`) es lo que
  dispara el constructor estático; si falla, `ShowMapUnavailable` deja la ventana con su barra de
  título y un panel que informa, y `MainForm`, el ACARS y el vuelo siguen. Los métodos que
  `BtnMap_Click` llama después (`SetAirspaces`, `SetAtcStations`, `LoadRoute`, `CenterOnAirport`,
  `UpdatePosition`, `SetMetarData`) toleran un mapa nulo.
- **La caché SQLite de GMap se queda: no se puede quitar la dependencia.** Se comprobó con el código
  delante (IL de `GMap.NET.WindowsForms.dll`): `GMapControl..cctor` llama a
  `GMaps.Instance.SQLitePing()` en cuanto el tipo se usa fuera del diseñador, y `SQLitePing` es
  `SQLitePureImageCache.Ping()` directo —no pasa por `GMaps.Instance.Mode`—. Poner
  `AccessMode.ServerOnly` **no evita** ese inicializador; el `new GMapControl` ya lo dispara y con una
  nativa de bitness equivocada revienta igual. Además `ServerAndCache` es lo que permite cumplir el
  TTL de **30 días** que CARTO impone a través de NavData. El proxy de teselas sirve los PNG por HTTP
  y no necesita la caché para funcionar, pero quitarla no eliminaría el `Ping` y sí perdería el
  borrado de 30 días: se deja igual y el arreglo es proteger la creación.
- **`Helpers/NativeFailure` sustituye a `PdfNativeFailure`** (helper puro, con test). El módulo sale
  de `ex.StackTrace` / `InnerException` —`SQLite.Interop`, `pdfium`— y si no aparece ninguno dice
  **«no identificado»**: nunca inventa pdfium. El detalle añade la bitness del proceso y de Windows y
  el estado de las **cuatro nativas** del paquete (`x86`/`x64` × `pdfium`/`SQLite.Interop`) con
  **tamaño real** y **machine del PE** (`0x14c` x86, `0x8664` x64; `0x?` si el archivo no es un PE
  legible), y distingue `OK` / `falta` / `bitness cruzada` / `ilegible`. Un archivo truncado o un
  directorio sin permisos no lanzan: el manejador global es la última red.
- **Una línea al arrancar, junto a OS/CPU/GPU/bitness:** `🧩 Nativas: …` con el resultado de las
  cuatro. Solo informa: no bloquea nada y no impide volar.
- **Textos con la acción correcta.** Si el módulo es `SQLite.Interop`, el aviso
  (`Err_SqliteNativeMissing`, es/en simétricos) dice que se reinstale en una carpeta limpia y se
  borre cualquier `SQLite.Interop.dll` suelta en la raíz, y que **el ACARS y el vuelo continúan**. El
  mapa tiene su clave genérica (`Map_MapUnavailable`) y el arranque la suya (`Log_Natives`):
  **520 claves** en cada idioma.
- Tests nuevos en `NativeFailureTests` (13, sustituyen a los 7 de `PdfNativeFailureTests`): traza de
  SQLite, traza de pdfium, `0x8007000B` sin módulo, archivo de bitness cruzada, archivo ausente,
  tamaño raro, detalle de las cuatro nativas, línea de arranque y textos simétricos. La suite pasa de
  **1035 a 1041** (1 se omite sola).

### Pendiente de verificación

No se puede reproducir aquí el escenario exacto (una `SQLite.Interop.dll` de 32 bits suelta en la
raíz de una instalación de 64 bits) ni verse la ventana del mapa en ese estado. Lo verificado es que
compila en **Debug y Release**, que `ProductVersion` es **0.9.64** y que la suite pasa (**1041**, 1 se
omite sola). Queda pendiente un arranque real en ese escenario.

---

## [0.9.63] — 03/11/2026

### Fixed

**El cuadro genérico de .NET (`0x8007000B`) seguía saliendo al cargar el OFP: el arreglo de la
0.9.61 protegía el sitio equivocado.** El `try` de `UI/Forms/OFPViewerForm` envolvía **solo**
`_pdfViewer.Document = PdfDocument.Load(pdfPath)`, pero la línea que revienta es anterior: crear el
control `PdfViewer` ya toca los tipos de PdfiumViewer y dispara su **constructor estático**, que es
el que carga la nativa `pdfium.dll`. Con una nativa de bitness equivocada eso lanza
`BadImageFormatException` —`ERROR_BAD_FORMAT`, `HRESULT 0x8007000B`— desde el **constructor del
formulario**, cuando el `try` aún no existe, y la excepción sube por `BtnOfp_Click` (`async void`)
hasta `Program`. Y `Program.Main` no tenía red: `Application.Run(new MainForm())` sin
`SetUnhandledExceptionMode`, sin `Application.ThreadException` y sin
`AppDomain.CurrentDomain.UnhandledException`, así que el framework pintaba su diálogo y con él se
podía perder el vuelo en curso. Detalle del propio `catch` de la 0.9.61: `_pdfViewer.Visible = false`
con el campo `readonly` sin asignar habría dado `NullReferenceException` si el fallo era crear el
control, que es justo el caso real.

- **`OFPViewerForm`: toda la vida del visor dentro de la protección.** El `try` abarca ahora la
  creación de `PdfViewer`, su `Controls.Add` y la carga del documento. El campo deja de ser
  `readonly` y puede quedar en `null`; si el control llegó a crearse se retira y se libera, y si no,
  se pinta el aviso legible (`Ofp_PdfNativeMissing` / `Ofp_PdfOpenFailed`) sobre el panel de error.
  `OnFormClosed` tolera `null` en `_pdfViewer` (antes, cerrar la ventana en ese estado daba
  `NullReferenceException`). El resto del formulario y el ACARS siguen funcionando.
- **Manejadores globales en `Program.Main`**, antes de `Application.Run`:
  `Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException)`;
  `Application.ThreadException` → vuelca la excepción completa al log del ACARS
  (`MainForm.LogUnhandledException`, el mismo log que el piloto ve), avisa con
  `Err_UnhandledMsg`/`Err_UnhandledTitle` en su idioma y **devuelve el control**, así que la
  aplicación sigue viva; y `AppDomain.CurrentDomain.UnhandledException` → registra la excepción
  completa (sin `Invoke` bloqueante: usa `BeginInvoke`) y se calla, porque en un hilo que no es el
  de la UI ya no se puede continuar. Los dos van en `try/catch` mudo y con un guardia de
  reentrada: el manejador no puede recursar.
- **Diagnóstico en el mensaje, para no volver a adivinar.** `Helpers/PdfNativeFailure` gana
  `ExpectedNativePath(string baseDir, bool is64Bit)` → `<base>\x86\pdfium.dll` o
  `<base>\x64\pdfium.dll` (tolera la barra final), `BuildDiagnosticDetail(...)` —excepción, bitness
  del **proceso** y de Windows, ruta esperada y si el fichero existe— y `DescribeFailure(ex, baseDir)`,
  que lo resuelve en una llamada. Lo usan el aviso global y el panel del visor.
- **Claves nuevas, simétricas**: `Err_UnhandledTitle` y `Err_UnhandledMsg` en `es.json`/`en.json`.
  Dicen qué pasó, que ACARS y el vuelo siguen, que si el aviso se repite se cierre y se reabra, y
  llevan el detalle técnico en `{0}`.
- Tests nuevos en `PdfNativeFailureTests` (2): la ruta por bitness con y sin barra final, y el
  contenido del detalle (32/64 bits, ruta esperada, `exists`/`missing`); la comprobación de idiomas
  pasa a exigir también las dos claves nuevas. La suite pasa de **1033 a 1035** (1 se omite sola).

### Pendiente de verificación

No se puede provocar aquí el fallo de la nativa (haría falta un Windows de 32 bits sin
`x86\pdfium.dll`) ni verse los diálogos: lo verificado es que compila en Debug y Release y que la
suite pasa. La ruta de `BadImageFormatException` desde el constructor del visor y la del manejador
global quedan pendientes de un arranque real en ese escenario.

---

## [0.9.62] — 03/11/2026

### Added

**El viento de la aproximación, punto a punto, y su resumen en el análisis del aterrizaje.** Hasta
v0.9.61 el ACARS leía el viento del simulador **en cada ciclo** (`FsuipcService`: `0x0E90` INT16 en
nudos y `0x0E92` USHORT × 360/65536 en grados) pero solo lo guardaba en el **instante del toque**
(`flights.landing_wind_dir_deg / _speed_kt / _gust_kt / _headwind_kt / _crosswind_kt`). La traza de
aproximación —muestras cada 2 s por debajo de 3 000 ft AGL— **no llevaba viento**, así que se perdía
cómo evolucionó entre ~5 NM y el umbral: una racha que entra en la final, un giro de dirección o una
cizalladura no dejaban rastro en la base. El promedio del descenso tampoco es la racha que el piloto
vio.

- **`approach_track` gana dos columnas `REAL` nullable**, `wind_dir_deg` y `wind_speed_kt`, con la
  lectura **cruda** del simulador (dirección de donde viene y nudos). Las componentes cara/cruzada
  no se guardan: se calculan al pintar con `Helpers/WindComponents`, que sigue siendo la única regla
  de descomposición y la que documenta el signo.
- **La migración es `EnsureColumn`** (`PRAGMA table_info` + `ALTER TABLE ... ADD COLUMN` solo si
  falta), el mismo patrón que las columnas de `flights`. Las bases y las trazas existentes se
  migran solas al abrir la base y sus filas quedan con **NULL**, que es el caso que el análisis
  tiene que saber degradar.
- **El muestreo guarda el viento de cada punto** en `TelemetryCoordinator`: se copia de
  `FsuipcService` en el mismo ciclo que ya trae todos los offsets con un `Process()` de 20 Hz (no
  cuesta una lectura nueva). Si FSUIPC no está conectado o publica el centinela **0/0**, se guarda
  **NULL**, no un cero: un 0/0 persistido sería un viento del norte en calma inventado en todo el
  descenso.
- **`Helpers/FinalWindSummary.cs`** (puro, con test): el resumen de la final —máximo de cruzada y
  máximo de cola **en valor absoluto**, cada uno con su distancia al umbral—, ignorando los puntos
  sin dato y distinguiendo la **calma** (0 kt con dirección, un dato) del **hueco** (NULL). La cola
  llega negativa en el convenio de `WindComponents` y el resumen se queda con su magnitud.
- **Una franja nueva en `LandingAnalysisForm`**, debajo de la cabecera del vuelo:
  `VIENTO EN LA FINAL · máx cruzada 14 kt @ 3,2 NM · máx cola 6 kt @ 1,8 NM`. Va en su propio panel
  acoplado y no dentro de los cuatro gráficos `Chart`: una quinta serie de viento obligaría a tocar
  ejes, leyendas y escalas de los cuatro, y la línea cuenta lo mismo sin riesgo de romper el
  pintado. **Sin datos de viento la franja no se crea** (vuelos anteriores a las columnas, trazas
  muestreadas con FSUIPC desconectado, o sin rumbo verdadero de pista para descomponer). En calma
  dice `VIENTO EN LA FINAL · calma`; si no hubo cola no se escribe «máx cola 0 kt», que inventaría
  un dato.
- Claves nuevas en los dos idiomas: `LandingFinalWind_Head`, `LandingFinalWind_Cross`,
  `LandingFinalWind_Tail` y `LandingFinalWind_Calm`.
- Tests nuevos: `FinalWindSummaryTests` (8) y la migración/ida y vuelta de la traza con viento y
  con hueco en `LandingLogServiceTests` (1). La suite pasa de **1024 a 1033** (1 se omite sola).

---

## [0.9.61] — 03/11/2026

### Fixed

**El OFP reventaba con el diálogo genérico de .NET (`0x8007000B`) en Windows de 32 bits.** El
reporte del piloto, con la 0.9.60, traía esta secuencia: en el log `Plan cargado. Destino: SKAR
(elevación: 3976 ft)` y, al abrir el **OFP**, el diálogo del sistema:

```
Excepción no controlada en la aplicación. …
Se ha intentado cargar un programa con un formato incorrecto.
(Excepción de HRESULT: 0x8007000B)
```

`0x8007000B` es `ERROR_BAD_FORMAT`, o sea **`BadImageFormatException`**: una DLL **nativa** con la
bitness equivocada. `UI/Forms/OFPViewerForm.cs` llamaba a `PdfDocument.Load(pdfPath)`
(PdfiumViewer), y `PdfiumViewer.NativeMethods` resuelve la nativa así: primero `pdfium.dll` de la
carpeta **`x86`/`x64` según `IntPtr.Size`** y, si esa carpeta no existe, por el
`DllImport("pdfium.dll")` normal. El proyecto referenciaba **solo** el paquete x64
(`packages\PdfiumViewer.Native.x86_64.no_v8-no_xfa.2018.4.8.256`, `pdfium.dll` de **4.294.144 B**,
PE `0x8664`) y **`x86\pdfium.dll` no existía** ni en `packages\` ni en `bin\Release`; el `.exe` es
`AnyCPU` con `Prefer32Bit=false`, así que en un Windows de 64 bits corre a 64 bits (donde todo
funcionaba) y en un **Windows de 32 bits corre a 32 bits**, donde la carpeta `x86` falta y el
P/Invoke acaba cargando el `pdfium.dll` x64 que la raíz de la salida recibía del `<Link>` →
`0x8007000B`. Encaja con todo el reporte: `x86\SQLite.Interop.dll` **sí** existe y es x86 (por eso
SQLite funcionaba en ese equipo) y el resto del cliente iba bien.

Reproducido sin la interfaz, con el mismo layout y el mismo `PdfiumViewer` 2.13.0.0: en un host de
PowerShell de **32 bits** con solo `x64\pdfium.dll` y el x64 en la raíz, `PdfDocument.Load` da
exactamente `An attempt was made to load a program with an incorrect format. (Exception from
HRESULT: 0x8007000B)`; con `x86\pdfium.dll` (**4.016.128 B**, PE `0x014C`) abre el PDF con las dos
bitnesses, y sin ninguna copia en la raíz también.

### Added

- **La nativa de PDF de 32 bits**: `PdfiumViewer.Native.x86.no_v8-no_xfa` **2018.4.8.256** (la misma
  versión que la x64), descargada de nuget.org e instalada en
  `packages\PdfiumViewer.Native.x86.no_v8-no_xfa.2018.4.8.256\`, con su entrada en `packages.config`,
  su `<Import>` del `.props` y su condición en `EnsureNuGetPackageBuildImports`. El `.props` copia
  `Build\x86\pdfium.dll` a **`x86\pdfium.dll`** de la salida, que es donde `PdfiumViewer` lo busca
  cuando el proceso va a 32 bits. Medido en `bin\Release`: `x86\pdfium.dll` 4.016.128 B y
  `x64\pdfium.dll` 4.294.144 B.
- **Se retiró la copia de `pdfium.dll` en la raíz de la salida** (el `<Content>` con
  `<Link>pdfium.dll</Link>`): era la x64 y era justo la que el P/Invoke de 32 bits cargaba para
  acabar en `0x8007000B`. Las dos nativas entran por los `.props` de sus paquetes, y se comprobó con
  los dos hosts que el caso de 64 bits sigue abriendo el PDF **sin** la copia de la raíz.
- **`Helpers/PdfNativeFailure.cs`** (puro, con test): `IsNativeLoadFailure(Exception)` —cierto para
  `BadImageFormatException`, `DllNotFoundException`, `EntryPointNotFoundException` y para un
  `TypeInitializationException` **cuyo `InnerException` sea alguno de esos**, recorriendo la cadena de
  `InnerException`— y `MessageKeyFor(Exception)`, que devuelve `Ofp_PdfNativeMissing` cuando lo es y
  `Ofp_PdfOpenFailed` cuando no.
- **`OFPViewerForm` ya no deja subir el fallo**: envuelve `PdfDocument.Load` y, si falla, pinta en la
  ventana el texto en el idioma del piloto —que falta la librería de PDF para su sistema, que el
  ACARS y el vuelo **no** se ven afectados y que el OFP se puede ver en la web de SimBrief— con el
  detalle técnico en gris para el próximo reporte. `es.json` y `en.json` siguen simétricos:
  `Ofp_PdfNativeMissing`, `Ofp_PdfOpenFailed` y `Log_Bitness`.
- **La bitness en el log de arranque**, junto a las líneas de sistema: `Log_Bitness` imprime
  «Proceso: N bits · Windows: N bits» (`Environment.Is64BitProcess` y
  `Environment.Is64BitOperatingSystem`). Este fallo pasa a ser un dato del siguiente reporte en vez
  de una hipótesis.

### Pendiente de verificación

No se lanzó el cliente (proceso WinForms) en esta sesión: lo comprobado es el layout de
`bin\Debug`/`bin\Release` y la carga real de PdfiumViewer con los dos hosts de PowerShell (32 y 64
bits) sobre un PDF real del repositorio. Queda por confirmar en un Windows de 32 bits que el OFP
abre con `x86\pdfium.dll` y que el aviso nuevo aparece cuando la nativa falta.

## [0.9.60] — 02/11/2026

### Fixed

**El aviso de «Actualización disponible» enseñaba el Markdown de las notas en crudo.** El cuerpo
de la Release de GitHub es el `.md` de `Docs/NOTAS-PILOTOS-<versión>.md` tal cual, y se
interpolaba sin tratar en el `MessageBox`:

```
Novedades:
# Novedades de vmsOpenACARS — versión 0.9.59

**En una frase:** la actualización automática deja de fallar en
```

—almohadillas, asteriscos y acentos graves a la vista—. Un `MessageBox` no interpreta Markdown y
no hace falta un visor: lo que hay que hacer es aplanar el texto. `Helpers/MarkdownPlainText.cs`
(puro, sin red ni WinForms) quita los `#` de los títulos, el énfasis (`**`, `__`, `*`, `_`), los
acentos graves del código en línea, la URL de los enlaces, las líneas de separación (`---`) y
convierte las viñetas en `• `; une las líneas del mismo párrafo —el `.md` viene cortado a ~90
columnas y en el diálogo se veía una columna rota—, colapsa los saltos repetidos y recorta a un
límite **cortando en un espacio** y marcando con `…`.

El límite vive en `MainForm.UpdateNotesMaxChars` (**600**): las notas completas de la 0.9.59 miden
**1.520 caracteres** y en un aviso eso es un muro de texto. Las tres etiquetas cableadas del
diálogo («Nueva versión disponible», «Novedades», «Actualización disponible») **no se tocan**:
pasarlas a los `.json` es deuda aparte.

Texto resultante de las notas reales de la 0.9.59 con el helper (598 caracteres, con el `…` del
recorte):

```
Novedades de vmsOpenACARS — versión 0.9.59

En una frase: la actualización automática deja de fallar en el segundo intento y, si algo sale
mal, el aviso te dice qué hacer en vez de enseñarte un error en inglés con una ruta interna.

Lo que hay que saber

• Qué fallaba. La actualización descomprimía el paquete en una carpeta temporal siempre con el
mismo nombre, y al descomprimir no se permitía sobrescribir. Si quedaba algo de un intento
anterior —una descarga que se cortó, un reintento—, la segunda vez fallaba siempre, con el
mensaje The file 'C:\Temp\vmsOpenAcars_update\pdfium.dll' already…
```

`MarkdownPlainTextTests` (11 tests, sin abrir ventanas) fija una regla por test y el caso central
es el texto literal de las notas de la 0.9.59, comprobando que no queda `**` ni `#`. La suite pasa
de **1008** a **1019** tests (1018 pasan, 1 se omite sola).

---

## [0.9.59] — 02/11/2026

### Fixed

**La actualización automática fallaba en el segundo intento con `The file
'C:\Temp\vmsOpenAcars_update\pdfium.dll' already exists`.** La carpeta de trabajo era **fija**
(`%TEMP%\vmsOpenAcars_update`) y se extraía con `ZipFile.ExtractToDirectory(tempZip, tempFolder)`,
la sobrecarga de **dos argumentos**, que **no sobrescribe**: lanza `IOException` en cuanto
encuentra un fichero que ya existe. Bastaba con que quedara la carpeta de un intento anterior
—una descarga fallida, un reintento, o el mismo zip extraído dos veces— para que a partir de ahí
**fallara siempre**. El que chocó fue `pdfium.dll`, que va en el paquete y también en `x64/`, así
que es el primer choque que aparece.

El arreglo: **una carpeta nueva por intento** y **borrarla al terminar**, en vez de limpiar la
fija y confiar en que el borrado funcione. `Helpers/UpdateStaging.cs` (puro, con test) es quien
decide: `CreateWorkspace(baseTempDir)` devuelve `vmsOpenAcars_update_<8 hex>` recién creada y
vacía, y `Cleanup(dir)` la tira. Ya no hay carpeta compartida que pueda estar sucia, así que la
extracción no depende de que nadie la haya dejado limpia; `DownloadAndUpdate` la borra en un
`finally` y **no** la borra cuando el `Updater.exe` ya se lanzó — desde ese momento la carpeta es
su origen de copia y el cliente se está cerrando—. `Cleanup` **no lanza**: si un fichero sigue
bloqueado, deja lo que haya y el intento siguiente estrena otra carpeta, porque el piloto no
puede hacer nada con un error de borrado en `%TEMP%`.

_Nota de toolchain:_ la sobrecarga `ExtractToDirectory(zip, carpeta, overwrite)` **no está
disponible** en esta compilación (las fachadas netstandard que resuelve MSBuild solo exponen la
superficie portable: `CS1503: cannot convert from 'bool' to 'System.Text.Encoding'`), y tampoco
hace falta: la carpeta es nueva y está vacía por construcción.

### Changed

**El diálogo de error dice qué hacer.** Antes enseñaba el `.Message` crudo de la excepción —en
inglés y con una ruta interna, `C:\Temp\...`— y una línea con la descarga manual. Ahora son las
claves `Upd_ErrorMsg` / `Upd_ErrorTitle` (simétricas en `es.json` y `en.json`): primero la acción
—cerrar la aplicación y reintentar—, luego el plan B (la descarga manual) y **al final**, entre
paréntesis, el detalle técnico de la excepción para soporte. Texto real del diálogo en español:

```
No se pudo completar la actualización.

Cierra vmsOpenACars y vuelve a intentarlo. Si el aviso se repite, cierra también
cualquier ventana de actualización que haya quedado abierta, por si un archivo está en
uso. Como plan B, descarga la versión nueva a mano desde:
https://github.com/fhprietor/vmsOpenACars/releases/latest

Detalle técnico: <mensaje de la excepción>
```

El nombre del zip, el del asset y la URL de descarga **no cambian**: solo el manejo de la carpeta
de trabajo.

---

## [0.9.58] — 30/10/2026

### Changed

**La línea de arranque de NavData dice hasta cuándo vale el AIRAC.** Antes solo anunciaba el ciclo
—`🗺️ NavData API: AIRAC 2611 — activo`—, que no contesta la pregunta que se hace el piloto: la fecha
de vigencia ya viajaba en `airac_valid_until` y el cliente la recibía sin enseñarla. Ahora:

```
🗺️ NavData API: AIRAC 2611 — activo hasta 2026-11-12
```

**El formato es `yyyy-MM-dd` a propósito.** NavData no fija el formato del campo y el cliente lo
compara con `DateTime.TryParse`, así que llega tanto `2026-11-12` como un instante ISO completo: se
parsea **de forma tolerante**, pero se imprime siempre ISO porque `12/11/2026` es el 12 de noviembre
en España y el 11 de diciembre en Estados Unidos. La decisión vive en `Helpers/AiracStatusLine`
(puro, con test): usa `DateTimeOffset` —un `DateTime` con `DateTimeStyles.None` convierte
`2026-11-12T00:00:00Z` a la hora local y en un huso al oeste de Greenwich devuelve **2026-11-11**— y
**degrada sin dato**: si el campo falta o no parsea devuelve cadena vacía y se usa
`Log_NavDataApiOkNoDate`, el texto de siempre, para no imprimir «hasta » vacío.

### Fixed

**Con el AIRAC vencido salían las dos líneas a la vez**, y se contradecían: la de «activo» arriba y
la de «expirado» justo debajo. Ahora la de «activo» solo sale cuando el ciclo **no** está vencido; si
lo está, queda únicamente la de expirado, que ya lleva ciclo y fecha.

---

## [0.9.57] — 29/10/2026

### Fixed

**Dos anuncios de cabina llegaban con el avión ya en marcha.** Reportado con el PIREP `r4JNk2b2bBMJd8lD`
(B738, SKCC→SKUC): el PA de pushback («cerramos puertas, vamos a empujar») sonaba **con el empuje
hecho** y el de desarmar toboganes, **con el avión todavía frenando en la pista**.

Los tiempos de su registro lo dicen todo. Salida: `01:54:34` freno liberado · `01:54:42` beacon ·
`01:54:47` `── PUSHBACK ──` · `🔊 PA pushback` 01:55:03 · **freno puesto 01:55:24**. Llegada: toque
`02:38:28` a **145 kt** · `── AFTER LANDING ──` 02:38:29 · `🔊 PA slides_disarm` 02:38:37 (con las
reversas al 100 %) · `── TAXI IN ──` 02:38:51.

La causa no era el audio: era **el disparador y la propia marca del registro**.

- **`pushback` se anunciaba al entrar en fase `Pushback`**, y esa fase se declara cuando la GS lleva
  **8 s** por debajo de 6 kt (`PushbackMinSec`) **más el debounce de 3 s**: ~11 s de empuje ya hechos
  por construcción. Ahora se dice **antes de moverse**, con la primera señal que llegue —**beacon
  encendido** o **freno de parqueo liberado** con el avión en `Boarding`— y la entrada en fase queda
  como **red** para el vuelo que arrancó con el empuje en curso (`rMBVEKj5PZzx0pX9`). Helper:
  `Helpers/CabinPushbackPolicy` (con test).
- **`slides_disarm` iba en `AfterLanding`**, que se declara **en el mismo tick del toque**, y `taxi_in`
  en `TaxiIn`, que la máquina entra a **40 kt** (aún en pista). Ahora los dos —primero la orden de
  cabina, luego la bienvenida— esperan a **despejar la pista**: `Helpers/CabinRunwayExitPolicy` pide al
  detector de pista de NavData (`FindRunwayEntry`, el que usa el RAAS) que no esté sobre ninguna, con
  el techo de 40 kt para ni preguntar durante la carrera. **Sin dato de pista no bloquea** (degrada
  al comportamiento anterior).
- **La línea del log pasa a marcar el principio del audio, no el final.** `SpeakSync` es síncrono y
  bloquea hasta terminar, así que el registro antiguo ponía la hora del **fin**: esos 16 s entre la fase
  y el PA no eran latencia, eran el propio anuncio leído antes de escribir la línea. Con la marca al
  principio el log sirve para juzgar la oportunidad del aviso.

### Verificado

**987 tests** (986 pasan, 0 fallan, 1 se omite sola), con `CabinAnnouncementTimingTests` nuevo: los
tiempos reales de ese vuelo (toque a 145 kt, `TaxiIn` a 40 kt, despeje de pista) contra las dos reglas,
la red de la entrada en fase, y que sin NavData el anuncio no se pierde.

**Lo que NO está verificado**: un vuelo real con el cambio. Los tiempos de referencia están en el
registro de ese PIREP y son los que hay que volver a medir.

---
## [0.9.56] — 27/10/2026

### Fixed

**La casilla de avisos de espacio aéreo no callaba lo que el piloto creía, y las fronteras de clase E
eran ruido.** Lo reportó un piloto sobre el PIREP `nk2a96dl5vO0B2ab` (SKBO→TJSJ, B738, v0.9.55):
desmarcó *Zonas restringidas → Avisar en el OSD* y los avisos seguían saliendo en la llegada a San Juan.

Su registro lo confirma: entre 19:01 y 19:36 hay **19 entradas de espacio aéreo**, y **cuatro caen en
los últimos tres minutos de la final** (`CTR SAN JUAN LUIS MUNOZ MARIN … CLASS C`,
`TMA SAN JUAN LUIS MUNOZ MARIN`). Ninguna es una zona acotada: son entradas en `CTR`/`TMA`/`CTA`, y
hasta la v0.9.55 el interruptor **solo** silenciaba las acotadas (`AIRSPACE …`, `AIRSPACE AHEAD`,
`ABOVE … DO NOT DESCEND`). El interruptor no mentía; cubría menos de lo que prometía su rótulo. Las
cuatro zonas restringidas de verdad de ese vuelo (`SKP35`, `SVR2513`, `SVR2511`, `SVR2509`, todas en
ruta por Colombia) salieron **solo en el registro**, como debía ser.

- **La casilla cubre ahora todos los avisos de espacio aéreo en el OSD**, no solo las zonas acotadas, y
  se **relabela** a *Airspace zones* → *Espacios aéreos* (clave nueva en los dos idiomas;
  `Restricted zones` queda en los `.json`, sin cablear). El log y el polígono del mapa siguen intactos.
- **`Helpers/AirspaceOsdPolicy`** (puro, con test): las **`CTA`** —aquí todas de clase E: `CTA SAN JUAN
  LOW`, `CTA PUERTO RICO CLASS E5`, `CTA PONCE CLASS E2`— van **solo al registro**, con la casilla
  encendida o apagada. Cruzar una frontera de clase E no pide nada, y eran casi todos esos 19 avisos.
  `CTR`/`TMA`/`ATZ`/`RMZ` se quedan en el OSD: llevan frecuencia y autorización.

### Fixed (más grave, del mismo vuelo)

**Ningún PIREP pasaba por revisión: se mandaba `state = 2`, que en phpVMS es «aceptado».**

El cliente ponía `["state"] = 2` en **todos** los PIREP. Contra producción se comprueba: los vuelos
`6aB60vzYbAKm7Z71` y `rMBVEKj5PZzx0pX9` llegaron con `state = 2`. Con `auto_approve_acars = true` en
todos los rangos, ese 2 era la aceptación automática de todo lo que se fileaba.

**El equipo de phpVMS confirmó el mecanismo (27/10/2026): el `state` lo fija el servidor y no se toca;
la marca es un campo del PIREP.** Se manda `fields.restricted_airspace` con la zona como texto libre
(«1» si no hay detalle); el servidor entonces **no auto-aprueba** —deja el PIREP en `PENDING`— y añade a
las notas `[Revision obligatoria] Espacio restringido: <valor>`. El campo no hay que crearlo antes en el
admin: cualquier nombre que llegue en `fields` se guarda. Vacío o «0» no cuenta, así que un vuelo limpio
**omite el campo** en vez de mandarlo vacío.

- **`PirepBuilder`**: fuera `["state"]`; la marca entra como `fields` **después** del inicializador, para
  que un vuelo limpio no lleve ni `"fields": null`.
- **`Helpers/PirepFields`**: `RestrictedAirspaceName` (`restricted_airspace`) y `ReviewMark(violaciones,
  detalle)` — el valor, o `null` si no hay nada que marcar.
- **La invasión se registra siempre**, también con el OSD apagado: `FlightManager.RegisterAirspaceViolation`
  desde el handler de `OnAirspaceAlert`, que solo dispara con el avión **dentro** del polígono y **por
  debajo** del techo. Sobrevolar por encima (`OVERFLIGHT`) no es invadir.
- El piloto se entera al filear (`Log_PirepToReview`, con la zona) y el `notes` del PIREP lo repite
  (`AIRSPACE VIOLATION: RESTRICTED SKP35`) para el revisor.
- **No se penaliza la nota**: cambia el estado, no la puntuación. Lo que deduzca el staff, lo deduce él.
- De paso, **`Models/Pirep.cs`**: el enum `PirepState` tenía los números **inventados** (`Paused=1`,
  `Pending=2`), así que un PIREP en revisión se leía como «pausado» = activo y el fallback de
  `FilePirep()` lo tomaba por no archivado. Ahora son los de `app/Enums/PirepState.php`
  (`0 IN_PROGRESS, 1 PENDING, 2 ACCEPTED, 3 CANCELLED, 4 DELETED, 5 DRAFT, 6 REJECTED, 7 PAUSED`).
### Verificado

**978 tests** (977 pasan, 0 fallan, 1 se omite sola), con `AirspaceOsdPolicyTests` y
`AirspaceReviewMarkTests` nuevos: los tipos del OSD con el interruptor encendido y apagado, la llegada a
TJSJ entera en silencio con la casilla apagada, que el payload **no lleva `state`** y sí
`fields.restricted_airspace` con la zona, el «1» sin detalle, y los números de `PirepState` contra phpVMS.

**Lo que NO está verificado**: el viaje de ida y vuelta con el servidor. Su receta es prefilar y presentar
un vuelo con `fields.restricted_airspace = "SKEZ"` y comprobar que queda pendiente y con la línea en las
notas; presentarlo sin el campo debe auto-aprobarse. Tampoco está verificado el vuelo real con el OSD
apagado.

**Lo que NO está verificado**: el vuelo real con el cambio.

---
## [0.9.55] — 23/10/2026

### Fixed

**La tercera puerta del `Pushback`: que el avión esté rodando de verdad.** Cierra el caso que dejó al
descubierto el PIREP `rMBVEKj5PZzx0pX9`, donde `TAXI OUT` esperó **299 s** con el avión rodando desde
hacía 110.

La puerta del **freno de parqueo** solo reacciona al **cambio** de estado, y eso deja fuera a un piloto
concreto: el que arranca el ACARS con el freno **ya liberado** (así fue en ese vuelo, y no lo volvió a
poner en todo el trayecto). Sin cambio no hay evento, la puerta no se arma y solo queda el rescate de
300 s. El avión no tiene la culpa: el mismo A321 reportó **cinco** eventos de freno en
`6aB60vzYbAKm7Z71` y `FsuipcService.cs` **no ha cambiado** entre v0.9.46 y v0.9.54 (`git diff` vacío).

- **`Helpers/PushbackTaxiGate.cs`** (puro, con test): **GS ≥ 8 kt sostenidos 15 s** (**62 m**) **con al
  menos un motor en marcha**. Los números salen de los tres vuelos medidos: un tug empuja a **4-6 kt**
  (`XPNkY9jDneZ6ByGQ` rozó 5 kt con **una sola muestra**, con los motores apagados) y el rodaje real va a
  **9-24 kt**. La ventana se re-arma al bajar de 8 kt, así que mide el tramo continuo y no la suma.
- **Sin dato de motores la puerta no se abre** y deciden las otras dos: es la misma regla de siempre, un
  dato que falta no puede bloquear. Un addon que no publique motores conserva freno y rescate.
- En `rMBVEKj5PZzx0pX9` habría cerrado a las **18:28:56**, **95 s** antes del rescate. En el remolque del
  13/10 no habría disparado.

### Verificado

**957 tests** (956 pasan, 0 fallan, 1 se omite sola), con `PushbackTaxiGateTests` nuevo: el caso real con
sus tiempos, el remolque del 13/10, el remolque incómodo **con** motores a 6 kt, el re-armado al frenar,
la ausencia de dato de motores y el reset por empuje.

**Lo que NO está verificado**: el vuelo real con la puerta nueva.

---
## [0.9.54] — 22/10/2026

### Fixed

**El rodaje de salida cuenta desde que el avión se mueve, no desde que la fase lo dice.** Lo reportó un
piloto sobre el PIREP real `rMBVEKj5PZzx0pX9` (SKRG→SKSM, A321 de Fenix): `TAXI OUT` se declaró cuando
iba a **24 kt**, y todo lo rodado antes no contaba.

Los tiempos del registro lo explican:

| Hora | Qué pasó |
|---|---|
| 18:25:32 | `── PUSHBACK ──` |
| 18:26:11 | último movimiento del empuje (GS 4) |
| 18:26:40 | parado (GS 0) |
| **18:28:41** | **empieza a rodar de verdad** (GS 6, y a 17, 22 y 24 kt) |
| **18:30:31** | **`── TAXI OUT ──`** → **299 s** después de entrar en `Pushback` |

O sea: la transición la hizo el **rescate de 300 s**, no el freno de parqueo, porque en ese vuelo **no
hubo ningún evento de freno** — `0x0BC8` documenta `0 = off, 32767 = on` y el umbral del cliente es el
60 %, así que o el avión no lo publica o el piloto no lo puso—. Resultado: **110 s** de rodaje real
quedaban fuera de la fase y, por tanto, fuera de la métrica de motor único.

- **`Helpers/TaxiStartAccrual.cs`** (puro, con test): durante `Pushback` acumula lo rodado **desde la
  última parada** —una parada reinicia la racha— y lo vuelca a `TaxiOut` **una sola vez** cuando la fase
  se declara, con su tiempo, sus metros y el reparto de motor único que de verdad hubo. No estima: los
  ciclos de 50 ms ya traían el estado de los motores, solo que se tiraban por no estar en la fase.
- **No se retrasa la fase**: `Block Off` y las líneas del registro se escriben con la hora de la
  transición, y moverla haría que el PIREP dijera que el avión salió del puesto 110 s antes de moverse.
  Solo se recupera la cuenta de la métrica.
- Un ciclo con delta no creíble (reloj hacia atrás, `SampleClock`) sigue sin sumar.

### Verificado

**951 tests** (950 pasan, 0 fallan, 1 se omite sola), con `TaxiStartAccrualTests` nuevo: los 110 s del
vuelo real, que cuenta desde la última parada y no desde el principio del empuje, una parada en medio,
que sin movimiento no hay nada que volcar, que no se paga dos veces y que un vuelo nuevo vuelve a
empezar.

**Lo que NO está verificado**: el vuelo real con la corrección. Y queda sin explicar por qué no llegó el
evento del freno de parqueo en un A321 de Fenix; si se repite, el siguiente paso es apuntar el valor
crudo de `0x0BC8` en el diagnóstico.

---
## [0.9.53] — 22/10/2026

### Fixed

**Ninguna función depende ya de que el piloto edite un archivo del simulador.** La 0.9.52 leía el
bloque SDK de PMDG, pero para que ese bloque se pueble hace falta `[SDK] EnableDataBroadcast=1` en el
`737_Options.ini` del avión, y la versión salió pidiéndoselo al piloto en el registro. Es un error de
diseño: traslada al piloto un trabajo técnico, no depende de nosotros y no habla el mismo idioma que
el resto de la aplicación. La misma regla que ya estaba escrita para la pintura del avión —«el ACARS no
escanea el disco del piloto»— se aplica aquí: **no se le pide nada**.

- **Fuera el aviso y el texto con la ruta del `.ini`**, y con ellos `PmdgSdkHint`, `PmdgFamilyName` y
  los ayudantes `OptionsFileName`/`EnableLine`.
- **El lector del bloque SDK se queda, oportunista**: cuesta unas 20 lecturas de un byte y, si el
  piloto ya tiene el flag puesto por otra herramienta (FS2Crew, AOC…), le funciona el AP con sus
  modos de verdad. Si no lo tiene, `---` y silencio.
- **La alternativa se evaluó y se descartó con la tabla delante**:
  - **SimConnect directo no evita el flag**: el emisor es el avión, que publica su estado por
    SimConnect *Client Data*; FSUIPC7 solo escucha. Un cliente propio chocaría con la misma puerta.
  - **LVars por FSUIPC** (`0x0D6C` + `0x0D70`, `:nombre`) sí evitan el flag, pero **PMDG no publica
    los nombres de sus LVars**: serían suposiciones sin verificar, que es justo el tipo de error que
    ha costado tres correcciones (el rumbo como bandera, el spoiler como booleano, los carteles como
    estado).
  - **Deducción por comportamiento**: posible, pero es una inferencia y puede mentir en un crucero a
    mano. No se implementa.
- El AP, el autobrake y los carteles de PMDG **no alimentan nada puntuable** — una línea de registro,
  el OSD y el `nav_type` de la posición —, así que el coste de no tenerlos es cosmético.

### Verificado

**944 tests** (943 pasan, 0 fallan, 1 se omite sola) y build Debug y Release OK. Se retiró el test del
`OptionsFileName`, que ya no existe.

---
## [0.9.52] — 22/10/2026

### Fixed

**El piloto automático, el autobrake y los carteles de PMDG no se podían leer por la vía estándar, y
ahora se leen de su bloque SDK.** Lo destapó el vuelo de prueba `4Vz9nwaKKgQpYrEl` (PMDG 738,
v0.9.51, SKBG→SKRG): la línea de diagnóstico salió **con las doce banderas a 0** —`AUTOPILOT MASTER`,
`AUTOPILOT AVAILABLE`, los modos, el flight director— con el avión en crucero manteniendo **23 990 ft y
240°**, y el piloto había movido el autobrake y los carteles. No era un fallo del cliente: esos offsets
son del **AP del simulador**, y el 738 de PMDG vuela con su propio AFDS, así que el AP del sim nunca se
engancha y `0x2F80`/`0x341C`/`0x341D` no se escriben nunca.

- **`Helpers/PmdgSdk.cs`**: lee el bloque que PMDG sí publica, con los offsets de
  `Offset Mapping for PMDG 737.pdf` y `…777.pdf`. AP por los anunciadores del MCP (`0x65E5`/`0x65E7`
  `CMD A/B` y `0x65E6`/`0x65E8` `CWS` en el 737; `0x6584`/`0x6585` `MCP_annunAP[2]` en el 777), **un
  offset por modo** (LNAV, VNAV, LVL CHG/FLCH, HDG, ALT HOLD, VS, VOR LOC, APP), autobrake en
  `0x6607`/`0x64FE` (**misma tabla**: 0 RTO, 1 OFF, 2..5) y carteles en `0x64FB`/`0x6483` (cinturones)
  y `0x64FA`/`0x6482` (no fumar), con 0 OFF / 1 AUTO / 2 ON.
- **Prueba de vida**: el 737 publica `0x65E9 MCP_indication_powered`; el 777 no tiene nada equivalente,
  así que sirve la **huella** del bloque (`SignalAvailability`). Sin ninguna de las dos el bloque está
  apagado y **no se usa**: se sigue con los offsets estándar, que es lo que había.
- **Si está apagado se dice una vez**, con la línea exacta que falta: `[SDK] EnableDataBroadcast=1` en
  `737_Options.ini` / `777_Options.ini` (está en la primera página de esos PDF). Es config del avión y
  el cliente no puede escribirla; callarlo dejaría al piloto creyendo que su avión no publica nada.
- `nav_type` de la posición y el autobrake del bloque de aterrizaje salen ahora de la misma decisión.

### Verificado

- **945 tests** (944 pasan, 0 fallan, 1 se omite sola), con `PmdgSdkTests` nuevo: familia por título/ICAO,
  el crucero real del 738 (CMD A + LNAV + ALT → `LNAV+ALT`), APP/LOC, que el **FD no cuenta como AP**,
  la tabla del autobrake, `AUTO` ≠ encendido y la huella.
- **Lo que NO está verificado**: que PMDG rellene ese bloque con `EnableDataBroadcast=1` activo en el
  equipo del piloto. Las direcciones y los tipos salen del PDF oficial de PMDG, pero el primer vuelo con
  el interruptor encendido es el que lo confirma.

---
## [0.9.51] — 21/10/2026

### Fixed

**El piloto automático salía «enganchado» siempre y el autobrake decía RTO en todos los vuelos.** Los
dos venían de leer offsets con la semántica equivocada, y los dos se encontraron cruzando el código con
la tabla oficial de FSUIPC7 (`FSUIPC7 Offsets Status.pdf`), que trae una columna que el cliente no
estaba usando: **`MSFS SDK Read Response`** — «`Responded`» = el simulador rellena ese offset.

- **Autopiloto**: el respaldo para los addons que no escriben `0x07BC` usaba **`0x07CC`**, que el
  documento define como `AUTOPILOT HEADING LOCK DIR` (*«Autopilot heading value, as
  degrees*65536/360»*): un **rumbo**, no una bandera. Vale 43 690 con 240°, así que `!= 0` era verdad
  prácticamente siempre y el registro anunciaba `AP ENGAGED` con el avión volado a mano; y los modos se
  deducían comparando ese rumbo con `1`, `2` y `3` —de ahí el `HDG ALT` fijo en todos los vuelos—.
  Ahora se leen las banderas reales (maestro, NAV1 lock, heading lock, altitude lock, VS, IAS, mach,
  approach, glideslope, backcourse y flight director), todas `Responded`, y el **FD no cuenta como AP**:
  va encendido también en la final a mano.
- **Soltar el AP también exige sostenido**: antes bastaba **un frame** con la bandera a 0 para anunciar
  `AP DISENGAGED` —a 200 ft, en plena final—; ahora hacen falta las mismas seis muestras que para
  engancharlo.
- **Autobrake**: se leía `0x0C46` (`AUTOBRAKES ACTIVE`, una bandera de «está actuando» y **sin**
  `Responded` en MSFS) y se decodificaba con la tabla del **selector**, que es otro offset; encima el
  enum y `GetAutobrakeName` tenían **el 0 y el 1 cambiados**. Suma: `0x0C46` = 0 → `Off` → «RTO», o
  sea **`Autobrake: RTO` en todos los vuelos**, se hubiera puesto RTO, MAX o nada. El ajuste sale
  ahora de `0x2F80` (el único `Responded`: 0=RTO, 1=Off, 2..5=brake1..max) o, en el A320neo de MSFS,
  de `0x0260`; `0x0C46` queda como «está actuando». Cuando el addon no demuestra publicarlo se publica
  `---`.
- **`nav_type` de la posición** se deducía del mismo rumbo y devolvía 0 casi siempre: ahora sale de las
  banderas de modo (1 = NAV, 3 = ILS/GS).

### New

**Los carteles de cabina se leen** (`0x341C` no fumar y `0x341D` cinturones, 1 byte, `Responded` en
lectura **y** escritura): la deuda que el proyecto tenía anotada —«la señal de cinturones no se lee»—
deja de existir. Se publican en el registro, pero **no cambian ningún aviso todavía**: el motivo
documentado para no usarlos (el piloto los deja puestos todo el vuelo) sigue siendo bueno, y ahora hay
con qué decidirlo sin adivinar.

**Una línea de diagnóstico del panel al entrar en subida y en aproximación** con las banderas crudas del
AP, los dos carteles y el selector de autobrake. Es lo que se lleva al vuelo de prueba: sin saber qué
publica cada addon, cambiar umbrales es adivinar. Los offsets nuevos se dan por publicados solo cuando
su valor **cambia** alguna vez en el vuelo (`Helpers/SignalAvailability`), y hasta entonces se publica
«sin dato» en vez de suponer.

### Verificado

- Build Debug y Release OK y **934 tests** (933 pasan, 0 fallan, 1 se omite sola), con
  `AutopilotPanelTests`, `AutobrakeSelectorTests` y `SignalAvailabilityTests` nuevos.
- **Lo que NO está verificado**: qué escribe cada addon. La tabla dice `Responded`, pero eso es la
  respuesta del SDK de MSFS; si el 777/738 de PMDG publica esas banderas o las lleva por LVars solo se
  ve en un vuelo. Hasta entonces el cliente no afirma nada que no haya medido: `---` donde no hay dato.

---
## [0.9.50] — 21/10/2026

### Fixed

**El cliente anunció turbulencia en pleno ascenso y «pueden moverse por la cabina» dos minutos después
del despegue.** Del PIREP real **`5ow69vzDNW5ZMayB`** (KSEA→SKRG, B77W, v0.9.49): a las **13:17:54**
sonó `turbulence_on` y a las **13:19:12** —con el avión a **5 200 ft subiendo a 1 800 fpm**, 2 min
después de la carrera— `turbulence_off`, que es el aviso que libera a los pasajeros. Lo que el avión
marcaba en el disparo era **`g 0,83`** y **`VS 5221 fpm`**.

**Causa raíz: el detector confundía un desvío sostenido con turbulencia.** Contaba muestras con
`|g − 1| ≥ 0,15` y reversos de la tasa vertical dentro de 6 s. En un ascenso acelerando g se queda
**por debajo de 1 de forma sostenida**, así que *todas* las muestras de la ventana (120 a 20 Hz)
estaban «desviadas» y el detector declaraba turbulencia permanente; el VS del perfil real salta
entre **717 y 5 536 fpm**, de modo que sus reversos también encajaban. Ninguna de las dos cosas es
turbulencia —un «level-off» o una aceleración dan el mismo g—, y el aviso se «superó» cuando g volvió
a 1, 77 s más tarde.

**Lo que se cambió:**

- **La turbulencia se mide por oscilación, no por desvío** (`Helpers/TurbulenceAdvisor.cs`): el estado
  pasa a «por encima» con `g ≥ 1,10` y a «por debajo» con `g ≤ 0,90`, y una oscilación es **cruzar de
  una banda a la otra**. Hacen falta **3 cruces en 6 s** —media oscilación por segundo, lo que hace el
  aire turbulento y lo que no hace ninguna maniobra—. Un ascenso deja dos cruces en un minuto como
  mucho; un golpe aislado, ninguno. **La tasa vertical ya no decide**: es derivada, ruidosa y dominada
  por el perfil de subida.
- **Sin dato de g no se anuncia nada**: si el addon no escribe `0x11BA` el valor llega 0 y no oscila.
  Se calla en vez de suponer.
- **El aviso de fin solo se da en crucero** (`Helpers/CabinCalloutPolicy.cs`): «pueden moverse por la
  cabina» es un permiso, y en subida o descenso es falso —en descenso la cabina dice justo lo
  contrario—. En el resto de fases se sigue evaluando y se registra, pero no se anuncia. La **entrada**
  en turbulencia no se filtra: una salida turbulenta se anuncia en cualquier fase en el aire.
- El registro del fin ya no dice «cabina libre de cinturones» —el PA pide **mantener el cinturón
  puesto**— sino `〰️ Turbulencia superada`, y cuando no se anuncia lo explica con la fase.

### Fixed

**El registro del vuelo se llenaba de rebotes de spoilers, tren y una «rotación» repetida.** En el
mismo PIREP **`5ow69vzDNW5ZMayB`**, con el avión limpio en el ascenso:

```
13:17:46  Spoilers: EXTENDIDOS
13:17:49  Spoilers: RETRAÍDOS
13:17:50  Spoilers: RETRAÍDOS     ← dos seguidos: hubo un EXT/RET en medio
13:17:50  Spoilers: EXTENDIDOS
13:20:30  Spoilers: RETRAÍDOS
13:20:31  Spoilers: EXTENDIDOS
13:20:32  Spoilers: EXTENDIDOS
```

y en el despegue `Tren: UP` dos veces seguidas y `Velocidad de Rotación` **dos veces con números
distintos** (173 y 176 kt).

- **Los spoilers se leían como un booleano y son una POSICIÓN.** La tabla oficial de FSUIPC7
  (`FSUIPC7 Offsets Status.pdf`) los documenta así:
  ```
  0x0BD8  4  SPOILERS RIGHT POSITION   "Spoiler Right position indicator (0-16383)"
  0x0BCC  4  SPOILERS ARMED            "Spoilers arm (0=off, 1=arm for auto deployment)"
  ```
  y el cliente hacía **`0x0BD8 > 0 || 0x0BCC > 0`**: una posición de **1 sobre 16 383 —el 0,006 %—**
  contaba como «EXTENDIDOS», y **estar armado** también —armar antes de aterrizar es lo normal—. De ahí
  los rebotes: 26 líneas en 44 s de final, y rachas en el ascenso con el avión limpio. Ahora se lee la
  **posición** (`Helpers/SpoilersPosition`) y se considera desplegado a partir del **10 %** (1 639 de
  16 383), con el bit de armado fuera de la decisión. El `StateChangeGate` de 2,5 s se queda como segunda
  línea de defensa, no como la única. Y la posición que va al bloque de aterrizaje es la **real**: antes
  se publicaba `1.0` por convenio y salía «Spoilers: 100 %» aunque estuvieran al 20 %.

- **Rebotes de tren y spoilers** (`Helpers/StateChangeGate.cs`, puro y con test): el **estado** que
  consume la telemetría ya se filtraba en `FlightManager.DebounceState`, pero el **evento** que
  escribe la línea del registro no tenía filtro: cada rebote de 1 s era una línea. Ahora el evento
  solo sale cuando el valor nuevo lleva **2,5 s sostenido** —el mismo criterio que las luces—, la
  primera muestra **siembra sin publicar** (un vuelo que empieza con el tren abajo ya no anuncia
  «tren abajo» al pulsar START) y el evento lleva el valor anterior real. El estado de la telemetría
  **no cambia**: esto es solo el registro.
- **La final y la toma eran el peor sitio**: **26 líneas de spoilers en 44 s** (20:24:54 → 20:25:38),
  con pares partidos por menos de un segundo. Es el mismo camino de código, así que el filtro las
  quita igual (`StateChangeGateTests.LaAproximacionYLaTomaTampocoSeLlenanDeRebotes`); el despliegue
  real de la toma (que dura todo el rodaje) sigue publicándose.
- **Reversas: se informaba 0 % justo cuando no podía haber dato.** El bloque de datos de aterrizaje
  las pintaba en el tick del toque —`Reversas: 0% / 0%` a las 20:25:39, con las reversas todavía
  guardadas— y el único aviso de verdad llegaba **44 s después**, al entrar en `TaxiIn`
  («detectada 95,2 %»). El dato existía y era bueno: **95,2 % en los dos motores**. Ahora
  `ThrustReverserMonitor` expone `FirstDetection` y `FlightManager` escribe
  `Reversa: desplegada ENG1 95% ENG2 95%` **en el momento**, el bloque de aterrizaje ya no pinta un
  0 que no significa nada y el máximo del rodaje se resume en `TaxiIn`.
- **El umbral de reversa era 0,6 %**, o sea ninguno: cualquier lectura positiva contaba como
  «reversa usada» y activaba el cool-down de 180 s. Ahora hay dos: **0,5 %** para dar el offset por
  publicado y **10 %** para darlo por usado.
- **La desviación del localizador se cobraba dos veces por el mismo apartamiento** (`Helpers/ExcursionCounter.cs`).
  El conteo sumaba un punto **por ciclo de 20 Hz** con tope 2, así que un solo apartamiento de **−5,1°
  que duró un segundo y medio** —rumbo 355° contra CRS 0°— gastó el tope entero y costó **−2** en un
  aterrizaje de −126 fpm:
  ```
  20:25:12  ⚠️ LOCALIZADOR: rumbo 355° desvía -5,1° del CRS ILS 0°
  20:25:13  ⚠️ LOCALIZADOR: rumbo 355° desvía -5,1° del CRS ILS 0°
  ```
  Ahora se cuenta **una vez por excursión**: hace falta **0,5 s** fuera de la tolerancia para darla por
  real (un frame suelto no gasta nada) y el contador **se re-arma cuando el avión vuelve** al eje, así
  que dos apartamientos separados siguen siendo −2. El tope no cambia.

- **Rotación duplicada**: se escribía desde la máquina de fases (con la **velocidad de tierra**) y
  desde el bloque de datos de despegue (con la **IAS**), 1 s aparte. Se queda la de la IAS, que es el
  dato bueno; la otra se retira.

### Verificado

- **Build Debug y Release OK** y **915 tests** (914 pasan, 0 fallan, 1 se omite sola).
- El caso del PIREP es un **test de regresión** con sus datos: `ElAscensoDelPirepRealNoEsTurbulencia`
  recorre las 17 filas `ICL` del ascenso (871 → 4 700 ft) con el **`g 0,83` sostenido** que el cliente
  registró al disparar, más el ruido del sensor, y exige **cero avisos**. `UnDesvioSostenidoDeGNoEsUnaZona`,
  `CambiarDeNivelTampocoEsTurbulencia`, `UnGolpeAisladoNoEsUnaZona` y `SinDatoDeGNoSeAnunciaNada` fijan
  las otras caras del mismo error, y `CabinCalloutPolicyTests` fija que el permiso solo se da en crucero.
  `StateChangeGateTests` reproduce la racha del registro con sus tiempos y exige que los rebotes de
  0,4–1,4 s no se publiquen.
- **Lo que NO está verificado**: el umbral de 3 cruces en 6 s no se ha podido contrastar con una
  turbulencia real grabada —no hay ninguna en el corpus—, así que puede quedarse corto en un chop muy
  ligero (no anunciaría). Lo que sí está medido es el **falso positivo**, que era el problema. Y no se
  descarta que el offset de spoilers del 777 publique «armado» donde nosotros leemos «desplegado»
  (`CurrentSpoilersDeployed` usa `0x0BD8 > 0 || 0x0BCC > 0`): el filtro quita el parpadeo, no cambia
  esa semántica.

---

## [0.9.49] — 20/10/2026

### Fixed

**En X-Plane el ACARS no detectaba un CEO: no se podía saber qué avión era.** Con el **ToLiss
A320neo** cargado, el log publicaba `✈️ Aeronave: ToLissA320_V1p2p1` y `📋 ICAO: A320`, y al pulsar
START saltaba un **AIRCRAFT MISMATCH contra el OFP del propio piloto** (`A20N`). El avión es un
A320neo: su `.acf` dice `P acf/_ICAO A20N`.

**Causa raíz, medida en vivo** (X-Plane 12.4.3 + XPUIPC 2.0.3.8, sonda propia contra los offsets con
el avión cargado): **XPUIPC no publica el tipo de aeronave en ningún offset**. `0x0618` (modelo ATC),
`0x0600`, `0x0630`, `0x09D2`, `0x0B26` y `0x3138` devuelven **cadena vacía**; el único dato de
identidad es `0x3D00`, que devuelve el nombre de la **carpeta** (`ToLissA320_V1p2p1 `, con su espacio
final). De ahí `ExtractIcaoFromTitle` deducía `A320` por contener la subcadena. Y no hay atajo
posible: el binario de XPUIPC **no referencia el dataref `acf_ICAO`** y sus expresiones `.cfg` son
numéricas, así que no pueden volcar una cadena.

**No hay regresión de versión.** La comparación por igualdad exacta —la que avisaba— existe desde
v0.7.1 y el designador se deducía del título desde v0.2.x. Lo que cambió en v0.9.36 fue el **log**, que
empezó a publicar el `ICAO` en un renglón propio, y el dato —que siempre estuvo mal— se hizo visible.
Tampoco se puede fechar por el corpus de phpVMS: sus PIREPs guardan el avión de la **flota**, no el
del simulador, y lo único que guarda la identidad del simulador son las métricas de aterrizaje, que
solo existen desde v0.9.36 (en este piloto, 4 vuelos: tres del iFly B38M y uno del ATR).

- **`Helpers/XPlaneAcfIdentity.cs`** (puro, con test): lee el designador de la línea `P acf/_ICAO` del
  `.acf`, lo valida (`A20N`, `B738`, `AT76`…; `????`, `737` o `AIRBUS` no) y **solo lo afirma si
  coinciden todos los `.acf` de la carpeta** — el ToLiss trae cuatro (`a320`, `a320_StdDef`,
  `a320_XP11`, `a320_XP11_StdDef`) y los cuatro dicen `A20N`; si discreparan, sin dato.
- **`FsuipcService`** lo busca con la carpeta del `0x3D00` y la raíz del **proceso del simulador**
  (`<X-Plane>\Aircraft\<carpeta>` y el último tramo si el nombre llegó con ruta relativa). Son dos
  rutas construidas, no un barrido: la decisión de v0.9.16 de no escanear la carpeta de community
  sigue en pie — allí se descartó buscar la **pintura**, un dato cosmético; aquí se lee la ficha del
  avión que el simulador dice tener cargado, una vez por conexión.
- **`Helpers/AircraftTypeSource.cs`** (nuevo): `AtcModel` (publicado en `0x0618`), `AcfFile` (`_ICAO`
  del `.acf`) o `TitleGuess` (deducido). **El origen decide la comparación**: con `AcfFile` el `.acf`
  manda y el título no lo afina (sin esto `ResolveVariant` prefería el título, `ToLissA320_V1p2p1` →
  `A320`, y el avión correcto seguía avisando); con `TitleGuess` se compara **solo por familia**.
- **`FamilyKey` en `AircraftTypeMatch`**: el CEO y el NEO de Airbus **no comparten los tres primeros
  caracteres** (`A320` → `A32`, `A20N` → `A20`; igual `A319` → `A31`, `A21N` → `A21`), así que la
  degradación honesta no funcionaba justo en el caso que la motivó. Se agrupan `A19`/`A20`/`A21`/`A31`/
  `A32`; el aviso exacto sigue intacto (`A20N` contra un plan de `A320` **sí** avisa).

### Added

- **`Log_IcaoFromAcf`** (`📋 ICAO: A20N  (del .acf del avión)`) y **`Log_IcaoDeduced`**
  (`📋 ICAO: A320  (deducido del título: el simulador no publica el tipo)`, en gris avisando de que es
  una suposición) en los dos idiomas. La línea `✈️ A20N  [ToLiss]` del inicio del vuelo usa la misma
  identidad de siempre, ahora con el tipo bueno.
- **`flights.aircraft_type_source`** (`INTEGER`, migración defensiva, NULL en las filas viejas = se
  resuelve como siempre): sin persistir el origen, la ventana del FLARE volvía a resolver la variante
  con el título —que en X-Plane es la carpeta— y pintaba `A320` en un vuelo cuyo `.acf` decía `A20N`.

**Pruebas: 884 pasan, 0 fallan, 1 se omite sola** (885 en total). Los casos nuevos usan el texto real
de `a320.acf` alrededor de la clave (línea 63.505), el nombre de carpeta real con su espacio final y
las cuatro variantes del paquete. Build **Debug** y **Release**. Verificado además contra el
simulador que estaba corriendo: el código compilado, con los cuatro `.acf` reales, devuelve `A20N`, y
con ese valor acepta el OFP de `A20N` y rechaza el de `A320` y el de otro avión. **Sin verificar**:
una sesión completa de la app nueva contra X-Plane —la que corría era la 0.9.48— y el detector en
MSFS, que no se ha tocado.

---

## [0.9.48] — 20/10/2026

### Added

**Los anuncios de cabina que faltaban, locutados con la voz de Windows.** La librería de NavData se
queda en **siete clips** (`boarding`, `taxi_out`, `on_runway`, `cruise`, `top_of_descent`,
`approach`, `taxi_in`) y **no va a publicar más**, así que los cuatro momentos que sí existen en una
operación real —puerta cerrada al empujar, «ya pueden usar sus dispositivos» al dejar los 10 000 ft,
**desarmar toboganes y chequeo cruzado** al dejar la pista, llegada a puesto— no iban a tener voz
nunca. Y si el briefing no respondía (503, sin clave, sin red) las siete fases se quedaban **en
silencio con el piloto esperando**.

Ahora cada anuncio se resuelve en este orden: **grabación si existe, locución SAPI si no**. El
motivo de ese orden es que la grabación es mejor locución; el TTS es lo que hace que el sistema no
dependa de la disponibilidad de un endpoint. Sin dependencia nueva: `System.Speech` ya estaba
referenciado para el RAAS.

- **`Helpers/CabinAnnouncementScript.cs`** (puro, con test): las trece fases en español e inglés con
  los datos de vuelo como **cláusulas opcionales**. Aerolínea, número de vuelo, aeropuerto,
  temperatura y condición del METAR se dicen cuando están y **la frase desaparece cuando no**: nunca
  se oye «con destino .» ni un hueco. Se lee como se habla: `1 grado` (singular), `menos 3 grados`,
  el número de vuelo sólo dígitos deletreado (`1234` → `1 2 3 4`, porque «mil doscientos treinta y
  cuatro» no es un vuelo) y la condición del METAR traducida; lo que no se reconoce se omite.
- **El destino se dice por su nombre, no «Bogotá» a secas.** Medido en la caché real de NavData
  (`bin\Release\NavData_cache.sqlite`): `name` llega **abreviado y sin tildes** —«El Dorado Intl»,
  «Alfonso Bonilla Aragon Intl», «Palonegro»— junto a `city`. La frase expande la abreviatura, la
  reordena a la construcción española y le añade la ciudad: **«Aeropuerto Internacional El Dorado de
  Bogota»**, «Aeropuerto Palonegro de Bucaramanga». Con sufijo desconocido no se inventa categoría
  («Aeropuerto El Dorado Air Base»), y sin nombre se cae a la ciudad y al código.
- **`Helpers/LocalTimeOfDay.cs`** (puro, con test): la hora local del destino, que **no hay en ningún
  dato**: NavData da `lat`/`lon` y nada más, así que el huso sale de la longitud (15° por hora).
  Acierta donde no hay horario de verano —SKBO −74,1469 → −5 h, SBGR → −3 h— y se queda una hora
  corta en los países que lo tienen (LEMD → 0 h en verano). Asumido por decisión del mantenedor. Se
  dice **como se habla**, no como un reloj de 24 h: reloj de 12 h con franja del día y sin sonar a
  máquina — «Son **las diez de la mañana con cinco minutos**», «Son **las dos de la tarde con
  veinticinco minutos**», «**Es la una** de la tarde» (no «Son la una»). Franjas: antes de las
  05:00 **madrugada**, hasta las 11:59 **mañana**, las 12 **mediodía**, hasta las 19:59 **tarde** y
  de 20:00 en adelante **noche**.
- **`Helpers/SapiVoicePolicy.cs`** (puro, con test): el idioma de la locución se decide **contra las
  voces instaladas**, no por el país de la aerolínea. En un Windows en inglés sin paquete de idioma
  español, pedir `es` hacía que la voz por defecto leyera **texto español con fonética inglesa**; en
  un RAAS es una palabra mal dicha, en un anuncio de quince segundos no se sostiene. La regla nueva:
  se cambia **el texto**, no la voz.
- **`Services/CabinVoice.cs`**: sintetizador propio, distinto del de `RaasVoice` a propósito —un
  PA habla a `Rate = 0` y con el volumen de cabina, y **bloquea** al hilo de anuncios porque va en
  la misma cola FIFO que el chime y los clips; compartir sintetizador habría mezclado las dos
  políticas—, con techo de espera de 120 s y cortado en vivo.
- **Anuncios de turbulencia** (`Helpers/TurbulenceAdvisor.cs`, puro y con estado, y
  `Services/CabinVoice`): «estamos atravesando una zona de turbulencia, abróchense los cinturones» al
  entrar y «hemos salido de la zona, pueden moverse por la cabina» al quedar liso. Se anuncia una vez
  por zona (10 min de enfriamiento) y el final pide **60 s lisos**, porque una tregua de diez
  segundos no es el final de nada.
  **No se usa la señal de cinturones**: ese offset no se lee hoy en `FsuipcService` y, cuando está,
  el piloto suele dejarlo puesto todo el vuelo, así que como disparador no distingue nada. Se mide la
  turbulencia con lo que **ya** se lee cada ciclo: el factor de carga (`0x11BA`, ahora expuesto en
  `RawTelemetryData.GForce`) y la tasa vertical (`0x02C8`). El ancla de los umbrales es del propio
  proyecto: **~100 fpm de ruido de VS es turbulencia leve** —es la cifra con la que la máquina de
  fases evita falsas transiciones—, así que un golpe cuenta a partir de **150 fpm** y ese ruido de
  100 fpm **no** dispara. **Corregido en el mismo cambio**: la primera versión miraba una ventana de
  20 s y pedía 3 s de señal, con lo que un bache de 3 s seguía contando como turbulencia **20 s
  después de haber terminado** —anunciaba el bache corto y retrasaba el «ya pasó»—; ahora la señal se
  mide sobre **6 s** y hacen falta **6 reversiones del VS o 4 muestras con g fuera de 1** dentro de
  ellos, algo que un golpe aislado no alcanza.

Los cuatro momentos nuevos: `pushback` (al entrar en la fase), `after_takeoff` (10 000 ft AGL en
`Climb` o `Enroute`, una vez por vuelo — no se espera al crucero aunque sea el mismo umbral: entre
los 10 000 ft y el nivel de crucero pueden pasar veinte minutos), `slides_disarm` (al entrar en
`AfterLanding`, que es la orden del comandante **a la tripulación**, no un PA a los pasajeros: «desarmen
los toboganes y realicen el chequeo cruzado») y `on_block` (al entrar). El descenso y el rodaje de
entrada **refrescan el METAR del destino** antes de locutar (espera acotada a 3 s): en un vuelo
largo la temperatura de la salida ya no vale, y leer una temperatura falsa es peor que no leer
ninguna. Cada anuncio deja línea en el log —`🔊 PA taxi_in (grabación)` o `(voz es)`— para poder
auditar después si salió y en qué modo. Y dos **eventos** que no son momentos del vuelo y por eso no están en esa lista: `turbulence_on` y `turbulence_off`, que decide `Helpers/TurbulenceAdvisor` y pueden ocurrir en cualquier punto en el aire.

### Verificado

- **Build Debug y Release OK** y **873 tests** (872 pasan, 0 fallan, 1 se omite sola): 45 nuevos, las cuatro piezas puras.
- **SAPI probado en esta máquina, sin hacer ruido**: 8 voces instaladas (`es-MX` Sabina y Raul,
  `en-US` Zira, David y Mark), y la bienvenida completa sintetizada a WAV → **357 604 bytes ≈ 8,1 s**
  de audio. Se comprobó además que `SelectVoiceByHints(es-ES)` **sí** cambia a la voz `es-MX`
  partiendo de una inglesa: SAPI casa por idioma, no por cultura exacta.
- **Los dos nombres reales de la caché** (`El Dorado Intl`/`Bogota`, `Palonegro`/`Bucaramanga`) son
  los fixtures de los tests, y el texto final se comprobó sobre el **`.exe` compilado** por reflexión:
  `Señores pasajeros, … con destino al Aeropuerto Internacional El Dorado de Bogota.`

### Pendiente (anotado, no implementado)

- **La señal de cinturones del avión no se lee**: el anuncio de turbulencia se dispara por la turbulencia medida (g y VS), no por el letrero. Si algún día se lee su offset, el letrero puede ser un segundo disparo — pero no se ha verificado contra un simulador, y hoy no se afirma en el texto que el comandante lo haya encendido.
- **Los nombres llegan sin tildes y la voz los acentúa a su manera.** `name`/`city` de NavData vienen
  en ASCII («Bogota», «Jose Maria Cordova», «Rafael Nunez»), así que la sílaba tónica puede caer mal:
  «Bogota» se lee llana. No hay forma barata de arreglarlo en general —habría que mantener un
  diccionario de pronunciación— y queda anotado como deuda; lo que sí se hace es no inventar el
  nombre cuando falta.
- **`slides_arm` (armar toboganes al cerrar puertas) no está**: caería en el mismo instante que el PA
  de `pushback` y los dos saldrían por el mismo altavoz, uno detrás del otro. Necesita un canal de
  «intercom» separado o un disparador distinto, y es una decisión de diseño, no un olvido.
- **El chime del PA sigue siendo `chime_warning.wav`**, el mismo del aviso crítico del OSD: un
  dos-tonos propio necesita un WAV que aún no existe.
- **La caché de clips se sigue borrando en cada `Reset()`**, así que un piloto de la misma aerolínea
  vuelve a descargar 7–14 ficheros por vuelo. Con el TTS esto duele menos, pero sigue siendo trabajo
  de red evitable.
- **El audio en vuelo no se ha escuchado con simulador**: la lógica está probada en seco (tests +
  SAPI), los disparadores nuevos no.

---

## [0.9.47] — 15/10/2026

### Fixed

**El criterio de motor único contaba rodaje que no existía, y lo contaba en los dos sentidos.** Del
PIREP `29Z3A8r748rGPnzq` (SKRG→KSEA, 20/10/2026), reclamado por el piloto **en vuelo**: con el avión
aparcado en el puesto y los motores apagados, el simulador publicaba **GS 4-7 kt** e **IAS 0** mientras
la traza enseñaba **60 m en 451 s**. Esas lecturas entraban como rodaje —**243 s** de más en el
denominador y **~90 s** de regalo en el numerador—, abrieron la fase `TaxiOut` **doce minutos** antes de
que el avión rodara y cobraron un **−5 de luces con los motores apagados**.

Ahora «moverse» se mide por **desplazamiento** (`Helpers/GroundMotion.cs`: ventana de 5 s, **8 m ≈ 3 kt**
—el mismo umbral de siempre, pero exigiendo que el avión se haya movido—) y **sin ningún motor en marcha
no hay rodaje**. La línea del log publica además los segundos descartados y los **metros realmente
recorridos**:

```
🚶 Motor único en salida: 228 de 448 s con un solo motor (50 %) · 0 s sin ningún motor en marcha · 1370 m rodados · mínimo 50 % · bonificación +5
```

**Y la cifra de ese vuelo sigue estando en la raya**: con la medida buena son **~49 %**, o sea que el
veredicto depende de un punto sobre un criterio que se decide en un punto. El **crédito proporcional**
queda pendiente de corpus: las cifras no viajan a phpVMS ni estaban en esta máquina, así que hay que
persistirlas y publicarlas primero. Los tres pasos que quedan, con lo que hay que leer antes de tocar
cada uno, en **`Docs/CAMBIOS-PENDIENTES-RODAJE.md`**.

Tests: **828** (827 pasan, 0 fallan, 1 se omite sola), con los dos tramos reales de ese vuelo: el
aparcado (60 m en 451 s) no cuenta como movimiento y el rodaje real (~250 m en 31 s) sí.

---

## [0.9.46] — 15/10/2026

### Fixed

**Número nuevo para el arreglo que quedó dentro de la 0.9.45.** La 0.9.45 se publicó, se **despublicó** al
encontrar el fallo de visualización del OFP y el METAR, y se volvió a publicar **con el mismo número** (el
tag se movió al commit del arreglo). Eso deja un agujero real: **el Updater compara números de versión**,
así que un piloto que hubiera actualizado en esa primera ventana —la 0.9.45 con la tinta del plástico dentro
de las pantallas— **no habría recibido el arreglo nunca**: su cliente ya se cree al día y no vuelve a bajar
la misma versión. Esta versión es **el mismo contenido que la 0.9.45 corregida, con número nuevo**, y su
único cometido es que ese piloto lo reciba. **Sin cambios de comportamiento** respecto a la 0.9.45 buena.

---

## [0.9.45] — 15/10/2026

### Changed

**Los botones de toda la aplicación son teclas de MCDU retroiluminadas: cuerpo negro y leyenda encendida
con el color del botón.** Lo pidió el mantenedor con la foto de un MCDU A320 delante: «que los botones
parezcan retroiluminados desde atrás, con sus respectivos colores». Hasta aquí un botón era un rectángulo
de color con letra blanca encima; ahora el color **no rellena el botón, lo enciende**.

**El problema no era pintar letras de colores.** Un color que funciona como fondo con letra blanca encima
no funciona como texto sobre negro, y eso se mide: los ocho colores de la barra, usados como leyenda,
dan entre **1,75:1** (`rgb(60,70,80)` de MAPA y METEO) y **4,29:1** (el verde de DISPATCH), todos por
debajo del **4,5:1** que la WCAG pide para texto normal. Y hay un segundo efecto que se descubrió al
encender la luz: el **lavado de color dentro del capuchón sube el brillo del fondo** justo detrás de la
leyenda, así que el contraste efectivo es menor que contra el negro puro — el **rojo puro de hoy
(`Color.Red`) se queda en 4,39:1** con la luz puesta y hubo que aclararlo a `rgb(255,118,110)` (5,25:1).
La paleta de la barra se aclaró conservando la familia de cada botón (azul, pizarra, verde, ámbar, rojo):
es la única forma de conservar el convenio sin perder la legibilidad.

**Qué se copia del MCDU.** El capuchón negro con degradado y esquinas redondeadas (4 px), el bisel de dos
tonos (filo iluminado arriba, sombra pegada al borde inferior) y la leyenda espaciada (0,7 px de
*tracking*). **Qué es nuestro**: la luz, en tres piezas — el **lavado** del propio color dentro del
capuchón (`PathGradientBrush`, más denso en el centro y desvanecido hacia el borde: la luz que atraviesa
el plástico), el **halo** de la leyenda (la propia leyenda desenfocada —capa aparte, reducida a un cuarto
y reampliada con bicúbica— y teñida por una **matriz de luminancia**, así que pega con la forma de cada
rótulo) y la **fuga por la junta** (un filo del color en el borde inferior del capuchón). Pulsada, la
tecla **se enciende**: el cuerpo se apaga, el bisel se invierte y la leyenda y el halo suben de brillo.
Deshabilitada, la leyenda **conserva su color hundido al 45 %** —un `OFP` apagado sigue siendo azul y se
distingue de un `MAPA` apagado—, no se vuelve gris.

**El color cambia de sitio, no de significado.** `MainButtonSpec.BackColor` pasa a **`LegendColor`** y los
valores salen del convenio compartido **`UI/McduLegend.cs`** (utilidad, consulta, panel, confirmar,
acción, cancelar). Los tres estados del botón grande siguen viajando igual —`MainViewModel` y
`AcarsReporter` mandan su `Color` por `OnButtonStateChanged`, que ahora enciende la tecla en lugar de
rellenarla—: **cero cambios en los ViewModels**. La barra de la cabecera, los popups de `EcamDialog` y los
botones de `SettingsForm`, `MapForm`, `FlightPlannerForm`, `FlightSelectorForm`, `FlightHistoryForm`,
`LandingAnalysisForm`, `FlareAnalysisForm`, `TaxiRouteForm`, `SidebarController` y la barra principal
—**34 botones**— pasan por el mismo control. También el **aspa de cerrar**, que ahora es roja sobre negro.
`MainForm.UpdateCancelButton` deja de aclarar el fondo de CANCELAR según haya vuelo activo: un rojo más
apagado sobre un cuerpo negro deja de leerse, y la diferencia ya la dice el rótulo (CANCELAR contra SALIR).

### Fixed

**La tinta del plástico se usó dentro de las pantallas, y el OFP y el METAR desaparecieron.** Lo destapó el
mantenedor nada más publicarse la primera 0.9.45 —«no se visualizan bien los mensajes del ofp y el metar»—
y la release se **despublicó** (quedó en borrador) hasta arreglarlo. La causa es una sola: `McduPalette.Ink`
(`#1F2933`) es la **tinta grabada para el plástico claro** —**5,1:1** sobre `ChassisHigh`— y se usó como
color de texto en rótulos que viven **dentro de un `McduDisplayPanel`**, cuyo cristal es `#1B1D20`:
**1,14:1**, o sea invisible. Los cinco sitios eran las dos líneas del plan del FMA (`planFore1`/`planFore2`,
antes `rgb(190,210,230)` y `rgb(160,185,205)`) y los tres rótulos del METAR (el valor, el recibido y
«fetching…», antes `rgb(160,175,195)` y `rgb(100,120,140)`). Ahora usan los colores del cristal —**blanco**
la primera línea del plan y **gris de lectura** (5,44:1) la segunda y el METAR— y **dos pruebas nuevas lo
vigilan**: `LaTintaGrabadaNoLlegaAlUmbralSobreElLcd` mide que la tinta no sirva para el LCD, y
`LaTintaGrabadaSoloSeUsaDondeHayPlastico` recorre `UI/` y exige que cada `McduPalette.Ink` tenga un color de
carcasa al lado. Comprobada al revés: con la tinta puesta a propósito, la prueba señala los dos rótulos del
METAR por su posición. **824 pruebas** (823 pasan, 0 fallan, 1 se omite sola).

**La leyenda se pinta con GDI, no con GDI+, y recorriendo elementos de texto.** Dos fallos que el arnés de
previsualización destapó antes de que llegaran a un piloto: **GDI+ no hace enlace de fuentes**, así que los
glifos que Consolas no tiene salían como cuadros vacíos —el engranaje de la cabecera (`⚙️`), el disquete de
`💾 PNG`, la papelera de `🗑 DELETE BID`, el portapapeles de `📋 PLAN IN SIMBRIEF` y las flechas de
`🔄 FETCH OFP`, medido en `Tools/McduPreview/probe`—; y recorrer el rótulo **`char` a `char`** partía los
pares surogados (`📋` es U+1F4CB) y el selector de variación de `⚙️` (U+FE0F), dejando **dos cuadros** por
emoji. Ahora la leyenda va por `TextRenderer` (GDI) y por **elementos de texto** (`StringInfo`), que
resuelve las dos cosas y encima sale más afilado en pantalla.

**28 rótulos de botón estaban escritos a mano en inglés, y las traducciones ya existían sin usar.** Lo
destapó el mantenedor al revisar el barrido: «aún hay botones con labels hardcode o sin traducir». Lo
primero que apareció fue el inventario: de las 480 claves de `Languages/{es,en}.json`, **128 estaban
definidas y sin una sola referencia en el código** —y entre ellas, escritas justo para esos botones,
`Fp_BtnPlanSimbrief`, `Fp_BtnFetchOfp` y `Fp_BtnAccept`—. No faltaban traducciones: **faltaba
cablearlas**. Se han puesto los 28 (`SELECT`, `CANCEL`, `CLOSE`, `ACCEPT`, `VIEW ANALYSIS`, `COMPARE`,
`DELETE`, `FLARE`, `💾 PNG`, `TEST`, `REFRESH`, `TEST ▾`, `Enabled` ×3, `Play cockpit chimes`, `FOLLOW`,
`TILES`/`ROUTE`/`SPACES`/`IVAO`, `ATC ▸`, `📋 PLAN IN SIMBRIEF`, `🔄 FETCH OFP`, `🗑 DELETE BID` y
`Closeup`) y se han añadido **20 claves nuevas** —los ficheros siguen simétricos, **500 y 500**— para los
que no tenían ninguna. Cinco formularios no tenían ni el `using static …L;` con el que se traduce.

**Y uno de ellos escondía la trampa de v0.9.42 otra vez.** `FlightPlannerForm` habilitaba su botón de
aceptar con `this.Controls.OfType<Button>().FirstOrDefault(b => b.Text == "ACCEPT")`: **buscaba el botón
por su rótulo visible**, así que traducirlo lo habría dejado muerto —el mismo fallo que se corrigió en
`MainForm.btnStartStop`, donde el despacho se hacía comparando el texto—. Ahora `btnAccept` es un
**campo** y se habilita por referencia.

`ButtonLabelsTests` (2 pruebas) impide que vuelva: recorre los inicializadores de `Button`,
`McduKeyButton`, `CheckBox` y `RadioButton` de todo `UI/` y las fábricas (`CreateButton`, `MakeBtn`,
`MakeTitleBtn`, `MakeLayerChk`) y exige que `Text` sea **o un símbolo** (`✕`, `─`, `▾`, `...`, `+`) **o
una llamada a `_("Clave")`**. Un literal con letras ASCII es un rótulo que nadie va a traducir, y el
mensaje de fallo dice fichero, línea, el literal y qué hacer. Antes de arreglarlo, la prueba listó los
**28** exactos: sirvió de inventario, no de adorno.

**Lo que queda pendiente, medido.** Las **128 claves sin usar** son la lista de trabajo. Además de los
botones había bloques enteros sin cablear —las píldoras de estado de `MainForm` (`Status_SimReady` /
`Status_NoSim` contra `"🟢 SIM READY"` / `"🔴 NO SIM"` literales), los rótulos de sección
(`FlightInfoTitle`, `IncomingTitle`, `Panel_*`), los mensajes de progreso de `FlightPlannerForm`
(`Fp_Loading`, `Fp_Assigned`, `Fp_FetchingOfp`, `Fp_OfpMismatch`…), las cabeceras de la rejilla de
`FlightHistoryForm` y los `Metar_*`— que **no** entran en este cambio ni en la prueba: no son controles
con `Text` en su inicializador, así que la regla no los ve. Es el siguiente paso natural y está a un
`_()` por línea.

**Y aun así quedaban rótulos en inglés y rótulos que no caben.** Dos rondas más, las dos del mantenedor:

1. **`DISPATCH` seguía en inglés** (y con él `LOGIN`, `TEST`, `Chimes`, `Cabin Ann.`). Se encontraron con
   una comprobación que cruza las claves **usadas** por la interfaz contra los dos idiomas y lista las que
   tienen el mismo texto en los dos: de ahí salieron esos cinco, más un aviso para el futuro (los
   acrónimos —`OFP`, `IVAO`, `ATC`, `FLARE`, `PNG`, `METAR`— son iguales a propósito y **no** se traducen).
   Ahora: `DESPACHO`, `ENTRAR`, `PROBAR`, `Timbres`, `Anuncios cabina`.
2. **«ACEPTAR Y CERRAR» y «📋 PLANIFICAR EN SIMBRIEF» desbordaban su botón.** Medido: el primero ocupa
   **128 px** en el botón de aceptar del planificador, que mide **100**; el segundo **199** en uno de 200,
   y con el espaciado de la leyenda más. Se acortaron a **`✅ ACEPTAR`** y **`📋 SIMBRIEF`** (en los dos
   idiomas, que el inglés también era largo), y —esto es lo que evita que vuelva— **el rótulo ahora se
   encoge para caber**: `McduKeyRenderer.FittedSize` mide la leyenda con el mismo contexto con el que la
   va a dibujar y baja el cuerpo de letra en pasos de 0,5 pt hasta que quepa, con un suelo de 6 pt y un
   recorte contra el capuchón como última red (`ButtonLabelsTests.ElRotuloLargoSeEncogeParaCaberEnLaTecla`).

   **El caso que obliga a que la regla se calcule al pintar y no en una tabla: el DPI.** En este equipo, al
   **200 %** de escalado, el proceso de tests mide «ENTRAR» en **99 px** donde un proceso sin consciencia
   de DPI mide **51** — en una tecla que sigue midiendo 90. O sea: **una traducción que hoy cabe puede no
   caber mañana en el monitor de otro piloto**, y por eso el tamaño se decide en el momento de pintar, con
   el `Graphics` de verdad. Lo destapó la propia prueba al fallar por un factor de dos.
3. **Y la tercera ronda, con los botones ya en pantalla: `DESPACHO`, `BITÁCORA` e `INICIAR` salían más
   pequeños que el resto** («hay que guardar armonía, todos del mismo tamaño; el de SALIR es el apropiado»).
   Dos causas, y la segunda era **nuestra**:

   - **La tecla medía 90 px fijos con ~270 px muertos a la derecha.** Medido al **150 %** —lo que había en
     su pantalla—: `DESPACHO` ocupa **98 px** y con el aire de la leyenda pide **106**, así que no cabía y
     se encogía; `ENTRAR` (81) y `SALIR` (58) sí cabían, y de ahí que solo unos pocos se vieran pequeños.
     **El ancho ahora se reparte**: `MainButtonBar.ButtonWidthFor` divide el ancho del panel entre las ocho
     teclas (en la ventana de 1024 salen **123 px** cada una, en vez de 90 con 270 px muertos al lado) y
     `MainForm` lo recalcula en cada `Resize`. El suelo sube a **108 px** —los 106 medidos más dos de
     holgura— y el mínimo de ventana de 800 a **910**, que es lo que ahora pide la barra (898).
   - **La leyenda se medía carácter a carácter, y esa medida se infla.** Sumar la anchura de cada letra
     medida por separado daba **24 px por letra** donde la cadena entera mide **16**: `DESPACHO` salía a
     199 px cuando son 72. El rótulo se ensanchaba de mentira y se encogía antes de tiempo. Ahora se mide
     **y se dibuja de una tirada** (`TextRenderer` con la cadena completa), lo que además retira el antiguo
     efecto de espaciado entre letras —era el que obligaba a dibujar por caracteres— y hace que los pares
     surogados (`📋` U+1F4CB) dejen de ser un caso aparte.
   - **Y la armonía, como regla**: el cuerpo de letra lo decide **el grupo**, no cada tecla
     (`McduKeyButton.CommonLegendSize`: mismas teclas hermanas del mismo padre, mismo ancho y misma fuente
     toman el menor que necesite la más larga). Con el ancho repartido no hace falta encoger nada al 150 %,
     y si algún día hace falta —otro DPI, otra traducción— se encogen **todas a la vez**, que es lo que se
     pidió.

   Las dos comprobaciones nuevas lo fijan: `MainButtonBarTests.ElAnchoDeCadaTeclaCubreElRotuloMasLargoAl150PorCiento`
   mide **los rótulos reales de los dos idiomas** con la fuente configurada al 150 % y exige que el ancho
   que le toca a cada tecla los cubra; `ButtonLabelsTests.LasTeclasHermanasCompartenElCuerpoDeLetra` monta dos
   teclas hermanas y exige que pinten al mismo cuerpo y que la más larga quepa. La primera mide con la
   fuente al 150 % y **no** multiplicando la medida de 10 pt por 1,5: la anchura se redondea por letra, y
   de 10 a 15 pt la relación real es **1,36** (72 px contra 98), no 1,5.
4. **Y la ventana entera pasó a ser un MCDU.** Con la maqueta aprobada, la piel llegó al código:
   **carcasa de plástico azuloso gastado** (`UI/McduChassis.cs`) y **cada grupo hundido como una pantalla
   LCD** (`Controls/McduSurface.cs`), con la paleta **muestreada de la foto del A320** (`UI/McduPalette.cs`,
   contando píxeles por zona): fondo `#1B1D20` (55.122 px), blanco `#F8F4ED` (604), verde `#08DA09` (519) y
   cian `#09CFCF` (374); carcasa de `#859AB2` a `#5A6A7E` y cara de tecla `#323233`. **El ámbar y el rojo no
   están medidos** —en esa foto no hay un solo píxel cálido— y van por convención MCDU; el detalle, con la
   tabla y las decisiones, en **`Docs/PROPUESTA-MCDU-CARCASA.md`**.

   Las tres decisiones que no eran obvias: **la carcasa va de `#859AB2` a `#5A6A7E`, no de `#93A6BD`**, que
   en la foto es el reflejo del canto y no el color del panel (un panel entero así se ve *nuevo*); **sobre
   el plástico el texto va grabado** en tinta `#1F2933`, porque el blanco se queda en **2,9:1** y el cian
   que usaba la aplicación en **1,5:1** (tinta: 5,1:1), y por eso la información viva vive dentro de las
   pantallas; y **dos verdes**, el medido para los valores y uno rebajado `#3FCB55` (8,0:1) para el cuerpo
   del log, que se lee durante minutos. El interruptor `mcdu_look` apaga la textura y deja colores y biseles.

   **Tres trampas que costaron horas, encontradas verificando contra la ventana real** (captura en
   `Tools/McduPreview/out/07-app-real.png`), no razonando: (1) **nada pintado sobre una superficie hecha a
   mano puede llevar `BackColor = Color.Transparent`** —sale con basura detrás, cuadros de color con la
   forma del texto—, así que el contenido va con fondo sólido y el cristal se pinta **plano** con la textura
   en la banda del título; (2) un **degradado de GDI+ sobre un rectángulo virtual no da el color que toca**
   —medido: la barra, al 96 % de la altura, salía con el color del 26 %— y se sustituyó por la función pura
   `McduChassis.RampAt`; y (3) **`PointToScreen` devolvía −220** para un panel colocado en Y=40, con lo que
   todos pintaban el mismo trozo de rampa y **la ventana se veía plana** aunque cada panel pintara bien: se
   suma el `Top` de la cadena de padres. Y una cuarta de composición: lo que más superficie ocupa manda —el
   layout y el flujo de estado también tienen que pintar la carcasa—.

### Añadido

- **`Controls/McduKeyRenderer.cs`** (343 líneas): el dibujo de la tecla. `internal static`, recibe
  `Graphics` + rectángulo + color + estado — sin ventana, así que se previsualiza y se prueba sin abrir un
  formulario, como los demás helpers puros del proyecto. Expone `BacklitBody(color)`, que es **contra lo
  que hay que medir el contraste**: el capuchón con su lavado encendido.
- **`Controls/McduKeyButton.cs`**: `Button` con `ControlStyles.UserPaint`, `LegendColor` y los cuatro
  estados. `Text`, `Enabled`, `Click` y el foco se comportan igual que antes; el rectángulo de foco se
  vuelve a dibujar a mano, que al pintar sin `Button` se pierde.
- **`UI/McduLegend.cs`** y **`UI/ColorContrast.cs`** (luminancia relativa y ratio de la WCAG 2.1).
- **`Tools/McduPreview/`**: el arnés de previsualización y la sonda de glifos que produjeron las láminas de
  la propuesta (`Docs/PROPUESTA-MCDU-BOTONES.md`) y destaparon el fallo de los emoji. Material de
  desarrollo: no se distribuye ni se commitean sus PNG.

### Tests

`MainButtonBarTests.CadaLeyendaSeLeeConLaRetroiluminacionEncendida` (los ocho botones de la barra contra
`BacklitBody`, mínimo 4,5:1) y `LosColoresDelConvenioSeLeenYNoSeConfunden` (los seis de `McduLegend`, y
que dos significados distintos no compartan color), más las **cuatro** de `ButtonLabelsTests`: ningún
rótulo de botón ni de casilla escrito a mano —ni en su inicializador ni pasado a una fábrica—, **toda
clave que la interfaz usa existe en los dos idiomas** (una que falte no cae al inglés: se pinta
`[[Clave]]`) y **el rótulo largo se encoge hasta caber** en la tecla. **822 tests** en total: 821 pasan,
0 fallan, 1 se omite sola.

### Verificado

Build **Debug y Release** limpios y la suite completa. **Lo que no está verificado**: la aplicación en
pantalla. El arnés usa los mismos controles y `DrawToBitmap`, pero no es la ventana real: queda mirar la
barra con los dos botones que arrancan deshabilitados (`OFP` y `MAPA`) y el coste de repintado del halo
con el ratón encima de la barra.

---

## [0.9.44] — 15/10/2026

### Fixed

**El popup de confirmación tenía los botones en inglés.** Reportado por el mantenedor en el modal de
salir de la aplicación: se leía «¿Salir de la aplicación?» con **YES** y **NO** debajo. El mensaje sí
estaba traducido (`ConfirmExit`); los rótulos estaban **escritos a mano** dentro de `EcamDialog`
(`"OK"`, `"YES"`, `"NO"`, `"CANCEL"`), que es el diálogo de confirmación de **toda** la aplicación, así
que el fallo no era de ese modal sino de todos los que usan el popup —incluido el aviso de
discrepancia de aeronave—. Ahora salen de `Languages/{es,en}.json` (`BtnOk`, `BtnYes`, `BtnNo`, más el
`BtnCancel` que ya existía) y se leen **ACEPTAR / SÍ / NO / CANCELAR**.

Se corrige además el mensaje de `ConfirmCancelFlightOrClose`, que **nombra los botones en su texto**
(«YES    · Cerrar el vuelo…») y habría dejado de coincidir con ellos.

### Tests

`EcamDialogTests.ButtonLabels_ComeFromTheLanguageFile`: los rótulos con el idioma en español y en
inglés, comprobando que no vuelven a salir los de antes (el literal inglés se colaba con el mensaje ya
traducido). **805 tests** en total: 804 pasan, 0 fallan, 1 se omite sola.

---

## [0.9.43] — 15/10/2026

> Verificado con build **Debug y Release** y la suite completa: **804 tests**, 803 pasan, 0 fallan,
> 1 se omite sola.

### Fixed

**Un vuelo que se quedaba sin poder enviarse: el falso touch-and-go del `RBmrBApLOjWlYmO2`.**

PIREP real `RBmrBApLOjWlYmO2` (SKSJ→SKSV, BE58 de Carenado en X-Plane, `vmsOpenACars/0.9.38`, UTC del
14/10/2026). El piloto tomó a las **03:35:57** (−104 fpm, **96 kt**), llevó el avión al parking y lo
apagó, y **nunca pudo enviar el PIREP**: lo único que le ofrecía la aplicación era cancelar, que lo
borra. El vuelo lo cerró a mano un administrador, y la fila que existe hoy lo delata —**`score` y
`notes` vacíos**—, porque `PirepBuilder.BuildPayload` manda los dos siempre.

**Causa raíz, en cuatro eslabones:**

1. **El touch-and-go se declaró 5 s después del toque**, con la condición
   `GS > 60 && SecondsSinceTouchdown >= 5` y el avión en **plena carrera de aterrizaje**: a las
   03:36:02 iba a **88 kt** y **−178 fpm**. La velocidad no distingue rodar de despegar.
2. La fase saltó a **`Climb`** y **nunca volvió**: `OnBlock` sólo se alcanza desde `TaxiIn`, y desde
   `Climb` no hay camino al suelo.
3. El simulador publicaba «en el aire» con el avión **rodando y aparcado** —de **03:36:06 a 03:39:19**,
   `ICL` con **GS 6–21 kt** y el `msl` clavado en **873–880 ft**—, y el reparto entre el camino del
   suelo y el del aire colgaba entero de esa bandera: `GROUND_CONFIRM_FRAMES = 1` no confirmaba nada y
   el paso a «aire» no tenía comprobación alguna.
4. La referencia de elevación se elige por fase, así que pasó a ser la del **origen** (SKSJ, **611 ft**)
   y el AGL publicado salió de **264 ft** (`875 − 611`) con el avión en el suelo: el número falso que
   hacía que la fase equivocada **pareciera coherente**.

**Lo que se cambió**, cada regla en un helper puro con su test:

- `Helpers/TouchAndGoPolicy.cs` — exige **ascenso sostenido** (+200 fpm durante 3 s) además de lo que ya
  había. La tasa vertical es lo que separa las dos cosas.
- `Helpers/GroundContactGate.cs` — confirma la bandera de suelo **en las dos direcciones** (3 frames,
  150 ms a 20 Hz). El propio código ya decía que *«el sim reporta OnGround=0 brevemente tras el primer
  contacto»* y había un debounce de 10 s para el toque; lo que faltaba era la otra mitad.
- `Helpers/StuckAirPhasePolicy.cs` — el reparto de fases **no se fía sólo de la bandera** (por debajo de
  40 kt y sin tasa vertical no se vuela), y una fase de vuelo con el avión rodando **vuelve al camino
  del suelo** a los 15 s, a `AfterLanding` si el vuelo ya aterrizó. Es la garantía de que `OnBlock`
  siempre es alcanzable.
- **La referencia de elevación**: con un toque capturado es el campo de **llegada** en cualquier fase
  (`FlightPhaseHelper.GetTerrainElevation` y `FlightManager.ReferenceAirportElevation`).
- **`ON BLOCK` manual** (`FlightManager.ForceOnBlock` + `FlightPhaseStateMachine.ForceOnBlock`): en el
  menú de la bandeja y en el diálogo de `CANCEL`, que ahora avisa de que cancelar **elimina** el PIREP.
  El cierre manual hace **el mismo** cierre que la detección (`CompleteBlockOn`) y **publica la
  transición** —sin eso `MainViewModel` no habilitaría `SEND PIREP`—.

Con las cuatro, el vuelo **se habría cerrado solo**: `AfterLanding` → `TaxiIn` → `OnBlock`.

### Added

**El veredicto del motor único se publica siempre, con sus cifras.** El PIREP real
`lA4ZVAzgxYzlG4vD` (SCEL→SKBO, `vmsOpenACars/0.9.42`) rodó **290 s de 630** con un solo motor
(**46 %**) y **no tuvo forma de saber por qué no cobró**: hasta ahora sólo se escribía algo cuando la
bonificación se concedía. La regla vive en un solo sitio (`Helpers/SingleEngineTaxiPolicy.cs`), se mide
en **segundos** en vez de ciclos de sondeo —que no se le pueden enseñar a nadie— y el log dice:

```
🚶 Motor único en salida: 290 de 630 s con un solo motor (46 %) · mínimo 50 % · sin bonificación
```

Además: el **rodaje completo** (las dos fases sumadas en un porcentaje) se publica al cerrar el vuelo,
el porcentaje se **trunca** en vez de redondearse —con redondeo un 49,6 % se leía «50 % · mínimo 50 % ·
sin bonificación»— y los contadores se guardan en **`landing_log.sqlite`** (cinco columnas nuevas en
`flights`, con su migración defensiva).

**Aviso cuando la fase de vuelo no se corresponde con el avión** (`Log_AirPhaseOnGround`), a los 15 s de
verlo: la racha del BE58 habría aparecido en el log en **una línea**.

**La suma de las dos fases no relaja el criterio, y queda demostrado.** `(a+b)/(w1+w2) ≥ 0,5` con
`a/w1 < 0,5` y `b/w2 < 0,5` es imposible; así que el porcentaje total **informa** —da el 26 % del vuelo
real, que es la cifra que explica el veredicto— pero no puede aprobar lo que ninguna fase apruebe. El
aprobado por fase se queda, además, porque una fase que aprueba sola **puede no llegar sumada**
(51,7 % de salida y una llegada con los dos motores dan 19 %): si la suma fuera la única regla, ese
piloto perdería la bonificación que hoy cobra.

### Changed

- **La barra de botones pierde los dos que no hacían nada** y gana sitio: `MENU` (su desplegable sólo
  repetía «Settings» y «Test OSD», que ya están en el engranaje de la cabecera y en `SettingsForm`) y
  `ATIS` (no tenía `case` y caía en un manejador genérico que sólo escribía la pulsación en el log; el
  ATIS se pinta en `AtcPanel`). La barra pasa de **942 a 754 px** y **cabe en el ancho mínimo de la
  ventana** (800): hasta ahora, a poco que el piloto la encogiera, `START` y `CANCEL` quedaban fuera del
  panel y **no se podían pulsar**.
- **Los rótulos de la barra se traducen** (`MAPA`, `METEO`, `BITÁCORA`, `INICIAR`…): salían de un literal
  en inglés y sólo cuatro se traducían después.
- **El botón `START`/`ABORT`/`ENVIAR` despacha por un comando estable**, no por su texto visible:
  comparaba el rótulo contra `"START"`, así que traducirlo lo habría dejado mudo.
- Se retiran las claves muertas `BtnMenu`, `BtnAtis`, `BtnMsg`, `Log_ButtonPress` y
  `Log_SingleEngineTaxiOut`/`In`.

**Tests** (713 → **804**; 803 pasan, 0 fallan, 1 se omite sola). Los casos nuevos usan las cifras reales
de los dos vuelos: `TouchAndGoTests` (la carrera de aterrizaje del BE58 contra la máquina),
`AirPhaseRescueTests` (el estado atascado y el rescate), `GroundContactGateTests`, `SampleClockTests`,
`StuckAirPhasePolicyTests`, `SingleEngineTaxiPolicyTests` (el 46 %, el umbral exacto, el truncado y la
propiedad de la suma), `TerrainReferenceTests` (**264 ft** fantasma contra **3 ft** reales),
`ManualOnBlockTests` y `MainButtonBarTests`.

---

## [0.9.42] — 13/10/2026

### Fixed

- **El desvío a SKMR del vuelo `wk0896ajpxKalPrp` no se detectó: la puerta de la consulta medía el
  AGL contra el destino planeado, no contra el suelo que había debajo.** PIREP real
  `wk0896ajpxKalPrp` (SKBQ→SKCL, `vmsOpenACars/0.9.40`, UTC del 11/10/2026): el avión **alternó a
  SKMR** y el cliente nunca lo vio.

  **Lo que pasó:** aterrizó en **SKMR** (elevación 41 ft) —los dos toques quedaron a **0,08 NM** y
  **0,38 NM** del ARP y los rumbos **316°/136°** son los de su pista **14/32**; SKCZ está a 44 NM y
  SKCL a 319 NM—.

  **Causa raíz:** la puerta que antecede a `GET /nearest/approach-airport/` exigía
  `computedAgl > 1000`, y `CurrentAGL` se mide contra **`_activePlan.DestinationElevation`** =
  **SKCL (3162 ft)**. El avión a **3181 ft MSL** sobre SKMR daba `3181 − 3162 = 19 ft` de «AGL» —
  **la prueba literal está en el log del vuelo**: a las 04:11:12, con el avión a 3181 ft MSL, el
  cliente escribió *"COMPUERTA DE APROXIMACIÓN (18 ft AGL)"*. Con esa referencia el AGL fue
  **negativo en el 100 % de los sondeos** de las dos finales (de **−43** a **−3111 ft**), la puerta
  no abrió **ni una vez** y **SKMR nunca llegó a ser candidato**. Los descartes que sí se loguean
  —SKCB, SKCZ— ocurrieron en descenso, cuando la referencia todavía era el origen **SKBQ (95 ft)**.

  **Y no era culpa de los filtros:** llamando **en vivo al endpoint con las posiciones reales**, el
  servidor devolvió SKMR en **todos** los sondeos y **los seis filtros pasaban**: lateral
  **0,001–0,081 NM** en la final de la 32, cono de 4°, gradiente **318 ft/NM**, alterno **8,2 NM
  frente a 319**, `along ≤ 0`, persistencia, y **285 NM fuera** del corredor de la llegada ULQ4E de
  SKCL.

  **Lo que se cambió, y nada más** (`Helpers/DiversionQueryGate.cs`, nuevo, puro y con test;
  usado en `ViewModels/TelemetryCoordinator.cs`): la puerta pregunta por la **altitud MSL** del
  avión con techo de **10 000 ft**, así que ya no depende del destino planeado; **sin dato de MSL
  degrada a la condición de siempre** (`AGL > 1000`). **`CurrentAGL` NO se toca**: sin desvío
  confirmado no hay otra referencia de elevación posible, y ese es justamente el círculo que la
  puerta rompe.

  **La consecuencia que queda:** como el aeropuerto de llegada nunca cambió, ese PIREP quedó con
  `arr_airport_id = SKCL` (y el QNH se puntuó contra el METAR de SKCL: **1018 hPa** del METAR frente
  a los **1013** del avión). Hay que **corregirlo del lado de phpVMS**; el cliente no puede
  enmendarlo solo.

  **Tests** (700 → **708**; 707 pasan, 0 fallan, 1 se omite sola):
  `vmsOpenACars.Tests/DiversionQueryGateTests.cs` fija el caso real `wk0896ajpxKalPrp` —la altitud
  MSL de 3181 ft con SKCL a 3162 ft de destino abre la puerta, y con la condición antigua
  (`AGL > 1000`) no abría—, el techo de 10 000 ft y la degradación sin dato de MSL.

---

## [0.9.41] — 13/10/2026

### Fixed

- **La 0.9.40 no bastó: el tope de `PushbackMaxSec = 90` declaraba el `TaxiOut` falso a mitad de
  pushback.** PIREP real `wk0896ajpxKalPrp` (SKBQ→SKCL, `vmsOpenACars/0.9.40`, **en curso** cuando se
  informó), con estas cifras (UTC del 13/10/2026):

  ```
  03:19:25  🅿️ Freno de parqueo: LIBERADO
  03:19:42  ── PUSHBACK ──
  03:21:12  (90 s de fase: aquí se abría el tope de la 0.9.40)
  03:21:34  ── TAXI OUT ──        <-- 112 s después de entrar en Pushback, avión aún remolcado
  03:21:39  ⚠️ PENALIZACIÓN: Luces TAXI APAGADAS durante el rodaje (−5 pts)
  03:21:40  ✅ Conectado en IVAO    <-- la gracia de IVAO sí funcionó: no se cobró
  03:22:04  🔄 Motores iniciados    <-- 30 s DESPUÉS del TAXI OUT
  03:22:10  🅿️ Freno de parqueo: PUESTO  <-- aquí terminó de verdad el pushback (148 s)
  ```

  **Causa raíz:** no falló el detector de la 0.9.40 —el freno de parqueo y la velocidad sostenida
  siguen siendo las señales correctas—, falló su **tope**: era demasiado corto. A los **90 s**
  (03:21:12) el avión **seguía remolcado** —motores sin arrancar (arrancaron a las 03:22:04) y freno
  sin poner— y el remolque lo movía por encima de 5 kt, así que la segunda puerta se abría en pleno
  empuje; como el avión siguió moviéndose, la gracia de 5 s de la 0.9.40 tampoco canceló el −5.
  **Confirmado con dos vuelos reales del mismo piloto**, y en los dos el tope caía antes del fin
  real del empuje:

  | PIREP | pushback real | `PushbackMaxSec` |
  |---|---|---|
  | `XPNkY9jDneZ6ByGQ` | 01:57:12 → 01:59:34 = **142 s** | 90 s ✗ |
  | `wk0896ajpxKalPrp` | 03:19:42 → 03:22:10 = **148 s** | 90 s ✗ |

  **El cambio, y nada más que el cambio** (`Core/Flight/FlightPhaseStateMachine.cs`): `PushbackMaxSec`
  de **90 a 300 s**. El porqué queda en el comentario de la constante: **el timeout no puede ser la
  puerta habitual, solo el rescate** del piloto que nunca pone el freno. Con 90 s se disparaba a mitad
  de **todos** los pushbacks reales medidos (~145 s); con 300 s la puerta habitual pasa a ser el
  **freno de parqueo** —la señal semántica correcta— y el rescate sigue existiendo para quien no lo
  ponga (a los 112 s del caso de hoy quedaban 188 s de margen).

  **Lo que NO se añadió, y por qué:** ninguna señal nueva. Una heurística de «se ha detenido» a mitad
  del empuje reabriría el falso positivo (una pausa del remolque no es el fin del pushback), y el
  estado de motores es indistinguible de «el addon no lo publica» (ya documentado en `CLAUDE.md`).
  Es una constante y su comentario: ni una línea más de la máquina de fases.

  **Tests** (699 → **700**; 699 pasan, 1 se omite sola):
  `SinFreno_PeroPasadosLosTrescientosSegundos_DeclaraTaxiOut` (el tope que ya existía, renombrado y
  recorrido con el valor nuevo: 303/308/311 s, porque a los 90 s del caso real el empuje seguía)
  y `RemolqueDe112SegundosSinFrenoNiMotores_NoDeclaraTaxiOut` (nuevo, con las horas reales del PIREP
  `wk0896ajpxKalPrp`: a los 112 s —03:21:34—, sin freno y sin motores pero por encima de 5 kt, **no**
  se declara `TaxiOut` y no hay violación de luces; con los 90 s de la 0.9.40 sí se declaraba, que es
  el fallo que el test fija; el rodaje entra a las 03:22:34, con el empuje ya terminado).

---

## [0.9.40] — 12/10/2026

> **Por qué sube la versión.** El número **0.9.39 existió unas horas hoy** en una copia de trabajo
> que se revirtió; por el mismo motivo por el que 0.9.37 saltó a 0.9.38 —`source_name`
> (`vmsOpenACars/<versión>`) es la única marca de procedencia que phpVMS guarda—, **un número que ha
> existido en una build no se reutiliza**: un PIREP con `0.9.39` sería indistinguible de aquella.

### Fixed

- **−5 inmerecido por «Luces TAXI APAGADAS durante el rodaje» en pleno pushback.** PIREP real
  `XPNkY9jDneZ6ByGQ` (SKCG→SKBQ, `vmsOpenACars/0.9.38`), con el avión **en curso** y estas cifras
  (UTC del 13/10/2026):

  ```
  01:56:55  🅿️ Freno de parqueo: LIBERADO
  01:57:12  ── PUSHBACK ──
  01:57:42..01:58:43  posiciones: GS 2, 2, 4 kt · rumbo 323° → 2° → 66°  (el remolque girándolo)
  01:58:56  ⚠️ PENALIZACIÓN: Luces TAXI APAGADAS durante el rodaje (−5 pts)
  01:58:56  ── TAXI OUT ──        <-- mismo tick que la penalización
  01:58:57  ✅ Conectado en IVAO  <-- el −5 por IVAO estuvo a 1 segundo
  01:59:06  🔄 Motores iniciados  <-- DIEZ SEGUNDOS después del TAXI OUT
  01:59:13  posición: GS 5 kt, rumbo 93°
  01:59:34  🅿️ Freno de parqueo: PUESTO  <-- aquí terminó de verdad el pushback
  ```

  **Causa raíz:** `FlightPhaseStateMachine`, `case FlightPhase.Pushback`, hacía
  `if (inp.GroundSpeed > TaxiOutMinSpeed) TransitionTo(TaxiOut, prev)` con `TaxiOutMinSpeed = 5.0`:
  **una sola muestra** por encima de 5 kt —y el remolque la rozó— declaraba el rodaje. Al entrar en
  `TaxiOut`, `ApproachValidator.CheckPhaseEntryLights` comprobaba NAV y TAXI y sumaba una violación
  por cada una que faltara (**−5 cada una, tope 10**). Con los motores apagados y el avión todavía
  remolcado, el taxi light apagado **es lo correcto**: el cargo era inmerecido, y como el check se
  cobraba en el tick de entrada, **no se revirtió** aunque la fase sí.

  **Los cuatro cambios** (ninguno toca las demás transiciones ni los demás checks):

  1. **Freno de parqueo puesto = fin del empuje** (`Core/Flight/FlightPhaseStateMachine.cs`). Nuevo
     `PhaseInput.ParkingBrakeSet`, alimentado desde `RawTelemetryData.ParkingBrakeOn` en
     `BuildPhaseInput()`; bandera `_pushbackEndedByBrake`, que se enciende **solo** estando en
     `Pushback` (y se limpia al entrar en la fase y en `Reset()`). **Tope de seguridad** con la
     constante nueva `PushbackMaxSec = 90` para el piloto que nunca pone el freno: sin él se quedaría
     atrapado en `Pushback` para siempre —un fallo peor que el que se arregla—. Con los datos reales,
     el `TaxiOut` se habría declarado a las **01:59:34** y no a las 01:58:56.
  2. **Velocidad sostenida, no una muestra** (mismo fichero). Constante nueva
     `PushbackToTaxiSustainSec = 3` y temporizador `_pushbackAboveSpeedStart` que se rearma cuando la
     GS cae a 5 kt o menos: el mismo patrón de los demás antirrebotes del fichero
     (`_takeoffRollStart`/`TakeoffRollConfirmSec`, `_climbStableStart`…). La máquina de fases pasa a
     tener **reloj inyectable** (`FlightPhaseStateMachine(Func<DateTime>)`) para poder fijar la
     secuencia real en los tests sin esperar 90 s de reloj de pared.
  3. **Gracia de 5 s en el check de luces de `TaxiOut`** (`Core/Flight/ApproachValidator.cs` +
     `Helpers/PhaseEntryGrace.cs`, nuevo). Al entrar en la fase **no** se evalúa: se **arma**
     (`ArmTaxiOutLightsCheck`) y lo decide `TickDeferredTaxiOutLights` desde el ciclo de telemetría
     (`FlightManager.UpdateTelemetry`) con la constante nueva `TaxiOutLightsGraceSec = 5`. Si la fase
     deja de ser `TaxiOut` antes (el falso positivo volvió a `Pushback`, o ya pasó a otra cosa) **el
     check se cancela y no se cobra nada**. Se evalúa con el estado **vivo**, que es el del piloto que
     enciende el taxi light justo al soltarse el remolque. **El caso normal sigue penalizando**: rodar
     con el taxi light apagado más de 5 s sigue costando su −5.
  4. **La misma gracia para el −5 de IVAO** (`ViewModels/MainViewModel.cs`): el check «desconectado al
     iniciar `TaxiOut`» se difiere `TaxiOutLightsGraceSec` y solo se lanza si la fase sigue siendo
     `TaxiOut` (`PhaseEntryGrace.PhaseHeld`). En el caso real el piloto se conectó **1 segundo**
     después del falso `TaxiOut` (01:58:56 → 01:58:57), así que el cargo estuvo a un pelo; además, al
     consultar **después** de la gracia, al que se conecta tarde le cuenta como conectado.

  **Lo que NO se hizo, y por qué (era el primer cambio del encargo):** exigir **al menos un motor en
  marcha** para declarar `TaxiOut`. La regla de la casa es degradar sin datos —solo bloquear si el
  dato **existe y dice cero motores**—, y con lo que hay **no se puede distinguir «cero motores» de
  «sin dato»**: `RawTelemetryData.Eng1Running/Eng2Running` se derivan de N1/RPM/torque en
  `FsuipcService` (umbrales por categoría), así que un addon que no publique esos offsets devuelve
  exactamente lo mismo que un motor parado. El propio código ya asume esa ambigüedad en otro sitio
  (`ThrustReverserMonitor.CheckAddonSupport`: «el addon puede no soportar este offset»). Una puerta
  así dejaría a ese piloto **atrapado en `Pushback` para siempre**, y **tampoco habría ayudado en este
  caso**: a las 01:58:56 —la hora del −5— **no había arrancado ningún motor todavía** (arrancaron a
  las 01:59:06), así que cualquier inferencia por historial habría degradado y dejado pasar la muestra
  igual. Se prefieren ②+③+④ a una puerta frágil, que es lo que pidió el encargo.

  **Tests** (11 nuevos, con los valores reales del caso y reloj inyectable; 688 → **699**):
  `PushbackToTaxiOutTests.Pushback_FrenadoSinMotores_YVelocidadDeRemolque_NoDeclaraTaxiOut` (el caso
  real: motores apagados, sin freno, la muestra de 5–6 kt del remolque → **no** transiciona y **no**
  hay violación de luces), `ConMotorEnMarcha_VelocidadSostenidaTresSegundos_YFreno_FinalmenteDeclaraTaxiOut`,
  `MotoresApagadosONoSinDato_NoBloqueanElRodaje` (la decisión de dejar fuera el ①),
  `SinFreno_PeroPasadosLosNoventaSegundos_DeclaraTaxiOut` (el tope no exime de sostener la velocidad),
  `LaVelocidadDeRemolqueQueSeCae_ReiniciaLaVentanaDeTresSegundos`, `Reset_LimpiaElFrenoYLaVentanaDeVelocidad`,
  y en `TaxiOutLightsGraceTests`: `LaGraciaDeLuces_CancelaSiLaFaseNoSeSostiene`,
  `RodarMasDeCincoSegundosConElTaxiLightApagado_SiguePenalizando` (el caso normal no se pierde),
  `ElTaxiLightEncendidoDentroDeLaGracia_NoCuestaPuntos`, `LaGraciaDeIvao_SoloSeCobraSiElRodajeSeSostiene`
  y `LaGracia_SinArmar_NoEvaluaNada`.

---

## [0.9.38] — 11/10/2026

> **Por qué sube la versión, aunque solo sean dos campos opcionales**: la **0.9.37 ya estaba
> publicada** cuando se añadieron, y `source_name` (`vmsOpenACars/<versión>`) es **la única marca de
> procedencia** que phpVMS guarda. Dejar una capacidad nueva bajo una cadena ya distribuida
> convertiría esa marca en una mentira justo en el vuelo de control que están esperando.

### Added

- **Los dos campos de métricas que pidió phpVMS en la respuesta (7)** (nuestra respuesta, en
  `Docs/RESPUESTA7-PHPVMS-ANALISIS-FLARE-2026-10-11.md`):
  el **desfase del umbral** (`metrics.offset_threshold_ft`, pies) y el **Vref del plan**
  (`metrics.vref_kt`, nudos). Los dos son opcionales y aditivos, así que **no se sube
  `schema_version`**. El desfase sale del `offset_threshold_ft` de NavData —el mismo dato con el que
  la traza se alinea desde v0.9.37— y el Vref del **análisis de aterrizaje (TLR) del OFP de SimBrief**
  (`tlr.landing.distance_dry.speeds_vref`; medido en el plan real: **148 kt**).
- **`offset_threshold_ft` es el único campo del contrato donde el `0` mide**, y por eso su tipo es
  anulable **de punta a punta** (NavData → `RunwayTouchdownResult` → geometría del toque → registro →
  payload). El fallo que eso cierra es el más silencioso de todo el cambio: **`FindTouchdownRunway`
  no rellenaba el offset** —solo lo hacía `SelectApproachThreshold`—, así que su resultado salía con
  el **0 por defecto**, un cero que *parece* medido, y en la 17 de SKBG (496 ft) phpVMS habría
  alineado la traza **496 ft mal** sin que nada fallara. La asignación pasa a vivir dentro de
  `ProjectOnRunway`, así que **los dos caminos la heredan** y un olvido futuro degrada a «dedúcelo
  tú» (`null`) en vez de mentir con un 0. Lo fijan `TouchdownStateTests` (0 medido / `null` no se
  sabe / sin pista) y los dos tests nuevos del payload.
  - **Y una corrección de semántica verificada en vuelo, que NO hay que «arreglar» en la dirección
    contraria**: el offset **no es el desplazamiento que hay que aplicar a la traza**. Lo era para las
    trazas históricas —las que tienen el **extremo físico** como cero—, pero desde v0.9.37 **el
    cliente alinea**, así que la traza nueva ya viene al umbral legal y volver a aplicarlo la correría
    **dos veces** (en la 17 de SKBG, 496 ft, con la traza que ya estaba perfecta). La regla que lo
    cubre todo sin distinguir convenciones es **desplazamiento = −residual**, con
    `residual = dist_toma_en_la_traza + touchdown_dist_ft`: ≈0 en las alineadas y ≈−offset en las
    históricas. Medido por phpVMS en el primer vuelo con la 0.9.37 (`mdXr7GYgEp1GwN3o`, SKBO→SKVV
    pista 23): primer `on_ground` en **−218,8 ft** contra un `touchdown_dist_ft` de **218,82** →
    residual **+0,003**, o sea la alineación en cliente **confirmada con el dato**. El offset sigue
    siendo imprescindible para **dos** cosas: **red de seguridad** cuando la traza no se puede validar
    (el flag `on_ground` llega tarde, el tramo de tierra es discontinuo —el vuelo 43—) y
    **validación**, porque el residual *debe* ser 0 o −offset y cualquier otro valor significa que la
    traza y la distancia de toma no hablan del mismo punto. Los dos caminos de nuestro cliente
    comparten ese cero **por construcción** (`ProjectOnRunway` resta el offset y `FlareDistanceFt` lo
    suma), que es por lo que el residual sale ~0 y no por casualidad.
- **El Vref no se estima si el plan no lo trae.** El OFP lo publica **como texto** dentro de `tlr`,
  así que la ruta se prueba con un trozo del **OFP real** (`SimbriefVrefTests`): si alguien la mueve,
  el campo se quedaría en `null` **en silencio** —es opcional y no falla nada—. Va `null`, **nunca
  `0`**, y **no se deriva del tipo de avión**: la ventana de Vapp por tipo que usa el gate de
  aproximación **no es un Vref**. Corresponde al **peso de planeo** del plan, no al real (ese ya va
  en `landing_weight_lbs`, que es una lectura del simulador).
- **`trace_stop_reason`: el tercer campo, y el que dice si la traza está entera.** phpVMS lo
  aceptó con ese nombre y **ya tiene la columna** (11/10/2026), y lo usa en dos sitios: su IA recibe
  `fin_captura` y sabe que `stopped:post-touchdown` y `stopped:on-ground` son finales normales
  mientras que **`stopped:cap` y `stopped:timeout` significan traza TRUNCADA**, y su gráfico pinta un
  aviso cuando la captura se cortó. El motivo ya existía en `FlareCapturePolicy` y solo se usaba para
  el log; ahora se publica con `StopReason`, que **solo devuelve el motivo cuando la captura se
  cerró** (`Sealed`): un `armed:threshold` sin cerrar **no** es un motivo de cierre, y mandarlo diría
  que la traza se cortó cuando lo que pasó es que el vuelo se acabó antes. Por eso **`null` es un
  valor con significado** —«aquí no hubo cierre»: no se armó, o el vuelo terminó con ella abierta— y
  viaja como `null`, **nunca como cadena vacía**. Los motivos van en `CultureInfo.InvariantCulture`,
  así que el número es `2.0s` y no `2,0s` según el idioma del equipo del piloto. Se guarda también en
  `landing_log.sqlite` (`flights.trace_stop_reason`), que es lo que deja distinguir al releer el
  vuelo semanas después una traza completa de una truncada.
  - **Y el tope del motivo son 32 caracteres, que es SU validación, no un margen nuestro.** phpVMS lo
    publicó el 11/10/2026 al confirmar que `stopped:post-touchdown 2.0s` (27) entraba, y aquí ponía
    **64** con un razonamiento **al revés**: «para que un motivo nuevo no cueste el envío entero». Su
    validación es **todo o nada**, así que un motivo de 33–64 caracteres **no se recorta en su lado:
    tumba el envío completo**, traza y métricas incluidas. Recortando nosotros a 32, un motivo nuevo y
    largo degrada a una cadena cortada en vez de costar el análisis del vuelo, y **el prefijo
    sobrevive** —es lo que ellos parsean, hasta el primer espacio, y el más largo
    (`stopped:post-touchdown`) son 22—. Fijado con `ElMotivoDemasiadoLargo_SeRecortaAlTopeDeSuValidacion`.
- **Sin verificar en vuelo**: **ninguna versión con estos tres campos ha volado todavía**. Lo probado
  es el payload (el 0 medido contra `null`), el viaje de ida y vuelta a `landing_log.sqlite` con su
  migración, la semántica del toque (`TouchdownStateTests`) y el parseo del TLR contra el OFP real.
  El tramo `NavData → geometría del toque` **no tiene test propio** (necesita la caché de NavData):
  ahí lo verificado es la lectura de **los dos** caminos de construcción, ya en `ProjectOnRunway`.

### Changed

- **La versión sube a `0.9.38` en los tres atributos del cliente** —`AssemblyVersion`,
  `AssemblyFileVersion` y **`AssemblyInformationalVersion`**, que es el que prefiere
  `AppInfo.Version` y el que viaja en `source_name`— y en los dos del proyecto de tests, que en
  Release no se compila y por eso se queda atrás sin que nadie lo note.

## [0.9.37] — 11/10/2026

### Added

- **El análisis del aterrizaje viaja al servidor: métricas y traza del flare al PIREP.**
  phpVMS desplegó el **11/10/2026** la ingesta que pedimos (`Docs/PEDIDO-PHPVMS-ANALISIS-FLARE.md`,
  respuesta en `Docs/RESPUESTA-PHPVMS-ANALISIS-FLARE-2026-10-11.md`): aceptó el contrato tal cual, y
  además hizo por su cuenta las fases 3 y 4 (IA y web), así que **la traza deja de ser un PNG que un
  piloto comparte a mano**. En el cliente es **un solo `POST /api/pireps/{id}/landing` por vuelo**,
  **después** de filear y en segundo plano: `Helpers/LandingUploadPayload.cs` arma el cuerpo (puro,
  con `LandingUploadPayloadTests`) y `ApiService.SendLandingAnalysis` lo envía.
  - **El `pirep_id` se copia antes del `await`, y es la tercera vez que este orden muerde.**
    `FilePirep` pone `ActivePirepId = ""` **antes** de devolver `true`
    (`FlightManager.Lifecycle`), así que leerlo después del file mandaba el análisis a
    `/api/pireps//landing`. Los dos casos anteriores fueron la traza del flare vacía (v0.9.34) y el
    `dist_ft` a cero (v0.9.37); la regla que los cierra es siempre la misma: **lo que haga falta
    después del file se copia antes del file**.
  - **`null` es «sin dato», nunca `0`**, que es lo que phpVMS necesita para que las medianas de su
    `/landings/aggregate` no se envenenen. Obliga a traducir tres ceros que **en el modelo local sí
    son huecos**: el centinela **`NoLandingData` (-1)** de un vuelo sin toque capturado —que en su
    agregación entraría como una tasa real—, el **`0` de `GForce`** (la puntuación ya lo trata como
    ausencia: omite el criterio «si dato = 0») y el **`0` de `CenterlineDevFt`** (mismo guard que
    `ScoringService`, `> 0`). **`touchdown_dist_ft` no entra en la lista**: tocar justo en el umbral
    es un `0` de verdad, y ahí el 0 es una medida.
  - **Nada no finito se cuela como número.** `FlareTrackPoint` puede traer `NaN` —`FlapTrackSummary`
    los filtra explícitamente— y Newtonsoft los escribiría como `NaN`, que **no es JSON válido**: su
    validación es **todo o nada**, así que una sola muestra así habría tirado **el vuelo entero**,
    traza incluida. Se convierten en `null`.
  - **Se respetan sus topes de longitud recortando en cliente** (METAR 400, título 191, pista 16…),
    por lo mismo: con validación todo-o-nada, un METAR de 420 caracteres no costaría el METAR,
    costaría la traza. Se dice en la respuesta que preferimos perder el final de un texto informativo.
  - **Los `null` van escritos en el cuerpo**, no omitidos, y **un test lo fija** para que nadie añada
    `NullValueHandling.Ignore` a este camino.
  - **El instante de cada muestra va en ISO-8601 con `Z` explícita**, compuesto en el cliente: el
    formato de un `DateTime` en JSON depende de su `Kind`, y un `Unspecified` viajaría sin huso —su
    servidor lo leería como su hora local y el flare caería a las tantas—.
  - Interruptor **`pirep_landing_analysis_enabled`, encendido por defecto** (el pedido lo dejaba
    apagado «hasta que vuestro endpoint exista», y ya existe). Si contesta 400/401/403/404 o el
    piloto vuela sin red, **el vuelo se filea igual** y el análisis se queda en su
    `landing_log.sqlite`: es un extra del análisis, **nunca** un requisito para acreditar el vuelo.
  - **Sin verificar en vuelo**: no se ha enviado ni un PIREP real todavía (phpVMS lo pidió y es el
    siguiente paso). Lo verificado es el contrato contra los **números reales del vuelo 44**, no la
    ingesta de extremo a extremo.
- **El log de la traza y la leyenda del gráfico dejan de decir «10 Hz» a secas.** Son **~8 Hz reales**
  con el simulador cargado (97 muestras en 12,1 s, medido en el vuelo 43), y el rótulo pasa a
  `~10 Hz` / `(~8 Hz reales…)`: el diseño es 100 ms nominales y el ciclo de telemetría corre a
  ~126 ms, así que prometer 10 Hz exactos era prometer lo que no se mide.
- **Herramienta manual de relleno, para los vuelos anteriores a la ingesta** (`LandingBackfillToolTests`).
  Convierte el análisis de un aterrizaje que **ya está** en el `landing_log.sqlite` en el cuerpo del
  `POST`, reutilizando **el mismo `LandingUploadPayload` del cliente** en vez de una segunda
  implementación de la regla de `null`/`0`, del detente y del corte de potencia. **No sale a la red
  a propósito**: escribe un JSON por vuelo y el POST lo hace una persona con el `pirep_id` ya
  comprobado —un test que escribe en producción se dispararía solo en cualquier corrida de la suite—.
  Sin las variables de entorno (`VMSACARS_BACKFILL`, `VMSACARS_LANDING_DB`) se declara `Inconclusive`,
  así que la suite sigue verde en cualquier equipo. Con ella se subieron los vuelos **43 y 44**.
- **La marca de los rellenos y el tope del METAR, concretados con phpVMS (11/10/2026).** Ellos
  verificaron los dos aterrizajes **contra su propio log ACARS** —no contra nuestra palabra— y de ese
  intercambio salen dos ajustes:
  - **`source_name = vmsOpenACars/0.9.37-relleno`** para los rellenos históricos
    (`LandingUploadPayload.BackfillTag`), con una prueba que **fija la cadena** para que no se
    cambie sin avisarles. Es la única marca de procedencia que guardan, y así pueden responder
    «¿esto se voló o se rellenó?» sin adivinarlo por fechas.
  - **El recorte del METAR sube de 400 a 500**, que es su nuevo tope, ya desplegado en su lado.
  - El número se eligió **midiendo, no suponiendo**: sobre los 44 vuelos del log local el METAR más
    largo son **81 caracteres** (vuelo 35, `SKPE`, con `RMK TCU/E`) y **ninguno** pasaba de 400. En la
    ronda anterior habíamos dicho que no podíamos medirlo; teníamos el dato delante.
  - **Los dos aterrizajes ya enviados se reenviaron con la marca** (iban sin ella porque se subieron
    antes de que la pidieran): su ingesta es un **UPSERT** y el cuerpo va completo, así que el
    reemplazo fue total y las 97 y 81 muestras siguen ahí.

### Fixed

- **La tasa de descenso se publica siempre en negativo, aunque la captura la traiga en positivo.**
  Medido en el log local: **3 de los 41 vuelos con dato (7%)** tienen la tasa en positivo —`+156` y
  `+34` fpm entre ellos, los tres con el toque a **0 ft** y **sin captura de flare**, que es la firma
  de las capturas antiguas—. Una tasa positiva en el toque es un artefacto del detector de contacto
  (un rebote, el borde de una transición), **no una subida**. Nuestro scoring lo tolera
  (`CalcLandingRateDeduction` usa `Math.Abs`, así que `+156` puntúa como `−156`: los dos vuelos dan
  **95** y **100**, coherentes), pero **la mediana de la agregación de phpVMS se calcula sobre el
  valor con signo**, así que un positivo se va al otro lado del cero y la arrastra hacia arriba. Se
  normaliza en el borde, que es donde vive la convención, y **no se pierde nada de la medida**: la
  magnitud es el dato y el signo no lo lleva. Los dos vuelos ya subidos se reenviaron corregidos.
  **Y uno más se escapó al primer reenvío** (`9E20We81wlBgp3Nj`, `+74`): el cruce con phpVMS solo
  listaba las tasas que **diferían** de las suyas, y esa coincidía en los dos lados, así que no
  apareció —**una comprobación que solo mira las diferencias no ve lo que está mal en los dos
  lados**—. Lo detectaron ellos, se reenvió, y con los **32** subidos repasados **no queda ningún
  positivo** en su tabla.
  **Y de este hilo salió un fallo nuestro, ya corregido:** al explicar phpVMS de dónde sale su
  `pireps.landing_rate` quedó claro que la copia local del toque y el payload del `file` eran **dos
  lecturas en vivo del mismo toque separadas por el `await` de `FilePirep`** (la copia antes, el
  payload después), así que **el logbook y el PIREP podían discrepar en la tasa**: medido en 2 de los
  41 vuelos del log, y en los dos la copia era la que traía el artefacto del signo. Ahora la
  puntuación y el payload leen una **lectura congelada del toque** (`TouchdownState.FrozenTouchdown`,
  fijada en `SnapshotLandingRecord` con `FreezeTouchdownForReport`) que un rearme del detector ya no
  puede sobrescribir — y **phpVMS sigue recibiendo exactamente el mismo número que recibía**. El
  detalle y los tres casos medidos, en `Docs/ESTADO-FLARE-2026-10-08.md` §5; 5 pruebas nuevas en
  `TouchdownStateTests`.
- **La marca de tiempo de la muestra viajaba con el huso cambiado al releerla del log: 5 horas antes.**
  El `ts_utc` se guarda en UTC (`ToString("o")` sobre un `DateTime` UTC, con su `Z`), pero el lector lo
  devolvía con **`DateTime.Parse` a secas**, que lo convierte a la hora **local** del equipo —así que
  una propiedad llamada `TimestampUtc` dejaba de ser UTC—, y el compositor del cuerpo del análisis la
  **reetiquetaba** como UTC en vez de convertirla. Lo destapó el **relleno de los vuelos 43 y 44** a
  phpVMS: su primera muestra salía a las `06:26:39Z` cuando se capturó a las `11:26:39Z`. **El camino
  en vivo nunca estuvo afectado** —recibe las marcas en UTC directamente del simulador— y **ningún
  consumidor de la traza lo veía** porque todos (`PowerCut`, `ThresholdToTouchdown`) usan **diferencias**
  entre muestras, donde un desplazamiento constante se cancela; el test de ida y vuelta tampoco, porque
  **se adaptaba al fallo** comparando contra `TimestampUtc.ToUniversalTime()`. Arreglado en los dos
  sitios —`LandingLogService.ParseUtcTimestamp` con `AdjustToUniversal`, y `LandingUploadPayload.ToUtcIso`
  convirtiendo el `Kind.Local`— y **con una prueba que ahora fija el caso** en vez de esquivarlo.
- **La traza del flare se guardaba sin posición en todo el tramo posterior al toque (`dist_ft = 0`).**
  Al salir de la fase Approach el `_approachThreshold` se suelta (`TelemetryCoordinator`), pero la captura
  **sigue viva los 2 s siguientes**, así que `CaptureFlareSample` escribía `distFt ?? 0.0`. En el vuelo 43
  las **16 muestras en tierra** (seq 81–96) llevaban `dist_ft = 0,0` y `agl_ft = 0,0`: el margen que captura
  «la frenada y el morro bajando» caía entero en x=0 del gráfico, sin poder posicionarse en la pista.
  `FreezeFlareThreshold` congela las coordenadas del umbral **al armarse la captura** y la distancia se mide
  contra ese umbral aunque la fase ya no sea Approach. **Verificado en vuelo real (vuelo 44, SKCC→SKBG):** las
  15 muestras en tierra ya **no** colapsan; `dist_ft` sigue negativa de **−698 a −1196 ft** (~500 ft de rodaje
  en ~1,9 s, coherente con 145 kt frenando).
- **El flare y el touchdown medían desde umbrales distintos: 496 ft de desfase en la pista 17 de SKBG.**
  `ProjectOnRunway` (touchdown, desde v0.7.2) mide desde el **umbral legal** restando `OffsetThresholdFt`,
  mientras `ComputeApproachMetrics` —el que alimenta la traza del flare— proyecta sobre el **extremo físico**
  del pavimento sin restar nada. En el vuelo 44 eso es `touchdown_dist_ft = 202,3 ft` contra los **~698 ft**
  que situaba la traza: la marca `TD` y las bandas de la TDZ quedaban corridas respecto a la traza, y las dos
  «distancias al umbral» **no eran comparables** —justo el dato que se quiere subir al servidor—. Ahora
  `OffsetThresholdFt` viaja del dataset de NavData al umbral congelado y `FlareDistanceFt` **suma el offset**
  a la proyección sobre el extremo físico, de modo que las dos comparten el mismo cero.
  **Sin verificar en vuelo**: los datos que lo destaparon son del vuelo 44, **anterior** a este cambio, y la
  aritmética solo está contrastada contra ese caso (202,3 + 496 ≈ 698). **Sin test propio tampoco**: la suma
  vive dentro de `FlareDistanceFt`, que es privado y con estado; convertirlo en helper puro queda pendiente.
- **La cadencia real de la traza fina es ~8 Hz, no 10.** `FlareInterval` son 100 ms **nominales**, pero el
  ciclo de telemetría corre a ~126 ms con el simulador cargado: el vuelo 43 capturó **97 muestras en 12,1 s**
  (112–154 ms entre muestras). La consecuencia es práctica, no cosmética: a 151 kt la distancia de toma se
  mueve **±1 muestra ≈ 32 ft**, no los 25 ft que se deducían del «10 Hz». La documentación pasa a decir
  «~8 Hz con el simulador cargado» y el número de muestras deja de presentarse como si fuera fijo.

**669 pruebas: 668 correctas y 1 omitida** (665 + la de los tres husos + la de la marca del relleno + la
del signo de la tasa + la herramienta, que se omite sola sin variables de entorno) e idiomas simétricos
(**463 claves**). Y el contrato ya no está probado solo contra el fixture: **32 aterrizajes están subidos
a phpVMS** —los dos con traza (`Me7BMgzvAwylvDan`, `kP9PDeXLPrNlY9me`) y **30 de la serie histórica**,
todos como `-relleno`— y **releídos con su `GET`**, con **cero divergencias** y los `null` conservados.
Ellos lo verificaron además **contra su log ACARS**, que se escribe en vivo por otro camino, y su IA ya
analizó los dos vuelos con traza usando nuestras derivadas.

## [0.9.36] — 08/10/2026

### Added

- **Cabecera de datos en la ventana del FLARE, para poder compartir el gráfico**, con lo que exista y **sin rellenar huecos
  con ceros**: **AERONAVE** (variante + `[addon]` + la familia ATC sólo si difiere), **FABRICANTE** (deducido del
  designador ICAO; el **addon sólo si el título lo nombra**, porque no está en FSUIPC y el cliente **no escanea la
  carpeta de community** desde v0.9.16), **LTOW**, **VUELO** (UTC, ruta, pista, largo, puntuación), **TOMA** (tasa, GS/IAS
  del contacto, distancia al umbral, CL), **FLAPS**, **CORTE POT.** y **VIENTO**, con la línea `vmsOpenACars <versión>`.
  Fuera por sitio: el METAR en crudo (ya está en el logbook y es larguísimo) y ancho/peso máximo (no se leen).
- **Botón 💾 PNG** en la barra de título: `SaveFileDialog` + **`Chart.SaveImage`**, sin dependencias nuevas. El bloque de
  texto no sale en el PNG (es una franja del formulario), así que **el título del gráfico lleva la identidad compacta**
  para que la imagen se entienda sola.
- **Tres columnas nuevas en `flights`**, con la migración defensiva de siempre y **leídas en el snapshot antes del
  `await`** (el error que dejó `flare_track` vacía en 0.9.32–0.9.33): `aircraft_title` y `aircraft_model` (que se leían
  en vuelo y **sólo se logueaban**) y `landing_weight_lbs`. El ***title*** (`0x3D00`) y el modelo (`0x0B26`) viven en
  `FsuipcService`, y **LTOW es una lectura medida** (`FSUIPC.PayloadServices.GrossWeightLbs`, en libras, capturada en el
  contacto con un `RefreshData()` **una vez por vuelo**, no a 20 Hz). **Sin lectura va `NULL` y la línea se omite**: no se
  deriva del ZFW del plan para llamarlo LTOW.

### Fixed

- **Una sola identidad de aeronave, y era un fallo real que destapó el mantenedor con dos PIREPs suyos.** La línea del log
  (`ViewModels/MainViewModel.cs:740`) publicaba **`_fsuipc.AircraftIcao`, la familia ATC**, mientras el bloque del gráfico
  resolvía **la variante**: con el PMDG 777 el log decía `✈️ B777  [PMDG]` y el gráfico `B77L`. En los dos casos reales
  aportados (`A319 [ToLiss]`, `B38M [iFly]`) coincidían porque **esos simuladores ya publican la variante** — o sea el
  fallo estaba latente y sólo se veía en los aviones que publican la familia. Ahora `AircraftIdentity.Resolve/Compose/LogLine`
  es **la única fuente** y la usan el log y el gráfico, con un test de coherencia que falla si divergen.
  (Matiz: la transcripción de la web muestra un espacio entre el tipo y el corchete y nuestra plantilla tiene dos; el HTML
  **colapsa los espacios**, así que es lo mismo).
- **El título del gráfico en dos líneas cruzaba la traza de AGL**, porque `ChartArea.Position` son porcentajes del control
  y el título no aparta el gráfico: el título quedó en **una línea** y las áreas bajan a una banda del 5 %. Y documentado
  en test, no tapado: la línea técnica de `TouchdownCloseupGeometry.Summary` mide **1 505 px** y ya se cortaba antes.
- **649/649 → 655/655** (630 + 19 del bloque + 6 de la identidad). Idiomas simétricos (**460 claves**).

## [0.9.35] — 08/10/2026

### Fixed

- **Una ventana de excepción en la cara del piloto: `Axis Object - Auto interval does not have proper value`.**
  La pila lo delataba (`Control.OnPrint` → `WmPrintClient`), y eran las **cinco** llamadas a **`Chart.DrawToBitmap`**
  del proyecto, **todas en las pruebas** (`FlareAnalysisFormTests`): `DrawToBitmap` manda `WM_PRINTCLIENT` y llega al
  `Chart` por `OnPaint` → `ReCalcInternal` → `Axis.EstimateAxis`, que revienta cuando el eje se queda en **intervalo
  automático sin valor válido**. Ahora las sondas usan **`Chart.SaveImage`** (el render propio del control, sin
  `WM_PRINTCLIENT`) dentro de un `try/catch` que **falla el test con el mensaje** en vez de abrir un diálogo.
  **Honesto**: la excepción **no se pudo reproducir** (19 sondas); lo confirmado es que ese era el **único** camino del
  código que pasaba por `WM_PRINTCLIENT`.
- **Y la causa de fondo, que es la que importa: un gráfico no puede reventar al pintarse.** Nuevo
  `Helpers/ChartAxisSafety.cs` (puro, con test): un área **sin un solo punto** queda con **marco fijo** y el rótulo
  **«SIN DATOS»**; los rangos explícitos degenerados se corrigen; y el **automático se respeta cuando hay datos**, para
  no romper la Y autoescalada del closeup. Con pruebas de los dos casos reales de hoy: **un vuelo sin traza de flare** y
  **uno sin traza de aproximación** se abren sin lanzar. El PNG destapó además el rótulo **espejado** (el eje X va
  invertido), su colocación cuando `Position` no está resuelto, la pérdida de la escala del eje X y marcas `NaN` en un
  área sin eje.
- **`LocalizationService` no encontraba `Languages\` en el host de pruebas** (usaba `Application.StartupPath`, el del
  proceso host) y devolvía `[[clave]]`: ahora resuelve **junto al ensamblado** y el proyecto de tests copia los dos
  `.json`. Ese era el rojo que arrastraba la suite.

### Added

- **Flaps y potencia en el análisis del aterrizaje.** Los dos datos **ya se capturaban** y ahora se interpretan y se ven.
  - **Flaps**: lo que se guardaba era el **porcentaje del recorrido del mando** (offset `0x0BDC`, 0–16383 → 0–100), que
    **no es un detent**. La etiqueta (`CONF 2`, `FLAPS 30`) se deduce **por bandas de familia** —Airbus CONF, 737/747/777
    sus detents— **sólo si el valor cae claramente en una banda**, y va marcada **aproximada** (`≈FLAPS 30`). **Familia
    desconocida o valor dudoso → el porcentaje, sin etiqueta.**
  - **Y el detent real ya se persiste** (`flare_track.flaps_index`, de `0x0BFC`, que se leía y se tiraba): cuando existe,
    la etiqueta va **sin `≈`**. Sin dato, **NULL**, nunca 0.
  - **Potencia por N1** (offset `0x2000`/`0x2100`, en por ciento — que es lo que importa en el flare): el **corte** se
    calcula **relativo al pico** de la aproximación (no con un umbral absoluto, que depende del avión) como la **primera
    caída sostenida ≥5 puntos durante ≥0,3 s**, y se expresa en **segundos antes de la toma**. Sin datos devuelve
    **motivo, nunca un cero**; con la traza de 2 s no publica tiempos finos.
  - Se ve en la **ventana del FLARE** (curva de N1 con la marca `PWR CUT`, áreas de flaps), la **línea del aterrizaje**,
    el **logbook** (columnas FLAPS y PWR CUT) y el **PIREP** (`~FLAPS 30 | PWR-CUT 4.2s`, ~140 caracteres).
- **630/630** (625 + 5). Idiomas simétricos (**446 claves**, con `Chart_NoData`).

## [0.9.34] — 08/10/2026

### Fixed

- **La traza fina del flare no se guardaba: `flare_track` estaba vacía en TODOS los vuelos desde v0.9.32.**
  Medido en la base local: **0 filas** en la tabla con capturas terminadas —el vuelo 42 (SKCG → MMTL, pista 12)
  dejó `🎯 FIN TRAZA FLARE: 196 muestras (stopped:post-touchdown 2.1s)` en el log y ni una fila en la base—. La
  causa era el **orden** dentro de `AcarsReporter.SendPirep`: `_cb.ResetTelemetry` (que corre
  `TelemetryCoordinator.Reset()` → `ClearFlareBuffer()`) iba en la línea **192**, y `SaveLandingRecord` en la
  **196**. Al llegar el guardado, el buffer ya tenía **0 muestras**, así que la condición «hay muestras» no se
  cumplía nunca y `SaveFlareTrack` no se llamaba. El buffer de **aproximación** se libraba porque `Reset()` no lo
  vacía —y eso es lo que hacía invisible el fallo: el vuelo se guardaba, solo perdía la traza fina, y la ventana
  del flare se abría para decir que no había datos—. El comentario de `Reset()` afirmaba justo lo contrario
  («el reset va DESPUÉS de que `AcarsReporter` haya persistido»), y era falso: con la traza del flare, el único
  consumidor que corre en ese camino va **antes** del reset.
  **Fix estructural, no de orden:** `SendPirep` copia las dos trazas junto al registro **antes** de
  `await FilePirep()` y `SaveLandingRecord` las recibe como argumentos, así que la persistencia deja de depender
  del orden de las sentencias de un método de 700 líneas. Es lo que ya se hacía con `SnapshotLandingRecord()`, y
  por el mismo motivo.
- **`flights.flare_capture_armed`** (columna nueva, migración defensiva como las demás): «la captura del flare se
  armó en este aterrizaje», leída **antes** del reset —después, el estado en vivo ya no existe—. **No es** «hay
  filas en `flare_track`», y esa diferencia es su razón de ser: con cero filas es lo único que separa «esta
  captura se perdió» de «este vuelo es anterior a la traza». Sin ella, la ventana del flare contaba lo primero
  como lo segundo: `FlightHistoryForm` pasaba `GetFlareTrack(id).Count > 0` como «¿se armó?», y el
  `FlareCaptureStarted` que se escribió para eso (`TelemetryCoordinator`) **no lo usaba nadie**. NULL en las
  filas anteriores a la columna = «no se sabe» = no armada.

- **568/568** (567 + 1). El test nuevo
  (`LandingLogServiceTests.LaCapturaArmadaDelFlare_ViajaDeIdaYVuelta`) cubre el viaje de ida y vuelta de la
  columna y fija que «armada» **no** es «tiene traza». **Lo que no cubre ningún test automático es el cableado
  de `SendPirep`** —necesita la API, el `FlightManager` y la base—: ese camino se verificó por lectura y queda
  pendiente de un vuelo real.

## [0.9.33] — 07/10/2026

### Added

- **El closeup autoescala el EJE Y al tramo que se está viendo.** La Y se quedaba con la escala del perfil entero
  —que va a miles de pies— y por eso el tramo final salía **aplastado**: medido en el vuelo 41, que arranca a
  2.563 ft AGL, el encuadre del closeup va de **50 a 309 ft**. Ahora `Helpers/CloseupVerticalAxis.cs` (puro, con
  test) ajusta la Y **a lo que entra en el encuadre**, con **recorrido mínimo de 100 ft** —elegido con el dato
  delante: el vuelo 35 (SKBO→SKPE 08) tiene **19 ft** de variación real de AGL, casi todo ruido de elevación, y sin
  mínimo el eje se estiraba ×5 para enseñar ruido—, el **cero del terreno siempre dentro** con 50 ft de holgura
  (la banda de pista vive en 0) y **pasos bonitos de 25/50/100/250/500 ft**, ≤5 intervalos. Sin datos, la Y se
  queda como estaba.
- **El closeup aprovecha la traza fina del flare.** Con muestras en `flare_track` pinta **la de 10 Hz** en vez de
  la de 2 s y aparece una **tercera escala, ±1.000 ft**, que ahora sí tiene datos que la sostengan (~40 muestras
  frente a las 3 de la traza de 2 s). **Si no hay traza fina, la de 2 s es el fallback** y todo queda exactamente
  como estaba. Y el gráfico **dice de dónde sale la traza** (`LandingCloseup_TrackFlare` / `LandingCloseup_TrackApproach`),
  porque **una resolución no es la otra** y no conviene confundirlas. La elección de fuente y la conversión viven
  en `Helpers/CloseupTrackSource.cs`, con su test, y el signo de `dist_ft` (negativo pasado el umbral) se conserva
  literal: un test fija que **la muestra en tierra y la marca del toque caen en la misma X**.

### Fixed

- **Renderizado fuera de pantalla a PNG otra vez, y otra vez encontró cosas**: los rótulos **`0 pts` / `3 pts`
  salían en vertical** en el closeup (la banda no fijaba la orientación del texto, que la ventana del flare sí
  tenía) y, al autoescalar la Y, el rótulo **`THR` quedaba enterrado en la banda de pista** porque estaba anclado
  a una fracción del alto que ahora cae sobre el cero → anclado **al cero del terreno**. Además, el test de
  reparto destapó que el rótulo nuevo del origen medía 23 px y **se salía de la barra de 32 px**.
- **567/567** (549 + 18). Idiomas simétricos (**436 claves** cada uno; el recuento real antes de este cambio era
  **434**, no 431: la cifra anterior estaba desfasada).

## [0.9.32] — 07/10/2026

### Added

- **Traza fina del flare, capturada a 10 Hz desde el umbral hasta el toque.** El análisis del flare era imposible
  con lo que había: **medido**, `approach_track` guarda **una muestra cada 2 s** (mediana real 2,25 s y, a 148 kt
  de IAS en final, **≈550 ft por muestra**: en los últimos 1.500 ft caben **6** puntos). Y no hacía falta subir
  el ritmo de todo el vuelo: la telemetría cruda ya va a **20 Hz** (`polling_interval_ms` = 50 ms) y
  `FSUIPCConnection.Process()` trae **todos** los offsets en una sola llamada, así que muestrear más fino **no
  cuesta lecturas nuevas** —sólo decodificar, ~1 µs por muestra frente a un presupuesto de 50 ms—.
- **La captura se arma sólo donde importa** (`Helpers/FlareCapturePolicy.cs`, puro y con test): **a 1.500 ft del
  umbral** —donde el corpus está a 107 ft AGL de mediana y quedan ~3,3 s—, **respaldo a 300 ft AGL sólo si no hay
  distancia** (con 1.000 ft AGL el vuelo 41 habría armado *antes* del umbral: lo destapó un test y está fijado),
  **desarme 2 s después del toque**, **cap de 400 muestras**, **tope de 45 s** y **sin rearmarse** en ese
  aterrizaje. Salen **~60–80 muestras** por aterrizaje.
- **Tabla nueva `flare_track`** (no se reutiliza `approach_track`): instante, distancia al umbral, AGL,
  **radioaltímetro**, IAS, VS, pitch, bank, GS, N1 de los dos motores, flaps, spoilers y on-ground. Migración
  **defensiva** (`CREATE TABLE IF NOT EXISTS` + columnas idempotentes), con una sola lista de columnas para el
  `CREATE` y la migración, y borrado junto al vuelo. **Lo que no existe no se inventa**: el **estabilizador** no
  viaja en ningún offset que el cliente lea y se queda fuera en vez de rellenarse con ceros; el radioaltímetro a
  0 se guarda **NULL** (ahí 0 significa «no lo publica»).
- **Gráfica propia del flare** (`UI/Forms/FlareAnalysisForm.cs`, botón **FLARE** en la barra del closeup): tres
  áreas apiladas —**altitud, IAS y pitch**— contra la distancia al umbral, con la **pista como banda**, el
  **umbral** y el **punto de toque** marcados y las **bandas de la TDZ** delegando en `TouchdownCloseupGeometry`
  y `TouchdownZonePolicy` (no se duplica esa geometría). Los vuelos anteriores dicen que **no hay traza fina** en
  vez de rellenarla con la de 2 s, que sería mentir sobre la resolución.

### Fixed

- **El eje X del closeup iba con decimales.** Ahora `Helpers/CloseupAxis.cs` (puro, con test) decide el **paso**
  (100/250/500/1.000/2.500/5.000 ft) y los rótulos en **pies enteros**, con **THR** en x=0 y miles con
  separador: `5.000 · 2.500 · THR · 2.500`. El `Paint` ya no calcula nada.

- **Renderizado fuera de pantalla a PNG** (desde tests, en `%TEMP%`) para poder mirar los gráficos sin piloto
  delante: destapó **siete** defectos que ninguna aserción de propiedades veía —etiquetas rotadas y amontonadas,
  `TD`/`THR` girados, las bandas de la TDZ en vertical, el rótulo pegado al borde— y **dos de fondo**: que el
  contador de rótulos partía del borde del encuadre en vez de la rejilla del paso, y que con paso de 1.000 ft el
  **signo menos se recortaba** (`-3.000` se pintaba `3.000`, que miente sobre el lado del umbral → el máximo de
  rótulos bajó de 13 a **9**); y que **`flare_track.dist_ft` es negativo pasado el umbral** mientras la geometría
  del closeup lo espera en positivo — sin esa conversión **el gráfico se quedaba sin punto de toque**.
- **549/549** (510 + 39).

## [0.9.31] — 07/10/2026

### Added

- **La guía de rodaje es opcional: checkbox en Settings (`taxi_guidance_enabled`, por defecto ACTIVADA).** No es un
  interruptor decorativo: al apagarla **no hay avisos RAAS, ni voz, ni popup de confirmación de ruta**, y las
  **tres puertas de la cadencia** (`UpdateIntervalPolicy`: intervalo, suelo de envío y umbral de deduplicación)
  vuelven a los **30 s** de `update_interval_taxi` —los 5 s de 0.9.23 solo tienen sentido si hay guía—. Aplica
  **sin reiniciar**: al marcar o desmarcar se recorta la voz ya encolada y se vuelve a decidir el intervalo con
  la fase actual. Una clave ausente (el `.config` de todo piloto ya instalado) **no la apaga**.
- **La meteo del aterrizaje queda registrada, y se ve.** En el mismo instante del contacto se capturan el
  **METAR** del destino (con su hora de observación) y el **viento del simulador** (`0x0E92`/`0x0E90`; la racha
  sale del METAR, porque FSUIPC no publica ese offset y **no se inventa**), y se calculan las **componentes**
  contra el rumbo **verdadero** de la pista (`Helpers/WindComponents.cs`: `HW>0` en cara, `XW>0` desde la
  derecha). Se guarda en `landing_log.sqlite` (columnas `landing_*` nullable, migración defensiva con
  `PRAGMA table_info` + `ALTER TABLE`) y en el **logbook** se muestra la franja de viento
  (`WIND 010/03 kt · RWY 14R TRUE 127° · TAILWIND 1.4 kt · CROSSWIND 2.7 kt (from the left)`) además de una
  columna **Wind** en el historial. Casos reales en los tests: SKBO 14R verdadero 127,23° con `01003KT` →
  **HW −1,37 / XW −2,67**; SKBG 17 con `32003KT` → **cola 2,83 / XW +1,00**.
- **Al PIREP va en el `notes`** (texto libre, sin tocar el contrato): `WX LANDING: METAR … | WIND 010/03 | HW -1 XW -3`.
  El camino de **campo personalizado** existe y va **apagado** (`pirep_landing_weather_field_enabled=false`)
  porque **phpVMS tendría que crear el campo `Landing Weather`** — inventarlo desde el cliente solo serviría
  para que la API lo ignore en silencio.
- **Closeup del toque en el perfil vertical** (v0.9.31): la **pista como línea lateral** desde el umbral, el
  **umbral** y el **punto de toque** rotulados con su distancia, y las **bandas de la zona** —delegando en
  `TouchdownZonePolicy`, para que no puedan desincronizarse de lo que se puntúa—. Dos escalas: **5.000 ft antes /
  4.500 después** y **±2.500 ft**. La de 1.500 ft se descartó **con el dato delante**: el muestreo es de **2 s
  (≈500 ft)**, y en los últimos 1.500 ft solo entran 2–4 puntos y el toque aparece en **9 de 32** vuelos, frente a
  **31/32** dentro de los 4.500 ft. Geometría en `Helpers/TouchdownCloseupGeometry.cs` (puro, `TouchdownX = NaN`
  **prohíbe** pintar el toque fuera de encuadre). Estrena columna **`flights.runway_length_ft`** (nullable): los
  vuelos anteriores salen **sin** línea de pista y el closeup sigue funcionando. La barra de controles va en su
  propio panel acoplado, **no** en una celda compartida de la rejilla.
- **510/510** (458 + 37 del interruptor y la meteo + 15 del closeup). Idiomas simétricos (**431 claves**).
  Ventana de Settings a **920×590** (celda nueva en la columna derecha, comprobada celda por celda).

## [0.9.30] — 06/10/2026

### Changed

- **La zona de toma deja de ser ciega a la pista: los puntos siguen siendo 0/3/7, pero las rayas se
  calculan con la longitud.** Regla nueva (`Helpers/TouchdownZonePolicy.cs`, puro y con test):
  **0 puntos** hasta `max(1.500 ft, 15 % de la pista)` **con techo de 3.000 ft**; **3 puntos** hasta
  `min(3.000 ft, mitad de la pista)`; **7 puntos** por encima. **Sin dato de longitud → la regla de
  siempre (1.500 / 2.500)**, que es la regla de la casa: degradar sin datos, no puntuar a ciegas.
- **El porqué**: el punto de mira está a **1.000 ft** y la zona de toma se marca hasta los **3.000 ft**
  —o la mitad de la pista si es más corta—, así que el juicio **depende de la pista**. La regla anterior
  medía igual una pista de 2.400 m que una de 4.200: en pistas cortas **no cambia nada** (el suelo de
  1.500 ft protege el estándar) y en las largas se concede entre **150 y 650 ft**. El **techo de 3.000 ft
  no se negocia**: en una pista larga, tocar a 3.200 ft **sigue siendo 7 puntos**.
- **Medido antes de cambiarlo, con 32 aterrizajes reales** cruzados con la longitud real de su pista:
  **5 cambian de tramo y los cinco a mejor** (de 7 a 3 puntos) —SKCC 16, SKCL 02, MPTO 03R, SKRG 01 y
  SKBO 14R—, **20 puntos de penalización retirados** y **ninguno empeora**; los pies de exceso que se
  castigaban iban de **1.098 a 1.451 ft**. **5 casos son pocos para concluir**, así que la medición se
  repetirá cuando haya más vuelos.
- **Y ahora se ve**: la línea del aterrizaje dice **dónde tocó y en qué tramo cayó**
  (`🛬 PISTA 14R | TD: 2924 ft desde umbral | … | zona 0–1870 ft (3 pts)`), con el aviso expreso cuando
  **falta la longitud**, y durante la aproximación aparece el **punto de mira (1.000 ft)**.
- **Dato de NavData**: la longitud viene en **`length_ft`** (en pies). **No publica hoy ningún campo de
  zona de toma ni de punto de mira**, por eso se deducen; cuando lo hagan, la regla los leerá. En
  **SKVP 05** el servicio no publica la longitud de esa pista: ahí se aplica la regla anterior y la
  línea del aterrizaje lo dice.
- **El baremo (0/3/7), su clave `Score_CritTdz` y `PirepBuilder._critKeyMap` quedan intactos**: no hay
  criterio nuevo. Idiomas simétricos (**430 claves** cada uno). **458/458**.

## [0.9.29] — 06/10/2026

### Changed

- **El despacho de SimBrief lo monta el servidor: el cliente sólo abre su URL.** Hasta ahora el cliente construía
  la URL de SimBrief por su cuenta, con el problema de tener **dos copias** de los parámetros canónicos —de ahí
  salieron bugs como `fl` en centenas y `maps=detailed`—. Desde 0.9.29 el botón **PLAN IN SIMBRIEF** pide el
  despacho a phpVMS (`GET /api/flights/{id}/dispatch?aircraft_id=…`) y **abre `simbrief.url` tal cual**, sin
  añadir ni quitar un parámetro. La decisión está en `Helpers/SimbriefDispatchPolicy.cs` (puro, con **22 tests**):
  si el endpoint contesta, se usa **su** URL aunque el constructor local funcione.
- **El constructor local queda SÓLO como respaldo** (`SimbriefEnhancedService`), para servidores viejos o caídas:
  `404` **sin** `flight_not_found` (ruta no desplegada), `5xx`, timeout o red. Los **errores de negocio no caen al
  respaldo**, cada uno con su aviso en los dos idiomas (`401` clave, `404` el vuelo ya no existe, `422` falta el
  avión, `403` subflota no permitida).
- **Auditoría de lo que pedían**: `maps` era **`detailed`** y es **`detail`** — corregido; **`static_url` no existe**
  en SimBrief — eliminado; **`fl` no estaba mal** en nuestro constructor (los `/100` del repo son de presentación
  «FL330» para 33.000 ft, correctos) y ahora un test **prohíbe** un `fl` mal escalado; el **`extrarmk` propio ya
  no se envía** en el camino principal —el Item 18 lo pone el servidor, y sumar el nuestro daría dos— pero el
  **respaldo lo conserva**, porque contra un phpVMS viejo nadie más lo pone y el plan se quedaría sin Item 18.
- **Los `notes[]` y el `suggestion` del servidor se muestran tal cual**, con su color por `level` y su texto sin
  reescribir. Con `applicable: false` (charter/ferry) hay URL sin `pax`/`cargo`: no se pinta como error.
- **Verificado en vivo** contra el endpoint desplegado (vuelo real SKBG→SKCG): `fl=33000` **en pies**, `maps=detail`,
  Item 18 presente (`CS/VHOLAR IVAOVA/VHR OPR/VHR`), sugerido `pax=166`/`cargo=7991` y margen `+20,0 %`, y los
  cuatro errores ejercitados (`401`, `404`, `422`, `403`). **416/416**.

## [0.9.28] — 05/10/2026

### Fixed

- **`block_fuel` y `fuel_used` se enviaban en KILOGRAMOS y phpVMS los guarda en LIBRAS: el consumo quedaba
  2,20462 veces por debajo.** Lo destapó la aerolínea (Vholar) con 8 PIREPs: el valor de `pireps.fuel_used`
  **coincidía exactamente** con el total que **nuestro propio log** escribe como `Combustible: … kg`. La
  causa es nuestra y fue **por omisión**: del simulador (`0x126C`, `CurrentFuelLbs`) el cliente **convierte a
  kg para el piloto** —el log dice kg y son kg de verdad— y **enviaba ese mismo número**, sin declarar
  unidad, a una API cuya masa interna son libras.
- **Lo que lo cierra no es la etiqueta, es su contrato**: la respuesta de su propia API declara
  `"block_fuel":{"localUnit":"kg","internalUnit":"lbs"}`, su `config` fija `internal_units.fuel = 'lbs'` y
  `FuelCast::set()` **devuelve el número plano sin convertir** (su test lo fija: *«no conversion with plain
  numbers»*). Y el cruce interno lo confirma: **4444 kg × 2,20462 = 9797 lbs**, exactamente el `fuel` que
  enviábamos en las **posiciones** —que sí iba en libras—. Ese cruce es lo que convierte una coincidencia en
  una unidad demostrada.
- **Corregido** con la opción A: `block_fuel` (prefile y file) y `fuel_used` (file) salen **en libras**
  (`Helpers/PirepMassUnits.cs`, puro y con test, incluidos el caso real 4444→9797 y el contrafactual 4444 sin
  convertir = 2015,76). El **`fuel` de las posiciones no se toca** (ya iba en libras) y el **log sigue en kg**
  a propósito: es la cifra que entiende el piloto.
- **Pendiente, y es de su lado**: `zfw` no tiene unidad declarada —phpVMS lo declara `float` **sin cast**— y
  hoy enviamos el valor del OFP en kg. Hasta que la aerolínea diga en qué unidad lo espera, **no se toca**.
- **Aviso para su contabilidad**: los PIREPs ya registrados están 2,20462 por debajo; el arreglo aplica **de
  aquí en adelante**. La corrección del histórico es decisión suya. El precio del combustible **no** se toca.
- **394/394** (388 + 6).

## [0.9.27] — 03/10/2026

### Changed

- **La sección *NavData API* de Settings desaparece: fuera el campo de la URL y el de la clave.** Con la clave
  llegando en el sobre cifrado de phpVMS (0.9.25–0.9.26) los dos campos sobraban, y el de la clave era
  además una invitación a volver a poner ahí la clave vieja. La columna izquierda pasa de **14 a 12 filas**
  (ApiUrl · ApiKey · SimbriefUser · Airline · Language · *— SimBrief Dispatch —* · SimbriefUnits · SimbriefCI ·
  SimbriefRmk · *— NavData API —* · **NavData (resultado del test)** · `[REFRESH][TEST]`), rejilla
  **renumerada y comprobada celda por celda** instanciando el formulario real —que es como se detecta un
  rótulo tapado, no compilando— y **la ventana baja a 920×530** (`MinimumSize` 760×530): dos filas menos son
  70 px que ya no hay que pagar. El bloque del test se queda: el botón prueba la API **con la clave del sobre**.
- **Fuera el código que quedaba sin uso**: los dos `TextBox`, su carga y guardado, `NavDataKeyDetail()`, el
  `KeyId` del estado de la clave y el parámetro `urlOverride` de `TestApiAsync` (solo lo alimentaba el campo
  borrado). `AppConfig.NavDataApiUrl` se conserva: es el respaldo de la `url` del sobre y el destino del TEST.
- **Consecuencia asumida**: cambiar `navdata_api_url` vuelve a exigir editar el `.exe.config` a mano, como
  antes de v0.9.11. La URL vigente sigue viéndose, de sólo lectura, en la fila del test.
- Idiomas simétricos: **423 claves** cada uno (se quitan `NavData URL`, `NavDataKey` y
  `Stg_NavDataKeyFromEnvelope`). **388/388**.

## [0.9.26] — 03/10/2026

### Changed

- **La clave de NavData ya NO tiene respaldo en el `.config`: o viene en el sobre cifrado, o no hay clave.** El
  respaldo que dejamos en 0.9.25 era peligroso por dos motivos, y el segundo es el que decide: la clave del
  fichero es **la misma que se filtró** —así que el respaldo mantenía viva justo la que queremos enterrar— y,
  además, **enmascaraba el fallo**: si el sobre dejaba de llegar, el cliente seguía volando en silencio con la
  clave vieja y nadie se enteraba. Ahora `AppConfig.NavDataApiKeyEffective` sale **sólo** del estado del sobre
  (`NavDataKeyState.Key`) y la clave del `.config`, **si alguien la escribe, se ignora** (con test que lo fija).
  `navdata_api_key` **desaparece de `App.config` y de `App.Release.config`**; `navdata_api_url` se queda, y
  `vms_api_key` también, que es la que autentica la petición del sobre.
- **Si no hay clave, se dice.** Una sola línea en el log del vuelo: «⚠️ NavData: sin clave ({motivo}) — esta
  sesión vuela sin NavData», con el motivo separado (`Log_NavDataNoKey` + `ReasonKey`): falta de configuración,
  `401`, `503`, cifrado no soportado (GCM) o fallo de red. El vuelo sigue, sin los cuatro criterios de NavData,
  como cuando no había clave.
- **El campo de la clave en Settings pasa a ser de sólo lectura** y muestra el `key_id` del sobre (que no es
  secreto) o «(llega en el sobre cifrado de phpVMS)»: ya no se guarda ni cuenta como cambio. La URL sigue
  editable.
- **Verificado**: ninguna aparición del patrón de la clave en el árbol. Idiomas simétricos (**425 claves** cada
  uno). **388/388**.

## [0.9.25] — 02/10/2026

**Endurecido en la misma versión (respuesta de phpVMS del 03/10).** El defecto del servidor sigue siendo **GCM**, así que el cliente **manda siempre X-NavData-Cipher: aes-256-cbc-hmac-sha256** (ya lo hacía: NavDataKeyProvider), y si algún día llegara un sobre **GCM** se **rechaza con un aviso claro** antes de intentar abrirlo (NavDataCipher.IsSupportedCipher): la sesión queda sin NavData, **sin reintentos** y **el vuelo sigue** —con una línea visible en el log, clave nueva Log_NavDataCipherUnsupported en los dos idiomas—. **385/385**.

### Changed

- **La clave de NavData ya no viaja en el `.config`: la entrega phpVMS en un sobre cifrado.**
  La causa raíz, con su cifra: la `navdata_api_key` **estaba publicada** en el `.config` que los
  pilotos descargan del gestor de ficheros, así que cualquiera que se bajara el paquete la tenía
  —una **clave de 20 caracteres** con prefijo `vhr-`, sin fecha de caducidad—. Ahora el `.config`
  publicado la deja **vacía** y el cliente la pide a phpVMS (`GET {vms_api_url}/api/navdata` con
  **`X-API-KEY`** —el `Bearer` **no** vale: comprobado en vivo, 401—) en un sobre
  **HKDF-SHA256 + AES-256-CBC + HMAC-SHA256** (decisión: **CBC+HMAC** y **BCL pura**, sin
  BouncyCastle; GCM exigiría una dependencia nueva en un cliente que se distribuye a pilotos y no
  compensa). El sobre se abre **en memoria**, **una vez por sesión** —el límite de phpVMS es
  **30/min por piloto**—, se cachea hasta `expires_at` (entrega real medida: vigencia de **6 h**) y
  **nunca se escribe** en el `.config`, en los logs ni en la telemetría. Por orden del contrato, el
  **MAC se comprueba antes de descifrar** y con comparación en tiempo constante, así que un
  criptograma que no autentica **no llega a AES**. `503 navdata-not-configured`, `401` (clave
  inválida o piloto no `ACTIVE`) y `400 unsupported-cipher` son deterministas: dejan la sesión **sin
  NavData** —el vuelo sigue, sin scoring NavData, como hoy sin clave— y **no se reintentan en
  bucle**. Si cambia el `key_id` (rotación dentro del mismo AIRAC) se **purga la caché de NavData**
  antes de usarla; el `key_id` es lo único que se registra, porque identifica la clave sin revelarla.
- **La `url` del sobre se usa TAL CUAL**, como manda el contrato (phpVMS entrega la base
  **completa**, no el host); solo si el sobre no trae `url` (o viene vacía) se cae a la
  `navdata_api_url` del `.config`. Y **un aviso para phpVMS**: la entrega real devolvió
  `https://navdata.vholar.co` **sin `/api/v1`** —su setting está mal configurado—, así que el
  cliente, que no normaliza ni parchea por su cuenta, la usa verbatim y las llamadas fallarían;
  se les comunica para que lo ajusten.

### Tests

- **382/382**. Los tests que fijan este cambio: los **vectores oficiales del RFC 5869** (HKDF-SHA256
  Test Case 1 con salt e info, y Test Case 3 **sin salt ni info**, que es el que se rompe cuando
  alguien «simplifica» con `salt = new byte[0]`), el **round-trip** del sobre contra el contrato
  firmado, y el **rechazo**: un byte manipulado del **criptograma**, del **MAC** o del **IV** —el IV
  también está autenticado, `AAD || iv || ct`— falla **en el MAC**, antes de descifrar; una
  **`vms_api_key` ajena** no abre nada; y el ciclo de vida de la credencial (una petición por
  sesión, sin reintentos, con purga de caché por cambio de `key_id`).

## [0.9.24] — 01/10/2026

### Changed

- **El envío de la ruta propuesta queda APAGADO por defecto**, tras la opción
  `taxi_planned_observation_enabled` (`AppConfig.TaxiPlannedObservationEnabled`, `false` si falta o
  está mal escrita). **El motivo es suyo, no nuestro**: el validador de la ingesta de NavData
  **rechaza** el cuerpo que enviamos —falta **`stand`** (`missing_stand`) y **`route` es obligatorio
  con ≥2 calles** (`route_too_short`), y la propuesta **no** puede ir en `route`— y van a montar un
  almacén propio (`TaxiRoutePlanned`) con migración, avisándonos con la forma exacta. Hasta entonces
  cada vuelo guiado mandaba una petición condenada: no rompía nada, pero era ruido en su log y en el
  nuestro. Con el interruptor apagado **no se construye el cuerpo ni se llama al cliente HTTP** —no se
  sale a la red—, y el día que publiquen el almacén se enciende **sin recompilar**.
  La política es pura y con test (`TaxiPlannedObservationPolicy`): apagado no publica ni con una ruta
  perfecta, y encendido sigue exigiendo ruta encontrada y **≥2 puntos** de polilínea. **350/350**.

## [0.9.23] — 01/10/2026

### Added

- **El cliente publica su ruta PROPUESTA** (`POST /taxi-routes/observations`, con `planned: { text,
  runway, polyline[], dataset_version }`), **una vez por vuelo**, al abrir el popup y en segundo plano:
  es la línea base que NavData necesita para poder calcular su regla «no empeora», que hoy no es
  calculable porque el cliente no guardaba la propuesta. **La polilínea no existía**: `RouteSuggestion`
  sólo exponía texto y distancia, así que ahora construye los vértices del camino (`RouteSuggestion.Polyline`,
  sin cambiar ninguna firma) y `PolylineResampler` los reduce a **500 puntos** conservando primero y
  último si hiciera falta. Van como **`planned`**, nunca como `typed`/`traced`, que son las categorías
  del uso real: la ruta que el piloto escribe sigue yendo al campo `Taxi Route` del PIREP.
  **Un fallo del envío no puede tumbar el vuelo** (segundo plano, aviso en el log una sola vez).

### Changed

- **La traza de rodaje se manda cada 5 s cuando la guía está activa** (antes: el valor configurado,
  30 s). Es lo que hace medible la cobertura que NavData pre-registró: con 30 s salían 9–34 puntos
  por rodaje y la mediana se quedaba en **65,0 %** (mínima 22,2 %). **Con la guía apagada no cambia
  nada** — el valor configurado sigue mandando, para no multiplicar el tráfico de quien no la usa.
  **No era una puerta, eran tres**: además del intervalo, `PositionUpdateInterval` (fijo en 5 s) y el
  umbral de `HasSignificantChange` (0,0003° ≈ **33 m**, o sea 4–6 s a 15 kt) frenaban el envío; los
  tres los decide ahora `UpdateIntervalPolicy` (puro, con test), y cada uno es **una línea** de
  volver atrás. Se eligió **5 s y no 1 s** por el coste en phpVMS: a 1 Hz sería 30× el tráfico actual
  durante los vuelos guiados, y a 5 s ya se pasa de 9–34 puntos a una traza medible.
  **Sin verificar en vuelo real**: el endpoint de observaciones **no se ha llamado nunca** (crear una
  observación sintética está prohibido en este proyecto), así que si su esquema exige algún campo que
  no mandamos, se sabrá con el primer vuelo.

### Tests

- `PolylineResamplerTests`, `TaxiRouteObservationTests`, `TaxiPolylineTests` y `UpdateIntervalPolicyTests`
  (10): extremos intactos al recortar, cuerpo del POST, vértices del camino y los dos lados del intervalo
  (con guía 5 s; sin guía, el configurado — 15, 30 y 60 —, y sin dato el de siempre). **343/343**.
  Dato medido que queda fijado: en SKBO G74→A3 la polilínea da **2.126 m** contra los **1.869 m** de
  `DistanceM`, porque la fusión por proximidad de 45 m **no cobra los saltos de unión** — otro argumento
  para el `node_id`.

## [0.9.22] — 01/10/2026

### Fixed

- **La confianza del empalme llegaba al grafo como 1,0, así que el umbral de dos niveles estaba inerte.**
  `TelemetryCoordinator.TaxiSegments` armaba las aristas de los empalmes publicados **sin copiar**
  `j.Confidence`, y el valor por defecto de `TaxiGraph.Segment.Confidence` es **1,0**. Con eso,
  `ConfidenceFloor = 0.5` no filtraba nada: aristas tan flojas como `A1|B` (**0,30**) y `G|D`
  (**0,27**) — las dos que **cruzan pista** — entraban en la primera pasada como si fueran firmes.
  El mapeo pasa a ser la ayuda pura `TelemetryCoordinator.JoinToSegment`, que sí la copia, y
  `TaxiSegments` la usa: **una sola definición, no dos**.
- **Y el test que faltaba.** `TaxiConfidenceTests` ya probaba la regla construyendo **su propia** lista
  de segmentos con la confianza a mano, así que pasaba en verde mientras la ruta de producción estaba
  rota — el mismo patrón contra el que avisa la guía («el banco usa la regla, no una copia»).
  `JoinToSegment_CarriesTheJoinConfidence_SoTheTwoTierThresholdWorks` fija ahora que el empalme llega
  al grafo con **su** confianza: **0,30** cae al segundo nivel y **0,96** se queda en el primero.
  Lo señalaron los dos equipos a la vez: NavData lo llamó «el agujero más serio del hilo» y nuestro
  propio código lo confirmó. **318/318**.

## [0.9.21] — 01/10/2026

### Fixed

- **El rumbo de la pista se convierte a verdadero antes de compararlo con el del avión.** `rwy.Heading`
  es **magnético** y el rumbo que leemos de FSUIPC (`0x0580`) es **verdadero**, así que la comparación
  de 15° de `SelectApproachThreshold` —y las dos de dentro de `ProjectOnRunway`, que es la que decide
  **en qué pista está el avión**— arrastraba un sesgo igual a la variación local: inofensivo en
  Colombia (8,4°), pero **13,7° en Boston**, donde dejaba 1,3° de margen de los 15. El comentario del
  propio método afirmaba lo contrario («magnetic vs magnetic: la variación se cancela»).
  Nuevo campo `NavRunway.MagVar` (el `mag_var` de `/runways/`, publicado el 30/09/2026) y las tres
  comparaciones usan `rwy.Heading + rwy.MagVar`. **Sin dato (`MagVar = 0`) el comportamiento es el
  anterior**: degrada sin datos. La aritmética cierra con el vuelo real SKCG→KBOS: 33,4° magnético con
  `mag_var` −13,73 → **19,67° verdadero**, que es el rumbo del eje que marcaba el avión.

### Tests

- `ApproachThreshold_Kbos04R_WithItsMagVar_RecognisesTheFinalTwoDegreesOffAxis`, sobre el fixture real
  `KbosRwy04R()` que ya usaban los casos de Boston: a **2° del eje verdadero** la pista se reconoce
  **con** la variación, y **sin** ella el avión queda fuera de los 15° por el sesgo de 13,73°. **317/317**.

## [0.9.20] — 30/09/2026

### Fixed

- **La calle que el avión «pisa» se resuelve con el radio de pavimento, no con 300 m.** El resolutor de
  calle activa (`TaxiGraph.NearestName` vía `NavDataService.NearestTaxiway`) aceptaba cualquier segmento
  a menos de **300 m** y sólo después castigaba el rumbo, así que en el rodaje de LMML
  (`V15MObj3MxOdAZab`) el puesto —**64,2 m** de `F` y **262 m** de `T`, su primera calle— devolvía `F`:
  una calle por la que el avión **no** rodaba (64 × 2,5 = 160 < 262, gana con cualquier rumbo). La guía lo
  leía como «fuera de su ruta» y el piloto oyó **15 avisos** pidiéndole volver a calles del apron,
  mientras seguía la autorización de ATC que él mismo había escrito.
  Nuevo `TaxiGraph.OnTaxiwayM = 45` (mismo orden que `SnapM`): por encima de eso la respuesta es
  **«ninguna calle»**, que es la verdad —un puesto no está sobre la red de rodaje—. El advisor necesita
  una calle activa para decir `FUERA DE RUTA`, así que calla **por la razón correcta**, y un desvío real
  **sobre el pavimento** sigue avisando. Es el arreglo de la **causa**; la zona muerta de v0.9.19 queda
  como segunda red.
- `NearestName` gana un parámetro opcional `maxM` —por defecto el radio de 300 m—, así que ningún otro
  llamador cambia de comportamiento; el resolutor privado es el que pide el de pavimento. Dos tests
  nuevos con las distancias **reales** del caso: a 64 m devuelve `null` con el radio de pavimento y `F`
  con el de 300.

### Note

- **Revisado el efecto en `FindNextIntersection`**, que usa el mismo resolutor: **no necesita cambios**.
  Ya tenía la guarda (`string.IsNullOrEmpty(current) ? null : …`), así que fuera del pavimento devuelve
  `null` —su único llamador se queda sin dato y calla— en vez de calcular el «próximo cruce» desde una
  calle a 300 m por la que el avión no va, que era el comportamiento anterior. Es decir, el radio de
  pavimento **mejora** también esa ruta. Y en `FindHoldingPoint`, el nombre de la calle del punto de
  espera cae al sugerido cuando no hay calle activa; en el punto de espera el avión está sobre el
  pavimento, así que no cambia nada.
## [0.9.19] — 30/09/2026

### Fixed

- **`FUERA DE RUTA` ya no dispara al salir del puesto.** Un puesto no está sobre la red de calles: en el
  rodaje real de LMML (`V15MObj3MxOdAZab`, ruta escrita a mano `T J K L`) el avión arrancó a **64 m** de
  la calle más cercana y a **262 m** de la primera calle de su ruta, así que el aviso saltó en el primer
  sondeo y se re-armó cada 20 s: **15 avisos en cinco minutos** pidiéndole volver a calles del apron
  que no tenía que usar. Ahora no se avisa hasta que el avión ha estado **una vez dentro de su ruta**
  (`_wasOnRoute`), que es cuando «estar fuera» significa algo.
- **El aviso nombra la calle a la que hay que volver**, no la que el avión tiene debajo. Hasta esta
  versión el campo era `i.ActiveTaxiway`, así que «VUELVE A CALLE F» nombraba **la calle por la que iba
  el avión** — una orden incoherente — mientras el plan en vigor era otro. Ahora nombra la primera calle
  del plan; la `Key` sigue siendo la activa, que es lo que distingue una situación de otra.
- Los dos tests que fijaban el comportamiento anterior se han adaptado: arrancaban fuera de ruta sin
  haber estado nunca dentro, que no ocurre en un rodaje real. Con dos tests nuevos para las reglas de
  arriba. **Efecto medido en el vuelo que originó el cambio: 15 avisos → 0.**

### Documented

- **El hilo de conectividad con NavData, cerrado** (11 documentos en `Docs/`, indexados). De un rodaje
  ruidoso en LMML salieron **cinco bugs suyos** —los cuatro grupos de componentes, los contadores
  duplicados, `crosses_runway` mal clasificado, `gaps_published` sin publicar y la búsqueda limitada a
  600 nodos que ocultaba un hueco de **1,3 m** en LEMD— y **dos nuestros**, los de arriba. Verificado
  desde fuera: **7 de 7 aeropuertos con `components_after_joins: 1`** y uniones que faltan a 0.
- Queda apuntado, con el dato delante, que **`useNodeId` ya se puede encender**: su bloqueo («sin
  empalmes publicados deja aeropuertos sin ruta») ha desaparecido.
## [0.9.18] — 30/09/2026

### Changed

- **Las teselas del mapa las sirve el proxy de NavData**, no CARTO: los dos proveedores de calle piden
  `{navdata_api_url}tiles/{style}/{z}/{x}/{y}.png?key=…&origin_domain=…` y solo caen a CARTO directo si
  el proxy falla. El motivo está medido: **sin clave de CARTO no hay mapa, hay un cartel** —
  `dark_all/14/4736/8200.png` sin clave son 2.513 B que dicen «API KEY REQUIRED · carto.com/basemaps/apikey»,
  frente a los 1.203 B del mismo tile por el proxy—, y los pilotos no llevan clave de CARTO. El proxy
  deja de ser una comodidad: es lo único que hace funcionar el mapa en la distribución.
- La clave de NavData viaja **en la URL** porque GMap.NET pide las teselas por dentro
  (`GetTileImageUsingHttp`) y **no permite añadir cabeceras**; NavData admite esa forma **solo en esa
  ruta** (en el resto, sin cabecera, sigue dando 401). Lo que se registra va **enmascarado**
  (`CartoTileUrl.Mask`): la clave no puede acabar en un log.
- `CartoTileUrl` gana lo puro y con test: **`ProxyBase`** (deriva `…/api/v1` → `…/api/v1/tiles`, con
  `tile_proxy_url` opcional), **`ProxyTile`** y **`Mask`**; y los contadores **`ProxyFallbacks`** y
  **`PlaceholderTiles`** para contestarle a NavData con números. `PlaceholderTiles` cuenta exactamente
  lo mismo que su contador `placeholder`, desde el otro extremo: cruzarlos dice de qué lado está el
  problema.
- Los dos proveedores comparten **`CartoProxyProvider`**: la secuencia (proxy → CARTO → nada) vive en un
  solo sitio porque `GetTileImageUsingHttp` es `protected` y solo se puede llamar desde un tipo derivado.

### Note

- Después de actualizar, **borrar la caché del mapa** (menú de la bandeja): la caché de GMap.NET puede
  tener guardadas las teselas-cartel que servía CARTO antes de este cambio, y las seguiría pintando.

## [0.9.17] — 30/09/2026

Publicada después de **verificar contra el servicio real** el proxy de teselas de NavData (el hilo
completo está en `Docs/`).

### Added

- **La caché de teselas cumple la obligación de CARTO/NavData.** Las condiciones de las basemaps
  prohíben cachear en el dispositivo del piloto más de **30 días** y retener esa caché si se deja de
  usar el servicio. GMap.NET guarda las teselas en su caché de disco y **no lee las cabeceras HTTP**,
  así que el TTL se impone en el cliente: al abrir el mapa se borra lo que pase de 30 días, y el menú
  de la bandeja tiene **«Borrar caché del mapa»**. Sin eso, NavData cumplía su parte y nosotros no la
  nuestra.
- **Contador de teselas fallidas** (`CartoTileUrl.TileFailures`): las dos capturas que descartaban el
  error en silencio (`catch { return null; }`) ahora cuentan y dejan rastro. Es el número que NavData
  nos pidió para saber si el proxy cumple; hoy cuenta los fallos contra CARTO directo.
- **Cambiar la ruta de rodaje a mano** («Cambiar ruta de rodaje (ATC)» en el menú de la bandeja): el
  caso real es hacer pushback, poner el freno, **preparar el avión y solo entonces llamar** —la
  autorización de ATC puede llegar minutos después del fin del empuje y la ruta aceptada ahí queda
  vieja—. Se salta el «una vez por vuelo» y el filtro de «la ruta no cambió», recalcula desde la
  posición actual y manda lo que teclee el piloto (que en la base de rutas de NavData cuenta doble).

### Changed

- **El popup de ruta de rodaje ya no sale durante el pushback.** La luz de taxi se enciende antes o
  durante el empuje, y ahí el avión todavía lo lleva el remolque y el punto de inicio del rodaje no
  existe: el popup salía con el avión en el puesto y la ruta se calculaba desde ahí. Ahora la luz no
  abre el popup en fase `Pushback`, y los tres caminos —fin del empuje, luz con el avión libre, y
  `TaxiOut` para un puesto remoto— lo dejan **después** del pushback.
- **El destino del grafo es consciente del componente** (`RouteSuggestion.GoalMoved`): si el destino
  pedido no es alcanzable, se enruta al nodo alcanzable más cercano —el borde de plataforma— con tope
  de 500 m. En KMIA convierte «sin ruta» en `26 24 Q P U P M1` (seis calles) donde la fusión por
  proximidad proponía veintiocho. El Dijkstra ya sabía qué es alcanzable: no hizo falta unión-find.
- **Umbral de confianza de los empalmes en dos niveles** (`ConfidenceFloor` = 0,5): primero se intenta
  **sin** los empalmes dudosos y solo si con eso no hay ruta se repite con todos, marcándolo
  (`UsedLowConfidence`). En CYUL —cuyo único empalme tiene **0,14**— descartarlo a secas partiría el
  aeropuerto, y el test lo fija: sin él, con identidad por nodo, **no hay ruta**.
- **Se consumen `version`, `criterion_version`, `confidence`, `kind` y `stats`** de
  `/airport/{icao}/taxiway-joins/`; la caché de empalmes se invalidará con **los dos** tokens.

### Documented

- **Medición de calidad contra la traza real** (`TaxiRouteQualityTests`, 650 muestras de 36 vuelos):
  las dos políticas proponen la mitad de lo que el piloto rodó (**recall 0,494 / 0,488**) y la
  identidad por `node_id` propone menos ruido (**precisión 0,615** contra 0,560). 24 vuelos empatan.
- **Las cifras del corpus se corrigieron dos veces el mismo día** (el corte del rodaje se lee en los
  logs y no en las posiciones; y hay 25 empalmes publicados, no uno): 14 idénticas, 17 distintas,
  **0 solo con proximidad**, +329 m de media con ids → **el interruptor sigue apagado**.
- Documentos del hilo de teselas: `PEDIDO-NAVDATA-TILES.md` refinado, nuestras `RESPUESTA-`,
  `RESPUESTA2-` y `RESPUESTA3-`, y las suyas `RESPUESTA5/7/8/9-`, todas indexadas en el README.

- **El hilo de teselas con NavData queda cerrado** (12 documentos en `Docs/`): el proxy con `?key=` +
  `origin_domain`, `criterion_version`, el `401` del borde, `voyager` en la ruta correcta, y **una clave
  de aerolinea que estaba en claro en su log de accesos** (10 apariciones: `%(r)s` de gunicorn escribe el
  query string) — rotacion coordinada con **28 dias de gracia** y `expires_at = 2026-10-28` para que la
  vieja muera sola. Nuestra auditoria: la clave no esta en el arbol, ni en el historial, ni en los documentos.
- **`mag_var` ya esta publicado** (`/airport/{icao}/` y `/runways/`: -8,58 en SKBO, -13,73 en KBOS): se
  desbloquea la conversion de rumbo verdadero contra magnetico del apartado de rumbo, y con ella el margen
  completo de 15 grados en Boston, que hoy se queda en 1,3 grados.
- **Sin clave de CARTO no hay mapa, no una tesela con marca de agua** (medido el 30/09/2026):
  `dark_all/14/4736/8200.png` sin clave devuelve una imagen que dice `API KEY REQUIRED` (2.513 B)
  mientras el mismo tile por el proxy son 1.203 B de mapa real. Corrige lo que habiamos escrito en el
  hilo de NavData: la caida al tercer escalon **no** mantiene el mapa utilizable, asi que el proxy pasa a
  ser lo unico que hace que el mapa funcione en la distribucion (los pilotos no llevan clave de CARTO).
## [0.9.16] — 2026-09-29

### Fixed
- **Umbral de confianza de los empalmes, en dos niveles (29/09/2026, mismo día).** NavData publica
  `confidence` por empalme (0,45 × distancia + 0,35 × giro + 0,20 × nombre) y `version` y `stats` por
  aeropuerto: todo mapeado en `NavTaxiwayJoin`/`NavTaxiwayJoinsResponse` y expuesto por
  `NavDataClient` (`GetTaxiwayJoinsVersion`, `GetTaxiNetworkStats`), con `turn_deg` **nullable** porque
  el empalme curado del `K2` no lo trae. La regla vive en `TaxiGraph`: **primero se intenta sin los
  empalmes por debajo de 0,5 y solo si con eso no hay ruta se repite con todos**, marcando el
  resultado (`UsedLowConfidence`). El motivo está medido: en **CYUL** el **único** empalme tiene
  **0,14** de confianza y **68°** de giro —descartarlo a secas dejaría el aeropuerto partido, y el test
  lo fija: sin él **no hay ruta** con identidad por nodo—, mientras que el puente de SKBO viene con
  **0,88**. La medición del corpus **no cambia** con el umbral (14 idénticas / 17 distintas / 0 solo con
  proximidad / +329 m): el umbral solo muerde donde un empalme dudoso hacía trabajo, que es exactamente
  lo que se buscaba. `stats.components` queda además disponible para que el cliente sepa de su lado que
  una red está partida. **Pendiente**: persistir los empalmes para que `version` invalide caché de
  verdad —hoy viven en la caché de sesión y cada `PrefetchAirport` los sustituye enteros, así que no
  hay nada rancio que invalidar—; y los 5 vuelos que siguen sin ruta con ninguna política (SKCG×2,
  SKRG×2, SKLT), donde el borde de plataforma queda a más de 500 m y el caso es otro.

- **Destino consciente del componente: el arreglo que cierra el caso de KMIA (29/09/2026, mismo día).**
  NavData explicó que la red de KMIA **sí tiene la plataforma conexa** (2.728 nodos) y que lo que queda
  aparte son **16 muñones del eje de pista** modelados como caminos, que su criterio **rechaza unir con
  razón** (2,8 m de separación pero **giro de 179,6°**: serían dos muñones opuestos sobre el pavimento).
  El destino de nuestra ruta caía justo ahí. El arreglo es del lado del cliente y **el Dijkstra ya lo
  sabía**: si el destino no es alcanzable, se enruta al **nodo alcanzable más cercano** —el borde de
  plataforma— con tope de 500 m (más allá, el destino está mal, no desconectado) y se deja dicho en
  `RouteSuggestion.GoalMoved`/`GoalMovedM` para que el llamante lo registre. Medido en el corpus:
  **por primera vez no hay ningún vuelo donde una política encuentre ruta y la otra no** —31 con
  proximidad y **31** con ids, 14 idénticas y 17 distintas, **0 solo con proximidad** (antes 1)—. El
  interruptor sigue apagado: las de ids siguen **+329 m** de media (+15%). Y 5 vuelos siguen sin ruta
  con ninguna (2 de SKCG, 2 de SKRG, 1 de SKLT): ahí el borde de plataforma queda a más de 500 m, así
  que el caso es otro y está por diagnosticar.

- **Medición repetida con los empalmes ya publicados (29/09/2026, mismo día)**: NavData desplegó el
  criterio calculado y el fixture de redes pasó de **1 empalme a 25** (SKBO 14 —13 calculados + 1
  curado—, MMGL 2, SKSM 2, y 1 en CYUL, SEGU, SKBQ, SKCG, SKCL, SKLT y SKPE; KBOS y KMIA 0 porque el
  criterio los rechaza con razón: KBOS es **1 solo componente** y en KMIA el par más cercano está a
  2,8 m con giro de 179,6° **sobre el pavimento de pista**). Resultado: **14 idénticas, 16 distintas,
  1 solo con proximidad, 0 solo con ids, +307 m, cobertura 31 prox / 30 ids (+14%)**, y **MMGL pasa de «sin ruta» a «las dos
  idénticas»** — era el aeropuerto de 5 componentes, así que ahí el `component_bridge` ha hecho
  exactamente lo que prometía. **El interruptor sigue apagado**, pero el motivo ya está medido y no es
  lo que creíamos: el bloqueo **no son los empalmes**, es **el destino**: donde la ruta no sale con ids
  (KMIA) el punto de destino cae en el **componente de los muñones del eje de pista**. Eso sí lo
  arreglamos nosotros, y es la tarea siguiente: el destino tiene que estar en el componente del origen.

- **CORRECCIÓN de la medición del `node_id` publicada unas horas antes: el corpus estaba mal cortado,
  y con él la causa que le atribuí a la ruta de KMIA** (29/09/2026, el mismo día). Tres cosas:
  - **33 de los 37 vuelos no tienen fila de posición `TOF`**, así que el extractor —que cortaba el
    **Comprobado en los 37**: la línea `Status: TOF` **sí está en el log** de todos ellos (es el
    registro de la transición de fase, que el cliente escribe siempre); lo que no existe es una
    **fila de posición** con ese estado, porque las posiciones se muestrean y el instante del
    despegue cae entre dos (`INI` con 135 kt y `ICL` a 386 ft en el caso de KMIA). Y las dos
    fronteras —la línea de log y el primer `ICL`/`ENR` de las posiciones— **eligen la misma
    muestra**: 37 de 37, separación 0 m. Así que las cifras corregidas son firmes, y queda la
    regla para lo que venga: **la frontera de fase se lee en los logs, no en las posiciones**.
    rodaje de salida en el primer `TOF` y, si no había, tomaba el final de la lista— ponía como
    destino **el aeropuerto de llegada**, a mil kilómetros. La comparación de esos 33 no valía nada.
    El corte correcto es el primer `TOF`/`ICL`/`ENR`; en el producto, la línea de log de la fase.
    Corpus regenerado y medición repetida: **13 rutas idénticas, 16 distintas, 1 solo con proximidad
    y 0 solo con ids; +303 m de media (+14%)** (antes dije 14 / 15 / 1 / 0 y +349 m). El sentido no
    cambia —los ids pierden una ruta y alargan el resto— pero las cifras publicadas no eran válidas.
  - **La ruta monstruosa de KMIA no la causaba el destino**, como afirmé. Probado con el mismo código
    de la app: apuntando al **umbral** de Navigraph sale **exactamente** la ruta que el vuelo anunció
    en su log (28 calles, `TaxiSuggestionKmIaTests` la fija), y apuntando al **punto de espera** sale
    **la misma ruta más `L1`** — el acceso de la 08R está a **84 m** del umbral, así que para el grafo
    es el mismo sitio—. Las 24 calles de más son de la **topología** de KMIA: 3.138 segmentos y
    **cero empalmes curados publicados**. El cambio de destino sigue siendo correcto por otros motivos
    (SKBO y la calle `E`), pero **no arregla este caso**.
  - Y en el corpus corregido KMIA pasa a ser el caso más claro **contra** encender el interruptor: con
    `node_id`, desde el puesto G181 hasta la entrada de la 08R **no encuentra ninguna ruta**.

- **La medición del `node_id` está hecha, sobre el corpus real: 37 PIREPs, 8 pilotos, 14 aeropuertos.**
  Es lo que decide el interruptor del grafo, y ya no es una promesa:
  - **El corpus**: 37 PIREPs de vmsOpenACars en **8 pilotos** (ids 1, 10, 17, 25, 27, 34, 55, 76) y
    **14 aeropuertos** — incluidos KMIA (3.138 segmentos), KBOS (1.477) y CYUL (608), cinco veces SKBO—,
    con clientes de la 0.8.9 a la 0.9.16. Se descubrieron **barriendo ids con `?id=`**: `api/user` solo
    devuelve la propia cuenta, que es el error que ya nos había mordido tres veces.
  - **Los datos**, en `Fixtures/`: `taxi-corpus-2026-09-29.csv` (los 37 vuelos con el inicio y el último
    punto de rodaje antes del `TOF`, de su propia traza) y `taxi-networks-2026-09-29.csv` (las 13 redes
    con sus empalmes, 6.637 líneas). Sin red publicada solo SKYP, así que su vuelo no es medible.
  - **El banco**: `TaxiCorpusMeasurementTests` (4 tests), que corre las dos políticas sobre los mismos
    extremos reales y vuelca la tabla a `%TEMP%\\taxi_corpus_measurement.txt`.
  - **Los números** (36 vuelos medibles): ruta con la fusión por proximidad **30**, con `node_id` **29**;
    **14 idénticas y 15 distintas**; **1 solo con proximidad y NINGUNA solo con ids**; longitud media
    **2.328 m → 2.677 m (+349 m, +15%)**.
  - **La lectura, que es la decisión**: la fusión por proximidad **no es solo ruido** —puentea huecos
    reales del escenario, de ahí que un vuelo pierda ruta y quince se alarguen— y a la vez **inventa
    uniones**: con ids desaparecen idas y vueltas que la fusión creaba (`A4 E A4`, `B E B`,
    `R A D A E A`). El intercambio no es gratis en ninguna dirección, así que **el interruptor sigue
    apagado** y se enciende **con los empalmes curados delante**, no con una corazonada. Criterio de
    aceptación que sale de aquí: encender cuando la cobertura con ids iguale los 30 de hoy sin alargar
    las rutas.
  - Y un hallazgo colateral que cierra un punto viejo: **`VHR610 SKCG→KBOS` SÍ tiene PIREP** (piloto 76,
    cliente 0.9.2). El «ese vuelo no está acreditado» era **falso**, por mirar solo la lista propia.

- **CORRECCIÓN del mismo día: dos entradas de abajo eran falsas, y la primera por un arreglo nuestro**
  (29/09/2026, phpVMS comprobó las dos contra su base de datos):
  - **`type` SÍ significa algo**: `0` = FLIGHT_PATH (posiciones), `1` = ROUTE, `2` = LOG (mensajes y
    eventos). Nuestras filas `type = 2` **nunca se perdieron** —estaban guardadas— y lo que faltaba era
    un `GET` que las sirviera. Lo añadieron y **verificado desde aquí: 139 filas, todas `type = 2`**.
    Peor: **el remedio que aplicamos era el equivocado**. Pasar los avisos a `type = 0` los mete en la
    traza de vuelo —perfil de altitud, mapa y **nuestro propio banco de rodaje**—, que es exactamente lo
    que ellos advierten. Revertido: los avisos del RAAS van por **`POST /acars/logs`** (el servidor
    fuerza `type = 2`, así que el cliente no elige el tipo) y las líneas informativas del arranque
    vuelven a `type = 2` en `/acars/position`, que ahora sí se pueden leer.
  - **`fuel` sí se guardaba**: el valor estaba en la base (`fuel=222.20`); lo que fallaba era **la
    serialización** —el cast `App\Contracts\Unit` guarda el número en una propiedad protegida y el
    resource devolvía solo los nombres de unidad—. Corregido en `AcarsRoute`: `fuel` llega como
    `{"kg":100.79,"lbs":222.2}`. **Seguimos enviando libras** (su unidad interna) y el cliente no
    cambia.
  - Las **cuatro** filas de prueba de `Z12naE7Ox6pxVyde` las borraron ellos: el PIREP vuelve a **199
    posiciones y 139 logs**, sin ninguna fila con prefijo `RAAS:`.
  - Su documentación de la API (`api_vms.md`, con la tabla de tipos y el contrato de cada endpoint)
    queda copiada en `Docs/api_vms.md`: varias de las confusiones de esta sesión venían de no tenerla.


- **El grafo ya come del dato del escenario: `node_id`, empalmes curados y destino en el punto de
  espera.** Tres cambios en `Helpers/TaxiGraph.cs` y su entorno:
  - **`Segment` lleva los ids de sus dos extremos** (`start_node_id`/`end_node_id`, 52 bits) y el
    fixture del caso real se regeneró con ellos: **237 de 237 segmentos emparejados** contra la API en
    vivo, sin inventar ninguna fila.
  - **Los empalmes curados entran como aristas** (`NavTaxiwayJoin` + `GET /airport/{icao}/taxiway-joins/`,
    con caché por aeropuerto). Un empalme **ya es** una arista entre dos nodos con una calle, así que
    se convierte en un `Segment` más: es lo que puentea huecos que el escenario no modela —el
    `K2`→`K1` de la 14R son 76,0 m de plataforma sin ningún segmento— **sin devolver al grafo la
    heurística de proximidad**.
  - **El destino es el punto de espera de la pista, no su umbral** (`HoldShortSelector.AccessPointFor`):
    el umbral de `/runways/` es de **Navigraph** y la red de calles del **escenario de MSFS**, y
    mezclarlos metía **75 m** de error en SKBO 14L —los nodos MSFS más cercanos a ese umbral son de la
    calle `E`, que es la `E` fantasma del final de la ruta—. Sin punto publicado se mantiene el umbral:
    degrada sin dato, no se queda sin ruta.

- **La identidad por `node_id` está implementada y medida, pero DESACTIVADA a propósito** — y ese es
  el resultado de la medición que NavData pidió, no una tarea a medias. Sobre los 237 segmentos reales
  del escenario, el mismo caso `G74 → A3` de la 14L:

  | Identidad de nodos | Ruta que propone el grafo |
  |---|---|
  | Fusión por proximidad (hoy, por defecto) | `F E X A B5 A A3` |
  | `node_id` del escenario | **`E F E X A B5 A A3`** |

  **Añade una calle, no la acorta**, y el prefijo `E` no está explicado: o el nodo de arranque del
  puesto se resuelve de verdad en `E`, o quitar la fusión deja al descubierto una vuelta que la
  proximidad escondía. Activar eso sería cambiar una heurística por otra peor a ojos del piloto, así
  que el interruptor (`useNodeIds`) queda **apagado** y `TaxiRouteCaseTests` **mide las dos variantes**
  para que el día que se entienda el `E` la decisión sea con la cifra delante. Con la lección de los
  **567 pares de nodos con id distinto a menos de 45 m**: el cambio afecta a cientos de sitios y puede
  desconectar rutas que hoy funcionan, así que la decisión se toma con la medición sobre las **39
  trazas reales**, no con este caso.

- **Añadido para phpVMS** (`Docs/ANADIDO-PHPVMS-CIERRE-2026-09-29.md`): el `type = 2` que no se sirve
  y el `fuel` que sigue sin persistirse, con la petición y la respuesta exactas para reproducirlo.

- **Las líneas de log del cliente se enviaban con `type = 2`, y el servidor las aceptaba sin
  servirlas: eran invisibles.** Probado contra su API el 29/09/2026: una posición con `type = 2`
  recibe `{"message":"1 positions added"}` y **no aparece** en `/acars/position`; con **`type = 0`**
  sí aparece (es el tipo de las filas `CHK`, que siempre se han visto). Es decir: los avisos del RAAS
  recién añadidos **y las cinco líneas informativas del arranque** —versión, CPU, GPU, OS, AIRAC— se
  guardaban donde nadie podía leerlas, justo lo contrario de «auditable desde el PIREP». Corregido en
  `FlightManager.LogRaasCallout` y en el batch `SCH` de `MainViewModel`. Lo encontró la prueba en
  vivo, no la lectura del código: los dos envíos devolvían `200`.

- **`fuel` por posición sigue sin persistirse en su lado** (matiz a lo que anunció su cierre): una
  posición nueva con `fuel: 222.2` se acepta y se sirve, pero su objeto `fuel` vuelve solo con las
  unidades (`{localUnit:"kg", internalUnit:"lbs", responseUnits:[…]}`) y **sin valor**, igual que el
  campo `distance` cuando va vacío. Se les reporta con la petición exacta. Nosotros ya lo enviábamos
  (en libras) desde antes de su cambio en `$fillable`.

- **El PIREP ya lleva la pista y la ruta de rodaje, y los avisos del RAAS dejan de vivir solo en el
  log del piloto** (las tres tareas acordadas con phpVMS). Nuevo `Helpers/PirepFields.cs` (puro, con
  test): arma el diccionario `fields` con **el nombre del campo, no el slug** —la API guarda la clave
  como nombre y deriva el slug con `str_slug()`, así que mandar `departure-runway` haría que el PIREP
  pintara el slug—, **omite los campos sin valor** (para que el envío posterior de la ruta no borre
  con `""` la pista que ya iba en el prefile) y **conserva las calles y el orden** de la ruta del
  piloto, que es la fuente buena de la observación. Al **prefilear** se mandan `Departure Runway` y
  `Arrival Runway` del OFP; al **confirmar la ruta en el popup**,
  `FlightManager.SendTaxiRouteFields` manda `Taxi Route` con el texto tal cual lo tecleó el piloto; y
  cada aviso del RAAS se registra en el PIREP con el prefijo **`RAAS:`** (`LogRaasCallout`), que es lo
  que phpVMS pidió para distinguirlo de las filas `CHK` —hasta ahora solo existían en el fichero local
  del piloto, así que no eran auditables desde fuera—. Los dos envíos van en segundo plano y con el
  `pirepId` capturado, para no bloquear ni al popup ni al hilo de telemetría. `PirepFieldsTests`
  (6 tests) fija los nombres y usa el caso real de SKBO (`14L`, ruta `F E M A A3`).

- **Corrección de una afirmación nuestra: el `fuel` por posición YA se enviaba.** Dijimos a phpVMS que
  no lo mandábamos y era **falso**: se comprobó grepeando solo `ApiService`, cuando la posición se arma
  en `TelemetryCoordinator.PrepareTelemetry` (`fuel = Math.Round(e.FuelLbs, 1)`, del dato de FSUIPC, en
  **libras** —su unidad interna—). Por eso su columna estaba a 0 filas: **no era nuestro silencio, era
  su `$fillable`**, y su arreglo activa datos que llevábamos enviando sin que se guardaran. Queda
  pendiente confirmar con ellos que esperan el valor en libras (su respuesta anuncia `localUnit=kg` en
  la lectura). Lección: antes de afirmar que «no enviamos algo», buscarlo en todo el proyecto y no en
  el fichero donde se espera encontrarlo.

- **Los datos de prueba de phpVMS quedan acordados, con tres tareas nuestras y una receta verificada.**
  Su cierre (29/09/2026) confirma: los campos `Departure Runway`, `Arrival Runway` y `Taxi Route` **ya
  existen** en `pirep_fields` y salen vacíos en todo PIREP ACARS hasta que los enviemos (es normal, no
  un error); **`fuel` por posición activado** en `$fillable` (0 filas hoy porque no lo mandamos); y el
  **backfill de `source_name` aplicado** — 5.718 `CrewSystem/import`, 227 `manual`, **0 vacíos**—, así
  que ya se excluye con `?source_name=vmsOpenACars` y sin inferir nada. Verificado desde nuestro lado,
  incluido que en `fields` hay que mandar el **nombre** y no el slug, y que la receta del corpus
  (`?id=<piloto>&source_name=vmsOpenACars&limit=1000`) responde en 0,4 s mientras que **un `limit`
  grande sin filtro devuelve 503** — el filtro es lo que reduce el conjunto. Queda pendiente nuestro:
  enviar los tres campos, el `fuel` y los avisos del RAAS por `acars/logs` con prefijo propio.

- **La fase de una posición ACARS va en `status`, no en `phase` — y `state` es la moderación, no el
  estado del vuelo.** Lo aclaró el equipo de phpVMS (29/09/2026) al revisar nuestro pedido de datos de
  prueba, y las dos cosas nos habían hecho medir mal: **`acars.phase` está vacía en el 100% de las
  21.494 filas** del servidor (la fase llega en `status`, códigos `INI`/`BST`/`PBT`/`TXI`/`TOF`/…), y
  **`pireps.state` es el estado de moderación** (`0 IN_PROGRESS … 2 ACCEPTED … 6 REJECTED`), no
  «llegado». Consecuencia de nuestro error: dimos por hecho que **solo un vuelo** tenía posiciones de
  rodaje, cuando hay **39 PIREPs con rodaje en 18 aeropuertos y 8 pilotos** desde la 0.8.10. El
  cliente ya leía el campo correcto (`AcarsPosition.status`, verificado: no hay bug), pero **la
  medición era nuestra y estaba mal**; la receta para reconstruir el corpus (filtro por productor,
  `?id=` por piloto, `limit` sin tope) va en `Docs/RESPUESTA-PHPVMS-PRUEBAS-2026-09-29.md`.

- **El `score` que faltaba en 13 de 20 PIREPs no era un fallo del cliente**: son los que no produce
  vmsOpenACars (`source_name` vacío; el marcador fiable de telemetría es `acars.source = vmsOp`). Se
  retira la pregunta y se pide en su lugar que los históricos se etiqueten (`CrewSystem/import`,
  `manual`).

- **El grafo apunta a una coordenada de una fuente y la red de rodadura es de otra: medido, y explica
  la calle de más del final de la ruta.** NavData documentó (29/09/2026) que **no mezclan fuentes**:
  `/runways/`, `/ils/`, `/approaches/`, `/sids/`, `/stars/` salen de **Navigraph** (AIRAC) y
  `/taxiways/`, `/holdshort/`, `/parkings/`, `/spots/` del **escenario de MSFS**; y los dos umbrales
  **no son el mismo punto** —mediana **33 m** en SKBO, **59 m** en LEMD con **máximo 163 m** (`18R`),
  3 m en KJFK—. Nosotros **cruzamos** las dos: `TaxiGraph` enruta hasta `rwy.ThresholdLat/Lon` (de
  `/runways/`, Navigraph) sobre una red que es MSFS. Medido en SKBO 14L: el umbral de Navigraph está a
  **75 m** del punto de espera de acceso (MSFS), y **los nodos MSFS más cercanos a ese umbral son de
  la calle `E` (30 y 43 m)**, con `A1`/`A2`/`A3` a 75 m. **Eso es la `E` de más** de `F E X A B5 A A3
  E`: no es una calle que ATC diga, es dónde cae el umbral de Navigraph cuando se pega a la red de
  MSFS. La corrección que sale de aquí: **enrutar al punto de espera de la pista de destino** (misma
  fuente que la red, lo que dice ATC y lo que la base de conocimiento guarda como `entry_taxiway`), no
  al umbral.

- **Los empalmes curados ya están publicados y con la arista, no el punto medio**:
  `GET /airport/{icao}/taxiway-joins/` → `{node_a, node_b, taxiway, gap_m, lat_a/lon_a, lat_b/lon_b,
  note, source: "curated"}` y `invalid[]` para los que apunten a nodos que ya no existen. Verificado en
  vivo el primero: el `K2`→`K1` de la 14R de SKBO, **76,0 m**, con los dos ids. Es lo que hace que un
  avión que entre por `K2` pueda resolverse (`K2` → empalme → `K1` → punto de espera) y lo que convierte
  en correcto el arreglo pendiente de nombrar la calle solo si es una de las del nodo. Y NavData
  confirma que **la base de conocimiento no se ve afectada por el cambio de grafo**: guarda secuencias
  de calles, no caminos de nodos.

- **Nuestro número de nodos reproducido por ellos, y aclarado el conjunto de referencia**: con lo que
  publica `/taxiways/` son **515 nodos y 567 pares de nodos distintos a menos de 45 m** —coincide
  exacto con lo nuestro—; sólo `T`/`PT` da 470 y 535; todos los tipos con `P` da 579 y 652. Es decir:
  la fusión por proximidad estaba **uniendo nodos que el escenario dice que son distintos**, en
  cientos de sitios.

- **La calle `V` del punto de espera de la 14R ya no se publica: era un muñón de entrada.** NavData la
  retiró el 29/09/2026 tras revisar la carta de Navigraph: `V` es **un único segmento de 54 m** que va
  del eje de la pista al punto de espera —el pavimento entre la raya y la pista—, con un nombre que el
  autor del escenario puso y las cartas no rotulan (misma clase: `B13`, `B8`, `H4`, `J1`). El punto de
  la 14R pasa de `taxiways: ["K1","V"]` a **`["K1"]`**; verificado en vivo, y **los recuentos no
  cambian** (26 puntos, 6/1/11/8, 25+1). El test del inventario comprueba además que no quede ninguna
  `V` en un `taxiways`, para que un retorno de ese muñón lo delate.

- **El dataset del escenario está incompleto y el umbral de 45 m no lo arreglaba: medido antes de
  tocarlo.** NavData revisó la entrada de la 14R con la carta delante: **`K2` es perpendicular a la
  pista y desemboca en `K1`**, pero **el escenario no las une** —el nodo interior de `K2` está a
  **76 m** del de `K1` y no hay segmento de ningún tipo que los conecte; lo que la carta dibuja como
  pavimento de plataforma no está modelado—. Eso explica la parada de 135 s del rodaje real: fue a
  ~120–145 m del umbral, donde la entrada por `K2` lo pide, no «antes de la raya». Medido en SKBO
  desde nuestro lado: **515 nodos** con id, **100 extremos sueltos**, distancia al nodo más cercano
  mediana **35,3 m** (p75 51,1 · p90 73,8 · máx 144,4) y **36 huecos entre 45 y 200 m** que no une
  ningún segmento. Y el dato que decide el trabajo pendiente: **567 pares de nodos con id distinto a
  menos de 45 m** — eso es lo que la fusión por proximidad **inventa** hoy, así que pasar a `node_id`
  cambia el grafo mucho más que «quitar un umbral»: hay que medir el caso `G74 → A3` y el rodaje real
  antes y después. NavData ofrece publicar esos empalmes como **conocimiento curado** en vez de
  deducirlos por proximidad, que es la opción coherente con todo lo demás: lo que no está en el dato,
  lo pone el conocimiento.

- **La base de conocimiento de rutas de rodaje está en producción y vacía** (verificado: los tres
  endpoints coinciden en cero). Al leerla encontramos **dos incoherencias entre endpoints** —la
  consulta por par (`?stand=&runway=`) devolvía `total: 0` y sin alternativas mientras la lista del
  aeropuerto publicaba 3 observaciones de `F E M A A3`, con `taxiway-stats` también en cero— y
  NavData las localizó y arregló: eran **sus propias filas de prueba**, borradas, y la **caché de
  24 h no se invalidaba con un borrado por `shell`**. Ahora cualquier escritura invalida la caché del
  aeropuerto. **Corrección de una lectura nuestra**: esas 3 observaciones **no** eran «el caso ya en
  la base» —era el dato de prueba de su verificación—; la primera observación real será la del
  mantenedor. Sin datos, la respuesta es `200` con `customary: null` (SKBO y SKCG, nunca 503) y el
  endpoint de ingesta existe (`405` a un `GET`). **No se envían observaciones sintéticas** para
  cruzar el umbral: un `support: 5` que no son cinco vuelos no vale nada.

- **`K1`/`V` confirmado como el único punto de espera de la 14R**, con sus cifras reproducidas al
  metro: **58,4 m del umbral**, +48 m a lo largo del eje y −34 m lateral (11 m fuera del borde del
  pavimento). Los puntos que publicaba la geometría a `4.7117`–`4.7125` **no eran nodos de espera**
  del escenario (misma clase de falso positivo que el `E` de 40 m de la 14L). Y explica el banco de
  pruebas: la parada de 135 s fue **65–170 m antes** del `HSND`, así que no había «ESPERA» que dar
  entonces; la que sale es posterior, ya a menos de 40 m. El escenario y la traza real cuentan la
  misma historia.

- **Re-verificado tras el despliegue en paralelo de NavData**: el inventario que fijan nuestros tests
  no se movió —26 puntos / 6 · 1 · 11 · 8, 25 `hold_short` + 1 `ils_hold_short`, 569 segmentos, 515
  nodos, `node_id` máximo `4492977946105596`—, así que los datos de `HoldShortSelectorTests` y del
  banco de pruebas siguen siendo los reales.

- **El filtro del punto de espera por pista de destino tiene que usar `runway_names`, no
  `runway_name`** (NavData, 29/09/2026). Un punto de espera a mitad de pista no es «de 14L» ni «de
  32R»: es de la pista **14L/32R**, y hay puntos etiquetados `32L` cuya pareja es `["14R","32L"]`
  —están en la franja que se va a usar yendo a la 14R—. Filtrando por la etiqueta se **descartaban
  por error**; con la pareja entran. `HoldShortSelector.ServesRunway` lo resuelve y cae a
  `runway_name` solo si la lista no viene.

- **NavData cambió la fuente de los puntos de espera: de geometría a los tipos de nodo del
  escenario** (`HSND`/`IHSND`), y con ella **la lista de SKBO**: 26 puntos (antes 35), **6 de la 14L**
  (antes 14, de los que 12 eran nodos de las paralelas), **1 de la 14R** (antes 5), 11 de la 32L, 8 de
  la 32R, 25 `hold_short` + 1 `ils_hold_short`. El nodo de 40 m del eje con calle `E` **ya no sale**
  —el escenario no lo marca como punto de espera—. Verificado en vivo y **fijado en un test de
  inventario** para que un cambio de fuente vuelva a delatarse. `NavHoldShort` mapea ya
  `runway_names` y `type`.

- **El banco de pruebas del rodaje real cambió de secuencia de avisos, y las dos diferencias tienen
  la misma causa: la sobre-generación se comía avisos correctos.** Con los puntos del escenario, el
  rodaje del `MNjR664PBAr25RbD` pasa de `TurnAhead · HoldShortApproaching · HoldShortStop ·
  HoldShortStop · RouteComplete` a **`TurnAhead · TurnNow · HoldShortApproaching · HoldShortStop ·
  RouteComplete`**: ahora **sí** se anuncia el giro —a las 22:08:19 el avión estaba a menos de 200 m
  de un nodo de la paralela y yendo hacia él, así que el aviso de punto de espera le ganaba el turno—
  y el episodio del hold-short es uno en vez de dos. Siguen siendo cinco avisos, sin ruido. Además el
  banco ahora usa **`HoldShortSelector` (el código que se publica)**, no una copia de la regla sin
  filtro de pista, que es lo que impide que este defecto vuelva a pasar desapercibido.

- **`node_id` de los extremos de `/taxiways/` mapeado** (`long?`). NavData lo corrigió a **52 bits**
  (`4492977946105596` de máximo en SKBO, 515 nodos): cabe en `long`, en `ulong` y es entero seguro en
  JavaScript. Cambió respecto a los 64 bits sin signo del primer despliegue, así que los ids de una
  caché vieja no valen. **Todavía no lo usa el grafo**: es el paso siguiente, y es lo que permite
  borrar el umbral de 45 m (afectaba a **318 de los 569 segmentos** de SKBO, el 56%).

- **El aviso de punto de espera podía nombrar una pista que no se iba a entrar** (histórico, y el
  filtro que lo evita). Con los puntos geométricos, NavData publicaba **14 para la 14L** y, medidos
  por distancia perpendicular al eje, solo **2** eran accesos reales —`E` a 40 m y el cruce
  `A1/A2/A3/E` a 74 m—; los otros **12 eran nodos de las paralelas `A`, `A1`, `A2` y `L`, a 139–254 m
  del eje**. El RAAS avisa del punto más cercano dentro de 200 m **que el avión tenga por delante**, y
  rodando *sobre* esas paralelas la distancia avión→punto es de metros y el rumbo apunta a ellos:
  yendo a la 14R (a 1,5 km) el piloto oía «espera antes de pista **14L**». La pista de destino que el
  piloto declara filtra los puntos (`Helpers/HoldShortSelector.cs`, puro, con tests sobre los puntos
  reales); sin pista declarada **no se filtra**, para no silenciar un aviso legítimo. El conjunto ya no
  tiene ruido —NavData lo cambió por los tipos de nodo del escenario, ver arriba—, así que el filtro
  queda como red de seguridad: sigue haciendo falta cuando el avión rueda en paralelo.

- **El nombre del punto de espera salía de un muestreo geométrico.** Desde el 29/09/2026 NavData
  publica `taxiway` (sugerida: la más perpendicular a la pista) y `taxiways` (todas las calles del
  nodo). Se usa **la lista**: el aviso nombra la calle por la que llega el avión **si está en el
  nodo** —en el cruce de la 14L, llegando por `A3`, dice `A3` y no el `A2` que sugiere NavData—, y si
  no está, cae a la sugerida y, sin datos, al muestreo de siempre. El nodo que el piloto llama «A3»
  es un cruce real de cuatro calles: los cuatro nombres son ciertos.

- **El mapa no mostraba el crédito de sus fuentes: cumplimiento de las condiciones de CARTO y ESRI.**
  Lo exigen los términos de las basemaps —«CARTO and OpenStreetMap must be credited on every map»— y
  el cliente **no mostraba ningún crédito** (verificado: no había un solo rótulo de atribución en
  `MapForm`). Ahora **cada proveedor publica el suyo** en el campo `Copyright` que GMap.NET define
  para esto —`© OpenStreetMap contributors · © CARTO` para los dos estilos de CARTO y
  `© Esri, Maxar, Earthstar Geographics` para el satélite— y el mapa lo pinta en un rótulo en su
  **esquina inferior derecha**, que se repinta al cambiar de proveedor en el combo y al
  apagar/encender la capa de teselas.

  Dos detalles deliberados: el rótulo es **transparente al ratón** (`AttributionLabel` responde
  `HTTRANSPARENT` al test de impacto), porque un `Label` normal se habría comido los clics de esa
  esquina y el mapa habría dejado de arrastrarse desde ahí; y `MapAttribution.For` **nunca devuelve
  texto vacío** —si un proveedor no publicase crédito, acredita a las tres fuentes, que es el lado
  seguro: acreditar de más no incumple, de menos sí—. `MapAttributionTests` (4 tests) impide que un
  proveedor del combo pueda quedarse sin crédito, así que añadir uno nuevo al mapa obliga a darle el
  suyo.

- **Los espacios aéreos se vaciaban en silencio: respuesta al aviso de NavData del 29/09/2026** —
  el equipo de NavData avisó de seis cambios en producción, y la verificación contra el servicio en
  vivo reprodujo los seis (`SBGR` a `117.7`, EDDF con 8 pistas, `radius_nm = 54`, L602 con 64
  tramos `backward`, SKBO con 2 `advisory`, `EDFJ` como más cercano a 500 nm). De los seis, **cinco
  nos eran indiferentes** —no leemos `parkings[].heading`, ni `ils_freq_mhz` sin comprobar `null`,
  ni `airway.direction`, ni `has_vertical_angle`, y el 404 de `approach-airport` ya se trataba como
  «sin resultado»— y **uno nos rompía**: `/airspaces/` pasó a devolver **503** (con `Retry-After`)
  cuando OpenAIP no responde y no hay caché, y nuestro cliente hacía `if (!IsSuccessStatusCode)
  return null` → lista vacía → el mismo camino que «aquí no hay espacios aéreos», **pisando además**
  los que ya tenía cargados. Es exactamente el falso «cielo vacío durante 2,5 meses» que ellos
  describen, y desde nuestro lado era indistinguible.

  Medido en vivo ese día, en la ruta real **SKCG→KBOS** (1.931 nm) con 16 muestras: **12 puntos
  devuelven 503** y sólo 4 responden 200 —los de la zona de Cartagena, que es la que el servidor
  tiene en caché—; KBOS devolvió 503 en tres intentos seguidos con `Retry-After: 300`.

  Correcciones: «no pude preguntar» (`Unavailable`) deja de confundirse con «aquí no hay nada» y no
  pisa lo cargado; se respeta `Retry-After` **por punto** —un bloqueo global habría dejado sin pedir
  los otros 15 puntos de la ruta—; una respuesta `partial` se marca y **no** se cachea a disco 7
  días; se lee el `radius_nm` que declara el servidor en vez de suponer 200 nm; y la cobertura deja
  de ser 3 puntos (origen, destino y a veces el medio) para **muestrear el arco** cada `0.75 × radio`
  con tope de 16 peticiones, interpolando sobre la esfera. El log ya no dice «0 espacios aéreos»
  cuando lo que pasó es que el servidor no contestó.

  Nuevo `Helpers/AirspaceRouteSampler.cs` (puro, 7 tests con el SKCG→KBOS real): reparto uniforme,
  ausencia de huecos con 200 nm de radio, y que el punto medio del arco se separa **12,9 nm** del
  promedio en línea recta —lo justo para cambiar qué espacios entran en el borde de la cobertura de
  54 nm—. La respuesta a NavData, con las tres preguntas que nos hacen, está en
  `Docs/RESPUESTA-NAVDATA-2026-09-29.md`: **les confirmamos que enviamos rumbo verdadero** (con la
  evidencia de nuestros registros: 3° en SKCG con verdadero 2,31 y magnético 10,8) y les pedimos
  radio configurable y ≥200 nm, o el `mag_var` del aeropuerto en la respuesta.

  **Resuelto por NavData el mismo día** (confirmación en `Docs/CONFIRMACION-NAVDATA-2026-09-29.md`).
  El diagnóstico que les pasamos les sirvió: el origen era que su servidor recibía **429
  intermitentes de Cloudflare** desde `api.core.openaip.net`, así que sólo respondían las celdas en
  caché. Lo sustituyeron por un **índice propio desde los bulk exports por país** (129 países, 31.930
  espacios, sin rate limit), y el radio vuelve a **200 nm garantizados**. Verificado en vivo:

  | Punto de la ruta SKCG→KBOS | Antes | Ahora |
  |---|---|---|
  | 10.4424, -75.5130 (SKCG) | 11 espacios | **21** (CO, VE) |
  | 12.5737, -75.2735 | 0 | **17** (CO, CW, VE) |
  | 18.9662, -74.5275 | 0 | **2** (CW, US) |
  | 31.7400, -72.8260 | 0 | **5** (US) |
  | 42.3630, -71.0064 (KBOS) | 503, 503, 503 | **417** (CA, US) |

  Recorriendo la ruta con los 24 puntos del muestreo: **24/24 consultas OK**, `source=local` en todas
  y **613 espacios aéreos** en la unión (antes 11 con el servicio caído).

  Adaptado el cliente a los campos nuevos de la respuesta: **`source`** y **`countries`** se pintan
  en el log de la ruta —un corredor servido por `openaip_api` o con un país ausente es un hueco que
  ellos pueden cerrar, y nos lo ofrecieron—, **`capped`** avisa de que la cobertura real es menor que
  el radio nominal, y el tope de muestreo sube de 16 a **24 puntos** para cubrir sin huecos con el
  radio reducido de las zonas densas (medido en Londres: `capped`, 91 nm en vez de 200 — con 16
  puntos habría saltos de 129 nm).

  Y **el pendiente del rumbo queda cerrado**: `GetNearestApproachAirportAsync` envía
  `heading_reference=true`, así que el servidor convierte nuestro rumbo **verdadero** con el
  `mag_var` de cada aeropuerto candidato antes de compararlo con sus rumbos magnéticos. Medido en el
  caso de SKCG: `heading_diff_deg` baja de **7,8° a 0,7°** y el `score` de 0,235 a **0,164**. El
  `mag_var` del aeropuerto elegido llega además en la respuesta, para cuando queramos corregir las
  comparaciones locales (la pista del destino), que hoy siguen siendo verdadero contra magnético.

- **Los mapas de CARTO salían con la marca de agua «API key required»** — reportado por el
  mantenedor: CARTO retiró el acceso sin clave a `basemaps.cartocdn.com`, así que las teselas siguen
  llegando pero **marcadas**. El formato lo documenta CARTO y es el mismo endpoint de siempre con un
  parámetro de consulta: `…/{z}/{x}/{y}.png?key=YOUR_KEY`, con clave gratuita (sin cuenta) en
  `carto.com/basemaps/apikey/` —5 millones de teselas al mes para uso no comercial—.

  Nuevo `Helpers/CartoTileUrl.cs` (puro, con test) y clave `carto_api_key` en `App.config` (local) y
  `App.Release.config` (vacía: la decide quien distribuye). Los dos proveedores de CARTO la añaden a
  su URL; el de ESRI no la necesita. Sin clave configurada nada se rompe: el mapa se ve, con la
  marca de agua.

  **Trampa de las apps de escritorio, documentada en el código y en el `App.config`**: si la clave se
  crea **con restricciones de web**, CARTO responde **403** y el mapa sale en blanco, porque un
  cliente de escritorio no envía la cabecera `Referer`. La clave debe crearse sin esa restricción; si
  se quiere restringir, hay que fijar además `GMapProvider.RefererUrl` (esta versión de GMap.NET lo
  tiene) al dominio autorizado.

  **Y la segunda mitad, reportada después por el mantenedor: «el Dark ya aparece bien, pero el
  Street sigue requiriendo api key».** No era CARTO ni el cableado —los dos estilos devuelven la
  misma marca sin clave, verificado descargando las teselas— sino **la caché de GMap.NET**. El `Id`
  del provider **es la clave de caché**: el constructor de `GMapProvider` calcula
  `DbId = Abs(BitConverter.ToInt32(SHA1(Id.ToByteArray()), 0))` (leído en el IL de
  `GMap.NET.Core.dll`) y `PureImageCache.GetImageFromCache/PutImageToCache` reciben ese `int`. Como
  GMap **no vuelve a pedir una tesela que ya tiene en disco**, todo lo cacheado antes de configurar
  la clave se quedaba con la marca de agua y el proveedor parecía seguir roto.

  Medido en la caché real (`%LOCALAPPDATA%\GMap.NET\TileDBv5\en\Data.gmdb`): el cubo de Street es
  `DbId 2108911682` y contenía una tesela de `light_all` de **exactamente 2049 B** —el mismo tamaño
  byte a byte que una tesela descargada sin clave—, cacheada en mayo; las de hoy son mapa real.
  Cambiados los dos `Guid`, los cubos pasan a `591066992` (Street) y `333360744` (Dark), que no
  existen en la caché: **se estrena namespace y se invalidan las teselas marcadas en todos los
  pilotos sin pedirles que borren nada**. Regla para el futuro: si cambia el esquema de URL de un
  provider, hay que cambiar también su `Guid`, o los pilotos seguirán viendo las teselas viejas.

- **Falso «AIRCRAFT MISMATCH» al arrancar un vuelo** — reportado por el mantenedor con un PMDG
  777-200LR en MSFS 2024: «el acars lo detecta como B777 … me dice que el simulador reporta B777 y
  el OFP es un B77L». La comparación era de **igualdad exacta** (`simType == planType`) y no podía
  funcionar: el simulador entrega el **modelo ATC** —`atc_model` del `aircraft.cfg`, leído del
  offset `0x0618` de FSUIPC, con `ExtractIcaoFromTitle` como respaldo—, que es un código de
  **familia** (`B777`, `B737`, `B747`, `B787`), mientras que SimBrief publica el **designador ICAO
  de tipo**, que es de **variante** (`B77L`, `B77W`, `B738`, `B748`, `B789`).

  Nuevo `Helpers/AircraftTypeMatch.cs` (puro, con su test), con **dos niveles** —usar el dato más
  preciso que haya y degradar solo cuando falte—:

  1. **Variante exacta si se puede resolver.** El simulador también publica el modelo completo
     —`AircraftModel` (`0x0B26`) y el *title* (`0x3D00`, el que se pinta como «✈️ Aeronave»)—, y
     ahí está la variante: el mantenedor lo confirmó en su propio log, `✈️ Aeronave: 777-200LR` con
     `📋 ICAO: B777`. `ResolveVariant` resuelve el **designador ICAO de variante** desde esas
     cadenas (`777-200LR` → `B77L`, `737 MAX 8` → `B38M`, `A320neo` → `A20N`; tabla ordenada de más
     específico a más genérico, para que `777-200LR` gane a `777-200` y `737-800` a `737-8`). Si el
     OFP también trae un designador de variante, se comparan **exactos**: un plan de 777-300ER
     (`B77W`) en un 777-200LR (`B77L`) **sí avisa** —son aviones distintos, con consumo distinto—,
     que es lo que pidió el mantenedor: «no hacer válido cualquier 777 para planes de diferentes
     versiones de 777».
  2. **Familia cuando falta la variante.** Si el addon solo publica el código de familia (`B777`) o
     su modelo no está en la tabla, se comparan los **tres primeros caracteres** (`B77` cubre
     B772/B773/B77L/B77W/B778/B779 y el `B777` del simulador; `B73` cubre 737-700/800/900; `A32`
     cubre A319/A320/A321). Es lo que evita el falso positivo reportado, y la tabla incompleta
     nunca produce un aviso equivocado: cae aquí. Un avión de otra familia —A320 contra B738, B77L
     contra A333, B772 contra B38M— **sigue avisando** en los dos niveles.

  Cuando se acepta por familia (no por variante) se registra una línea informativa en vez del aviso
  rojo (`Log_AircraftVariant`: «Variante de aeronave — Sim: B777 / OFP: B77L (misma familia, OK)»),
  en el arranque del vuelo y también en el advisory al cargar el plan. El diálogo de discrepancia
  ahora distingue los dos casos en su texto —«otra versión de la misma familia» frente a «otro
  avión»— y muestra la variante resuelta: `Simulator: B77W (B777)`. Sin dato (`????`, vacío) no hay
  nada que avisar, como el resto de filtros.

- **El log llamaba «pintura» al modelo del avión** — segundo hallazgo del mismo reporte: el
  mantenedor seguía viendo «🎨 Pintura: 777» con su 777-200LR. `FsuipcService.GetAircraftLivery`
  partía el título (`777-200LR`) por espacios y guiones y, si no reconocía ninguna aerolínea,
  devolvía **cualquier token de 3–4 caracteres en mayúsculas**; su lista de exclusión tenía `B777`
  pero no `777`, así que el modelo salía como pintura.

  La regla se movió a `Helpers/AircraftLivery.cs` (puro, con test) y ahora es **una sola**: una
  pintura no lleva dígitos (`AAL`, `SAS`, `VHR` sí; `777`, `200LR`, `B738`, `A20N` son el avión).
  Si el título solo dice el modelo, ya no se pinta esa línea: **no se inventa una pintura**.

- **La pintura, evaluada y descartada: no se escanea el disco del piloto.** Tercera vuelta del
  mismo hilo. El mantenedor veía la pintura en el simulador (`Vholar (N673VH)`, y adjuntó su
  `livery.cfg`: `[FLTSIM] atc_id = N673VH` + `[GENERAL] ui_variation = Vholar (N673VH)`) y preguntó
  si se podía detectar.

  Se implementó y **se retiró en el mismo cambio**, por decisión suya: «no quiero que escanee mi
  carpeta de community. Si no se puede por FSUIPC, prefiero no tener esa exactitud». El simulador no
  publica el nombre de la pintura por FSUIPC, así que la única vía era leer la matrícula
  (`0x3138`) y buscar su `livery.cfg`/`aircraft.cfg` recorriendo la carpeta de paquetes
  (`InstalledPackagesPath`) del simulador. **No se hace**: el ACARS no recorre el disco del piloto
  para un dato cosmético.

  Queda, eso sí, lo que sí arregló ese hilo: el detector de pintura por título ya no confunde el
  modelo con la pintura, y si el título no dice ninguna, la línea no se pinta. **Límite conocido**:
  un avión cuyo título solo publica el modelo (un PMDG 777 dice `777-200LR`) no muestra pintura, y
  se acepta: es preferible no tener el dato a escanear el disco.

- **El log enseña el tipo real, no solo el modelo ATC** — para que el log diga lo mismo que decide
  la validación contra el OFP, la línea `📋 ICAO:` pasa a mostrar la **variante resuelta** con el
  modelo ATC entre paréntesis cuando se puede resolver del modelo/título:

  ```
  ✈️ Aeronave: 777-200LR
  📋 ICAO: B77L  (modelo ATC: B777)
  ```

  Nueva clave `Log_IcaoResolved`; si no hay variante que resolver, la línea queda como estaba
  (`📋 ICAO: B777`).

- **El popup de confirmación se comía sus propios botones** — el mismo reporte: en la ventana de
  `AIRCRAFT MISMATCH` el mensaje quedaba **encima** de los botones y el NO era inalcanzable. Causa:
  `EcamDialog` construía el mensaje con `Location` absoluta y `AutoSize` dentro del panel de
  contenido, mientras los botones iban en un `FlowLayoutPanel` con `Dock.Bottom`; el `Label`, que
  se añadía **antes** (índice 0 del z-order, o sea pintado el último), crecía hacia abajo sobre la
  fila de botones. El aviso de discrepancia son ~10 líneas —el de «vuelos activos» es aún más
  largo— y en una ventana de alto fijo no cabía.

  Ahora el mensaje vive en un panel propio con `AutoScroll` y `Dock.Fill`, y los botones en
  `Dock.Bottom`: los dos se reparten el panel y **no pueden solaparse** por mucho que crezca el
  texto; si aun así no cupiera, el mensaje se desplaza. Además la ventana **se ajusta al texto**
  (`FitToMessage`: alto del título + mensaje ya envuelto al ancho disponible + fila de botones,
  recortado contra el área de trabajo de la pantalla).

### Verificación

- Build **Debug** y **Release** en verde; suite completa **290/290** (42 tests nuevos).
- `HoldShortSelectorTests` (7 tests): con los **26 puntos reales que publica `/holdshort/`** tras pasar
  NavData a los tipos de nodo del escenario (copiados en vivo, 29/09/2026). Fija el **inventario**
  —26 / 6 de la 14L / 1 de la 14R / 11 de la 32L / 8 de la 32R, 25 `hold_short` + 1 `ils_hold_short`, y
  que el nodo de 40 m del eje con calle `E` ya no existe—, que el filtro por pista se pregunta a
  **`runway_names`** (un punto etiquetado `32L` sirve para la 14R porque su pareja es `14R/32L`), que
  yendo a la 14L gana el cruce junto al umbral con la posición y el rumbo de la traza real de `A3`,
  que yendo a la 14R no se selecciona un punto de la franja 14L/32R, que con el punto **detrás** no se
  avisa y con el mismo punto delante sí, la regla del nombre —llegando por `A3` dice `A3`, y si la
  calle del avión no toca el nodo usa la sugerida de NavData (`A1` hoy) y no un vecino— y que sin
  nombres publicados se conserva el muestreo geométrico.
- `TaxiRouteCaseTests` (5 tests): el caso real **G74 → punto de espera A3 de la 14L en SKBO**,
  montado como fixture (`Fixtures/SKBO-taxi-2026-09-29.csv`, 237 segmentos de NavData de las calles
  que intervienen, **con precisión completa a propósito**: ese nudo del apron se decide al centímetro
  entre rutas casi empatadas, y redondear a 6 decimales cambia la ruta que elige el grafo). Fija lo
  que el grafo propone hoy, lo que propone sin `X`, sin `B5` y sin las dos, y que **ninguna** de esas
  variantes da la ruta del piloto; más la coherencia del propio fixture (que sus calles existan y que
  el hold-short «A3» siga cayendo en el extremo de la calle `A3`).
- `AircraftTypeMatchTests` (8 tests): los cinco pares reales de modelo ATC contra tipo ICAO
  (`B777`/`B77L`, `B777`/`B77W`, `B737`/`B738`, `B747`/`B748`, `B787`/`B789`), con el caso reportado
  primero; la resolución de variante desde las cadenas que publica el simulador (`777-200LR`,
  `737 MAX 8`, `A320neo`, títulos con ruido como `PMDG 777-200LR British Airways`); que **dos
  versiones del mismo 777 ya no se dan por buenas** (B77W contra B77L, B772 contra B77L, B39M
  contra B738, A20N contra A320); que sin variante a la vista se cae a la familia sin falso
  positivo; y que **sigue rechazando** otro avión (A320/B738, B77L/A333, B738/AT76, B772/B38M).
- `EcamDialogTests` (2 tests): con el mensaje real de discrepancia, el panel del mensaje no invade
  el de botones, los botones caben en la ventana y el texto entra sin desplazarse; y un aviso de
  una línea no agranda la ventana. Es el primer test del proyecto que mide un formulario WinForms
  (por eso el proyecto de tests referencia `System.Windows.Forms` y `System.Drawing`).
- `AircraftLiveryTests` (3 tests): el título real del mantenedor (`777-200LR`) ya **no** produce
  pintura, los títulos con aerolínea sí (`PMDG 777-200LR British Airways` → `British`) y un código
  de pintura alfabético se conserva (`B738 AAL` → `AAL`).
- `CartoTileUrlTests` (4 tests): la API key de CARTO va como parámetro `key`, se recorta antes de
  usarla, no duplica la consulta si la URL ya la trae, y **sin clave se devuelve la URL intacta** —el
  mapa se ve con la marca de agua, no se rompe—.
- `AirspaceRouteSamplerTests` (8 tests) con el **SKCG→KBOS real** (1.931 nm): puntos equiespaciados
  sobre el arco (slerp), sin huecos con 200 nm de radio, sin huecos **con el radio reducido a 91 nm de
  las zonas densas** (`capped`, medido en Londres), comportamiento degenerado (mismo punto, radio 0) y
  que el punto medio del arco se separa **12,9 nm** del promedio en línea recta.
- `MapAttributionTests` (5 tests): cada proveedor del combo publica su crédito, los de CARTO acreditan
  las dos fuentes que exigen sus condiciones, el respaldo nunca deja el rótulo vacío, y el rótulo
  **atraviesa el test de impacto del ratón** (`HTTRANSPARENT`), que es lo que evita que la esquina
  inferior derecha del mapa deje de arrastrarse.
- **Verificado contra los servicios en vivo**, no solo en tests:
  - **NavData**: reproducidos los seis puntos de su aviso (`SBGR` 117.7, EDDF con 8 pistas, L602 con
    64 tramos `backward`, SKBO con 2 `advisory`, `EDFJ` como más cercano a 500 nm, `radius_nm`); el
    503 de espacios aéreos medido **antes y después** (12 de 16 muestras caídas → **24/24 OK y 613
    espacios** en la unión de la ruta, antes 11); y el rumbo verdadero, con `heading_diff_deg` bajando
    de 7,8° a **0,7°**.
  - **CARTO**: que los dos estilos exigen clave (descargando las teselas y mirándolas, no deduciéndolo)
    y que el `Id` del proveedor **es** la clave de caché, leído en el IL de `GMap.NET.Core.dll` y
    comprobado contra la caché real (`%LOCALAPPDATA%\GMap.NET\TileDBv5\Data.gmdb`).
- `es.json` y `en.json`: **419 claves cada uno**, simétricos (sin claves nuevas en este ciclo).
- Versión **0.9.16** en los tres atributos de `AssemblyInfo` y en el proyecto de tests;
  `ProductVersion=0.9.16` en el binario Release.
- **No verificado**: en vuelo, el aviso con un OFP de otra familia, el popup con un texto más largo
  que el reportado y los avisos de RAAS con voz (la geometría del diálogo y la secuencia de avisos sí
  están medidas por tests); y en pantalla, el **aspecto** del rótulo del crédito —su colocación, su
  repintado al cambiar de proveedor y su transparencia al ratón están medidos, el contraste no—.

### Notas

- **SimConnect y datarefs de X-Plane: evaluado y descartado — se sigue con FSUIPC/XUIPC.**
  Planteado por el mantenedor al hilo de la identificación de la aeronave («es un buen punto de
  partida para iniciar una migración hacia simconnect… entiendo que es más completo») y cerrado por
  él mismo: «mejor dejémoslo quieto, seguimos con fsuipc». El análisis queda en
  `Docs/architecture.md` → "Capa de telemetría", con el balance por simulador y los disparadores que
  reabrirían la decisión. Lo que pesó: se gana sobre todo **lo operativo** (los pilotos de MSFS y de
  X-Plane no tendrían que instalar FSUIPC7 ni XUIPC, y se dejaría de esperar a que un tercero
  reaccione a cada parche del simulador) y se arriesga la **fidelidad de datos en aviones
  complejos**, porque el estado de sistemas de un PMDG o un Fenix vive en **LVars** que SimConnect a
  secas no lee —lo hace FSUIPC7 con un módulo WASM dentro del simulador—. Sin cambios de código.

- **El caso G74 → A3 de la 14L (SKBO), medido y archivado como fixture.** El mantenedor —que vuela
  ese aeropuerto— corrigió la ruta que propone el grafo: la normal es **`F E M A A3`**, `X` «no es
  ruta» y a `B5` «no se entra para continuar». Medido con el grafo del cliente sobre los taxiways
  reales: propone `F E X A B5 A A3` (1.869 m), sin `X` va por `F E M A B5 A A3` (1.930 m), y sin `B5`
  o sin las dos por `F E M S A A3` (2.051 m) — **ninguna de las cuatro variantes da la ruta del
  piloto**, así que no es cuestión de afinar el optimizador. `B5` está bien formada (sus dos extremos
  caen exactos sobre `A` y sobre un cruce `A`/`S`) y ahorra metros: el Dijkstra la usa porque **nada
  en el dataset dice que no se entra**. Eso es lo que solo saben los pilotos, y es la razón de ser de
  la base de rutas reales; el caso queda como fixture para que esa base tenga contra qué validarse.

  **La base la mantiene NavData, no el cliente**: el pedido está escrito en
  `Docs/PEDIDO-NAVDATA-RUTAS-TAXI.md` — observaciones de los pilotos (el texto que escriben en el
  popup, `source: typed`, sin identidad ni traza), agregación y moderación de su lado, dos lecturas
  (ruta acostumbrada y estadísticas de uso por calle) y los tres campos aditivos que hacen falta
  (nombre de la calle en el hold-short, `node_id` en los extremos de `/taxiways/`, cruces de pista).
  **Nada de una base local por piloto**: en el cliente solo la caché de la respuesta y el fixture de
  test.

- **Proxy de teselas de CARTO en NavData: propuesto, pendiente de una respuesta de CARTO.** Para que
  la clave del mapa deje de viajar a cada piloto y la cuota **se divida** por el número de pilotos en
  vez de multiplicarse, se pidió a NavData un endpoint que sirva las teselas con caché; el pedido
  completo —con `style` en lista blanca para no acabar siendo un proxy abierto y validación de
  `z/x/y`— está en `Docs/PEDIDO-NAVDATA-TILES.md`. **No se ha implementado nada**: antes hay que
  confirmar con CARTO que sus términos permiten cachear y reservir las teselas, y el cliente tendría
  que caer a CARTO directo si NavData no responde, para no cambiar una dependencia por un punto único
  de fallo.

- **Correspondencia con NavData archivada.** El aviso de cambios del 29/09/2026, nuestra respuesta y
  la confirmación de su arreglo quedan versionados en `Docs/RESPUESTA-NAVDATA-2026-09-29.md` y
  `Docs/CONFIRMACION-NAVDATA-2026-09-29.md`: sirven de acta de lo acordado (rumbo verdadero,
  cobertura, campos nuevos de la respuesta) y de punto de partida si alguna de esas piezas se mueve.

---

## [0.9.15] — 2026-09-24

### Added

- **La ruta de rodaje se vuelve a proponer después del pushback** — inquietud del mantenedor:
  «la guía sugerida debería volver a aparecer después del pushback, dado que de acuerdo al spot
  asignado el punto inicial de rodaje puede cambiar». El popup puede salir **dos veces por vuelo**:
  la primera al encender la luz de taxi o al entrar en TaxiOut, y la segunda ya en el punto de
  inicio del rodaje —al **poner el freno de parqueo en fase `Pushback`** (el fin del empuje, con el
  avión parado y las manos libres) o, si no hubo pushback, **al entrar en TaxiOut**—.

  No sale a ciegas: se recalcula la propuesta desde la posición actual y **solo se vuelve a
  preguntar si el grafo cambia de idea** (`TaxiRoutePlan.SameRoute`, comparando ya normalizado).
  Medido con el rodaje real del `MNjR664PBAr25RbD`: desde el puesto G49 y desde el fin de su
  pushback la propuesta es la misma (`C P G N H M K K2 K1`), así que ahí no aparece nada; el
  segundo aviso existe para los casos en que sí cambia. Y el recálculo se hace **en el punto de
  inicio**, no rodando: desde el primer `TXI` —ya en la calle B9— el grafo propone
  `B9 C P G N H M K K2 K1`, que manda volver a `C`.

  El popup que vuelve lo dice en su texto (`Raas_RepromptHint`), y el log anota
  «🎙️ Nuevo punto de rodaje: ruta recalculada desde la posición actual».

- **«RECALCULAR» usa la posición del momento**, no la que había cuando se abrió el popup: si el
  piloto cambia de pista después del pushback, la ruta se propone desde donde está ahora.

### Fixed

- **`FUERA DE RUTA, VUELVE A CALLE B` saltaba 8 veces en un rodaje en el que el piloto iba
  perfectamente** — hallazgo del banco de pruebas `RaasReplayTests` (pedido del mantenedor:
  «con los datos del pirep, haz un test y muéstrame los mensajes que saldrían en el rodaje,
  desde el pushback hasta el takeoff roll»). La ruta que sugiere el grafo es la **más corta
  geométricamente** —`C P G N H M K K2 K1`, 4 010 m— y ATC dio otra: el piloto hizo `C B9 B M K
  K1 V`. En cuanto el avión se salió de la propuesta, el aviso salió **cada 30 s** entre
  21:56:18 y 21:59:18 mientras rodaba por la calle B hacia la misma pista.

  El aviso ahora se gana: hace falta estar fuera de ruta **15 s seguidos** (`OffRoutePersistSec`)
  **sin acercarse** a la pista al menos 50 m (`OffRouteProgressM`) desde lo más cerca que se haya
  estado en ese episodio. La distancia recta al umbral de la pista elegida entra en el motor como
  un hecho más (`RaasAdvisor.Inputs.DistanceToRunwayM`, resuelto una vez al empezar la guía en
  `TelemetryCoordinator.ResolveRunwayThreshold`), y **sin dato el aviso se decide solo por
  insistencia** — degradar sin datos, no bloquear por suposición, como el resto de filtros.

  Es la regla correcta para lo que el aviso quiere decir: «te has perdido», no «no has tomado la
  calle que yo habría tomado». Rodando hacia la pista por otra calle el aviso calla; yendo hacia
  otro sitio o dando vueltas, sigue avisando.

- **`RUTA DE RODAJE COMPLETA` se anunciaba antes de entrar en pista** — se disparaba al agotar la
  lista de calles, o sea en el último cruce: en el rodaje real salió a las **22:09:19**, tres
  minutos antes del `ENTRANDO PISTA 14R por CALLE V` (22:12:32), y otra vez a las 22:12:19.
  Ahora significa lo que dice —**el avión está dentro de la pista**— y se anuncia **una sola vez
  por guía** (el despegue entero transcurre con el avión en pista, y con el antirrebote de 20 s se
  habría repetido en cada sondeo).

### Verificación

- Build **Debug** y **Release** en verde; suite completa **248/248** (5 tests nuevos).
- El **puesto remoto sin pushback ya estaba cubierto** y no hizo falta heurística nueva: la máquina
  de fases pasa de `Boarding` a `TaxiOut` por movimiento sostenido
  (`FlightPhaseStateMachine`, `GroundSpeed > 5 kt` durante 2 s), sin exigir pushback, beacon ni
  motores estabilizados. Ese es el disparador del segundo aviso en ese caso, y la regla del cambio
  de ruta lo deja callado cuando la propuesta es la misma.
- `Reprompt_AfterPushback_OnlyWhenTheNewStartPointChangesTheRoute` fija las cuatro posiciones
  reales del vuelo (puesto, fin del pushback, arranque del rodaje y primer `TXI`) con la ruta que
  propone el grafo desde cada una, y `SameRoute_IgnoresHowThePilotWroteIt` cubre la comparación
  normalizada.
- `RaasReplayTests` reproduce el rodaje real del `MNjR664PBAr25RbD` (569 segmentos de SKBO, 35
  hold-shorts, 4 pistas, las **72 líneas `SCH` del log completo** y las 42 posiciones entre el
  pushback y el takeoff roll) contra el mismo `Evaluate` que corre la app a 1 Hz, y ahora **exige**
  los dos arreglos sobre esos datos: ningún `FUERA DE RUTA` en todo el rodaje, y `RUTA DE RODAJE
  COMPLETA` una sola vez y **después** de entrar en la pista. Además fija la **secuencia completa**
  de avisos —cinco, en orden: giro a la K2, `APROXIMANDO`, `ESPERA`, `ESPERA` al reanudar y
  `RUTA COMPLETA`—, para que cualquier regla futura que añada ruido rompa el test. El volcado queda
  en `%TEMP%\raas_replay_MNjR664.txt`.
- `RaasTests` añade los casos del motor puro: fuera de ruta sin insistencia, fuera de ruta
  acercándose a la pista (el caso real), fuera de ruta sin acercarse, y `RUTA COMPLETA` solo en
  pista y una sola vez.
- Lo que **no cambia**: los avisos de hold-short siguen saliendo a 150 m y 40 m (`APROXIMANDO
  PISTA 14R` 22:08:19, `ESPERA ANTES DE PISTA 14R` 22:08:49, con el freno real puesto 14 s después
  y 135 s parado) y la guía de giro sigue anunciando el cruce (`CALLE K2 A LA DERECHA EN 220
  METROS`).
- **No verificado en vuelo**: los dos arreglos están probados contra la traza real y con el motor
  puro, no en una sesión de simulador.

---

## [0.9.14] — 2026-09-24

### Added

- **RAAS: avisos de rodaje y guía giro a giro** — pedido del mantenedor («una forma más didáctica
  e inmersiva de rodar, tipo RAAS»), con voz SAPI en esta primera versión. Sale un **popup de
  rodaje** al encender la **luz de taxi** o al entrar en **TaxiOut** —lo que ocurra antes, una vez
  por vuelo— donde el piloto elige la **pista del aeropuerto** (por defecto la del OFP,
  `SimbriefPlan.OriginRunway`) y revisa la **ruta sugerida**, escrita con las calles separadas por
  espacios y **editable** (la sugerencia es la más corta por el grafo, no la que ha dado ATC).

  Avisos (log + OSD + voz), con el formato de un RAAS real:

  | Aviso | Cuándo |
  |---|---|
  | `APROXIMANDO PISTA 14R` | a ≤150 m de un hold-short **yendo hacia él**, GS ≥ 2 kt |
  | `ESPERA ANTES DE PISTA 14R` | a ≤40 m |
  | `CALLE M A LA DERECHA EN 120 METROS` | a ≤250 m del cruce con la siguiente calle de la ruta |
  | `GIRA AHORA A LA DERECHA EN CALLE M` | a ≤60 m |
  | `FUERA DE RUTA, VUELVE A CALLE B` | la calle actual no está en la ruta |
  | `RUTA DE RODAJE COMPLETA` | sin waypoints pendientes |

  Cada aviso se dice **una vez por situación**, con 20 s de enfriamiento y re-armado al terminar la
  situación: el log de rodaje actual repetía `CALLE B, Próximo a C` varias veces por minuto, y eso
  en voz es inservible.

- **`Helpers/TaxiGraph.cs`** (nuevo, puro) — el aeropuerto como grafo: extremos de segmento a ≤45 m
  son un nodo, cada segmento una arista, y un Dijkstra hasta el umbral de la pista da la secuencia
  de calles. Resuelve también el cruce entre dos calles (para la distancia al giro) y el **lado**
  del giro a partir de los dos rumbos.

- **`Helpers/RaasAdvisor.cs`** (nuevo, puro y con estado) — `TaxiRoutePlan` (parsea lo que el piloto
  escribe de verdad: espacios, comas, flechas, `via`; colapsa nombres repetidos seguidos),
  `ResolveGuidance` (en qué punto de la ruta va, próxima calle, distancia al cruce y lado) y el
  motor de avisos con su antirrebote. El instante entra por parámetro: sin reloj propio, para poder
  probarlo.

- **`Services/RaasVoice.cs`** (nuevo) — voz por **SAPI** (`System.Speech`, que va con .NET
  Framework: nada que distribuir). Cola FIFO en un hilo propio, así que **el hilo de telemetría
  nunca se bloquea esperando a que termine de hablar**; volumen propio; intenta la voz del idioma de
  la aplicación y, si no hay ninguna instalada, **degrada en silencio** diciéndolo una vez en el log.

- **`UI/Forms/TaxiRouteForm.cs`** (nuevo) — el popup: pista, ruta editable, botón `RECALCULAR`
  (recalcula por grafo al cambiar de pista), casillas de RAAS y voz, volumen con prueba hablada, y
  `EMPEZAR GUÍA` / `AHORA NO`.

### Fixed

- **NullReferenceException al arrancar** («Error inicializando servicios: Object reference not set
  to an instance of an object») — reportado por el mantenedor al lanzar la depuración. La
  suscripción al nuevo evento del RAAS se puso dentro de `SubscribeToEvents()`, que
  `MainViewModel` llama en la **línea 107**, mientras que el coordinador `_tc` se crea en la
  **110**: la suscripción dereferenciaba un `_tc` todavía nulo y la excepción caía en el `try`
  del arranque. Movida a después de `_tc.WireEvents()`, con un comentario en el propio código
  avisando del orden, que es el que ya seguían las demás suscripciones al coordinador.

- **El aviso de hold-short nunca sonaba en un rodaje real** — encontrado al reproducir el rodaje del
  PIREP `MNjR664PBAr25RbD` (SKBO→MMGL). `NavDataService.FindHoldingPoint` filtraba por
  `HeadingDelta(hs.Heading, heading) > 45°`, pero el `heading` de un hold-short es el **eje de la
  pista**, no la dirección de llegada: en ese vuelo el avión rodó a **267–270°** mientras los
  hold-shorts de la 14R están a **136°**, o sea **134° de diferencia** — descartados todos, incluso
  pasando a **5–22 m** de ellos (y con una parada de **135 s** con el freno puesto a 22 m del de la
  14R). Ahora el filtro es «voy **hacia** el punto» (rumbo al hold-short dentro de ±90° del rumbo
  del avión), que sí discrimina: si queda de través, rodando en paralelo, no se avisa.

### Verificación

- Build **Debug** y **Release** en verde; suite completa **243/243** (13 tests nuevos + el replay).
- `RaasTests` usa **106 segmentos reales de SKBO** (AIRAC 2609) y las posiciones reales del rodaje:
  la ruta sugerida del puesto G49 a la pista 14R sale por las calles que el piloto hizo de verdad
  (C → B → M → K → V/K1, >1 500 m), el parseo acepta lo que se escribe en la práctica, la guía
  apunta al cruce correcto con su lado, y los cinco puntos reales frente al hold-short de la 14R
  producen `APROXIMANDO`/`ESPERA` mientras el filtro viejo del eje los habría descartado.
- `RaasReplayTests` **reproduce el rodaje entero** de ese PIREP (569 segmentos, 35 hold-shorts, 4
  pistas y las 42 posiciones reales entre el pushback y el takeoff roll) contra el mismo `Evaluate`
  que corre la app a 1 Hz, y escribe la secuencia de avisos a `%TEMP%\raas_replay_MNjR664.txt`. Con
  esa traza: `APROXIMANDO PISTA 14R` a 21:08:19 y `ESPERA ANTES DE PISTA 14R` a 22:08:49 (el freno
  real se puso a las 22:09:03 y se soltó a las 22:11:18, **135 s** de espera), `CALLE K2 A LA
  DERECHA EN 220 METROS` antes del desvío real, y el hold-short repetido tras reanudar la marcha.
  **Dos hallazgos quedaron abiertos** en ese vuelo —`FUERA DE RUTA` saltaba 8 veces porque la ruta
  que propone el grafo es la **más corta geométricamente** (C P G N H M K K2 K1) y no la que dio
  ATC (C B9 B M K K1 V), y `RUTA DE RODAJE COMPLETA` se anunciaba antes de entrar en pista—:
  corregidos en **v0.9.15**.
- `es.json` y `en.json`: **416 claves cada uno**, simétricos (21 nuevas).
- Versión **0.9.14** en los tres atributos de `AssemblyInfo` y en el proyecto de tests.
- **No verificado en vuelo**: el popup, la voz en un equipo con voces SAPI y la guía sobre un rodaje
  nuevo. La geometría y las decisiones están probadas con datos reales; falta la sesión de
  simulador, y en particular **oir** cómo quedan los avisos encadenados.

---

## [0.9.13] — 2026-09-24

### Fixed

- **El "resume desde el historial ACARS" estaba muerto: leía una ruta que no existe** —
  encontrado al buscar la traza del PIREP `MNjR664PBAr25RbD` para comprobar una duda geométrica.
  `ApiService.GetPirepAcarsAsync` pedía `GET api/pireps/{id}/acars` y esta instalación responde
  **404** (`The route api/pireps/{id}/acars could not be found`); como el método se tragaba el
  fallo con `return new List<>()`, el `ResumeFromAcarsHistoryAsync` que lo consume recibía una
  lista vacía **siempre** y fallaba en silencio: ni restauraba las penalizaciones del checkpoint
  ni mostraba el historial. Mismo patrón que `GetNearestAirport` (404) y `MovePilotAsync` (405),
  ya eliminados en v0.9.8.

  La ruta que sí existe es **`GET api/pireps/{id}/acars/position`**, la misma que el cliente usa
  por POST para enviar cada posición: con ese PIREP (SKBO→MMGL, **ya fileado**, `state=2`)
  devuelve **967 entradas / 1,8 MB en ~2 s**, con lat/lon, rumbo, GS, MSL, VS, IAS y `status`.

- **El historial no llega en orden cronológico** — y eso habría dejado el arreglo anterior a
  medias. `/acars/position` entrega **primero los 239 `CHK` y después las posiciones**, y dentro
  de cada grupo tampoco respeta la hora: en ese PIREP el último `CHK` del array era el de las
  **22:43** cuando el más reciente era el de las **02:52**. Como `ResumeFromAcarsHistoryAsync`
  usa `LastOrDefault(status == "CHK")` para restaurar el scoring y `Skip(count - 20)` para mostrar
  los últimos 20 apuntes, sin ordenar habría restaurado el **checkpoint equivocado** del vuelo.
  Ahora `GetPirepAcarsAsync` ordena por `created_at` en la frontera de la API, que es donde el
  contrato "el más nuevo al final" tiene que ser cierto.

### Docs

- **`CLAUDE.md` se partió en dos para que quepa.** Tenía **67,3 KB** y el presupuesto de
  instrucciones del agente es **65 536 bytes**: el harness lo **truncaba** en cada turno, y lo que
  cortaba era el final del archivo —*Próximas áreas*, justo las decisiones pendientes que no se
  pueden perder (y menos al cambiar de equipo). Se movieron a `Docs/architecture.md`:
  - la narrativa de desvíos (~21 KB: SKTL, SKGY, los tres falsos de KBOS, SKCL→SKBO, el QNH
    provisional, el corredor y los seis filtros) → `architecture.md` → *Aeropuerto de llegada
    distinto al planeado*, junto al flujo que ya vivía allí;
  - el índice de archivos clave (~10 KB, 46 filas) → `architecture.md` → *Referencias de archivos
    clave*.

  En `CLAUDE.md` queda de cada uno un resumen con puntero. Resultado: **38,0 KB** y sin
  truncación. La regla queda escrita en **Reglas de trabajo → Documentación**: el techo de 64 KB,
  que el harness trunca en silencio, y que lo largo va a `architecture.md`.
- **`Docs/architecture.md`** gana además una sección **API phpVMS — endpoints verificados**: qué
  rutas existen y cuáles no en esta instalación, los códigos de `status` del ACARS (`BST`, `PBT`,
  `TXI`, …), el formato del checkpoint `SC:` y el aviso de que el historial no llega ordenado, para
  no volver a probarlo a ciegas.

### Verificación

- Build **Debug** y **Release** en verde; suite completa **229/229**.
- `CLAUDE.md`: **38 KB**, por debajo del presupuesto con ~27 KB de margen.
- `architecture.md`: conserva íntegras las dos secciones movidas (comprobado por encabezado).
- Versión **0.9.13** en los tres atributos de `AssemblyInfo` y en el proyecto de tests.
- **No verificado en vuelo**: que el resume muestre bien el historial y restaure el checkpoint
  correcto. Los datos están comprobados contra la API real (967 entradas, orden corregido), pero el
  camino completo —arrancar un vuelo, cortarlo, reanudarlo— necesita una sesión del simulador.

---

## [0.9.12] — 2026-09-24

### Fixed

- **La API Key de NavData se quedaba sin su propia línea** — reportado por el mantenedor al ver
  la pantalla. Al añadir la fila de la URL en v0.9.11, el rótulo *NavData API* de la fila de
  estado se quedó apuntando a la **fila 11**, que es la de la API Key: dos `Label` en la **misma
  celda** del `TableLayoutPanel`, el segundo pintado encima del primero, y la fila 12 con la
  columna 0 vacía. Resultado visible: la API Key aparecía rotulada como *NavData API* y compartía
  línea con el estado/`TEST`/`REFRESH`, en vez de tener la suya entre la URL y el estado.

  Es un fallo de la v0.9.11 y se explica solo: ese rótulo estaba en la fila 11 y la renumeración
  movió a su vez la Key de la 10 a la 11, así que la celda quedó ocupada dos veces. Ninguna
  comprobación automática lo detecta —los `Label` superpuestos no dan error de compilación ni de
  ejecución— así que lo que lo caza es revisar la rejilla: **una celda, un control**.

  Corregido a la fila 12, con un comentario en el propio código explicando por qué el rótulo del
  estado va en su fila y no en la de arriba.

- **`REFRESH` y `TEST` compartían celda con el resultado del test** — pedido del mantenedor.
  Estaban en el mismo `Panel` que el texto de estado y se repartían el ancho en un manejador de
  `Resize` a mano: los botones se quedaban con el borde derecho y al `Label` del resultado le
  tocaba el ancho sobrante, así que en cuanto el mensaje era largo —`AIRAC 2509 until …⚠ EXPIRED`,
  o `Cache cleared — reload flight plan to fetch updated data`— se cortaba justo donde el piloto
  necesita leerlo. Ahora cada cosa tiene su fila: el resultado en una, los dos botones en otra,
  alineados a la derecha en un `FlowLayoutPanel` con `RightToLeft` (el orden en pantalla sigue
  siendo `[REFRESH][TEST]`) y sin manejador de `Resize`, que era pura aritmética manual
  sustituible por el layout.

- **El resultado del test ya no repite la URL.** Tenía `Text = AppConfig.NavDataApiUrl` de cuando
  el rótulo de estado era la única forma de ver la URL configurada. Con el campo propio de la
  v0.9.11 era redundante, y ahora muestra el ciclo AIRAC si la sesión ya lo conoce y queda en
  blanco hasta que se pulse `TEST`.

- **La última fila de la columna izquierda se habría recortado.** La tabla pasó de 13 a 14 filas
  (490 px) y el área de contenido útil son `alto − 99` px —barra de título 35, botones 44,
  `Padding` 4 y 16—: con los 560 px de ventana eran 461 px, así que la fila nueva no cabía. La
  ventana pasa a 920×**600** y el `MinimumSize` al mismo alto, para que no se pueda encoger hasta
  dejar la rejilla cortada.

La sección queda así:

| Fila | Columna 0 | Columna 1 |
|---|---|---|
| 9 | *── NavData API ──* (span 2) | |
| 10 | NavData URL | `navdata_api_url` |
| 11 | API Key | `navdata_api_key` (enmascarada) |
| 12 | NavData API | resultado del test / estado del AIRAC |
| 13 | _(vacía: los botones se explican solos)_ | `[REFRESH] [TEST]` |

### Verificación

- Build **Debug** y **Release** en verde; suite completa **229/229**.
- Rejilla de la tabla izquierda auditada celda por celda (14 filas × 2 columnas): hay
  **un solo control por celda**, sin superposiciones, y la fila 13 sólo lleva los botones. Es la
  comprobación que faltaba en v0.9.11.
- Versión **0.9.12** en los tres atributos de `AssemblyInfo` y en el proyecto de tests.
- **No verificado**: que se vea bien en pantalla. La superposición era invisible al compilador,
  así que la confirmación definitiva es abrir Settings.

---

## [0.9.11] — 2026-09-24

### Added

- **Campo editable para la URL de NavData en Settings** — pedido del mantenedor al ver que
  `navdata_api_url` existía en la configuración y se usaba en **todas** las llamadas
  (`NavDataClient` la lee en cada petición, no la cachea), pero no había ninguna forma de
  editarla desde la aplicación: había que abrir `vmsOpenAcars.exe.config` a mano. La sección
  **NavData API** de Settings tiene ahora la fila *NavData URL* → *URL NavData* encima de la API
  Key, con la tabla izquierda pasando de 12 a 13 filas.

  Es además una promesa incumplida que queda saldada: el `BRIEFING` (documento del piloto) ya
  listaba *NavData API URL* como campo de esa pantalla desde antes, y el campo no existía.

- **El TEST de NavData valida lo que hay escrito, no lo guardado** — `NavDataClient.TestApiAsync`
  acepta un `urlOverride` opcional y Settings le pasa el contenido del campo. Sin eso, pegar una
  URL nueva y pulsar TEST habría validado contra la URL antigua, dando por bueno un valor que
  todavía no se había guardado. Mismo criterio que la key, que ya se pasaba desde el formulario.

  Guardar un cambio de URL o de key sigue reiniciando la aplicación (`HasChanges()` lo detecta),
  que es el comportamiento que ya tenían las credenciales.

### Docs

- **`Docs/BRIEFING.md`** — la tabla de la sección NavData API dice ahora que la URL **sí** es un
  campo editable, que guardar reinicia la app y que TEST usa lo escrito; y aclara que
  *Origin Domain* **no** se edita en pantalla (se deduce del dominio de la API de phpVMS, y solo
  se toca a mano en el `.config` si NavData vive en otro dominio). Pie a v0.9.11.
- **`CLAUDE.md`** — versión actual a v0.9.11; firma de `NavDataClient.TestApiAsync` con el nuevo
  parámetro; contador de claves de idioma a 395.
- **`Docs/architecture.md`** — fila de `navdata_api_url` en la tabla de claves, indicando que se
  edita en Settings; versión del documento a 0.9.11.
- **`Docs/MEMORY.md`** — índice revisado a v0.9.11.

### Verificación

- Build **Debug** y **Release** en verde (MSBuild 15.0 de VS2017), exit 0.
- Suite completa **229/229**.
- `es.json` y `en.json`: **395 claves cada uno**, simétricos. `NavData URL` → *URL NavData* en
  español y *NavData URL* en inglés.
- Versión en los binarios: `FileVersion = 0.9.11.0` y **`ProductVersion = 0.9.11`** en Debug y
  Release — los tres atributos movidos juntos, siguiendo la regla añadida en v0.9.10.
- **No verificado**: que el formulario se vea bien con la fila extra no se puede comprobar sin
  abrir la interfaz. La tabla izquierda pasa de 420 a 455 px de alto y el área de contenido ronda
  los 474 px con el tamaño por defecto de la ventana (920×560), así que entra; con la ventana en
  su tamaño mínimo (760×520) es la fila del estado de NavData la que puede quedar apretada.

---

## [0.9.10] — 2026-09-24

### Added

- **Avisos de zona restringida en el OSD, configurables** — pedido del mantenedor. Settings →
  OSD incorpora la fila *Restricted zones* → *Alert on the OSD*, nueva clave
  `osd_airspace_alerts` (def `true`, así que el comportamiento actual no cambia para quien no la
  toque).

  Apaga **solo el aviso en pantalla** de las zonas acotadas: `AIRSPACE
  {PROHIBITED|RESTRICTED|DANGER}`, `AIRSPACE AHEAD` y `ABOVE … DO NOT DESCEND` — precisamente los
  que son intrusivos (severidad Crítica y con chime). **No** suprime el log de vuelo ni el
  polígono en el mapa: el piloto que apaga el OSD sigue teniendo el registro y la traza, que era
  el motivo de pedirlo (zonas con muchas áreas activas, o vuelo local dentro de una CTR). Las
  entradas y salidas de CTR/TMA/RMZ (`OnAirspaceEntered`, informativas) quedan fuera del ajuste
  porque no son zonas restringidas.

  Se evalúa al disparar y no al iniciar sesión (`MainViewModel.LogBoundedAirspace` y el handler
  de `OnAirspaceOverflight`), así que se puede cambiar en vuelo: aplica al siguiente aviso sin
  reiniciar. La casilla se auto-guarda al marcarla, igual que el resto de OSD/Cabin.

  Cobertura de configuración: `Helpers/AppConfig.cs` (propiedad con backing field, para el
  cambio en caliente), `UI/Forms/SettingsForm.cs` (fila nueva en la tabla, que pasa de 11 a 12
  filas), `UI/Forms/MainForm.cs` (default para instalaciones que regeneran el `.config`) y
  `App.config` local de desarrollo.

### Fixed

- **El rótulo de la fila nueva salía como `[[Airspace]]`** — reportado por el mantenedor al
  probarla. Los rótulos de `SettingsForm` se traducen con `_(clave)`, usando el propio texto en
  inglés como clave; **una clave ausente no cae al inglés**: `LocalizationService.GetString`
  devuelve `[[clave]]` y eso es lo que se pintaba en pantalla. Se añaden las claves
  `Restricted zones` (*Zonas restringidas* / *Restricted zones*) y `Stg_AirspaceOsdAlerts`
  (*Avisar en el OSD* / *Alert on the OSD*) a los dos idiomas — 394 claves cada uno, simétricos.
  El texto de la casilla, que estaba fijo en inglés, pasa por `_()` como el resto de la fila.
  Queda anotado en `CLAUDE.md` para que la próxima fila del formulario no repita el fallo.

- **El cliente seguía anunciándose como 0.9.9 con el binario ya en 0.9.10** — reportado por el
  mantenedor («sigo viendo 0.9.9 en el título»). `Properties/AssemblyInfo.cs` tiene tres
  atributos de versión y al subir a 0.9.10 solo se movieron dos: `AssemblyVersion` y
  `AssemblyFileVersion` quedaron en `0.9.10.0` pero **`AssemblyInformationalVersion` se quedó en
  `0.9.9`** — y `AppInfo.Version` (`Core/Helpers/AppInfo.cs`) **prefiere el informativo** sobre el
  numérico, con el numérico solo como respaldo. Ese valor es el que se pinta en la cabecera, el
  que se escribe en el log de ACARS y el que se envía a phpVMS, así que toda la traza del cliente
  decía 0.9.9 mientras el fichero era nuevo: se veía en `ProductVersion` del `.exe`
  (`FileVersion=0.9.10.0` contra `ProductVersion=0.9.9`).

  Corregido a `0.9.10` en el atributo, con un comentario en el propio `AssemblyInfo.cs`
  advirtiendo de que los **tres** van juntos, y una regla nueva **Versionado** en `CLAUDE.md` con
  la comprobación (`(Get-Item bin\Release\vmsOpenAcars.exe).VersionInfo` → `ProductVersion`).
  El historial confirma que es un desliz de este cambio y no algo arrastrado: en 0.9.2, 0.9.8 y
  0.9.9 los tres atributos sí se movieron juntos.

### Docs

- **`CLAUDE.md`** — la clave `osd_airspace_alerts` y el alcance exacto del ajuste en la sección
  OSD; en **Idioma**, cómo se traducen los rótulos de `SettingsForm`, que una clave ausente
  devuelve `[[clave]]` y no inglés, y la obligación de añadir la clave a los dos `.json`; contador
  de claves a 394. Versión actual: v0.9.10.
- **`Docs/architecture.md`** — fila nueva en la tabla de claves de `App.config`
  (`osd_airspace_alerts`) y versión del documento a 0.9.10.
- **`Docs/BRIEFING.md`** (documento del piloto) — la tabla de la sección OSD documenta ahora
  *Chimes* (que existía sin documentar) y *Restricted zones*, con la aclaración de que el log y el
  mapa no se ven afectados; nota equivalente en el capítulo 7 (OSD Overlay); pie a v0.9.10.
- **`Docs/MEMORY.md`** — índice revisado a v0.9.10.
- **`vmsOpenAcars.Tests/Properties/AssemblyInfo.cs`** — la versión del ensamblado de tests seguía
  en 0.9.4.0 (no se toca desde v0.9.4 porque Release no compila ese proyecto); alineada a 0.9.10.0
  para que ninguna versión del repo quede descolgada de la del cliente.

### Verificación

- Build **Debug** y **Release** en verde (MSBuild 15.0 de VS2017), exit 0.
- Suite completa **229/229** contra el `.exe` Debug recién compilado.
- `es.json` y `en.json`: **394 claves cada uno**, sin diferencias en ninguna dirección.
- Auditoría de las **18 claves de rótulo** y los **6 textos con `_()`** de `SettingsForm` contra
  los dos idiomas: todas existen (era el fallo reportado, y no había ninguna otra).
- La versión que muestra el cliente sale de `AppInfo.Version`, que **prefiere
  `AssemblyInformationalVersion`** y solo cae al `AssemblyVersion` numérico si el informativo
  falta (`Core/Helpers/AppInfo.cs`); `UpdateChecker` sí usa el numérico. Comprobado sobre los
  binarios generados: `ProductVersion = 0.9.10` (antes del arreglo, `0.9.9`) y
  `FileVersion = 0.9.10.0` en Debug y Release. `ProductVersion` es el indicador fiable, porque es
  el que refleja el informativo.

---

## [0.9.9] — 2026-09-24

### Fixed

- **Falso desvío por alineación casual con un aeródromo de la derrota** — reportado en vuelo:
  PIREP `E7DK47e88XdabzoL` (SKRG→SKBQ del 20/09/2026, con un desvío simulado a SKCG). A las
  15:12:47, descendiendo a ~17 000 ft en lat 9.22349, lon -75.43016, rumbo 348, el cliente
  anunció `DIVERTING TO SKTL` — un aeródromo en el que el piloto no pensaba aterrizar. Diez
  minutos después detectó SKCG, que sí era correcto.

  Causa: `NavDataService.FindApproachAirport` (`GET /nearest/approach-airport/`) empareja por
  **rumbo + cross-track**, y mide ese cross-track contra una centerline **infinita**. SKTL
  comparte la alineación costera de la llegada (su rwy 35 va a 348.9° magnética y el avión
  volaba a 348; `heading_diff_deg` **0.9°**), así que el endpoint siguió devolviendo SKTL
  durante **siete minutos** de descenso. El filtro de 3 NM introducido en v0.9.1 lo dejó pasar
  por **0.007 NM** (`cross_track_nm` = 2.993) durante **un solo sondeo** — 5 s después ya era
  3.06 NM y habría sido rechazado.

  Lo decisivo es que ambos matches, el falso y el real, están a **~19 NM del umbral**
  (19.13 vs 19.04), así que la distancia no los distingue: lo que los separa es el **ángulo**
  (9.0° contra 2.1°).

- **Tres falsos desvíos seguidos en la aproximación a KBOS** — mismo vuelo, día siguiente
  (PIREP del 22-23/09/2026, SKCG→KBOS, A320, **v0.9.2**): durante el descenso y el viraje de
  encaje a la final de Logan el cliente anunció `DIVERTING TO 28M` (03:44:33), `TO 1B9`
  (03:45:38) y `TO KOWD` (03:46:09), y revirtió a KBOS a las 03:47:49. Ese último desvío
  además dejó la captura de aproximación apuntando **a la pista 28 de Norwood mientras el
  avión estaba en Logan** (`INICIO CAPTURA APROX: PISTA 28 | Dist 3,4 NM` a las 03:47:16).

  Mecanismo distinto al de SKTL: aquí el destino real **estaba dentro del radio de 20 NM**
  del matcher (a 6.5 NM en el primer evento), pero durante el viraje no tenía ninguna pista a
  menos de 15° del rumbo en curso, así que el endpoint devolvía el aeródromo pequeño mejor
  alineado. Los tres `cross_track_nm` —1.244, 2.993 y 1.203 NM— están por debajo del corte de
  3 NM de v0.9.1: los tres pasaban el filtro viejo, y el de 1B9 por 0.007 NM otra vez.

  `ReconfirmApproachRunway` exige ahora **seis** filtros independientes para marcar un desvío:

  1. **Lateral** — `cross_track_nm ≤ 3 NM`, como en v0.9.1.
  2. **Angular** — `NavDataService.IsWithinFinalCone`: `|cross| ≤ max(0.25 NM,
     dist_umbral · tan 4°)`. Un corte lateral fijo no puede separar los casos reales: el falso
     de 28M estaba a 1.244 NM del eje (pasaba los 3 NM) pero a 14.99 NM del umbral, o sea
     4.7°; el desvío real a SKCG estaba a 0.70 NM y 2.1°. El suelo de 0.25 NM evita que el
     cono colapse a cero a menos de una milla del umbral, donde el ángulo degenera.
  3. **Vertical** — `NavDataService.IsPlausibleDiversionDescent`: el AGL sobre el aeródromo
     emparejado, dividido entre las millas que faltan, no puede pasar de 700 ft/NM (6.6°).
     Propuesta del piloto al ver el caso SKTL ("es ridículo pensar en aterrizar en un
     aeropuerto 10 000 pies por debajo, a tan corta distancia"), y los datos reales le dan la
     razón sin ambigüedad: la serie completa del falso SKTL corrió a **906–2 224 ft/NM**
     (8.5°–20.1°) y **empeoraba** conforme el avión se acercaba, porque descendía pasando de
     largo junto a un campo en el que nunca iba a aterrizar; el desvío **real** a SKCG se
     mantenía en 260 ft/NM (2.4°) y la final de Logan en 310–347 ft/NM (2.9°–3.3°) — sendas de
     planeo de manual. Se mide contra la elevación del aeródromo **emparejado**, no la del
     destino planeado, para que un destino en altiplano no enmascare un alterno a nivel del mar.
     Caza por sí solo la clase SKTL desde el primer sondeo; **no** caza los falsos de Boston,
     cuyo perfil de descenso era normal (2.8°–5.8°) y a los que paran el cono y la distancia.
  4. **El alterno tiene que estar más cerca que el destino planeado** —
     `NavDataService.IsPlausibleDiversionDistance`. No se desvía uno a un aeropuerto que está
     más lejos que aquel al que ya iba: en el primer evento de Boston el "alterno" (28M)
     estaba a 15.1 NM mientras el avión tenía Logan a 6.5 NM. Esta regla detiene ese caso con
     un margen de 2.3×, donde el cono sólo lo detenía por 0.7°.
  5. **Establecido en final** — `SelectApproachThreshold` (extraído de `GetRunwayThreshold`
     para poder probarlo) exige además estar **antes del umbral** (`along ≤ 0`).
  6. **Persistencia** — dos sondeos consecutivos (~10 s) nombrando el mismo alterno, para que
     una sola muestra no dispare el OSD ni reoriente el destino efectivo.

  Replay de la aproximación real completa (14 posiciones, 03:44–03:50) contra el endpoint en
  vivo con la puerta nueva: **cero falsos desvíos**, y la pista real (KBOS 04R) resuelta desde
  9.45 NM — 33 s antes de la reversión que se observó en el log, de modo que la captura de
  aproximación habría sido la correcta desde el principio.

  Marcar el desvío un poco más tarde (al establecerse en final, no al primer match) no degrada
  nada: desde v0.8.10 el veredicto de QNH de llegada es provisional y se decide al filear, y los
  gates de QNH/ILS disparan a TL−1000 ft / 1000 ft AGL, después de esa final.

- **`SelectApproachThreshold` proyectaba sobre el rumbo magnético de la pista, no el
  verdadero** — la variación magnética local (8.4°E aquí) rota el eje y produce un error lateral
  de `distancia × sin(variación)`: **2.8 NM a 19 NM de distancia**. En la práctica ese error
  hacía que el desvío **real** a SKCG (0.70 NM del eje, medido por el endpoint con 0.703)
  calculara 3.51 NM y superara la tolerancia de 2 NM — es decir, la primera versión de este fix
  **habría dejado pasar el desvío real mientras rechazaba el falso**, por el motivo equivocado.
  `ProjectOnRunway` ya proyectaba con `TrueRunwayBearing`; ahora el umbral también. Y
  `ThresholdHeading` devuelve el bearing verdadero en vez del magnético, porque alimenta
  `ComputeApproachMetrics`, que proyecta con él (misma clase de error, hasta ~600 ft de
  desviación lateral en el landing log con variación ≥ 13°).

- **La llegada del propio plan de vuelo como comprobación de "¿estoy donde debería?"** —
  sugerencia del piloto, y es la más directa de todas: el OFP de SimBrief trae el navlog completo
  con las coordenadas de cada fix (`SimbriefPlan.Waypoints`), así que la llegada presentada es una
  polilínea medible. Nuevo `Helpers/RouteCorridor.cs`: si el avión está dentro de su corredor
  (5 NM a cada lado de los últimos 40 NM de la traza planificada), está exactamente donde su plan
  dice, y que el matcher nombre otro aeródromo solo puede ser la llegada pasando cerca de él → no
  se marca desvío.

  Se pudo **validar con datos reales** porque el último OFP del usuario en SimBrief seguía siendo
  el del vuelo SKRG→SKBQ (ruta `BIVI1B BIVIG UW3 SERVO DCT LOLUD LOLU1A`): los puntos de su
  llegada planificada dan **0 NM** de desviación, y el avión se mantuvo a **25–33 NM** de esa
  traza durante todo el descenso del falso SKTL, porque se había ido hacia SKCG. Es decir, esta
  regla **no** habría tocado ese caso —allí deciden los seis filtros geométricos— y actúa en el
  escenario opuesto: volando la llegada presentada, que es exactamente donde ocurrieron los tres
  falsos de KBOS.

  De ese caso, en cambio, **no se pudo verificar el beneficio**: ese vuelo no tiene PIREP en la
  API (se comprobaron los 20; ninguno con KBOS), así que no hay ni ruta ni OFP que medir. Queda
  anotado como la única parte del arreglo sin validar contra vuelo real.

  El corredor se define por **distancia** (los últimos 40 NM de la traza) y no por las banderas
  `IsSidStar`/`Stage` del navlog, porque en este OFP real el fix de transición **LOLUD** llegó con
  `is_sid_star = 0` pese a pertenecer a la llegada: filtrar por bandera dejaba el corredor
  reducido a un tramo de 11 NM. Un desvío real empieza precisamente por salirse de la llegada,
  así que el coste es retrasar la detección lo que se tarde en abandonar 5 NM de corredor. Sin
  navlog (plan construido desde phpVMS, o sin OFP) la regla no opina y deciden los seis filtros.

- **Fuga en la red de seguridad de touchdown** — `LookupRunwayData` probaba el aeropuerto
  resuelto por la fase de aproximación y, como fallback, el de origen. Si `_approachDestination`
  había quedado apuntando a un alterno equivocado, el destino planeado **no se probaba nunca** y
  el PIREP se habría fileado con la llegada incorrecta. Ahora la huella de pista de touchdown
  (evidencia física) se contrasta contra una lista ordenada y sin duplicados: aeropuerto
  resuelto → origen → último alterno propuesto por el matcher → **destino planeado**. Aterrizar
  en el destino planeado tras un desvío revertido limpia también el flag y su override de
  elevación.

### Added

- **`NavDataService.SelectApproachThreshold`** (`internal static`, puro) — la definición de
  "está en final", testeable sin red.
- **`NavDataService.IsWithinFinalCone`** (`internal static`, puro) con
  `MaxFinalConeAngleDeg` (4°) y `FinalConeFloorNm` (0.25).
- **`NavDataService.IsPlausibleDiversionDistance`** (`internal static`, puro) y
  `INavDataService.GetAirportDistanceNm(icao, lat, lon)` — un desvío tiene que ser a un
  aeropuerto más cercano que el destino planeado.
- **`NavDataService.IsPlausibleDiversionDescent`** (`internal static`, puro) con
  `MaxDiversionGradientFtPerNm` (700 ft/NM ≈ 6.6°) y `MinGradientDistanceNm` (0.5) — el AGL
  sobre el aeródromo emparejado tiene que ser alcanzable con un gradiente de descenso usable.
  `ReconfirmApproachRunway` recibe ahora la altitud MSL de la telemetría.
- **`dist_to_threshold_nm`** se mapea en `NearestApproachAirportResult` y alimenta los filtros
  angular y vertical, y el diagnóstico (antes se descartaba).
- **`Helpers/RouteCorridor.cs`** (nuevo, puro) — `ArrivalFixes` / `DistanceFromArrivalNm` /
  `IsOnArrival`: el corredor de la llegada planificada, con `ArrivalCorridorNm` (5) y
  `ArrivalWindowNm` (40). Y **`GeoMath.DistanceToSegmentNm`**, que faltaba: el código solo tenía
  proyección sobre la recta infinita, y medir desviación de traza necesita la recta **recortada**
  a sus extremos (un punto pasado el destino no está "sobre la ruta").
- **Claves de log nuevas** (`es.json` + `en.json`): `Lnm_DiversionRejectedCrossTrack`,
  `Lnm_DiversionRejectedCone`, `Lnm_DiversionRejectedDescent`, `Lnm_DiversionRejectedFarther`,
  `Lnm_DiversionRejectedOnArrival`, `Lnm_DiversionRejectedNotOnFinal`. Los rechazos se registran
  **una sola vez** por aeródromo y motivo, para no repetir la misma línea en cada sondeo de 5 s
  durante todo el descenso.
- **`vmsOpenAcars.Tests/RouteCorridorTests.cs`** (nuevo) — 7 tests sobre el **navlog real de
  SimBrief** del vuelo SKRG→SKBQ, con las coordenadas que entregó el OFP: la llegada son los
  últimos tramos y no los marcados `is_sid_star` (LOLUD llegó sin la bandera), los puntos de la
  llegada dan 0 NM, el corredor aguanta 3 NM al lado y suelta a 7, un punto en crucero no cuenta
  como llegada, las seis posiciones reales del falso SKTL están a más de 20 NM del plan, y sin
  navlog la regla no suprime nada.
- **`vmsOpenAcars.Tests/ApproachThresholdTests.cs`** — 26 tests. Nueve usan las **coordenadas
  exactas de los dos vuelos reales**: el falso SKTL (SKRG→SKBQ) y los tres falsos de la
  aproximación a KBOS (28M, 1B9, KOWD) con sus `cross_track_nm`/`dist_to_threshold_nm`/altitudes
  reales, más la final correcta de Logan. Además comprueban que el eje devuelto es el
  **verdadero** (340.58° SKTL rwy 35, 2.31° SKCG rwy 01) y no el magnético, el límite y el suelo
  del cono, el gradiente con su frontera exacta y su suelo, que el AGL se mide contra la
  elevación del aeródromo emparejado, la regla de distancia, 1 NM pasado el umbral, 3 NM
  laterales, rumbo fuera de 15°, la recíproca y el desempate de paralelas.
- **Suite total: 229 tests** (los data-driven de `ScoringServiceTests` cuentan una vez por fila).
  Build Debug y Release en verde y suite completa en verde antes de esta entrada.

### Docs

- **`Docs/architecture.md`** — el flujo de re-detección de aeropuerto incluye ya el pre-filtro
  del corredor y los seis filtros, la red de seguridad de touchdown con sus cuatro candidatos y
  la sección de tests a v0.9.9 (229). Versión del documento: 0.9.9.
- **`Docs/BRIEFING.md`** — la nota de desvíos al día con v0.9.9 (senda de descenso, final,
  distancia y persistencia), pie a v0.9.9.
- **`CLAUDE.md`** — nueva sección **"Reglas de trabajo"**: el repo es la única memoria que
  sobrevive a un cambio de modelo o de sesión, así que se escriben explícitamente la
  verificación contra servicios reales, los tests con datos de vuelo reales, la obligación de
  declarar lo no verificado, el patrón "un helper puro por regla" y la simetría de idiomas. Y
  **"Decisiones del mantenedor pendientes"** en Próximas áreas (rotar claves, `vmsOpenAcars.txt`,
  el PIREP ausente del SKCG→KBOS).
- **`Docs/MEMORY.md`** deja de presentarse como fuente de verdad (la verdad es `CLAUDE.md` +
  `Docs/CHANGELOG.md`); **`Docs/README.md`** indexa el resumen 0.9.2→0.9.9, que estaba huérfano.

---

## [0.9.8] — 2026-09-21

### Removed

- **Todo el andamiaje de simulación (mock)** — sin código de datos falsos en el binario:

  - **`Services/MockSimulator.cs`** (274 l) eliminado y desregistrado del `.csproj`. Era
    un simulador IFR sintético (SKRG → MQT → AMVES → SKBO) que **nunca se instanciaba**:
    código muerto que además era geométricamente incorrecto (movía la posición mezclando
    grados con seno/coseno sin corregir la longitud).
  - **`LandingLogService.SeedMockData()`** eliminado junto con el botón **SEED DEMO DATA**
    del LOGBOOK y su `#if DEBUG`. Inyectaba 5 vuelos falsos con trayectorias sintéticas
    (SKRG RWY 01) para poblar la interfaz en desarrollo.

  > Consecuencia: el LOGBOOK arranca **vacío** en una instalación nueva y solo se llena
  > con vuelos reales. Las bases de datos existentes conservan sus registros; los vuelos
  > de demostración ya insertados, si los hubiera, no se borran — hay que eliminarlos a
  > mano desde el propio LOGBOOK.

- **Artefactos de documentación generados y desactualizados** (`Docs/`):

  El repositorio guardaba ~12,5 MB de PDF/HTML/PNG/JPEG generados desde los `.md`, y se
  habían quedado atrás en silencio: `architecture.html` era de **v0.4.12** (ni siquiera
  mencionaba la detección de desvíos, los espacios aéreos ni la carta de aproximación) y
  `BRIEFING` —la guía del piloto, la que sí se publica— era de **v0.8.7**, cinco releases
  por detrás del cliente. Ese PDF documentaba un producto que ya no existe: sin los fixes
  de scoring, sin el panel ATC y sin el comportamiento de desvíos actual.

  Eliminados los ocho artefactos. Los `.md` quedan como única fuente de verdad y
  `Docs/README.md` explica ahora cómo regenerar un PDF/HTML **fuera** del control de
  versiones, para que no vuelva a pasar.

### Removed (código muerto)

- **Tres métodos que ya no se llamaban desde ningún sitio**:

  | Método | Por qué se elimina |
  |---|---|
  | `IApiService.GetNearestAirport` / `ApiService.GetNearestAirport` | Confirmado roto en producción: `GET api/airports/nearest` devuelve 404 ("No query results for model `[App\Models\Airport] NEAREST`") — esa ruta no existe en esta instalación de phpVMS |
  | `FlightManager.DetectNearestAirport` | Su único propósito era llamar al anterior, y **no lo llamaba nadie**. Devolvía `CurrentAirport ?? "SKBO"` |
  | `IApiService.MovePilotAsync` / `ApiService.MovePilotAsync` | Confirmado roto en producción: `PUT api/user` devuelve 405. Se dejó de llamar en v0.9.0; phpVMS reubica al piloto solo vía `diversion-airport` |

  Estaban documentados como "rotos pero conservados", que es lo correcto mientras algo los
  use. Al quedar sin llamadores pasan a ser deuda: un método roto que nadie llama conserva
  en el código la tentación de volver a usarlo. Si algún día se confirma la ruta correcta
  de phpVMS, hay que reimplementarlos desde cero.

- **`FsuipcService.GetAutobrakeName(byte)`** — sobrecarga sin llamadores;
  `TelemetryCoordinator.GetAutobrakeName(int)` (que sí se usa) hacía lo mismo.

### Added

- **Panel ATC/ATIS detallado en el mapa** (`UI/Forms/AtcPanel.cs`): botón **ATC ▸** en la
  barra inferior que despliega un panel lateral con **todas** las posiciones activas en
  IVAO — callsign, frecuencia y **el texto completo del ATIS** de cada estación.

  Las formas geográficas del mapa ya indicaban *dónde* está cada posición a 20 NM; este
  panel dice *qué* hay activo y con qué frecuencia, y es el único sitio donde el ATIS se
  lee entero sin pasar el ratón por encima de cada marcador. Agrupa por aeropuerto y
  ordena las dependencias locales primero (DEL → GND → TWR → ATIS → APP → DEP → CTR),
  porque durante el rodaje lo urgente es la torre, no el centro de área. Se repuebla con
  cada poll de IVAO.

  La regla de orden vive en `Helpers/AtcStationOrder.cs`, fuera del control WinForms: es
  dominio, no dibujo, y así se prueba sin arrastrar `System.Windows.Forms` a los tests.

### Fixed

- **La carta de aproximación deformaba la geometría y encuadraba distinto en cada
  aeropuerto** (`ApproachChartForm`):

  La vista de planta proyectaba lat/lon a píxeles con
  `(lon - bounds.Left) / bounds.Width * w` mientras `ComputeBounds` usaba un factor
  **`/1.5` fijo** para el ancho. Ese factor no tenía relación con la latitud del
  aeropuerto, así que las cartas salían estiradas en horizontal y con un encuadre
  arbitrario en cada sitio.

  Ahora el encuadre se calcula **en metros** con `cos(lat)` y la conversión a pantalla
  normaliza ambos ejes con la misma escala, de modo que un grado de longitud ocupa los
  píxeles que le corresponden. Se añade una guarda para latitudes extremas.

- **El FAF se resolvía tres veces con ligeras variantes** (`ApproachChartForm`): la vista
  de planta, el perfil y el briefing strip calculaban el índice del FAF por separado, de
  modo que podían mostrar un FAF distinto para la misma aproximación. Unificado en
  `ComputeFafIndex(NavApproach)`.

- **Los tramos de procedimiento sin coordenadas se omitían, rompiendo la polilínea**
  (`ApproachChartForm`): los tipos `CI`, `VI`, `CA`, `VA`, `FA`, `FM` y `VM` no traen
  lat/lon propias (su extremo se define por un rumbo o por el punto de partida), y el
  render los descartaba — lo que partía la polilínea y **ocultaba el viraje real** que
  describen. Ahora se dibujan como vector desde el último fix conocido usando su rumbo
  publicado, prefiriendo `distance_nm` cuando existe y con un vector representativo en
  caso contrario. Las piernas `RF` (arco de radio a fijo) se dibujan con el arco real
  alrededor de su centro DME, reutilizando la misma rutina que los arcos `AF`.

- **Los METAR no llegaban al LOGBOOK** (`AcarsReporter`): `FlightRecord.MetarRaw` existía
  pero `SnapshotLandingRecord` nunca lo poblaba, así que la columna quedaba vacía siempre.
  Ahora toma el METAR de llegada del servicio METAR **ya descargado durante el vuelo** —
  el snapshot debe ser síncrono y reflejar lo que el piloto tenía delante —, y en caso de
  desvío prefiere el slot del aeropuerto de aterrizaje real sobre el del plan.

- **TA/TL sin fallback: dos criterios de scoring se perdían en silencio**
  (`MainViewModel`, `Helpers/TransitionDefaults.cs`):

  Cuando el NavData de un aeropuerto no publicaba `transition_altitude_ft` /
  `transition_level_ft`, el cliente simplemente no hacía nada: sin aviso de TA/TL, sin
  comprobación de 1013 al subir y sin gate de QNH de llegada por TL. Se añade un respaldo
  regional por `iso_country` (EE. UU./Canadá 18 000 ft, Colombia 18 000, Europa 5 000,
  etc.), marcado explícitamente en el log como respaldo. Con un país desconocido devuelve 0
  y **no inventa** un valor.

### Changed

- **Geometría flat-earth consolidada** (`Helpers/GeoMath.cs`): la proyección
  rumbo/distancia estaba implementada **tres veces** con la misma fórmula y tolerancias
  distintas al caso degenerado (`MapRouteController.Helpers.DispGeoNm`,
  `AirspaceMonitorService.ProjectPosition` y la local de `ApproachChartForm`). Un único
  punto de verdad, con la guarda de `cos(lat)` para latitudes extremas. Los envoltorios
  privados se conservan para no tocar los ~15 puntos de llamada.

- **`ApproachChartForm.InitLayout()` renombrado a `BuildLayout()`**: el nombre ocultaba
  `Control.InitLayout()` (virtual), que es un método del ciclo de vida del control —
  `CS0114`. Un nombre que sugiere ser parte de la infraestructura de WinForms cuando no lo
  es invita a que alguien lo llame en el momento equivocado.

- **Build sin warnings**: de 19 warnings iniciales a **cero**. Además de los 14 campos
  muertos, se corrigieron 4 `CS4014` (llamadas async sin await) y el `CS0114` anterior.

- **Excepciones sin observar en tareas fire-and-forget** (`Helpers/FireAndForget.cs`): los
  cuatro `CS4014` no eran solo ruido del compilador. Una tarea que nadie espera y falla
  deja la excepción sin observar, y en .NET Framework 4.x eso acaba en un
  `UnobservedTaskException` silencioso o en un cierre del proceso. Ocurría en la descarga
  del METAR, la del PDF del OFP, la recarga del approach y el refresco de datos del
  piloto: el usuario solo veía que "no pasó nada".

  Nuevo helper `FireAndForget.Run(work, onError, operationName)` que arranca el trabajo sin
  esperarlo **y observa la excepción**, reportándola al log en lugar de perderla. Se
  eligió una clase aparte y no un método en `L` porque estos archivos hacen
  `using static vmsOpenAcars.Helpers.L`, y `_` ya resuelve a ese helper de localización.

- **14 campos muertos eliminados** (`MainForm`, `FlightPlannerForm`, `MainViewModel`,
  `TelemetryCoordinator`): el build ya no produce ningún `CS0169`/`CS0414`/`CS0219`.

### Added (tests)

- `GeoMathTests` (25 métodos + 17 filas) y `AtcPanelTests` (6) — suite total: **193 tests**.
  Los tests de geometría se comprueban contra valores derivados, no contra reglas de tres
  mentales: al escribirlos descubrieron que 60 NM no son 1° de latitud con la constante
  usada (son ~0.998°, porque 111 320 m/grado equivalen a ~60.108 NM por grado) y que
  `GetTransitionLevelFt` devolvía 1 000 ft para un país desconocido en lugar de "no sé".


## [0.9.7] — 2026-09-21

### Fixed

- **Un fallo transitorio de red borraba el METAR que ya estaba en pantalla**
  (`MetarService`):

  `SafeFetchByIcaoAsync` / `SafeFetchNearestAsync` ponían el slot a `null` **antes** de
  pedir el METAR. Si la descarga fallaba (timeout, 500, DNS), el slot se quedaba vacío y
  `finally` disparaba `OnMetarUpdated` con huecos, de modo que un parpadeo de red hacía
  desaparecer un METAR válido. El valor anterior solo se reemplaza ahora cuando la
  descarga tiene éxito; la antigüedad queda visible vía `MetarData.FetchedAt`.

  Ese `null` tenía una segunda función legítima que se ha conservado de forma dirigida:
  cuando el aeropuerto de un slot **cambia** (nuevo plan, otro origen/destino), el slot se
  vacía en `SetStations` para que un METAR del vuelo anterior no quede en pantalla bajo la
  etiqueta del aeropuerto nuevo. Los slots cuyo aeropuerto no cambia se conservan, que es
  lo que permite tolerar el fallo transitorio.

- **El QNH cacheado no caducaba y podía penalizar con un valor de días atrás**
  (`WeatherService`):

  `_qnhCache` guardaba el último QNH bueno por aeropuerto **sin marca de tiempo** y se
  devolvía como último recurso cuando NavData y aviationweather fallaban. El QNH es una
  magnitud meteorológica, no estática: comparar el altímetro del avión contra un valor
  viejo podía penalizar por una diferencia de >2 hPa que ya no existe, o dar por bueno un
  QNH que sí cambió.

  La caché pasa a guardar `(Qnh, FetchedAt)` con **TTL de 1 hora** (un METAR es válido
  ~1 h y se emite cada 30 min). Un valor caducado se descarta y se elimina de la caché, y
  se devuelve `null` — que el scoring interpreta como "no se pudo comprobar" y **no
  penaliza**. Se elige ese lado del compromiso a propósito: ante un dato que ya no
  representa la realidad, omitir el criterio es más honesto que puntuar con él.

- **`LoadRoute` no descartaba los resultados obsoletos: ganaba el que terminara último**
  (`MapRouteController`):

  Cada cambio en el sidebar (pista, SID, STAR, transición) lanzaba un `Task.Run` sin
  cancelación ni serialización. Si una carga antigua terminaba *después* de una nueva,
  su commit pintaba la ruta y poblaba el sidebar de un procedimiento ya descartado. Un
  cambio de pista dispara además una recarga completa de NavData, así que dos carreras
  consecutivas son lo normal, no la excepción. El spinner tenía el mismo problema: la
  primera tarea en terminar lo apagaba mientras la segunda seguía trabajando, dando la
  impresión de que la recarga había acabado.

  Se añade un **token de generación** (`_routeGeneration`, sellado con `Interlocked`): la
  carga que ya no es la más reciente aborta en el arranque de la tarea y, lo que importa,
  no aplica su commit a la UI. El `StopSpin` vive dentro del commit, así que solo la carga
  vigente apaga el spinner.

  Se eligió el token de generación sobre un `CancellationTokenSource` por proporción: el
  cuerpo de `LoadRoute` son ~700 líneas de geometría y llamadas a NavData, y salpicarlo de
  comprobaciones de cancelación habría sido un cambio mucho mayor con el mismo resultado
  para el caso real (el commit era el único punto donde el daño se materializaba).

### Documented

- Nota de concurrencia en `CLAUDE.md` sobre el token de generación de `LoadRoute` y el TTL
  del QNH.


## [0.9.6] — 2026-09-21

### Fixed

- **"PIREP FILED" falso: el fallback de `/file` decidía con el campo equivocado**
  (`FlightManager.Lifecycle`, `ApiService`, `Models/Pirep`):

  phpVMS puede archivar el PIREP y aun así devolver un código HTTP no-2xx, así que desde
  v0.7.7 `FilePirep()` consulta el estado real con `GET api/pireps/{id}` antes de asumir
  fallo. El problema era **con qué campo decidía**:

  ```csharp
  if (pirepDetail?.Status != null &&
      pirepDetail.Status != "1" && pirepDetail.Status != "6")
      success = true;   // <-- "archivado"
  ```

  `Status` es un **código de fase ACARS** (`"BST"`, `"TXI"`, `"FIN"`… — los mismos que esta
  app envía vía `FlightPhaseHelper.GetStatusCode`), no un número de estado. Comparado
  contra `"1"`/`"6"` daba siempre distinto, de modo que **cualquier respuesta no nula se
  interpretaba como "PIREP archivado"**. Si el `/file` fallaba de verdad pero el `GET`
  respondía, el piloto veía "PIREP FILED — SCORE: XX/100", el botón SEND se desactivaba y
  el vuelo **no quedaba registrado**.

  La raíz estaba en `ApiService.GetPirepDetail()`: **no leía el campo `state`** —el
  numérico correcto, y el que `GetActivePireps()` ya usa para filtrar (`state == 0`)—
  dejando `Pirep.State` sin poblar. El fallback no tenía acceso a la información correcta y
  usaba la que sí tenía.

  **Fix:**
  - `GetPirepDetail()` puebla `State` desde `item["state"]`; si el campo no viene usa
    `Pirep.UnknownState` (-1), distinto de `InProgress = 0` para que un DTO sin poblar no
    se confunda con un estado leído del servidor.
  - Nuevo `PirepState` (enum) y `Pirep.IsActiveState(int?)`: un PIREP sigue activo solo en
    `InProgress` (0) o `Paused` (1); cualquier otro estado significa archivado.
  - El fallback usa `state`. **Ante un estado ilegible devuelve "activo"**, es decir no
    afirma que el PIREP se archivó: se prefiere que el piloto vea "no se pudo enviar" y
    pueda reintentar antes que perder el vuelo en silencio.

  > **Sobre los códigos de estado:** solo `InProgress = 0` está verificado contra
  > producción (es el filtro que usa `GetActivePireps` y funciona). El resto sigue la tabla
  > de estados de phpVMS, que no se pudo consultar en línea durante este cambio. Si se
  > observa un PIREP real, conviene confirmarlos: un valor equivocado aquí solo puede hacer
  > que un vuelo *no* se dé por enviado (el lado conservador), nunca al revés.

### Added

- `vmsOpenAcars.Tests/PirepStateTests.cs` — 13 tests de la clasificación de estado de
  PIREP, incluido el caso que motivó el fix (estado ilegible → no afirmar archivado).
  Suite total: **145 tests**.

---

## [0.9.4] — 2026-09-21

### Added

- **Proyecto de tests `vmsOpenAcars.Tests/` — 132 tests de `ScoringService`, todos en
  verde** (`vmsOpenAcars.Tests/ScoringServiceTests.cs`):

  El `CLAUDE.md` y el `CHANGELOG` de v0.8.0 documentaban desde entonces un proyecto
  `vmsOpenAcars.Tests/` con 66 tests MSTest que **nunca existió en el repositorio** —
  ni carpeta, ni `.csproj`, ni rastro en el historial de git. El motor de scoring, que
  es lo que decide la nota del piloto, llevaba 5 releases sin ninguna red de seguridad.

  La suite cubre los 17 criterios y sus umbrales con **un test por frontera, siempre en
  sus dos lados** (`≤150` penaliza 0 y `151` penaliza 5), porque es ahí donde un cambio
  de `<` por `<=` pasa desapercibido. Además:

  - Todos los tests parten de un vuelo perfecto (score 100, cero deducciones) y añaden
    **una sola** violación, de modo que la deducción observada es atribuible sin
    ambigüedad a ese criterio.
  - `AllCriteria_AreIndividuallyAttributable` exige **17 líneas de desglose únicas**: es
    el test de regresión del bug de contador compartido entre STD y QNH.
  - `Score_IsFlooredAtZero` lleva el vuelo a >100 pts de deducción bruta.
  - Regresión explícita del criterio omitido sin datos de aterrizaje.

  El proyecto referencia el `.exe` de la aplicación (el scoring vive en un WinExe) con un
  `ProjectReference` `ReferenceOutputAssembly=false` que solo fuerza el **orden** de
  compilación, más un `<Reference>` que sí copia el assembly para el runtime.

  Ejecución:
  ```
  msbuild vmsOpenAcars.sln /p:Configuration=Debug
  vstest.console.exe vmsOpenAcars.Tests\bin\Debug\vmsOpenAcars.Tests.dll
  ```

  En Release el proyecto de tests **no se compila** (la solución mapea su configuración
  Release a ActiveCfg Debug sin `Build.0`), para que no entre en el paquete distribuible.

### Fixed

- **Touch-and-go / stop-and-go dejaban la máquina de fases congelada en `TaxiIn`**
  (`FlightPhaseStateMachine`):

  Si el avión aterrizaba y deceleraba por debajo de 40 kt, la transición
  `AfterLanding → TaxiIn` disparaba antes de que el piloto aplicara potencia. A partir de
  ahí, el segundo vuelo era irrecuperable: `HandleAirPhases` **no tenía `case TaxiIn`**,
  así que la máquina se quedaba en `TaxiIn` indefinidamente y `OnBlock` nunca podía
  alcanzarse (exige GS<1 en tierra). El caso de touch-and-go solo era alcanzable desde
  `AfterLanding`, y el aterrizaje lento lo saltaba.

  Dos causas independientes:
  1. **`_wasOnGround` solo se actualizaba dentro del `case Takeoff`** (`if (... &&
     CurrentPhase == FlightPhase.Takeoff)`). Tras el aterrizaje quedaba fijado en `true`
     para siempre, de modo que `HandleAirPhases` no volvía a ejecutarse nunca más. Ahora
     se refresca de forma incondicional (salvo en el early-return del touchdown).
  2. **`TaxiIn` no manejaba el despegue.** El caso de touch-and-go se comparte ahora entre
     `AfterLanding` y `TaxiIn`, con la misma condición (GS>60 kt y ≥5 s desde el
     touchdown), de modo que ambos caminos de aterrizaje convergen.

  También se limpia `_takeoffRollStart` al detectar un nuevo aterrizaje y al pasar por
  `TaxiIn` con GS>60: los timestamps son absolutos y sobrevivían al aterrizaje, pudiendo
  disparar `TakeoffRoll` al primer ciclo del siguiente rodaje.

  **Nota:** sigue siendo un touch-and-go simplificado — el `ApproachBuffer` se limpia y la
  segunda aproximación se puntúa desde cero, pero la **primera** ya quedó registrada en el
  PIREP vía ACARS. Un touch-and-go de entrenamiento (varios ciclos) no está soportado como
  tal; lo que se corrige aquí es que el vuelo no quede bloqueado.

- **Un aterrizaje no capturado se puntuaba como "Butter" y enviaba `landing_rate = 0`**
  (`ScoringService`, `FlightScoreData`, `FlightManager`, `PirepBuilder`, `AcarsReporter`,
  `FlightRecord`, `LandingAnalysisForm`, `FlightHistoryForm`):

  `LandingRate` es un `int` no anulable y se rellenaba con `_td.Fpm ?? 0`. Es decir: si el
  touchdown nunca se detectaba, el criterio de mayor peso del sistema (**−40 pts**) se
  evaluaba como un aterrizaje perfecto de 0 fpm, la calificación cualitativa salía
  **"Butter"** y a phpVMS se le enviaba `landing_rate = 0` como si fuera un dato real.

  Se distingue "sin datos" de "0 fpm" con un centinela explícito
  (`ScoringService.NoLandingData = -1`) más el flag `FlightScoreData.LandingDataCaptured`,
  en lugar de cambiar el tipo a `int?`: ese valor fluye al esquema SQLite y al payload de
  phpVMS, donde un cambio de tipo forzaría una migración.

  - El criterio Landing Rate **se omite** cuando no hay datos (con red de seguridad: el
    flag *o* el centinela bastan, para que un constructor descuidado no devuelva un
    "Butter" gratis).
  - La calificación pasa a `"Unknown"` → `Score_Unknown` ("Sin datos de aterrizaje" /
    "No landing data").
  - `FlightRecord.DisplayLandingRate` muestra `—` en el LOGBOOK.
  - El centinela **nunca** llega a phpVMS: `PirepBuilder` lo normaliza a `0` en el payload.
  - Un 0 fpm real sigue puntuando como Butter (test de regresión).

- **`App.config` deja de estar trackeado en git** (`.gitignore` ya lo declaraba):

  La regla `App.config` del `.gitignore` no tenía efecto porque el archivo estaba
  añadido al índice: una regla de ignore no destrackea un archivo ya seguido. El archivo
  local se conserva intacto (es la configuración de desarrollo), pero `git rm --cached`
  impide que vuelva a subirse por accidente. Ver la nota de credenciales en `CLAUDE.md`.

### Documented

- `CLAUDE.md`: eliminada la referencia al proyecto de tests inexistente, que ahora sí
  existe y se describe con su comando de ejecución.
- `Docs/architecture.md`: nueva sección "Tests" en las notas de build.

---

## [0.9.5] — 2026-09-21

### Fixed

- **Carreras de datos reales entre el hilo de polling y las tareas de NavData**
  (`TelemetryCoordinator`, `TouchdownState`, `FlightManager`):

  Tres estructuras se escribían desde `Task.Run` mientras el hilo de polling (20 Hz) las
  leía y modificaba en paralelo. Ninguna estaba sincronizada.

  1. **`ApproachBuffer` era un `List<T>` desnudo.** `Add` se hacía en el hilo de polling
     (`ProcessRawData`) mientras `ReconfirmApproachRunway` le hacía `Clear()` desde un
     `Task.Run` (cambio de pista o desvío), y `SaveLandingRecord` lo enumeraba. La
     mutación concurrente de `List<T>` es la clase de fallo que corrompe el estado
     interno del array y puede lanzar `IndexOutOfRangeException` dentro de `List.Add`.
     Ahora está encapsulado tras un lock con `AddApproachPoint`/`ClearApproachBuffer`/
     `ApproachBufferCount`/`SnapshotApproachBuffer`; `AcarsReporter` trabaja sobre una
     **instantánea**, no sobre la lista viva.

  2. **`TouchdownState.SetRunwayData` hacía tres escrituras independientes**
     (`DistanceFt`, `CenterlineDeviationFt`, `RunwayName`) desde `Task.Run`, mientras
     `BuildScoreData` y `SnapshotLandingRecord` las leen. Un lector podía observar un
     conjunto a medio actualizar — nombre de pista nuevo con la distancia anterior — que
     es exactamente lo que decide la penalización de Touchdown Zone. Las tres se publican
     ahora como una única referencia inmutable (`RunwayGeometry`) vía `volatile`, de modo
     que el lector ve el conjunto anterior completo o el nuevo completo.

  3. **`_arrivalAirportElevation` era `double?`** (struct de 16 bytes: escritura y lectura
     no atómicas) publicado desde `Task.Run` y leído en cada ciclo de telemetría por
     `ReferenceAirportElevation` y `BuildPhaseInput()`. Pasa a almacenarse como su patrón
     de bits en un `long` y accederse con `Interlocked`, con `double.NaN` como "sin dato".
     La API pública (`ArrivalAirportElevationFt`) sigue siendo `double?`, así que los
     consumidores no cambian.

     > Nota: C# no permite `volatile` sobre `double` ni sobre `long` (solo tipos de hasta
     > 32 bits), que es la razón del patrón de bits en lugar de un campo `volatile`.

  `_effectiveDestination` y `_divertedAirport` pasan a `volatile` (referencias: la
  escritura ya era atómica, pero faltaba la visibilidad entre hilos).

### Changed

- **`IsApproachStabilized` duplicaba la lógica de velocidad del gate de scoring con otro
  valor** (`FlightManager`): el indicador STABLE/UNSTABLE de la UI usaba una ventana fija
  de **100–160 kt**, mientras el gate de 1 000 ft que puntúa usa
  `AircraftPerformanceTable.GetApproachSpeedRange(icao)` (65–100 en Cat A, 140–185 en
  Cat D). El piloto podía ver "✅ STABLE" en una aeronave ligera que el gate habría
  penalizado, o "⚠️ UNSTABLE" en un wide-body perfectamente estable. Ahora ambos leen la
  misma fuente; era el último sitio con un umbral de velocidad hardcodeado.

- **Debounce de luces: aclarado que las dos capas no son redundantes** (`FlightManager`):
  el informe de auditoría lo señaló como "doble debounce con latencia ~4.5 s", pero el
  análisis del flujo real muestra que son **dos cadenas paralelas sobre el mismo dato
  crudo**, no serie: `FsuipcService` (hold 2.5 s) debouncea solo la *emisión* de sus
  eventos `*LightChanged` (log y anuncios de cabina), mientras `FlightManager` debouncea
  el *estado* que consumen las penalizaciones. Los flags de `RawTelemetryData` son crudos
  —`FsuipcService` nunca los filtra— así que sin la segunda capa el scoring evaluaría el
  bitfield sin debouncear. **No se ha cambiado la lógica**; se alineó el umbral a 2.5 s
  (mismo flicker absorbido en ambas capas) y se documentó el porqué de cada una.

### Documented

- `CLAUDE.md` / `Docs/architecture.md`: notas de concurrencia en los puntos de captura de
  aproximación y en el estado de touchdown.

---

## [0.9.3] — 2026-09-21

### Security

- **Credenciales reales de producción comiteadas en el repositorio** (`App.config`,
  `App.Release.config`, `Helpers/AppConfig.cs`):

  El repositorio contenía la API key de phpVMS de producción
  (`vms_api_key`), la del servicio NavData (`navdata_api_key`, presente **dos veces**:
  en `App.config` y como valor por defecto en `AppConfig.cs`) y el usuario personal de
  SimBrief.

  La separación correcta es **dev vs. distribución**, no "vaciar todo":
  - **`App.Release.config`** (plantilla publicable) pasa a ser neutra: placeholders en
    lugar de la URL de la aerolínea, la API key de NavData, el nombre de aerolínea y la
    ruta de la BD del LOGBOOK.
  - **`App.config`** (configuración local del desarrollador, no se distribuye) conserva
    las claves del entorno propio, para no tener que reconfigurar la app en cada
    compilación. Ahora lleva un aviso explícito de ese rol.
  - **`Helpers/AppConfig.cs`** es donde estaba el problema real: aunque un despliegue
    limpiara su `.config`, el código seguía inyectando la clave de NavData como default.
    `NavDataApiUrl`/`NavDataApiKey` ya no tienen valor por defecto.
  - `navdata_api_domain` se deja vacío en `App.config` a propósito, para que
    `X-Origin-Domain` siga derivándose de `vms_api_url` (comportamiento idéntico al
    anterior a este cambio).

  > **Acción requerida:** las claves de NavData y phpVMS estuvieron comiteadas, así que
  > **deben rotarse** en sus respectivos servicios — eliminarlas de la plantilla de
  > distribución no las invalida.

- **La API key de phpVMS se enviaba a simbrief.com** (`IApiService`, `ApiService`,
  `SimbriefEnhancedService`, `MainViewModel`):

  `IApiService` exponía el `HttpClient` autenticado de phpVMS
  (`x-api-key` en `DefaultRequestHeaders`) y se reutilizaba para peticiones a terceros:
  el fetch del OFP a `simbrief.com` y la descarga del PDF del OFP. En cada vuelo, la
  credencial del piloto viajaba a un host externo.

  **Fix en tres partes:**
  1. Nuevo cliente dedicado `HttpClientProvider.Simbrief` — sin cabeceras de phpVMS.
     `SimbriefEnhancedService` y `DownloadOFPPdfAsync` lo usan.
  2. `HttpClient` eliminado de `IApiService` (permanece en `ApiService` con un comentario
     advirtiendo que es solo para el mismo host). `SimbriefEnhancedService` ya no recibe
     `IApiService` en su constructor: no puede alcanzar el cliente autenticado.
  3. Las tres llamadas que `PhpVmsFlightService` hacía con el cliente crudo
     (`api/flights`, `api/fleet`, `POST api/user/bids`) se encapsulan en
     `IApiService.GetAsync`/`PostJsonAsync`.

- **Credenciales enviadas sin escapar** — el usuario de SimBrief se interpolaba en la
  query string sin codificar; ahora usa `Uri.EscapeDataString`.

### Fixed

- **`GetStatusCode` y `FromPirepStatus` no compartían vocabulario — fase errónea al
  reanudar un PIREP** (`Helpers/FlightPhaseHelper.cs`):

  `GetStatusCode` emite `PBT/TOF/ICL/APR/LAN`, pero `FromPirepStatus` buscaba
  `PBK/TKF/CLB/DSC/LND`: ninguno de los códigos que este cliente envía era reconocido.
  Al reanudar un vuelo la fase restaurada caía al `default` (Enroute). Peor: `"APR"` — que
  esta app usa para **Descent** — se mapeaba a **Approach**, y `"FIN"` (Approach) no se
  reconocía en absoluto.

  `FromPirepStatus` ahora invierte `PhaseToStatusCode` para resolver primero el
  vocabulario propio, y solo después aplica un diccionario de alias de otras fuentes
  ACARS. Ambos sentidos ya **no pueden desincronizarse** al añadir una fase.

- **El intervalo de reporte por fase era código muerto** (`FsuipcService`,
  `MainViewModel`):

  `FsuipcService.SetUpdateIntervalForPhase()` no se llamaba desde ningún sitio, así que
  `_currentPhaseInterval` se quedaba en su valor inicial (30 s) durante todo el vuelo y
  las seis claves `update_interval_*` de `App.config` no tenían ningún efecto: el reporte
  de posición a phpVMS salía a una cadencia fija. Ahora se actualiza en
  `OnFlightPhaseChanged`, restaurando la tabla documentada (5 s en despegue/llegada a
  30 s en crucero).

  > Este cambio **sí altera el volumen de tráfico** hacia phpVMS respecto a v0.9.2
  > (más posiciones en despegue, aproximación y rodaje; menos en crucero). No afecta al
  > bucle de telemetría ni a la máquina de fases, que corren a ritmo completo vía
  > `RawDataUpdated`. Conviene validarlo en vuelo.

- **La trayectoria de aproximación se descartaba aunque el guardado fallara**
  (`ViewModels/AcarsReporter.cs`):

  `ApproachBuffer.Clear()` estaba fuera del `if (newId > 0)`, de modo que un fallo de
  `SaveFlight` (que devuelve −1) logueaba el error y aun así borraba el buffer — la única
  copia de los puntos de aproximación. Ahora solo se limpia si el registro se persistió.

- **El check de presión estándar consumía el tope del QNH** (`ApproachValidator`,
  `ScoringService`, `FlightScoreData`, `PirepBuilder`):

  `CheckStdPressure` (aplicar 1013 al cruzar la altitud de transición en subida)
  incrementaba `QnhViolations`, el mismo contador que los checks de QNH de salida y
  llegada, sujeto a un tope compartido de 10 pts. Un STD incorrecto podía agotar el tope
  y **enmascarar** la penalización del QNH de llegada — que es precisamente el check con
  más consecuencias del sistema. Pasa a ser un criterio propio
  (`StdPressureViolation`, −5 pts), independiente y visible en el desglose del score.

- **`NullReferenceException` al arrancar sin configuración** (`UI/Forms/MainForm.cs`):

  Si `vms_api_url`/`vms_api_key` estaban vacíos, `_viewModel` quedaba `null` y
  `InitializeViewModel()` lo desreferenciaba **fuera** del `try`, abortando el arranque
  con una excepción sin mensaje útil. Ahora muestra un aviso explicando qué configurar y
  retorna limpiamente.

- **`navdata_api_domain` documentada pero ignorada** (`Helpers/AppConfig.cs`):

  `CLAUDE.md` y `docs` describían la clave `navdata_api_domain`, pero `NavDataApiDomain`
  siempre derivaba el host de `vms_api_url`, ignorando la clave. Ahora respeta el valor
  explícito si está configurado y solo deriva del host como fallback.

### Documented

- Corregido el conteo de criterios de scoring: son **17** (no 14). El criterio
  **Engine Stabilization** (−5 pts) no aparecía en ninguna documentación pese a existir
  en `ScoringService` con entrada propia en `PirepBuilder`. El comentario XML de la clase
  afirmaba una suma máxima de 120 pts listando solo 8 criterios: corregido.

---

## [0.9.2] — 2026-09-20

### Fixed

- **Falso "TAKEOFF ROLL" durante un pico breve de velocidad en taxi — penalizaba strobe/landing
  lights y QNH de salida sin haber estado en pista** (`FlightPhaseStateMachine`, `FlightManager`,
  `ApproachValidator`, `NavDataService`):

  PIREP real en curso (`E7DK47e88XdabzoL`, SKRG rwy01→SKBQ) reportado por el usuario: rodando por
  la calle A (paralela a la pista 01/19), la velocidad en tierra cruzó momentáneamente 30 kt y el
  sistema interpretó eso como el inicio del despegue. La fase revirtió a `TaxiOut` dos segundos
  después, pero para entonces ya se habían aplicado, de forma irreversible, tres penalizaciones
  de -5 pts (landing lights apagadas, strobe apagada, QNH de salida incorrecto) pensadas para un
  despegue real. El log también mostró `🛫️ PISTA 19 | ALINEACIÓN: 6325 ft desde umbral | CL: 614
  ft de desviación` — geométricamente imposible para una pista real, confirmando que el sistema
  "detectó" la pista sobre la calle paralela, no sobre el asfalto.

  Causa: `FlightPhaseStateMachine.cs`'s transición `TaxiOut → TakeoffRoll` (`GS>30 kt && Pitch<1.0°`)
  era la única de toda la máquina de fases sin debounce — disparaba con una sola muestra de
  telemetría. En cuanto disparaba, `FlightManager.CheckProcedureAtPhaseEntry` evaluaba de forma
  irreversible ("una sola vez por transición de fase") las luces de despegue
  (`ApproachValidator.CheckPhaseEntryLights`) y el QNH de salida (`CheckQnhAsync`). Además,
  `NavDataService.ProjectOnRunway` (usada por `FindTakeoffRunway`/`FindTouchdownRunway`)
  seleccionaba la pista más cercana solo por rumbo (45° de tolerancia, sin validar posición) y no
  tenía fallback a `null` cuando ninguna pista pasaba el chequeo de footprint — devolvía el mejor
  candidato por rumbo igual, geométricamente inválido.

  **Fix, tres partes:** (1) `TaxiOut → TakeoffRoll` ahora exige `GS>30 kt` sostenido 5 s
  (`_takeoffRollStart`/`TakeoffRollConfirmSec`), mismo patrón "temporizador pendiente" que las
  demás transiciones de esta máquina de estados. (2) `ProjectOnRunway` retorna `null` si ninguna
  pista pasa `WithinFootprint` tras la desambiguación de paralelas — mismo criterio que ya usaba
  `GetRunwayThreshold`. (3) Defensa en profundidad: nuevos guards
  `ApproachValidator._departureQnhChecked`/`_takeoffLightsChecked` (reset en `Reset()`) evitan que
  un rebote de fase repetido, o un rechazo de despegue real seguido de un segundo intento,
  penalice dos veces — ninguno de los dos checks tenía guard de "ya evaluado este vuelo" (a
  diferencia del STD de climb o el QNH de llegada).

---

## [0.9.1] — 2026-09-19

### Fixed

- **Falsos positivos de desvío durante giros de STAR — nunca se revertían** (`TelemetryCoordinator`,
  `FlightManager`, `NavDataService`/`INavDataService`, `Db/RunwayService`):

  Vuelo real (`9QJYgErnggMdgKPO`, SKLT→SKBO) reveló que `ReconfirmApproachRunway` podía marcar
  como "desvío" un aeropuerto que el avión solo cruzaba de pasada durante un giro de STAR — el
  log mostró `⚠️ DESVÍO DETECTADO — aproximando a SKGY` (18:27:44) seguido de `⚠️ DESVÍO
  DETECTADO — aproximando a SKMA` (18:33:31), ambos falsos positivos a decenas de NM de SKBO. El
  tracking local se autocorrigió casi de inmediato (`↻ RUNWAY UPDATED — 14L (SKBO)` desde las
  18:35:10, sostenido ~4 min, sobreviviendo un touch-and-go y una segunda aproximación completa),
  pero el PIREP se fileó igual con `arr_airport_id` corregido a SKMA — el falso positivo nunca se
  revirtió pese a que el destino planeado sí se reconfirmó reiteradamente antes del touchdown.

  Confirmado en vivo contra NavData con las coordenadas exactas del log: `GET
  /nearest/approach-airport/` matcheó SKGY con `heading_diff_deg: 3.1` (coincidencia casual de
  rumbo durante el giro) pero `cross_track_nm: 11.36` — el avión estaba a más de 11 NM del eje
  extendido de esa pista, nada parecido a una aproximación real.

  **Causa 1 — sin filtro de plausibilidad geométrica:** el endpoint ya devuelve `cross_track_nm`
  en la respuesta, pero `NearestApproachAirportResult` lo descartaba. **Causa 2 — sin
  reconciliación:** `SetEffectiveDestination`/`SetDivertedAirport`/`SetArrivalAirportElevation`
  solo se reseteaban en `ResetFlightState()`/`ResumeFlight()` (inicio/fin de vuelo) — cuando un
  poll posterior volvía a confirmar el destino planeado, solo se actualizaban las variables
  locales de tracking (`_approachThreshold`/`_approachDestination`), nunca los flags de
  `FlightManager`.

  **Fix:** (1) `cross_track_nm` mapeado a `NearestApproachAirportResult.CrossTrackNm`;
  `ReconfirmApproachRunway` exige `≤ 3.0 NM` (o ausente) antes de aceptar un match como desvío
  genuino. (2) Nuevo `FlightManager.ClearDivertedAirport()`, llamado en cuanto un poll
  no-desviado reconfirma el destino planeado — revierte los tres campos a `null`
  (`EffectiveDestination ?? DestIcao` ya maneja ese fallback en `ApproachValidator`/`FilePirep()`).
  Nuevo log `Lnm_DiversionReverted` cuando hay una reversión real.

  Evaluado y descartado del alcance: filtro de tamaño de pista (`length_ft`/`width_ft` —
  propuesto con SKMA 70 ft / SKGY 66 ft de ancho como evidencia de que un A320 no cabría; el
  endpoint no expone esos campos y el filtro de `cross_track_nm` ya cubre el caso real sin ese
  costo) y conciencia de fixpoints de STAR (mismo motivo).

  Claves de log nuevas: `Lnm_DiversionReverted` (`Languages/en.json` + `es.json`).

---

## [0.9.0] — 2026-09-19

### Fixed

- **La elevación de referencia (AGL) no se actualizaba al confirmar un desvío — landing log vacío,
  gate de Stabilized Approach sin disparar** (`FlightManager`, `FlightManager.Telemetry`,
  `TelemetryCoordinator`, `NavDataService`/`INavDataService`):

  Confirmado en un vuelo real de prueba tras v0.8.10 (SKRG→SKCL, aterrizó en SKBO): el log mostró
  `⚠️ Landing log no grabado: solo 0 puntos en buffer (mínimo 3)`. Causa: `FlightManager.
  ReferenceAirportElevation` seguía devolviendo siempre `_activePlan.DestinationElevation` (SKCL,
  3162 ft) para todas las fases de llegada, **incluso después de que `SetEffectiveDestination`/
  `SetDivertedAirport` ya habían confirmado el desvío a SKBO (8361 ft)**. Con ~5200 ft de
  diferencia, el AGL calculado (`CurrentAGL`) nunca bajaba de 3000 ft ni en el touchdown real —
  el gate de captura del buffer de aproximación (`computedAgl < 3000` en `TelemetryCoordinator`)
  nunca se cumplía. Evidencia adicional en un log de una sesión anterior:
  `"Luces LANDING ENCENDIDAS (13843 ft AGL)"` con altitud real 16977 ft —
  `16977 − 3162 (SKCL) ≈ 13815`, coincide casi exacto con el AGL mal calculado.

  Había **tres** lugares independientes con el mismo patrón (ninguno consultaba el desvío
  confirmado):
  - `FlightManager.ReferenceAirportElevation` → `CurrentAGL` → gate de Stabilized Approach,
    `IsApproachStabilized`, `computedAgl` en `TelemetryCoordinator` (polling + captura de buffer),
    mensajes de log/OSD "(N ft AGL)".
  - `FlightManager.Telemetry.cs::BuildPhaseInput().DestinationElevation` → `FlightPhaseStateMachine`'s
    `altAboveDest` → la transición `Descent → Approach` (misma causa raíz documentada en v0.8.10
    como "por qué Approach puede no alcanzarse nunca" — corregir esto la resuelve de rebote).
  - `Helpers/FlightPhaseHelper.cs::GetTerrainElevation` → `TelemetryCoordinator.PrepareTelemetry`'s
    `altitude_agl` enviado a phpVMS en cada posición ACARS.

  **Fix:** nuevo campo cacheado `FlightManager._arrivalAirportElevation` (+ `SetArrivalAirportElevation`/
  `ArrivalAirportElevationFt`), seteado en los mismos dos call sites donde ya se confirma el desvío
  (`TelemetryCoordinator.ReconfirmApproachRunway`, `LookupRunwayData`) vía el nuevo
  `NavDataService.GetAirportElevationFt(icao)` (usa `NavDataClient.GetAirportInfo(icao)?.ElevationFt`,
  síncrono, carga on-demand — mismo patrón que `GetRunwayThreshold`). `ReferenceAirportElevation` y
  `BuildPhaseInput()` ahora hacen `_arrivalAirportElevation ?? <elevación planeada>`; `PrepareTelemetry`
  usa el mismo override para `altitude_agl`. Si la consulta a NavData falla, se mantiene el valor
  anterior (nunca cae a `0`, que sería peor).

  **Efecto colateral positivo:** al corregir `BuildPhaseInput().DestinationElevation`, la transición
  `Descent → Approach` de `FlightPhaseStateMachine` ahora también funciona correctamente para desvíos
  con diferencia de elevación grande — esto resuelve la limitación documentada en v0.8.10
  ("Stabilized Approach nunca se evalúa en desvíos severos"); ese criterio (hasta 15 pts) ahora puede
  evaluarse normalmente una vez el desvío se detecta a tiempo.

  **Archivos modificados:**
  - `Services/Interfaces/INavDataService.cs` / `Services/NavDataService.cs` — nuevo
    `GetAirportElevationFt(icao)`
  - `Core/Flight/FlightManager.cs` — nuevo campo `_arrivalAirportElevation`, `SetArrivalAirportElevation`,
    `ArrivalAirportElevationFt`; `ReferenceAirportElevation` actualizado
  - `Core/Flight/FlightManager.Telemetry.cs` — `BuildPhaseInput().DestinationElevation` actualizado
  - `Core/Flight/FlightManager.Lifecycle.cs` — reset del nuevo campo en `ResetFlightState()`/`ResumeFlight()`
  - `ViewModels/TelemetryCoordinator.cs` — fetch+set de elevación en los 2 call sites de desvío;
    override en `PrepareTelemetry`

- **`MovePilotAsync` roto — confirmado 405 en producción** (`FlightManager.Lifecycle`, `ApiService`):

  Confirmado en el mismo vuelo real: `❌ Error al reubicar al piloto en el aeropuerto real de
  llegada: Move pilot failed: {"...":"The PUT method is not supported for route api/user.
  Supported methods: GET, HEAD."...}`. A pesar del error, phpVMS dejó correctamente al piloto y
  al avión en SKBO — evidencia de que phpVMS ya reubica al piloto automáticamente al procesar el
  campo `diversion-airport` del PIREP. Se retiró la llamada rota de `FilePirep()` (mismo criterio
  que `GetNearestAirport` en v0.8.10: el método permanece en `ApiService.cs`, documentado como
  roto vía comentario, sin borrarse). El bloque `UpdatePirep(arr_airport_id)` justo antes no se
  toca — sigue siendo necesario y funciona.

  **Archivos modificados:**
  - `Core/Flight/FlightManager.Lifecycle.cs` — retiro de la llamada a `MovePilotAsync` en `FilePirep()`
  - `Services/ApiService.cs` — comentario documentando el 405 confirmado

---

## [0.8.10] — 2026-09-18

### Fixed

- **Desvío severo (aeropuerto real con elevación muy distinta a la planeada) nunca detectado
  — QNH penalizado sin posibilidad de revisión, pista/ILS nunca resueltos, PIREP dejaba al
  piloto y la aeronave en el destino planeado** (`TelemetryCoordinator`, `ApproachValidator`,
  `FlightManager.Lifecycle`, `ApiService`):

  Reportado con un vuelo real SKRG→SKCL que en realidad voló y aterrizó en SKBO (nunca cerca
  de SKCL ni del alterno filed SKPE). El log ACARS real mostró el status saltando de `APR`
  (código de `Descent`) directo a `LDG`, **sin pasar nunca por `FIN`** (código de `Approach`):
  la fase interna `FlightPhase.Approach` nunca se alcanzó. Causa raíz:
  `FlightManager.Telemetry.cs` hardcodea `DistanceToDestinationNm = -1` siempre, dejando
  muerta la rama de distancia en la transición `Descent → Approach`; solo puede disparar la
  rama de altitud, calculada contra la **elevación del destino planeado** (SKCL, 3162 ft).
  Como SKBO está ~5200 ft más alto, esa condición nunca se cumplió — ni en el touchdown.

  Como todo el mecanismo de detección de desvío (`ReconfirmApproachRunway`, endpoint NavData
  `nearest/approach-airport`) vivía gateado a `FlightPhase.Approach`, nunca corrió para este
  vuelo. El fallback de último recurso en touchdown (`LookupRunwayData` → `IApiService.
  GetNearestAirport`, `GET /api/airports/nearest`) tampoco salvó el caso: probado en vivo
  contra producción, devuelve `404 "No query results for model [App\Models\Airport] NEAREST"`
  — esa ruta no existe en esta instalación de phpVMS, y el fallo se tragaba en un `catch {}`
  silencioso.

  **Fix en tres partes:**

  1. **Detección también en `FlightPhase.Descent`** (`TelemetryCoordinator.ProcessRawData`):
     el gate de `ReconfirmApproachRunway`/captura del buffer de aproximación ahora corre en
     `Descent || Approach`, no solo `Approach`. `OnPhaseChanged` trata ambas fases como un
     superestado único — el reset de `_approachThreshold`/`_approachDestination` solo ocurre
     al entrar al par desde afuera (`Climb → Descent`), no en la transición interna
     `Descent → Approach`, así lo ya resuelto durante Descent sobrevive esa transición.
  2. **Retiro del fallback roto de `GetNearestAirport`** en `LookupRunwayData` (confirmado
     404 en producción) — `LookupRunwayData` vuelve a ser síncrono (`void`). El método sigue
     existiendo en `ApiService.cs` (documentado como roto vía comentario) porque
     `FlightManager.DetectNearestAirport` todavía depende de él — problema separado, no
     corregido aquí.
  3. **QNH de llegada: provisional durante el vuelo, confirmado/revertido al filear**
     (estilo "comisarios de F1", decisión del maintainer): el check de QNH de llegada puede
     disparar antes de que el desvío se detecte, incluso con el fix de la Parte 1 (a mucha
     distancia/altitud todavía). Antes penalizaba de forma inmediata e irreversible contra
     `EffectiveDestination ?? DestIcao` en ese momento. Ahora:
     - `ApproachValidator.CheckArrivalQnhProvisionalAsync` reemplaza a `CheckQnhAsync` en los
       dos call sites de llegada (gate TL−1000 ft y fallback 1000 ft AGL) — loguea/OSD en
       tiempo real pero **no toca `QnhViolations`**, solo guarda un veredicto provisional.
     - `ApproachValidator.FinalizeArrivalQnhAsync` — único punto que suma al contador para el
       componente de llegada. Llamado una sola vez, **awaited**, desde
       `FlightManager.Lifecycle.FilePirep()` antes de `BuildScoreData()`/`ComputeScore()`,
       usando el destino **final** conocido y el QNH **actual** del avión (no el capturado en
       el check temprano). Sin METAR definitivo, nunca puntúa en ningún sentido.
     - Los checks de salida (vs METAR de origen) y de clima (vs STD 1013) no cambiaron —
       nunca son ambiguos, siguen siendo inmediatos y definitivos.

  **Archivos modificados:**
  - `ViewModels/TelemetryCoordinator.cs` — gate de `ProcessRawData` extendido a Descent;
    `OnPhaseChanged` con superestado `{Descent, Approach}`; `LookupRunwayData` vuelve a
    `void`, retirado el fallback a `GetNearestAirport`; retirada la dependencia `IApiService`
    ya sin uso (constructor + call site en `MainViewModel.cs`)
  - `Core/Flight/ApproachValidator.cs` — nuevos campos `_arrivalQnhFinalized`,
    `_provisionalArrivalQnhViolation`; nuevos métodos `CheckArrivalQnhProvisionalAsync`,
    `FinalizeArrivalQnhAsync`; call sites C/D migrados
  - `Core/Flight/FlightManager.Lifecycle.cs` — `FilePirep()` reordenado: `arrivalIcao` se
    calcula antes del scoring y se awaita `FinalizeArrivalQnhAsync` antes de
    `BuildScoreData()`
  - `Services/ApiService.cs` — comentario documentando `GetNearestAirport` como roto
    (404 confirmado en producción)
  - `Languages/en.json` / `es.json` — nuevas claves `Log_QnhPenaltyProvisional`,
    `Log_QnhFinalPenalty`, `Log_QnhPenaltyReversed`, `Log_QnhFinalIndeterminate`

---

## [0.8.9] — 2026-09-18

### Added

- **Detección de aeropuerto de aproximación vía NavData — reemplaza el fallback dest→alt→origin
  y resuelve pistas paralelas** (`NavDataClient`, `NavDataService`, `TelemetryCoordinator`,
  `PirepBuilder`, `FlightManager`):

  phpVMS fue corregido del lado del backend para dejar de inferir diversiones desde
  `alt_airport_id` (poblado siempre por SimBrief, aterrice o no en el alterno) y solo procesar
  una diversión real cuando el pirep incluye el campo `diversion-airport`. Aprovechando el
  cambio, NavData expuso un endpoint dedicado (`GET /nearest/approach-airport/`) que resuelve
  aeropuerto+pista por posición/heading en una sola llamada, con desambiguación de **pistas
  paralelas** por `score` (dominado por `cross_track_nm`, la desviación lateral al eje de cada
  pista — validado por NavData para SKBO 14L/14R, ~355 m de separación, con margen de
  crosswind >20° antes de fallar el desempate).

  **Reemplaza** la cadena dest→alt→origin agregada en v0.8.8 (`TelemetryCoordinator.ProcessRawData`)
  por una **re-confirmación continua** durante toda la fase Approach (throttled a 5 s, activa
  mientras AGL > 1000 ft) — no solo una resolución única: pistas paralelas con un fix inicial
  compartido (ej. SKBO 14L/14R vía AMVES) son geométricamente ambiguas justo en ese fix, y el
  match solo se vuelve confiable cuando el avión diverge hacia el curso final específico. Si el
  resultado cambia respecto al ya confirmado:
  - **Diversión** (ICAO ≠ destino planeado): se marca de inmediato vía
    `FlightManager.SetEffectiveDestination` + nuevo `SetDivertedAirport`, sin esperar a
    resolver la geometría completa del umbral — los gates de QNH/Localizer necesitan esto lo
    antes posible.
  - **Corrección de pista paralela sin diversión** (mismo aeropuerto, pista distinta): limpia
    `ApproachBuffer` (los puntos previos se calcularon contra el umbral equivocado) y relanza
    `LoadApproachData` para recargar el ILS/approach de la pista correcta.

  El fallback dest→alt→origin→`GetNearestAirport` en `LookupRunwayData` (touchdown, v0.8.8) se
  mantiene como red de seguridad si la capa de Approach no llegó a resolver nada.

  **`diversion-airport` en el payload del PIREP** — `PirepBuilder.BuildPayload` se reescribió
  como `Dictionary<string,object>` (antes objeto anónimo) para poder omitir la clave por
  completo cuando no hay desvío, en vez de enviarla como `null` — phpVMS solo procesa una
  diversión si el pirep **incluye** el campo. Se agrega solo si `FlightManager.DivertedAirport`
  no es null.

  **Decisión de diseño:** vmsOpenAcars sigue siendo responsable de garantizar
  `arr_airport_id`/`curr_airport_id` (vía `UpdatePirep`/`MovePilotAsync`, agregados en v0.8.8)
  independientemente de lo que phpVMS procese internamente al recibir `diversion-airport` — no
  se asume ni se depende de eso.

  **Archivos modificados:**
  - `Models/NavData.cs` — `NavApproachAirportResponse`, `NavApproachAirportRunway`
  - `Db/RunwayService.cs` — `NearestApproachAirportResult`
  - `Services/NavDataClient.cs` — `GetNearestApproachAirportAsync`
  - `Services/NavDataService.cs` / `Services/Interfaces/INavDataService.cs` — `FindApproachAirport`
  - `Core/Flight/FlightManager.cs` — `_divertedAirport`, `SetDivertedAirport`, `DivertedAirport`;
    reset en `ResetFlightState`/`ResumeFlight`
  - `Core/Flight/PirepBuilder.cs` — `BuildPayload` ahora `Dictionary<string,object>`;
    `PirepPayloadArgs.DiversionAirport`
  - `Core/Flight/FlightManager.Lifecycle.cs` — pasa `DiversionAirport` a `PirepPayloadArgs`
  - `ViewModels/TelemetryCoordinator.cs` — reemplaza la cadena dest→alt→origin por
    `ReconfirmApproachRunway` (throttled, re-entrante-safe vía `_reconfirmingApproachAirport`)
  - `Languages/en.json` / `es.json` — nueva clave `Lnm_DiversionDetected`

---

## [0.8.8] — 2026-09-17

### Fixed

- **PIREP fileado con `arr_airport_id` incorrecto cuando el aterrizaje real ocurre en un
  aeropuerto distinto al destino planeado** (`TelemetryCoordinator`, `FlightManager.Lifecycle`,
  `PirepBuilder`, `ApproachValidator`):

  Reportado con un vuelo real SKCL→SKBO con alterno SKRG donde el avión en realidad nunca
  llegó a SKBO (heading de touchdown ~020°, coincidente con SKCL rwy 02, no con ninguna pista
  de SKBO). El sistema ya detectaba el mismatch — logueaba
  `⚠️ NavMap: runway not found for SKBO (heading 8°)` — pero no actuaba sobre él: el PIREP se
  fileaba igual con `arr_airport_id = SKBO`, dejando al piloto y a la aeronave "parados" en el
  aeropuerto equivocado en phpVMS. Un segundo caso (emergencia SKBO→SKCG con alterno SKBQ y
  regreso a SKBO) reveló que además el criterio **QNH Compliance** en el gate de aproximación
  seguía validando contra el METAR del destino planeado (SKCG) en vez del aeropuerto realmente
  aproximado (SKBO), porque el `EffectiveDestination` que usa `ApproachValidator` para los
  checks de QNH/Localizer/Minimums nunca se actualizaba con el aeropuerto de salida.

  **Detección en dos capas, ambas cruzando contra el aeropuerto de salida** (su NavData
  siempre está pre-cargado desde el inicio del vuelo):

  1. **Durante Approach** (`TelemetryCoordinator.ProcessRawData`): si `GetRunwayThreshold` no
     matchea ni destino ni alterno planeados, prueba `plan.Origin`. Si matchea, fija
     `EffectiveDestination` **antes** de que se disparen los gates de QNH (TL−1000 ft y
     1000 ft AGL), corrigiendo el METAR usado en tiempo real.
     **Superseded en v0.8.9** por `NavDataService.FindApproachAirport` (endpoint dedicado de
     NavData) — ver esa entrada.
  2. **En touchdown** (`TelemetryCoordinator.LookupRunwayData`): mismo cross-reference como
     red de seguridad si la capa de Approach no llegó a resolver el threshold. Añade además
     `CheckFlownDistance` — heurística secundaria: si la distancia volada es <60% de la
     planeada, loguea aviso de revisión (`Lnm_DistanceMismatch`) independientemente de si
     hubo match de pista.

  **Fallback genérico a cualquier aeropuerto** (`LookupRunwayData`): si destino, alterno
  y origen fallan los tres, consulta `IApiService.GetNearestAirport(lat, lon)`
  (`GET /api/airports/nearest` de phpVMS, ya existente pero solo usado antes para
  validación pre-vuelo) para resolver el ICAO más cercano a la posición real, y reintenta
  `FindTouchdownRunway` contra ese ICAO. `NavDataService`/`NavDataClient` cargan cualquier
  aeropuerto on-demand (no están limitados a los pre-cargados), así que esto generaliza la
  detección a un desvío a **cualquier** aeropuerto, no solo destino/alterno/origen.

  **Corrección del PIREP** — `FlightManager.Lifecycle.FilePirep()`: si `_effectiveDestination`
  difiere del destino planeado, llama a `_apiService.UpdatePirep(id, { arr_airport_id })`
  antes de filear (mismo mecanismo `PUT` ya usado para `block_off_time`/status).
  `PirepBuilder.BuildPayload` también incluye `arr_airport_id` en el payload de `/file` como
  refuerzo. Validado contra producción: el `PUT` es aceptado mientras el PIREP está
  `state=0/in_progress` (el momento exacto en que se llama); un PIREP ya `Accepted` lo
  rechaza con `503`, lo cual no afecta el flujo normal porque la corrección siempre ocurre
  antes de filear.

  **Corrección de la posición del piloto** — mismo punto en `FilePirep()`: llama a
  `_apiService.MovePilotAsync(arrivalIcao)` (`PUT /api/user { curr_airport_id }`). Este
  método ya existía en `ApiService`/`IApiService` (implementado, documentado, nunca
  invocado desde ningún flujo) — sin él, `user.curr_airport` en phpVMS quedaba "parado" en
  el destino planeado nunca alcanzado aunque el `arr_airport_id` del PIREP ya estuviera
  corregido.

  **Archivos modificados:**
  - `ViewModels/TelemetryCoordinator.cs` — fallback a `plan.Origin` y luego a
    `GetNearestAirport` en la detección de threshold de Approach y en `LookupRunwayData`
    (ahora `async Task`); nuevo método `CheckFlownDistance`; el lookup de parking en
    `OnBlock` ahora prefiere `_approachDestination`; nueva dependencia `IApiService`
  - `Core/Flight/FlightManager.Lifecycle.cs` — `FilePirep()` corrige `arr_airport_id` vía
    `UpdatePirep` y reubica al piloto vía `MovePilotAsync` cuando hay mismatch; logs
    `Log_ArrivalAirportCorrected` / `Log_ErrorPilotPositionUpdate`
  - `Core/Flight/PirepBuilder.cs` — `PirepPayloadArgs.ArrivalAirport` + `arr_airport_id` en
    `BuildPayload`
  - `ViewModels/MainViewModel.cs` — pasa `apiService` al constructor de
    `TelemetryCoordinator`
  - `Languages/en.json` / `es.json` — nuevas claves `Lnm_ArrivalAirportMismatch`,
    `Lnm_DistanceMismatch`, `Log_ArrivalAirportCorrected`, `Log_ErrorArrivalAirportUpdate`,
    `Log_ErrorPilotPositionUpdate`

---

## [0.8.7] — 2026-07-26

### Changed

- **Bonificación Single Engine Taxi condicionada al cumplimiento del ciclo de vida de motores**
  (`ScoringService`, `PenaltyState`, `FlightScoreData`, `FlightManager`):

  La bonificación de +5 pts por taxi en un solo motor ahora tiene reglas diferenciadas por tipo
  de propulsión, gestionadas mediante el nuevo enum `ScoredEngineType` en `Models`:

  | Tipo | Regla |
  |---|---|
  | **Piston** | Nunca elegible para la bonificación |
  | **Turboprop** (Q400, ATR, etc.) | Siempre elegible — no requiere cumplimiento de lifecycle |
  | **Jet** / Unknown | Elegible solo si warmup y cool-down fueron cumplidos |

  Para jets, la bonificación se deniega si:
  - `EngineWarmupViolation` — tiempo de ralentí insuficiente al iniciar TakeoffRoll
    (< 120 s con OAT ≥ 5 °C, o < 300 s con OAT < 5 °C)
  - `EngineCooldownViolation` — motores apagados antes de completar los 180 s de cool-down
    post-reversa en TaxiIn

  Cuando se deniega la bonificación, se registra en el log al finalizar el PIREP:
  `"⚠️ Single engine taxi sin bonificación — {razón}"`.

  **Archivos modificados:**
  - `PenaltyState` — nuevos campos `EngineWarmupViolation` / `EngineCooldownViolation`
  - `FlightManager.cs` — setea `EngineWarmupViolation` en TakeoffRoll cuando `CheckPreTakeoff()` falla
  - `FlightManager.Telemetry.cs` — setea `EngineCooldownViolation` en TaxiIn cuando `CheckShutdown()` detecta apagado prematuro
  - `FlightManager.Lifecycle.cs` — propaga flags + categoría de motor a `FlightScoreData`; agrega `using vmsOpenAcars.Services`
  - `FlightScoreData` — nuevas propiedades `EngineType`, `EngineWarmupViolation`, `EngineCooldownViolation`
  - `ScoringResult` — nueva propiedad `SingleEngineTaxiDeniedReason`
  - `PirepBuilder.LogScore` — emite warning cuando `SingleEngineTaxiDeniedReason != null`

---

## [0.8.6] — 2026-07-16

### Added

- **Panel de motores — temperatura y presión de aceite** (`EngineMonitorPanel`):  
  Nueva tercera fila por motor que muestra `OIL {temp}°C  {press}PSI` con código de color:
  rojo (<40 °C, fuera de rango verde), amarillo (40–70 °C, calentando), verde (>70 °C, temperatura
  operacional). La fila de estabilización ahora incluye el objetivo de tiempo: `IDLE 45s/2m` (rojo
  mientras no se alcanza, amarillo si el tiempo se cumplió pero el aceite aún no estabiliza, verde ✓
  cuando todo está en orden). Para motores pre-arrancados sin tiempo rastreado, se sigue mostrando
  `STAB ✓` / `CALENTANDO...` pero con la temperatura real de aceite visible debajo.  
  `EngineLifecycleSnapshot` extendido con `OilTemp1/2`, `OilPress1/2`, `OatCelsius`,
  `RequiredIdleSeconds`; poblados desde `LastRawData` en `FlightManager.GetEngineLifecycleSnapshot()`.

### Fixed

- **Pushback detectado inmediatamente al iniciar vuelo** (`FlightPhaseStateMachine`):  
  Si el avión ya tenía velocidad de suelo > 0,5 kt al pulsar START (tractor de pushback enganchado
  o ruido de GS del sim), el contador de pushback iniciaba desde el primer ciclo y disparaba la
  transición a Pushback tras exactamente `PushbackMinSec = 8 s`, registrando Block Off y penalización
  de salida con 10 min de antelación de forma errónea.  
  Corregido con el flag `_boardingStationaryConfirmed`: el conteo de pushback/taxi solo comienza
  tras observar al menos un ciclo con GS ≤ 0,5 kt durante la fase Boarding. Si el avión ya viene
  en movimiento al iniciar, se ignora hasta que se detenga.

---

## [0.8.5] — 2026-07-14

### Added

- **Engine Lifecycle Monitor** — dos subsistemas nuevos de monitoreo de ciclo de vida de motores:

  **Subsistema 1 — Arranque tardío de motor (`EngineStartMonitor`)**  
  Detecta motores arrancados durante TaxiOut sin suficiente calentamiento en ralentí antes de
  aplicar TOGA. Requisito mínimo: 120 s con OAT ≥ 5 °C, 300 s con OAT < 5 °C. Criterios de
  estabilización para el panel: N2 ≥ 58 % + presión aceite ≥ 15 PSI + temperatura aceite ≥ 40 °C.  
  Motores pre-arrancados (corriendo antes de iniciar el vuelo) no generan penalización; el panel
  muestra `STAB ✓` / `CALENTANDO...` en su lugar. Si un motor se arranca durante TaxiOut y el
  tiempo de ralentí es insuficiente al entrar en TakeoffRoll, se registra advertencia en log y OSD.

  **Subsistema 2 — Cool-down post-aterrizaje (`ThrustReverserMonitor`)**  
  Monitorea el despliegue de reversas tras aterrizaje (offset FSUIPC FLOAT64 0x207C/0x217C,
  umbral 0,6 %). Requiere 180 s de ralentí antes de apagar motores si se usaron reversas.
  Al apagar motores en TaxiIn con cool-down insuficiente se genera advertencia en log.  
  Si el offset retorna siempre 0 tras 30 s post-aterrizaje, el sistema advierte que el addon
  puede no soportar este offset.

  **Panel de motores (`EngineMonitorPanel`)** — nueva fila por motor y barra de reversa:
  - `STAB ✓` (verde) — motor estabilizado (pre-arrancado o tiempo idle suficiente)
  - `CALENTANDO...` (amarillo) — motor corriendo pero aceite aún frío
  - `IDLE 1m30s ✓` / `IDLE 45s` — motor arrancado durante TaxiOut (verde/amarillo)
  - `REV OK` / `REV COOL-DOWN Xs` / `REV —` / `REV N/D` — estado de reversas post-aterrizaje

  **Entradas de log por fase:**
  - TakeoffRoll: estado de cada motor (idle medido o pre-arrancado) + estabilización + OAT
  - Touchdown: confirmación de inicio de monitoreo de reversas
  - TaxiIn: resumen de reversas (pico ENG1/ENG2 %) o aviso de offset sin datos

  **Offsets FSUIPC nuevos en `RawTelemetryData`:**  
  `N2_1`/`N2_2` (0x2220/0x2420 DWORD → %), `Rev1Pct`/`Rev2Pct` (0x207C/0x217C FLOAT64 × 100),
  `OatCelsius` (0x0E8C INT16 ÷ 256).

---

## [0.8.4] — 2026-07-09

### Fixed

- **Error de login con IVAO ID vacío** (`ApiService`): usuarios sin ID de IVAO configurado
  en phpVMS recibían `Login error: Unexpected Error: La cadena de entrada no tiene el
  formato correcto`. phpVMS devuelve `ivao_id` como cadena vacía `""` en esos casos;
  `Value<int>()` llamaba internamente a `Convert.ToInt32("")` lanzando `FormatException`.
  Cambiado a `int.TryParse(...)` que trata `null`, `""` y cualquier no-numérico como `0`.

---

## [0.8.3] — 2026-07-09

### Fixed

- **Auto-actualización bloqueada por `fsuipcClient.dll` en uso** (`Updater`, `MainForm`):
  el Updater esperaba sólo 2 s fijos antes de copiar los archivos. Los DLLs permanecen
  mapeados en el proceso hasta su terminación completa —no sólo hasta que se llama a
  `FSUIPCConnection.Close()`— por lo que 2 s no eran suficientes para el shutdown de
  WinForms. El Updater ahora usa `Process.WaitForExit(30 000)` sobre el proceso por nombre,
  más 500 ms de gracia, eliminando la race condition.  
  Segundo problema: MainForm sobreescribía el `Updater.exe` del paquete de actualización con
  el instalado localmente, impidiendo que las correcciones del propio Updater llegaran a los
  usuarios (dependencia circular). Ahora se usa el `Updater.exe` del paquete si ya existe;
  el local se copia sólo como fallback si el paquete no incluye uno.

---

## [0.8.2] — 2026-07-07

### Fixed

- **Doble detección de touchdown** (`FsuipcService`): el debounce era de 2 s; un rebote del
  avión durante la rodadura generaba un segundo evento 3 s después del aterrizaje real.
  Nuevo `TOUCHDOWN_DEBOUNCE_SECONDS = 10 s` (el debounce de despegue no se modifica).

- **"PISTA DESOCUPADA" prematuro y doble** (`TelemetryCoordinator`): la salida de pista se
  declaraba a la primera lectura negativa del footprint, mientras que la entrada requería
  2 positivas. Se añadió `_pendingRunwayOffCount` — la salida ahora requiere **3 lecturas
  consecutivas** fuera del footprint. Además, un guard de **30 s** en `_lastRunwayVacatedTime`
  impide el re-disparo cuando el avión roza el borde después de haber vacado la pista.

- **Penalización incorrecta por "Bajo Mínimos" tras aterrizaje normal** (`ApproachValidator`,
  `FlightManager.Telemetry`): `BelowMinimums` se activaba al cruzar la DA en cualquier
  approach ILS, incluso en aterrizajes correctos. Se añadió `ClearBelowMinimumsIfLanded()`:
  el flag se limpia en el momento del touchdown, de forma que la penalización sólo persiste
  si el avión cruzó la DA y luego ejecutó una aproximación frustrada.

---

## [0.8.1] — 2026-07-06

### Fixed

- **MapForm — crash al abrir el mapa** (`NullReferenceException` en `MapRouteController.LoadRoute`):
  `_spinner` se inicializaba después de `InitMap()`, pero `InitMap()` ya pasaba `_spinner` al
  constructor de `MapRouteController`. Al llamar a `LoadRoute`, `_spinner.StartSpin()` intentaba
  acceder a un campo nulo. Solución: mover la creación de `SpinnerOverlay` antes de `InitMap()`.

---

## [0.8.0] — 2026-07-03

### Refactored

Gran refactoring arquitectural. No hay cambios funcionales — el comportamiento en vuelo
y el scoring son idénticos a v0.7.8.

**Core — FlightManager descompuesto** (`~2 000 l` → `532 l` + archivos satélite):
- `FlightPhaseStateMachine.cs` — máquina de estados de fase, umbrales y debounce
- `ApproachValidator.cs` — approach estabilizado 1 000 ft, localizer, DA/MDA
- `TouchdownState.cs` — touchdown data: TDZ, centreline, g-force, bank, pitch
- `PenaltyState.cs` — acumulación de penalizaciones y violaciones
- `FlightManager.Telemetry.cs` — procesamiento de telemetría raw
- `FlightManager.Lifecycle.cs` — ciclo de vida del PIREP (prefile, file, resume)

**ViewModels — MainViewModel descompuesto** (`~2 450 l` → `711 l` + archivos satélite):
- `TelemetryCoordinator.cs` — puente datos raw → FlightManager (throttling, debounce UI)
- `AcarsReporter.cs` — envío de PIREP, resume desde historial, checkpoint 60 s

**UI/Map — MapForm descompuesto** (`~4 100 l` → `1 473 l` + controladores):
- `MapRouteController.cs` — `LoadRoute`, SID/STAR virtual, suavizado Bézier
- `MapRouteController.Approach.cs` — overlay de aproximación y missed approach
- `MapRouteController.Helpers.cs` — 22 helpers estáticos (arcos DME, departure arc,
  hold racetrack, matching de procedimientos, GeodesicBearing, DistanceKm, etc.)
- `MapOverlayManager.cs` — overlays de airspaces y estaciones ATC IVAO
- `SidebarController.cs` — panel SID/STAR/APP, link carta de aproximación

**Interfaces de servicio** (`Services/Interfaces/`):
- `IApiService`, `IMetarService` y demás — desacoplamiento para testabilidad

### Added

- **Proyecto MSTest** `vmsOpenAcars.Tests/` con **66 tests de `ScoringService`** cubriendo
  todos los criterios y umbrales documentados en CLAUDE.md.

---

## [0.7.8] — 2026-07-01

### Fixed

- **PIREP archivado por phpVMS al recibir status="ARR", bloqueando el endpoint /file** — al
  entrar en fase OnBlock, `FlightManager` lanzaba `Task.Run(() => UpdatePirepStatus("ARR"))`.
  phpVMS, al recibir ese update, archivaba internamente el PIREP (lo movía a estado "pending"),
  pero lo hacía **sin pasar por el flujo de auto-aprobación** del endpoint `/file`. Resultado:
  cuando el piloto pulsaba SEND, `POST /api/pireps/{id}/file` llegaba a un PIREP ya en estado
  "pending" y phpVMS devolvía HTTP no-2xx. El PIREP requería aprobación manual del administrador
  porque nunca pasó por el mecanismo de auto-aprobación de phpVMS.

  **Tres correcciones en `FlightManager`:**
  1. **Supresión de `UpdatePirepStatus` en fases terminales** — el guard de envío de estado
     ahora excluye `FlightPhase.OnBlock` y `FlightPhase.Completed`. El endpoint `/file` es el
     que gestiona la transición de estado en phpVMS (incluido el trigger de auto-aprobación).
  2. **`block_on_time` consolidado en el payload de `FilePirep()`** — en lugar de enviarse como
     `Task.Run` fire-and-forget separado (que competía con `/file` y no tenía garantía de orden),
     `block_on_time` se incluye directamente en el `finalData` del envío final. `_serverBlockOnTime`
     se establece sincrónicamente al detectar OnBlock.
  3. **`UpdateBlockOffTime()` refactorizado** — eliminado acceso directo a `_apiService.HttpClient`
     (propiedad pública); ahora usa el método encapsulado `_apiService.UpdatePirep()`, igual que
     el resto de llamadas de actualización.

---

## [0.7.7] — 2026-06-30

### Fixed

- **PIREP archivado pero FilePirep() devuelve false** — phpVMS puede procesar y archivar un
  PIREP correctamente pero devolver un código HTTP no-2xx (comportamiento observado en producción).
  En ese caso `FilePirep()` retornaba `false` aunque el PIREP estuviera en el servidor como
  "pendiente de aprobar". Resultado: el mensaje "No se pudo enviar el PIREP" aparecía, SEND
  permanecía activo, y si el piloto pulsaba CANCEL el PIREP ya archivado se eliminaba del servidor.
  
  Corregido en `FlightManager.FilePirep()`: cuando la llamada HTTP devuelve error, se realiza
  un `GET /api/pireps/{id}` para consultar el estado real del PIREP en el servidor. Si el estado
  es distinto de `1` (in_progress) o `6` (paused), el PIREP ya fue archivado y se trata como
  éxito — `ActivePirepId` se limpia, la UI se actualiza correctamente y el vuelo queda completo.
  Si el GET también falla (sin conexión), el comportamiento previo se mantiene: SEND queda
  habilitado para reintento.

- **Variable `data` inaccesible en `UpdatePhase()`** — la corrección de Hotel Mode Block On
  de v0.7.6 usaba `data.HotelModeActive` en el método `UpdatePhase()`, que no recibe
  `RawTelemetryData`. Corregido usando el campo `_hotelModeActive`, que `UpdateTelemetry()`
  actualiza en cada ciclo de telemetría.

---

## [0.7.6] — 2026-06-24

### Fixed

- **Hotel Mode — Block Off falso al arrancar Motor 2 en Boarding** — el ATR72-600 y similares
  arrancan el Motor 2 como generador de tierra (Hotel Mode: turbina en marcha, hélice bloqueada)
  antes del vuelo. Esto hacía que `EnginesRunning` pasara a `true`, disparando la lógica de
  Block Off por encendido de motores en la fase Boarding (prevista para aviones sin pushback).
  El sistema registraba el Block Off antes de que el avión se moviera. Corregido añadiendo
  `&& !data.HotelModeActive` al guard de la condición en `FlightManager` (~línea 1766).

- **Hotel Mode — Block On bloqueado en TaxiIn** — con el Motor 2 en Hotel Mode (N1 > 10%),
  `_areEnginesOn` se mantenía `true` indefinidamente, impidiendo que la condición de Block On
  (`!_areEnginesOn` + 90 s detenido) se satisficiera. El Block On no se registraba hasta que
  el Motor 2 se apagaba completamente, lo que podía ser mucho tiempo después del parqueo.
  Corregido cambiando el guard a `(!_areEnginesOn || data.HotelModeActive)` en el case TaxiIn
  de `FlightManager` (~línea 1478).

- **SEND no se deshabilita / CANCEL borra PIREP ya enviado** — bajo ciertas condiciones de red
  (timeout en respuesta HTTP, error transitorio), `FilePirep()` podía devolver `false` aunque
  el PIREP hubiera llegado correctamente a phpVMS. Resultado: `SendPirep()` no tenía rama
  `else`, la UI no se actualizaba (SEND permanecía verde, CANCEL no cambiaba a EXIT), y al
  pulsar CANCEL el sistema borraba el PIREP ya archivado porque `ActivePirepId` seguía activo.
  Tres correcciones:
  1. **`FlightManager.FilePirep()`**: `ActivePirepId` se limpia inmediatamente cuando la API
     confirma éxito, antes de `ResetFlightState()` — así CANCEL nunca puede borrar un PIREP
     ya enviado aunque algo falle después localmente.
  2. **`MainViewModel.SendPirep()`**: añadida rama `else` con mensaje de error visible al
     piloto ("No se pudo enviar el PIREP, verifique la conexión"), y try/catch para excepciones
     inesperadas. En ambos casos SEND queda habilitado para reintento.
  3. **`MainViewModel.OnFlightPhaseChanged()`**: el guard de habilitación de SEND ahora
     verifica `!string.IsNullOrEmpty(_flightManager.ActivePirepId)` — previene que una
     continuación asíncrona tardía re-habilite el botón tras el éxito del envío.

---

## [0.7.5] — 2026-06-15

### Fixed

- **Turboprop — offset TRQ incorrecto** — `FsuipcService` leía el offset `0x2068` (FLOAT64) como "Torque %" cuando en FSUIPC7 ese offset corresponde a **Fuel Flow (lb/hr)**. En aeronaves como el ATR72-600 (PW127M) el flujo en crucero es 500–700 lb/hr, produciendo valores de "torque" de varios cientos de porcentaje. El offset correcto para Torque % es `0x2020` (motor 1) / `0x2120` (motor 2). Corregido en `FsuipcService._eng1TorquePctF64` y `_eng2TorquePctF64`.

- **Hotel Mode — falsa penalización de BEACON** — el ATR72-600 y otros turbohélices soportan **Hotel Mode**: el motor 2 arranca como generador de tierra (turbina en marcha, NH ~65-70%) con la hélice bloqueada, sin que el BEACON sea requerido (las hélices no están girando). vmsOpenAcars penalizaba −5 pts en dos puntos distintos del código:
  1. **Transición ON→OFF→ON** (en `OnRawDataUpdated`, línea de detección `EnginesRunning && !_areEnginesOn`): se evaluaba `!_isBeaconOn` antes de que `_hotelModeActive` se actualizara → siempre penalizaba. Corregido usando `data.HotelModeActive` directamente del paquete de telemetría.
  2. **Loop continuo** (`CheckViolations`): `beaconExempt` ahora incluye `|| _hotelModeActive`.

  **Detección de Hotel Mode** (`FsuipcService`): para categoría Turboprop, `HotelModeActive = true` cuando algún motor tiene N1 > 10% (turbina en marcha) pero `PropRpm < 50` RPM (hélice bloqueada). Se propaga en `RawTelemetryData.HotelModeActive`. En cuanto la hélice comienza a girar (`PropRpm ≥ 50`), hotel mode se desactiva y el beacon vuelve a ser obligatorio.

---

## [0.7.4] — 2026-06-14

### Added

- **Scoring en aeropuerto alterno** — al entrar en fase Approach, el sistema intenta adquirir el umbral de pista primero en el aeropuerto de destino del OFP (`SimbriefPlan.Destination`); si no lo encuentra (el avión está alineado con una pista de otro aeropuerto), reintenta con el alterno del OFP (`SimbriefPlan.Alternate`). Al confirmar el alterno se loguea `"⚠️ Approaching ALTERNATE — XXXX"` y se activa el modo alterno para el resto del vuelo:
  - **TDZ y Centreline**: `LookupRunwayData` usa `_approachDestination` (alterno) en lugar de `_activePlan.Destination` → `FindTouchdownRunway` localiza correctamente la pista en el aeropuerto alterno.
  - **ILS / Localizer / Minimums**: `LoadApproachData` carga los datos de ILS, approach type y fixes del alterno → el gate de 1 000 ft evalúa estos criterios contra la frecuencia y procedimiento reales del alterno.
  - **QNH de llegada**: `FlightManager._effectiveDestination` (nuevo campo) se establece al ICAO del alterno → ambas rutas de check QNH (basada en Transition Level y basada en gate 1 000 ft) llaman `GetWeatherAsync(alterno)` en lugar del destino original → sin falsos positivos por diferencia de QNH entre aeropuertos.
  - Si el aterrizaje ocurre en un aeropuerto que no es ni el destino ni el alterno del OFP, el comportamiento es el existente: TDZ/Centreline/ILS omitidos sin penalización.
- **`MainViewModel._approachDestination`** — nuevo campo `string` que almacena el ICAO resuelto (destino o alterno) desde la adquisición del umbral hasta el touchdown. Se resetea a null al iniciar cada nueva fase Approach; persiste intencionalmente al salir de Approach para que `LookupRunwayData` pueda usarlo tras el touchdown.
- **`FlightManager.SetEffectiveDestination(string)`** — nuevo método público que `MainViewModel` llama cuando detecta el alterno; redirige los dos puntos de check QNH de destino.

---

## [0.7.3] — 2026-06-14

### Changed

- **Overspeed — exención por instrucción ATC (IVAO)** — cuando el piloto tiene COM1 sintonizada en la frecuencia de una estación ATC activa en IVAO (TWR, APP, DEP, CTR…), los eventos de overspeed ya no generan deducción de puntos; la advertencia en el log y el OSD `OVERSPEED  XXX KTS` se mantienen. Si no hay ATC activo o COM1 está en UNICOM (122.8) u otra frecuencia no-ATC, aplican las penalizaciones habituales (0→0 / 1→−7 / ≥2→−15 pts). El desglose del PIREP diferencia eventos penalizados de exentos: `"3 event(s), 1 penalized (ATC exempt: 2)"`.

- **Vapp gate (Stabilized Approach, 1 000 ft AGL) — exención por instrucción ATC** — igual que overspeed: si COM1 está sintonizada en ATC activo IVAO, la deducción de −5 pts por velocidad fuera del rango Vapp queda suprimida, pero el log Warning persiste. Los otros seis sub-criterios del gate (VS, bank, pitch, gear, flaps, ILS) no cambian.

- Implementado mediante delegate `FlightManager.IsOnAtcFrequency` (`Func<bool>`) inyectado por `MainViewModel`. El helper `IsAtcOnCom1()` consulta `FsuipcService.Com1FrequencyMhz` (offset FSUIPC `0x034E` BCD) contra `AirspaceMonitorService.GetAtcStations()` con tolerancia ±0.005 MHz (5 kHz). `FlightManager` mantiene contadores separados `_overspeedCount` (total) y `_overspeedPenaltyCount` (solo penalizados), propagados en `FlightScoreData` al calcular el score.

---

## [0.7.2] — 2026-06-01

### Fixed

- **Touchdown Zone — umbral desplazado (displaced threshold)** — `FindTouchdownRunway` (NavDataService) restaba `NavRunway.OffsetThresholdFt` de la distancia proyectada antes de evaluar la penalización TDZ. Antes, la distancia se medía desde el extremo físico de la superficie pavimentada (`threshold_lat`/`threshold_lon`), ignorando que el umbral legal de aterrizaje puede estar hasta 1 800+ ft más adelante. Ejemplo: KSAM RWY 27 con `offset_threshold_ft = 1810 ft` — un aterrizaje a ~3 140 ft del extremo físico es en realidad a ~1 330 ft del umbral desplazado (dentro de la TDZ, sin penalización). Ahora: `distFt = along × 3.28084 − OffsetThresholdFt`; si `distFt < 0` (toca antes del umbral, en la zona TORA), se fija a 0 sin penalización. Pistas sin umbral desplazado (`OffsetThresholdFt = 0`) no cambian.

---

## [0.7.1] — 2026-06-01

### Added

- **AirspaceMonitorService: alertas predictivas** — `CheckPosition` acepta ahora `headingDeg` y `groundSpeedKts` para proyectar la posición ~3 min hacia adelante (lookahead = min(GS×3/60, 20 NM)):
  - `OnAirspaceApproaching` (nuevo evento): se dispara cuando la posición proyectada cae dentro del polígono y los límites verticales de un espacio Prohibited/Restricted/Danger. Se suprime mientras el ID esté en `_approachingIds`; se cancela automáticamente al entrar al espacio o al girar fuera de la trayectoria. Log: `⚠️ AIRSPACE AHEAD  {TYPE}  {ICAO}  [{lower} – {upper}]`. OSD: `AIRSPACE AHEAD  {TYPE}  {ICAO}` (Warning). No activo si GS < 30 kt.
  - `OnAirspaceOverflight` (nuevo evento): se dispara cuando el avión está lateralmente dentro del polígono pero por encima del límite superior (`altFt > upperFt`). Avisa que la restricción existe bajo él y que no debe descender. Log: `⚠️ OVERFLIGHT  {TYPE}  {ICAO}  [ABOVE {upper}]  DO NOT DESCEND`. OSD: `ABOVE  {ICAO}  DO NOT DESCEND` (Warning).
  - `_approachingIds` y `_overflightIds` — nuevos `HashSet<string>` de supresión; se limpian en `Reset()`.

- **AirspaceMonitorService: límites verticales robustos** — nuevo helper `ParseAltDisplay(string)` parsea el campo textual `NavAirspaceLimit.Display` cuando `ValueFt == null`: `"FL095"` → 9500 ft, `"GND"`/`"SFC"` → 0 ft, cadenas numéricas → ft, `"UNL"` → null (ilimitado). `IsWithinVerticalLimits` usa `ParseAltDisplay` como fallback para ambos límites, eliminando falsas alertas cuando `UpperLimit.ValueFt` es null pero `Display` contiene `"FLxxx"`. Nuevo helper `GetUpperLimitFt(NavAirspace)` para las comprobaciones de sobrevuelo. `OnAirspaceAlert` incluye `[{lower} – {upper}]` en el mensaje de log.

- **Validación de tipo de aeronave contra OFP SimBrief**:
  - `SetActivePlan`: si FSUIPC está conectado y el ICAO del sim difiere del OFP, emite log advisory `⚠️ Aircraft mismatch — Simulator: {simType} / OFP: {planType}` (Theme.Warning).
  - `StartFlight`: diálogo de confirmación bloqueante (YesNo) si los tipos difieren. El piloto puede continuar o cancelar.

### Changed

- **ScoringService: umbrales de Landing Rate** — ≤150 fpm → 0 / ≤250 → −5 / ≤350 → −15 / ≤450 → −25 / ≤650 → −35 / >650 → −40 (antes: ≤100/200/300/400/600/>600). `GetLandingRating` actualizado en consecuencia (etiqueta "Butter" hasta 150 fpm).
- **ScoringService: umbrales de G-Force** — ≤1.5g → 0 / ≤1.7g → −7 / >1.7g → −15 (antes: ≤1.3g/≤1.5g/>1.5g).

---

## [0.7.0] — 2026-05-28

### Added

- **MapForm: transiciones de aproximación** — nuevo combo `Trans.` en el sidebar de destino, inmediatamente debajo del selector de aproximación. Muestra los IAF de entrada (transiciones) del procedimiento activo:
  - `NavApproachTransition` (nuevo DTO en `Models/NavData.cs`): campos `Fix` (nombre del IAF), `FixType`, `FixRegion`, `Type`, `Legs` (`List<NavApproachLeg>`).
  - Propiedad `Transitions` (`List<NavApproachTransition>`) añadida a `NavApproach`.
  - `FillApproachTransCombo(cmb, approach, ref selection)` — puebla el combo con `(none)` + fixes ordenados por nombre; preserva la selección activa si el fix sigue disponible tras cambiar approach.
  - `OnApproachTransChanged` — al cambiar la selección llama `DrawApproachOverlay(app, trans, rwy, ils)`.
  - `DrawApproachOverlay` (firma actualizada) — acepta `NavApproachTransition trans`; si no es null, prepende los legs de la transición a los legs del procedimiento antes de dibujar la polilínea magenta.
  - El combo se limpia y re-puebla al cambiar el approach activo; se resetea a `(none)` al cambiar la pista de destino.

- **Invalidación manual de caché NavData** — botón **REFRESH NAVDATA** en Settings → sección NavData API (junto al botón TEST):
  - `NavDataCache.PurgeAirportData()` — elimina todas las filas de `airport_entries` y `navaid_entries` en la BD SQLite sin tocar `airspace_entries`.
  - `NavDataClient.ClearMemoryCache()` — limpia todos los `ConcurrentDictionary` de aeropuertos/procedimientos en memoria de sesión; sin necesidad de reiniciar la app.
  - Actualiza `lblNavDataStatus` con mensaje de confirmación. La siguiente llamada a `PrefetchAirport(icao)` descarga los datos frescos del API automáticamente.

### Fixed

- **MapForm: filtrado bidireccional SID/STAR ↔ pista** — al cambiar SID o STAR en el sidebar, `GetCompatibleRunways()` filtra el combo de pista de salida/llegada mostrando solo las pistas compatibles con el procedimiento seleccionado. Simetría completa: al cambiar pista, el SID/STAR incompatible sigue mostrando el diálogo de confirmación existente.

- **MapForm: `MatchProcedure` — preselección con nombres de sufijo NavData** — los nombres de procedimiento con designador de transición (ej. `"BIVI3C.01"`) no coincidían con el nombre base SimBrief (ej. `"BIVI3C"`). Añadidos dos pasos de lookup adicional que comparan el nombre truncado al primer punto con el nombre del plan, y viceversa, garantizando la preselección correcta del SID/STAR al cargar el OFP.

- **MapForm: barra de estado — recorte de controles de zoom y capas** — `_lblStatus` tenía `DockStyle.Left` con ancho fijo de 380 px; al reducir el ancho del formulario el label empujaba fuera de vista los controles de zoom (`−`/`+`, dropdown de proveedor) y las checkboxes de capa. Cambiado a `DockStyle.Fill` y añadido al final de la secuencia `Controls.Add` para que tome el espacio residual y los controles `DockStyle.Right` siempre queden visibles.

---

## [0.6.9] — 2026-05-27

### Changed

- **IVAO ATC — filtrado de estaciones para reducir ruido en el log** — el reporte de posiciones IVAO se filtra ahora con tres criterios encadenados antes de mostrarse en el log y en el mapa:
  1. **Suppressión de duplicados consecutivos** — si una estación (mismo callsign, frecuencia, posición y ATIS) no cambió desde el poll anterior, no se muestra. Elimina la repetición de las mismas 3-4 estaciones cada 3 minutos durante crucero.
  2. **Filtro de distancia** — se omiten estaciones cuyo aeropuerto está a más de 150 NM del avión (80 NM en fase Approach/Landing). Las coordenadas de aeropuerto se cachean perezosamente desde `NavDataClient.GetAirportInfo()`. Los matches de prefijo FIR (ej. todos los `SK*`) sin coordenadas en caché pasan sin filtrar — ya están limitados por `_relevantIcaos`.
  3. **Priorización por fase** — en fases Approach y Landing, solo se muestran estaciones del aeropuerto de destino + posiciones APP/DEP de aeropuertos cercanos. Elimina las estaciones del origen y otros aeropuertos de ruta que no son relevantes en la aproximación.

- **`AirspaceMonitorService`** — nuevos campos de estado (`_lastAtcPoll`, `_airportCoordsCache`, `_lastAcLat/Lon`, `_isApproachPhase`, `_destIcao`), métodos `UpdateAircraftState()` (inyectado desde MainViewModel en cada ciclo de telemetría) y `FilterAtcStations()` (aplicado en `PollIvaoAsync` antes de `OnAtcUpdated`). `InitRouteAsync` acepta parámetros opcionales `initLat/initLon` para inicializar la posición en el primer poll.

- **`MainViewModel`** — llamada a `UpdateAircraftState()` cada 30 segundos junto con `CheckPosition()`. Las dos llamadas a `InitRouteAsync` (en `SetActivePlan` y `StartFlight`) ahora pasan la posición actual del avión para que el primer poll IVAO ya tenga coordenadas válidas.

### Resultado esperado

En el vuelo SKRG→MMMX, el log pasó de ~200 líneas de 📻 a un número significativamente menor. En crucero solo aparecen estaciones dentro de 150 NM. En Approach, solo MMMX TWR/GND/APP y APP/DEP cercanos.

---

## [0.6.8] — 2026-05-27

### Added

- **Cartas de aproximación dinámicas** (`ApproachChartForm`) — ventana no-modal 960×720 px, paleta oscura, redimensionable. Se abre desde el botón **"📋 APPROACH CHART"** en el sidebar de destino del mapa.
  - **Plan view (GDI+ north-up):** bounding-box automático de todos los legs, escala flat-earth, extended centerline punteada (5 NM), rectángulo de pista, legs approach (línea sólida blanco/cyan para missed), arcos DME (`AF` leg con `DrawDmeArc`). Símbolos en fixes: triángulo = IAF, círculo verde = FAF, cuadrado cyan = MAP, punto = intermedio. Labels con ident, altitud con descriptor (`+`/`-`/`B`) y velocidad en kt.
  - **Profile view (GDI+ cross-section):** eje X = NM desde threshold (recorrido inverso de `legs[]`); eje Y = ft MSL. Glideslope naranja (`ils_gs`): línea sólida desde FAF a threshold+50 ft usando `NavIls.Glideslope.PitchDeg`. Glidepath verde (`vnav_path`): ángulo de `legs[FafIndex].VerticalAngle`. Advisory gris punteado. Escalera de escalones (`null`/non-precision). DA/MDA línea roja punteada horizontal (último leg con `AltDescriptor="A"`). Ticks de fix con ident y altitud.
  - **Selector de approach:** ComboBox con todos los approaches del aeropuerto, ordenado por pista y tipo; preselecciona el approach activo en el sidebar del mapa.
  - **Header informativo:** nombre de aproximación, ICAO + nombre del aeropuerto, frecuencia ILS o VOR/NDB, elevación pista, TA, TL, ciclo AIRAC.
  - **Carga de datos:** `NavDataClient.PrefetchAirport` + GetApproaches/GetIls/GetRunways/GetAirportInfo; muestra panel "Loading…" mientras carga; reutiliza caché si el aeropuerto ya fue prefetchado en `StartFlight`.
- **`NavApproach`:** campos `ApproachName`, `VerticalGuidance`, `FafIndex`, `Navaid` + propiedad calculada `DisplayName`.
- **`NavApproachLeg`:** campos `FixType`, `FixRegion`, `TurnDirection`, `Rnp`, `SpeedLimitType`, `DmeRadiusNm`, `DmeRadial`, `CenterFix`, `CenterFixRegion`, `CenterLat`, `CenterLon`.
- **`NavNavaid`:** campos `Region`, `VorType`, `NdbType`, `MagVar`.

---

## [0.6.7] — 2026-05-26

### Added

- **Mapa: ATC geográfico estilo WebEye** — las posiciones IVAO se representan como `GMapPolygon` escalados geográficamente (20 nm de radio), reemplazando el dot de 10 px en espacio de pantalla:
  - **TWR** → círculo de radio 20 nm, borde rojo (α 170) + relleno rojo muy transparente (α 30).
  - **GND** → estrella de 4 puntas alineada N/S/E/W, radio exterior 20 nm, radio interior 7.6 nm (0.38×), amarillo.
  - **DEL** → estrella de 4 puntas rotada 45° (puntas NE/SE/SW/NW), mismos radios, naranja.
  - Las puntas de GND y DEL rozan el borde del círculo TWR cuando coexisten (mismo radio 20 nm).
  - `AtcLabelMarker` centrado en ARP: texto ICAO 7 pt Consolas Bold con sombra de 4 px para visibilidad sobre formas de color + punto de 4 px en el centro.
  - Helpers privados en `MapForm`: `MakeCirclePolygon(lat, lon, radiusNm, fill, stroke, n=72)` y `MakeStarPolygon(lat, lon, outerNm, innerRatio, startDeg, fill, stroke)`.
  - APP / CTR / DEP / FSS siguen usando `AtcStationMarker` (text-box) sin cambios.
- **Mapa: capas toggleables en tiempo real** — cuatro `CheckBox` en la barra inferior permiten activar/desactivar capas independientemente sin recargar el mapa:
  - **TILES** — oculta los tiles del proveedor (usa `EmptyProvider`), mantiene la vista y el zoom.
  - **ROUTE** — oculta/muestra la ruta, waypoints, SID/STAR, overlay de aproximación y línea al alterno.
  - **SPACES** — oculta/muestra los polígonos de espacio aéreo (Prohibited/Restricted/Danger/CTR/TMA…).
  - **IVAO** — oculta/muestra las formas geográficas ATC y los `AtcStationMarker` de área.
- **Mapa: icono de aeronave por categoría** — `AircraftMarker` dibuja una silueta diferente según `FsuipcService.AircraftCategory`:
  - Jet (categoría A/B) — silueta de avión de fuselaje estrecho.
  - Turboprop (categoría C) — silueta con motores de hélice más anchos.
  - Piston (categoría D) — silueta de aeronave ligera.
  - Helicopter / Unknown — silueta genérica / flecha.
  - `SetAircraftCategory(FsuipcService.AircraftCategory cat)` en `MapForm`; llamado desde `MainForm` al abrir el mapa y al cambiar el OFP.
- **Mapa: ATC e airspaces visibles sin iniciar vuelo** — `SetActivePlan()` en `MainViewModel` lanza `InitRouteAsync` en segundo plano en cuanto se acepta el OFP, sin necesidad de pulsar START. Al abrir el mapa (`BtnMap_Click`), `MainForm` pre-carga airspaces y estaciones ATC ya disponibles.

### Fixed

- **IVAO ATC filtrado por `_relevantIcaos` — SKRG_TWR y posiciones locales no visibles** — `_relevantIcaos` se construía únicamente a partir de los objetos de espacio aéreo devueltos por NavData; si ningún airspace alrededor del aeropuerto tenía un `ExtractIcao()` que coincidiera exactamente, las posiciones TWR/GND/DEL quedaban filtradas. Corregido añadiendo `originIcao` y `destIcao` explícitamente al set en `InitRouteAsync`, garantizando que el ATC local de salida y llegada siempre pasa el filtro.
- **Debounce de luces — falsos positivos por parpadeo del simulador (~1.6 s)** — el modelo anterior (cooldown 1.5 s: dispara inmediatamente, bloquea repetidos) era sensible a glitches breves del sim que cambiaban el estado de una luz por 1–2 ciclos. Reemplazado por un **hold debounce de 2.5 s**: el nuevo estado debe mantenerse estable durante 2.5 s continuos antes de disparar el evento; cualquier revertido del estado cancela el contador.

### Changed

- **Opacidad de airspaces reducida al 50 %** respecto a v0.6.6 para evitar confusión visual con las formas ATC de IVAO. Valores de ejemplo: Prohibited fill (20,220,0,0) / stroke (95,200,0,0), CTR fill (12,0,180,255) / stroke (70,0,160,230).

---

## [0.6.5] — 2026-05-24

### Added

- **Sidebar de procedimientos en MapForm (estilo Navigraph Maps)** — panel lateral izquierdo que permite cambiar en tiempo real la pista, SID/transición, STAR/transición y aproximación de salida y llegada:
  - Panel colapsable (230 px expandido / 18 px colapsado, botón `◀`/`▶`).
  - Sección **ORIGIN**: label de aeropuerto (ICAO + nombre), selector de pista, SID, transición SID. Chip de viento HW/TW + XW calculado con el METAR en vigor.
  - Sección **DESTINATION**: igual + STAR, transición STAR, aproximación, contador de aproximaciones disponibles para la pista seleccionada.
  - **Validación de compatibilidad** al cambiar pista: si el SID/STAR activo no aplica a la nueva pista se muestra un `EcamDialog` de confirmación; si el usuario rechaza, el combo se revierte. El approach se borra silenciosamente en cualquier cambio de pista destino (siempre runway-specific).
  - **Overlay de aproximación** independiente (`_approachOverlay`, sobre la ruta enroute pero bajo el marcador de avión): trayectoria de legs con coordenadas, extended centerline ±5 NM (semitransparente punteado), missed approach (cian punteado). Color approach = magenta `#FF00C8`, missed = cian `#00C8FF`. No toca `LoadRoute` al cambiar approach.
  - **Chips de viento** actualizados en tiempo real desde `MainForm.UpdateMetarPanel` → `MapForm.SetMetarData()` (índice 0 = ORIG, índice 1 = DEST).
  - **Callback `OnProcedureChanged`** (`Action<string, string, string, string>`) — disparado en cada `RedrawRoute`; `MainForm` lo suscribe y llama `MainViewModel.UpdateProcedureOverrides` para mantener el plan activo sincronizado.
  - `RedrawRoute()` — redibujar la ruta completa con el estado actual del sidebar sin cambiar el par de aeropuertos.
  - `MainViewModel.UpdateProcedureOverrides(originRwy, sidName, destRwy, starName)` — actualiza los campos `OriginRunway`, `SidName`, `DestinationRunway`, `StarName` del plan activo.

### Changed

- **`LoadRoute`** guarda `_currentWaypoints/Icao/AltIcao` para `RedrawRoute`. Las selecciones del sidebar se resetean a los valores del plan de SimBrief solo cuando cambia el par de aeropuertos (no en cada llamada sucesiva de redibujado).
- **`InitMap`** — `_approachOverlay` insertado entre `_waypointOverlay` y `_aircraftOverlay`.

---

## [0.6.4] — 2026-05-24

### Added

- **Recuperación de vuelo activo con historial ACARS, penalizaciones y OFP** — al retomar un PIREP `IN_PROGRESS` tras reiniciar la app, el sistema ahora:
  - **Lee el historial ACARS** de phpVMS (`GET /api/pireps/{id}/acars`) y muestra los últimos 20 registros no-CHK en el log para reconstruir el contexto del vuelo.
  - **Parsea el último checkpoint de penalizaciones** (registro con `status = "CHK"`) y restaura todos los contadores de scoring: overspeed, luces, aproximación inestable, QNH, vuelo offline, salida tardía, velocidades en procedimientos, localizer violations y below minimums. Si no hay checkpoint previo, muestra un OSD de aviso.
  - **Recarga el OFP de SimBrief** — si el usuario tiene `simbrief_user` configurado, descarga automáticamente el último plan activo y lo carga si el origen/destino coincide con el PIREP. El mapa, la ruta y el FMA se populan exactamente igual que al iniciar un vuelo nuevo.
- **Checkpoints de penalizaciones cada 60 s** — mientras hay un vuelo activo, cada 60 segundos se envía automáticamente un registro `AcarsPosition { status = "CHK" }` al servidor phpVMS con el estado actual de todas las penalizaciones en el formato compacto `SC:ov=N,lt=N,sa=N,qnh=N,it=N,od=N,spd=N,lz=N,bm=N,ts=<unix>`. Estos registros son los que la recuperación anterior parsea al retomar el vuelo.
- **Sin límite de tiempo para retomar vuelos** — eliminado el filtro de 20 minutos en `CheckAndResumeFlight`; cualquier PIREP `IN_PROGRESS` (independientemente de cuándo fue la última actualización) se ofrece para retomar.

### Changed

- **`FlightManager`**: añadidas propiedades públicas de solo lectura para todos los contadores de penalizaciones (`OverspeedCount`, `LightsViolationCount`, `StabilizedApproachDeductions`, `QnhViolationCount`, `IsOfflineFlight`, `DepartedLate`, `ProcedureSpdViolations`, `LocalizerViolations`, `BelowMinimums`) y nuevo método `SetResumedPenalties()` para restaurarlos al retomar.
- **`ApiService`**: nuevo método `GetPirepAcarsAsync(pirepId)` — `GET /api/pireps/{id}/acars`, retorna `List<AcarsPosition>`.

---

## [0.6.3] — 2026-05-24

### Fixed

- **Conflicto de versión de System.Data.SQLite en equipos con GAC** — en Windows con software corporativo o de desarrollo instalado (Visual Studio, SQL Server Tools, etc.) el GAC puede contener una versión anterior de `System.Data.SQLite.dll` (p. ej. 1.0.115.5) que entraba en conflicto con la 1.0.119.0 incluida en vmsOpenAcars, produciendo el error `0x80131040` ("La definición del manifiesto del ensamblado no coincide con la referencia"). El `App.config` ya tenía el binding redirect correcto (`0.0.0.0-1.0.119.0 → 1.0.119.0`), pero `<AutoGenerateBindingRedirects>true</AutoGenerateBindingRedirects>` en el `.csproj` podía hacer que MSBuild sobreescribiera ese redirect en el `exe.config` de salida si el equipo del desarrollador no tenía SQLite en su propio GAC. Corregido añadiendo `<GenerateBindingRedirectsOutputType>true</GenerateBindingRedirectsOutputType>` al `.csproj`, que preserva los redirects manuales del `App.config` en el output sin que la generación automática los sobreescriba.

  > **Usuarios afectados:** editar manualmente `vmsOpenAcars.exe.config` en la carpeta de instalación y verificar que existe el bloque siguiente dentro de `<runtime><assemblyBinding>`:
  > ```xml
  > <dependentAssembly>
  >   <assemblyIdentity name="System.Data.SQLite" publicKeyToken="db937bc2d44ff139" culture="neutral" />
  >   <bindingRedirect oldVersion="0.0.0.0-1.0.119.0" newVersion="1.0.119.0" />
  > </dependentAssembly>
  > ```
  > Los builds posteriores a v0.6.3 incluyen este redirect de forma fiable.

---

## [0.6.2] — 2026-05-24

### Added

- **Log de sistema en la tabla ACARS de phpVMS al iniciar el vuelo** — al pulsar START y confirmar el inicio del vuelo, se envía automáticamente un `AcarsPositionUpdate` con hasta 4 entradas `log` a la tabla ACARS del servidor phpVMS: sistema operativo + RAM, GPU + VRAM, simulador + versión, y tipo de aeronave / fabricante del add-on. Cada entrada aparece como fila independiente en el historial ACARS del PIREP con `status = "ground"`. El envío es asíncrono (`Task.Run`), no bloquea la interfaz y usa la posición actual del avión como coordenadas de la entrada.
- **Líneas de información de sistema en el log local al arrancar** — al iniciar la aplicación el log muestra: (1) versión de vmsOpenAcars, (2) sistema operativo y RAM, (3) GPU y VRAM. Al conectar FSUIPC se añade una cuarta línea con el simulador y su versión. Todas estas líneas también se incluyen en el campo `notes` del prefile phpVMS.
- **`SystemInfoHelper`** — nueva clase `Helpers/SystemInfoHelper.cs` que recopila información de hardware sin WMI:
  - **OS + RAM**: nombre del SO desde el registro (`ProductName`; detecta Windows 11 por `CurrentBuildNumber >= 22000`) + RAM total vía P/Invoke `GlobalMemoryStatusEx` (kernel32, sin WMI).
  - **GPU**: lectura directa de `HKLM\SYSTEM\CurrentControlSet\Control\Class\{4d36e968...}`. Selección por **rango discreto primario** (NVIDIA/GeForce/RTX/GTX/Quadro = 3 · AMD Radeon RX/Pro/Intel Arc = 2 · otros = 1 · Intel integrado = 0); la VRAM es desempate secundario dentro del mismo rango. Garantiza que en portátiles NVIDIA Optimus (GPU discreta como `Render-Only Device` con VRAM = 0 en registro) se muestre la GPU dedicada y no la iGPU Intel. Filtra adaptadores virtuales (Hyper-V, VMware, VirtualBox, Parsec, VDDM, Remote Desktop). VRAM leída como QWORD (8 bytes), soporta tarjetas >4 GB.
  - **Simulador**: `FileVersionInfo` del proceso activo (`FlightSimulator2024`, `FlightSimulator`, `X-Plane`, `Prepar3D`), versión recortada a 3 partes.

---

## [0.6.1] — 2026-05-23

### Added

- **Restricciones de altitud/velocidad en fixes SID/STAR** — los fixes de salida (CLB) y llegada (DSC) que tienen restricciones publicadas en la base de datos NavData muestran ahora debajo de su etiqueta en el mapa:
  - Texto de altitud con las líneas aeronáuticas estándar: línea inferior ("a o superior" `+`), línea superior ("a o inferior" `-`), ambas ("exactamente" `A`/`@`), rango entre dos valores (`B`). Color amarillo cálido `#FFDC78`, fuente 9 pt Consolas. Visible con zoom ≥ 9.
  - Texto de velocidad en kt debajo de la restricción de altitud.
  - Nuevos campos en `NavProcedureLeg`: `Altitude2Ft`, `AltDescriptor`, `SpeedKts`, `SpeedLimitType`.
  - Nueva clase `Models/FixRestriction.cs` con helpers `AltText()`, `SpdText()`, `OsdLine()`.
  - Campo `Restriction` en `SimbriefWaypoint`.
- **OSD de fix próximo** — durante la fase Climb y Descent, cuando el avión se aproxima a ≤ 3 NM de un fix con restricción, aparece un OSD `"PRÓXIMO SIGOX  7000A  250 kts"` (una vez por fix). El log también registra el evento.
- **Scoring: velocidad en procedimientos** — al pasar el fix (≤ 0.5 NM), si la IAS supera el límite publicado en más de 5 kt, se registra una violación. Al enviar el PIREP: −3 pts por violación, cap −10 pts (`Score_CritProcSpeed`).
- **ILS con heading verdadero** — `GetIlsForRunway` usa ahora `loc_true_heading` del endpoint `/airport/{icao}/ils/` (heading TRUE) en lugar de `ils_course` del endpoint de pistas (magnético). Misma clase de error corregida en v0.5.7 para `TrueRunwayBearing`. La DA ahora usa `glideslope.altitude_ft` de la API cuando está disponible, en lugar de `threshold_elevation + 200 ft` constante.
- **Weather desde NavData** — `WeatherService` usa como fuente primaria el endpoint `/weather/{icao}/` de la NavData API (QNH pre-parseado, caché de 5 min) con fallback a aviationweather.gov.
- **is_flyover generalizado** — cualquier fix de SID/STAR con `is_flyover = true` en los legs de NavData recibe tratamiento de fly-over en el mapa (arco Bézier cúbico). Antes solo el primer fix del SID estaba hardcodeado.
- **Ciclo AIRAC en UI** — tras el test de conexión exitoso, si el ciclo AIRAC está expirado se muestra un OSD Warning y se registra en el log con fecha de expiración.
- **Mapa: proveedor Carto Dark** — nuevo proveedor de tiles "Dark (Carto)" (`dark_all`) añadido al combo. Pasa a ser el proveedor por defecto. La preferencia se persiste en `App.config` clave `map_provider_index` y se restaura al abrir el mapa.
- **Mapa: proyección de salida sin SID** — cuando el plan de SimBrief no incluye SID real (ningún fix con `is_sid_star = 1` en la fase CLB), el mapa dibuja la pista física y traza un arco de salida desde el final de pista hasta el primer fix del navlog:
  - Se proyecta un punto de pivote a 3 NM del final de pista en el eje de despegue. Si existe un waypoint publicado entre 2 y 5 NM en esa dirección (alineado con ≤ 25° del eje), se usa ese waypoint como pivote y recibe marcador `apfx` propio.
  - Desde el pivote se traza un arco circular de radio 2.5 NM que gira hasta que la tangente apunta al primer fix del navlog. El arco incluye una recta de tangencia hasta el fix.
  - Función `ComputeDepartureArc`; fallback a `ComputeTransitionCurve` (Bézier cúbico) cuando el fix está muy cerca del arco.
- **Mapa: proyección de llegada sin STAR** — cuando el plan no incluye STAR real, el mapa calcula la pista de llegada desde NavData y construye la llegada visual:
  - Se proyecta el punto `thr-5nm` a 5 NM delante del umbral en el eje de aproximación contrario. El último fix del navlog actúa como fly-over; `BuildSmoothedRoutes` genera la curva de interceptación hacia `thr-5nm`.
  - Tramo físico coloreado `thr-5nm → umbral` con marcadores en ambos extremos.
  - Nueva función `FindArrivalRunway` — selecciona la pista cuyo eje de aproximación es más próximo al bearing del último fix hacia el umbral; respeta `destRunway` cuando SimBrief lo provee.
- **Mapa: waypoint alineado como guía de final** — en dos escenarios, el mapa busca en la caché de waypoints ambient el fix más próximo a 10 NM del umbral alineado con el eje de pista (tolerancia ±20°):
  - *Sin STAR*: el fix encontrado se inserta como punto interior entre el último fix del navlog y `thr-5nm`; `BuildSmoothedRoutes` genera la curva fly-by en ese punto, llegando a `thr-5nm` ya en el eje.
  - *Con STAR desalineada* (último fix de la STAR con diferencia de rumbo > 25° respecto al eje de final): igual — el fix se inserta y hace de interceptor del eje final, añadiéndose también el umbral como endpoint.
  - El fix alineado recibe siempre un marcador `apfx` propio y se excluye del layer ambient.
- **Mapa: waypoints ambient del aeropuerto de origen** — además del destino, `LoadRoute` carga ahora los waypoints ambient del aeropuerto de **origen** y los muestra en el overlay ambient (atenuados), limitados a ≤ 20 NM del aeropuerto. Los fixes que ya tienen marcador explícito en la ruta (fix alineado, waypoint de salida) se excluyen automáticamente para evitar duplicados.
- **Mapa: visibilidad de waypoints ambient según zoom** — el overlay `_ambientOverlay` (navaids y fixes alrededor de origen/destino) solo es visible con zoom ≥ 10. Se aplica en el cambio de zoom (`UpdateZoomInStatus`) y al completar la carga de la ruta.
- **Mapa: anillos de distancia al umbral** — se dibujan dos círculos punteados a 5 NM y 10 NM alrededor del umbral de llegada cuando se detecta la pista de destino (tanto con STAR como sin STAR). Ayudan a estimar distancia al umbral durante la aproximación.
- **Mapa: línea al alterno** — si SimBrief provee aeropuerto alterno, se traza una línea punteada violeta desde el aeropuerto de destino hasta el alterno con marcador `apt`.
- **Mapa: icono de barra de tareas** — la ventana `MapForm` usa el mismo icono `logo.png` que `MainForm` (antes mostraba el icono genérico de Windows).
- **Mapa: redimensionado de ventana** — la ventana del mapa (`FormBorderStyle.None`) puede ahora redimensionarse arrastrando los bordes y esquinas como cualquier ventana normal de Windows. La solución añade `Padding = new Padding(6)` para que la franja de 6 px del borde quede expuesta al `WndProc` de `WM_NCHITTEST` sin ser interceptada por `GMapControl`.
- **NavData caché SQLite persistente** (`NavData_cache.sqlite`) — nueva clase `Services/NavDataCache.cs` que persiste localmente todos los datos estáticos de la API NavData entre sesiones:
  - Tablas: `meta` (ciclo AIRAC y fecha de validez), `airport_entries` (runways, taxiways, approaches, SIDs, STARs, waypoints por ICAO), `navaid_entries` (VOR, NDB, DME). Archivo junto al ejecutable.
  - `NavDataClient` integrado: comprueba la caché antes de cada petición HTTP y almacena tras fetch exitoso. Los datos estáticos (renovados solo con el AIRAC cada 28 días) no se refrescan hasta que el ciclo cambia.
  - Invalidación automática: `SyncAirac(airac, validUntil)` borra las entradas del ciclo anterior en una transacción atómica al detectar cambio de AIRAC. `Initialize()` lee `airac_valid_until`; si la fecha está expirada al arrancar la app, purga toda la caché antes del primer acceso.
  - Ganancia típica: 50–500× más rápido para aeropuertos ya cacheados; ~96 % menos peticiones a NavData API por sesión.
- **DISPATCH: carga condicional** — al abrir `FlightPlannerForm`, solo se cargan los bids del aeropuerto actual. Si no hay bids, se cargan los vuelos disponibles y se activa automáticamente la pestaña "Available Flights". Antes se cargaban ambas fuentes en paralelo siempre.
- **DISPATCH: eliminar bid** — nuevo botón `🗑 DELETE BID` en la pestaña "My Bids" (rojo, deshabilitado hasta seleccionar un bid). Requiere confirmación con diálogo ECAM `"CONFIRM DELETE BID"`. Tras borrar, refresca la lista y si queda vacía activa automáticamente "Available Flights".
- **Botón OFP deshabilitado sin plan** — `btnOfp` arranca `Enabled = false` y se habilita únicamente cuando hay un plan activo (`OnPlanChanged`). Elimina el modal de advertencia que aparecía antes al pulsarlo sin plan.

### Changed

- **`LoadRoute` ampliado** — firma extendida a `LoadRoute(waypoints, originIcao, originRunway, destIcao, destRunway, altIcao, sidName, starName)`. `MainForm` pasa `plan.Origin`, `plan.OriginRunway`, `plan.Destination`, `plan.DestinationRunway`, `plan.Alternate`, `plan.SidName` y `plan.StarName`.
- **Detección de SID/STAR real** — `hasSid` y `hasStar` ya no se basan en el conteo de fixes con `Stage == "CLB"/"DSC"`, sino en que al menos un fix tenga `IsSidStar = true` (campo `is_sid_star` del navlog de SimBrief). Elimina falsos positivos en rutas donde SimBrief usa `Stage = CLB` para todos los waypoints de subida aunque no haya SID publicada.
- **`SimbriefPlan`** — nuevos campos `OriginRunway`, `DestinationRunway`, `SidName`, `StarName` y `Alternate` leídos desde el JSON de SimBrief.
- **`SimbriefWaypoint`** — nuevo campo `IsSidStar` (`is_sid_star == "1"` en el navlog de SimBrief).

### Fixed

- **Cross-thread exception al cerrar la app** — `OsdOverlayForm.ShowMessage()` y `HideOsd()` llamaban `Invoke` (bloqueante) sin verificar `IsDisposed || !IsHandleCreated`. Al cerrar la app con FSUIPC activo, el hilo de telemetría podía disparar un OSD sobre un handle destruido. Corregido: guard `IsDisposed || !IsHandleCreated` + cambio a `BeginInvoke` (no bloqueante).

---

## [0.5.10] — 2026-05-20

### Added

- **Control de volumen en tiempo real** — nuevo `TrackBar` en Settings → Cabin Announcements (rango 0–100 %, default 80 %, pasos de 5). El cambio se aplica **en tiempo real** sobre el audio en reproducción vía `AudioFileReader.Volume` (NAudio). Cadena de propagación: `trkCabinVolume.ValueChanged` → `CabinVolumeChangedCallback` → `MainViewModel.SetCabinVolume()` → `CabinAnnouncementService.SetVolume()` → `_currentReader.Volume`. La clave `cabin_announcements_volume` se persiste **de forma inmediata** en `App.config` en el momento del cambio (auto-save), sin necesidad de pulsar Save.
- **Auto-save en controles de cabina** — el slider de volumen y el toggle "Enabled" se persisten automáticamente al cambiar, mediante `SaveConfigKey()`. No forman parte del ciclo `HasChanges` / `BtnSave`, por lo que mover el slider o activar/desactivar los anuncios **no activa el botón Save ni cierra el diálogo**.

### Changed

- **`TestAnnouncementAsync`** — al seleccionar una nueva fase en el botón `TEST ▾`, ahora detiene el audio en reproducción (`StopCurrent()`) y limpia la cola antes de encolar el nuevo anuncio. Evitaba que fases anteriores continuasen sonando mientras se reproducía la nueva selección.
- **`Reset()`** — también llama a `StopCurrent()` para detener inmediatamente cualquier audio al finalizar o cancelar un vuelo.

---

## [0.5.9] — 2026-05-20

### Added

- **Cabin Announcements** — pregrabados descargados desde la NavData API y reproducidos en cabina durante las fases de vuelo. Al iniciar el vuelo, `CabinAnnouncementService` descarga en paralelo los MP3 de 7 fases (`boarding`, `taxi_out`, `on_runway`, `cruise`, `top_of_descent`, `approach`, `taxi_in`) vía `/briefing/check/` + `/briefing/download/`. Los archivos se cachean en `%TEMP%\vmsacars\briefing\`. Reproducción: chime WAV (NAudio/SoundPlayer) + MP3 en cola FIFO secuencial vía **NAudio** (`AudioFileReader` + `WaveOutEvent`). Vuelos internacionales (ICAO prefix distinto): inglés primero, luego idioma nativo. Vuelos domésticos: solo idioma nativo. Trigger `on_runway`: primer evento `LandingLightChanged(on=true)` o `StrobeLightChanged(on=true)` con GS ≤ 40 kts. Trigger `cruise`: Enroute + AGL > 10 000 ft sostenido 30 s. Idioma nativo: detectado por `airline.country` (phpVMS API) — países hispanohablantes → `es`, resto → `en`. Supresión automática en aeronaves con capacidad < 40 pasajeros (`curr_aircraft.subfleet.total_seats`).
- **Settings — Cabin Announcements** — sección en el panel derecho de Settings con checkbox de activación (efecto inmediato, sin reinicio) y botón `TEST ▾` con dropdown por fase. El test descarga el audio bajo demanda si no está en caché, reproduce chime + MP3, y muestra el resultado debajo del botón: formato real del archivo (`MP3/ID3`, `OGG`, `AAC`…), tamaño en KB y nombre de archivo.
- **Settings — layout apaisado** — rediseño completo de `SettingsForm` de una sola columna (21 filas, ~760 px de alto) a dos columnas lado a lado (920 × 560 px, mínimo 760 × 520 px). Columna izquierda: Conexión + SimBrief + NavData API. Columna derecha: Landing Log + OSD + Cabin Announcements. Los botones Guardar/Cancelar quedan en un panel fijo inferior, siempre visibles.

### Fixed

- **Reproducción MP3** — reemplazado Win32 MCI (`mciSendString` + `type mpegvideo`) por **NAudio 2.3.0** (`AudioFileReader` + `WaveOutEvent` + `ManualResetEventSlim`). MCI fallaba silenciosamente en Windows 11 para streams de audio puro, reproduciendo solo el chime WAV pero no los MP3 de cabina.

---

## [0.5.8] — 2026-05-18

### Added

- **Mapa en movimiento (MAP)** — nuevo botón MAP (reemplaza MSG no utilizado) que abre una ventana no modal `MapForm` con un mapa GMap.NET en tiempo real. El avión se representa como un marcador amarillo con forma de flecha girado por heading. Modos de seguimiento: FOLLOW activa auto-centrado; el piloto puede desactivarlo para explorar el mapa manualmente. Proveedores disponibles: OpenStreetMap (defecto) y ESRI World Imagery (satélite, sin API key). Botones de zoom ±. Barra de estado inferior con coordenadas lat/lon, heading y zoom actual. El mapa se actualiza cada 5 ciclos de telemetría (~250 ms). Paquete NuGet: **GMap.NET.WinForms 17.2.0** y **GMap.NET.Core 17.2.0**.
- **Criterio de transición de calle de rodaje angular** — el cambio de calle ya no se basa únicamente en proximidad temporal. Una vez confirmada una calle (`_lastLoggedTaxiway`), el contador de histéresis sólo avanza si el heading del avión diverge más de **25°** respecto al bearing bidireccional del segmento actual de la calle confirmada (`FindTaxiwaySegmentBearing()`). Esto elimina los falsos cambios por calles paralelas o calles de cruce que momentáneamente están más cerca. Mientras el avión mantenga el rumbo de la calle actual, los segmentos de otras calles más cercanas se ignoran. Se usa la función `HeadingDeltaBidirectional` para tratar la calle como una línea sin dirección (ambos sentidos de rodaje son válidos).

### Changed

- `NavDataService` — nuevo método público `FindTaxiwaySegmentBearing(airport, taxiwayName, lat, lon)` que devuelve el bearing geográfico del segmento más próximo de una calle de rodaje dada (usado por el criterio angular).
- `MainViewModel` — `HandleTaxiPositionUpdate` modificado para usar el criterio angular; nuevo campo `_mapUpdateCounter` y evento `OnMapPositionUpdate` (lat, lon, heading) que dispara cada 5 ciclos de `RawDataUpdated` (~250 ms, independiente de la tasa de telemetría adaptativa). **Fix:** el contador estaba inicialmente en `OnTelemetryUpdated` (tasa adaptativa: 30 s en taxi → mapa se actualizaba cada 150 s); movido a `OnRawDataUpdated`.

---

## [0.5.7] — 2026-05-18

### Fixed

- **`WithinFootprint` y `ProjectOnRunway` usaban heading magnético como eje de proyección geográfica** — el bug idéntico al de v0.5.6 (heading magnético ≠ bearing geográfico verdadero) afectaba a dos rutas de código adicionales: (1) `WithinFootprint`, que proyecta la posición del avión sobre el eje de pista para detectar entradas y backtracks; (2) la proyección final de touchdown en `ProjectOnRunway`, que tras el fix de 0.5.6 usaba el heading verdadero del *avión* en lugar del magnético de NavData, pero ese heading incluye el ángulo de crab de viento en cruce. Caso real: **TJSJ pista 08** (var. −14°W) con el avión rodando por la Calle S a 513 ft del centreline — el código calculaba −90 ft de desviación lateral (footprint 96 ft halfW) y disparaba un falso backtrack. **SKBO pista 14L** (var. −8.5°W), aterrizaje prácticamente en el eje del ILS, reportaba 226 ft de desviación de centreline.
- Solución unificada: nuevo método privado `TrueRunwayBearing(NavRunway)` que calcula el bearing geográfico verdadero a partir de las coordenadas `EndLat/EndLon` → `ThresholdLat/ThresholdLon` de NavData (WGS-84, libres de variación magnética). Se usa en `WithinFootprint` (elimina falsos positivos en footprint check) y en `ProjectOnRunway` (touchdown metrics precisos independientemente del crab angle). El heading magnético de NavData (`rwy.Heading`) se conserva **únicamente** en `HeadingDelta` para la selección de pista, donde el error de ~13° no impacta la clasificación (umbrales 45°/135°).

---

## [0.5.6] — 2026-05-18

### Fixed

- **Desviación de centreline y distancia al umbral incorrectas por heading magnético vs. verdadero** — `ProjectOnRunway` usaba `rwy.Heading` (rumbo magnético publicado en el AIRAC, ej. 220° para la pista 22R de KEWR) como eje de proyección geométrica, pero FSUIPC offset `0x0580` devuelve el heading **verdadero (true)** del avión. La diferencia entre ambos es la variación magnética local; en KEWR (−13°W) eso produce un error de cross-track de `along × sin(13°)` ≈ **183 m (600 ft)** a 800 m del umbral, aunque el avión aterrice en el centro exacto de la pista. Corregido usando el heading verdadero del avión (`heading` ya disponible en el parámetro) en la llamada final a `Project()`. El heading de NavData se conserva para la selección de pista y el footprint check (donde el error angular de ~13° no afecta la desambiguación de pistas paralelas). El fix es universal: aplica a todos los aeropuertos con variación magnética significativa (Europa, Escandinavia, Alaska, América del Norte).

---

## [0.5.5] — 2026-05-18

### Added

- **Log de transiciones de fase** — cada cambio de `FlightPhase` registra una entrada en el log con el nombre de la fase nueva (formato `── FASE ──`), excepto la transición inicial a `Idle`. Implementado en `FlightManager.TransitionTo` con `OnLog?.Invoke`. Las 16 fases no-Idle tienen claves de localización en `es.json` / `en.json` (`Log_PhaseBoarding`, `Log_PhaseTaxiOut`, `Log_PhaseClimb`…).
- **OSD callout `10 000 FT` en climb** — al superar 10 000 ft AGL durante la fase Climb, el OSD muestra `10 000 FT` (Info). Dispara una sola vez por vuelo (`_passing10kFtSent`); se resetea con el vuelo.
- **Botón minimizar** — nueva acción `─` en el header junto al botón de ajustes ⚙️. Llama a `WindowState = FormWindowState.Minimized`. Compatible con la ventana borderless (`FormBorderStyle.None`); respeta el drag-to-reposition.

### Fixed

- **Falso backtrack / entrada a pista en calle de rodaje paralela** — `FindRunwayEntry` podía devolver un positivo en una calle paralela si las coordenadas de umbral o el ancho de pista en NavData eran ligeramente imprecisos (caso real: SKRG CALLE A detectada como backtrack en pista 14L durante un único ciclo de telemetría). Añadido debounce de **2 ciclos consecutivos** (`_pendingRunwayOnCount >= 2`) antes de confirmar presencia en pista, análogo al `_pendingTaxiwayCount >= 3` de los cambios de calle. Un falso positivo de 1 ciclo queda filtrado sin retardo perceptible en la detección legítima (~6 s con actualizaciones SCH).
- **Severidades OSD incorrectas** — tres mensajes de fase tenían severidad inconsistente con la especificación: `TAKEOFF ROLL` (`Warning` → `Info`), `APPROACH` (`Warning` → `Info`), `ON BLOCK` (`Success` → `Info`).

---

## [0.5.4] — 2026-05-17

### Added

- **Alertas sonoras de cabina para mensajes OSD** — cada mensaje OSD dispara ahora un chime de cabina acorde a su severidad: Info → single chime, Success → double chime, Warning → cavalry charge (3 tonos ascendentes Airbus), Critical → master warning burst. Los cuatro sonidos se compilan como `EmbeddedResource` dentro del ejecutable (no requieren archivos sueltos en la instalación). Los players se pre-cargan en memoria al arrancar, por lo que cada reproducción es instantánea y no bloquea el hilo UI.
- **Toggle de chimes en Settings** — nueva fila "Chimes" en la sección OSD de SettingsForm con checkbox "Play cockpit chimes" (activado por defecto). La preferencia se guarda en `App.config` como `osd_sound_enabled` y se lee vía `AppConfig.OsdSoundEnabled`.
- **Botón TEST ▾ en Settings** — botón desplegable junto al checkbox de chimes que permite probar los cuatro tipos de mensaje (Info / Success / Warning / Critical) directamente desde la ventana de ajustes, sin necesidad de simular un vuelo. El chime respeta el estado actual del checkbox aunque el cambio no haya sido guardado todavía. El OSD visual se muestra sobre la pantalla configurada.

### Changed

- **`OsdAudio.Play`** acepta parámetro opcional `forcePlay = false` para que el TEST ignore `AppConfig.OsdSoundEnabled` y use en su lugar el estado del checkbox en tiempo real.
- **Test OSD en menú MENU** — los cuatro items del submenú "Test OSD" disparan ahora también el chime correspondiente (antes solo mostraban el OSD visual).

---

## [0.5.3] — 2026-05-17

### Fixed

- **Distancia en actualizaciones de posición enviada en km en lugar de NM** — `PrepareTelemetry` en `MainViewModel` construía el campo `distance` de `AcarsPosition` con `totalDistanceKm` sin convertir. phpVMS espera millas náuticas; el valor llegaba aproximadamente 1,85× mayor de lo real. Corregido aplicando la conversión `× 0.539957`, consistente con el PIREP final y `UpdateTimerPirep`, que ya usaban NM.
- **QNH de aeropuerto de origen — fallo silencioso en despegue si la red no responde** — `WeatherService.GetQnhMbAsync` hacía siempre un fetch en vivo y devolvía `null` en cualquier error, sin caché. Si la petición HTTP fallaba en el momento del TakeoffRoll (la ventana de QNH de salida), se registraba `⚠️ QNH {ICAO}: no se pudo obtener el METAR` aunque el METAR hubiera sido obtenido exitosamente durante el embarque. Añadida caché estática por ICAO (`ConcurrentDictionary`): cada fetch exitoso persiste el valor; en caso de error (red, timeout, array vacío, altim nulo) se devuelve el último valor cacheado para ese ICAO. Si la caché también está vacía, el comportamiento es idéntico al anterior: devuelve `null` y la penalización no se aplica.
- **A/P ENGAGED falso al despegar** — el contador de debounce `_apEngagedCounter` se acumulaba durante la fase TakeoffRoll (fase de tierra no incluida en el guard de fases). Al producirse el liftoff y transicionar a Takeoff (`isAirbornePhase = true`), el contador ya tenía 6 ciclos y disparaba inmediatamente `A/P ENGAGED` con 0 ft AGL. Corregido reseteando `_apEngagedCounter = 0` al entrar en TakeoffRoll (`CheckProcedureAtPhaseEntry`), de modo que cualquier señal acumulada en tierra queda descartada y el counter debe acumular 6 ciclos frescos una vez en el aire.

---

## [0.5.2] — 2026-05-16

### Added

- **Detección de taxi en single-engine y bonificación +5 pts** — en aeronaves multi-motor, si el piloto rueda con un solo motor durante **≥ 50 % del tiempo de movimiento** en TaxiOut y/o TaxiIn, el sistema otorga automáticamente **+5 puntos** al score final (sin superar 100). La detección usa cuatro contadores de ciclos (`_taxiOut/InMovingCycles`, `_taxiOut/InSingleEngineCycles`) acumulados durante el rodaje. La evaluación ocurre al entrar en TakeoffRoll (TaxiOut) y al detectar OnBlock (TaxiIn). La bonificación solo aplica en aeronaves donde ambos motores corrieron simultáneamente en algún momento del vuelo (`_bothEnginesRunning`), lo que excluye aviones monomotor. El OSD muestra `SINGLE ENGINE TAXI  +5 PTS` (Success) en el momento de la detección.
- **Log de consumo de combustible en fases clave** — tres nuevas entradas en el log de vuelo registran automáticamente el combustible consumido en cada etapa en tierra:
  - Al entrar en **TakeoffRoll**: combustible consumido en taxi-out (bloque off → carrera).
  - Al abandonar pista (**AfterLanding → TaxiIn**): combustible de viaje (carrera de despegue → salida de pista).
  - Al detectar **OnBlock**: combustible consumido en taxi-in (entrada a pista de rodaje → puerta).

### Changed

- **AGL en mensajes de piloto automático** — los mensajes de log `A/P ENGAGED` y `A/P DISENGAGED` incluyen ahora el AGL en el momento del evento. Ejemplo: `🤖 A/P ENGAGED — HDG/ALT  2 340 ft AGL`.

### Fixed

- **Aproximación RNP/visual penalizada por no sintonizar ILS** — cuando una pista tiene ILS en NavData pero el piloto ejecuta una aproximación RNP, visual o de otro tipo, el sistema comprobaba si NAV1 estaba en la frecuencia del ILS y penalizaba −3 pts por no estarlo. Ahora, al cruzar el gate de 1 000 ft AGL, si NAV1 difiere de la frecuencia ILS esperada en más de 0.05 MHz, el criterio completo se omite en silencio: se anulan `_expectedIls` y `_daAltitudeFt`, lo que cancela tanto la verificación de ILS en el gate como los controles de Localizer Alignment y Minimums Compliance por debajo de 500 ft AGL.
- **Piloto automático — falsos positivos con iFly B38M (MSFS 2024)** — al mover cualquier dial del MCP (p. ej. el selector de HDG), el offset `0x07CC` recibía un valor no nulo por 1-2 ciclos de telemetría, lo que disparaba inmediatamente "A/P ENGAGED". Añadido debounce de confirmación: la señal raw debe mantenerse `true` durante **6 ciclos consecutivos (≈ 300 ms)** antes de confirmar el engagement y registrarlo. La desconexión (`DISENGAGED`) sigue siendo inmediata.
- **`ObjectDisposedException` en `FlightPlannerForm`** — al cerrar el planner de vuelo mientras `LoadAllDataAsync()` aún awaita la respuesta de la API, la continuación asíncrona intentaba acceder a un `RichTextBox` ya destruido. Añadida guarda `if (IsDisposed || !IsHandleCreated) return;` al inicio de `AppendLog()`.

### Removed

- **Penalización de 14 pts por NavData no disponible** — se elimina el criterio "LNM Database" (−14 pts aplicados cuando `NavDataClient.IsKeyValid` era `false`). La NavData API es una función premium; aerolíneas virtuales sin acceso pueden seguir obteniendo puntuaciones perfectas. Los criterios Touchdown Zone, Centreline Deviation, Localizer Alignment y Minimums Compliance simplemente no se evalúan cuando los datos no están disponibles, sin penalización adicional.

---

## [0.5.1] — 2026-05-16

### Added

- **Migración NavData API** — la dependencia de la base de datos local de LittleNavMap se reemplaza por un servicio REST alojado (`https://navdata.vholar.co/api/v1/`). El nuevo `NavDataService` (`Services/`) implementa la misma interfaz pública que el anterior `RunwayService`. La geometría flat-earth y la lógica de scoring se conservan intactas.
- **NavDataClient** — cliente HTTP estático con caché por ICAO (`ConcurrentDictionary`). Prefetch paralelo de 6 endpoints por aeropuerto (runways, taxiways, parkings, holdshort, approaches, info). Acceso síncrono thread-safe para uso desde `Task.Run`. Expone `IsReachable` e `IsKeyValid`.
- **NavAirportInfo** — endpoint `/airport/{icao}/` cargado durante el prefetch. Proporciona `transition_altitude_ft` y `transition_level_ft` (ambos `double?`, null cuando el aeropuerto no tiene el dato).
- **Transition Altitude OSD** — al ascender a través de la TA del aeropuerto de origen, el OSD muestra `TRANS ALT  SET STD 1013` (Warning). Dispara una sola vez por vuelo; se resetea en touch-and-go.
- **Transition Level OSD** — al descender a través del TL del aeropuerto de destino, el OSD muestra `TRANS LEVEL  SET QNH` (Warning). Dispara una sola vez por vuelo.
- **Penalización QNH en climb (STD)** — 1 000 ft por encima de la TA, se comprueba si el altímetro está en estándar (1 013 ±2 hPa). Si no, aplica penalización de QNH (−5 pts) con OSD `PENALTY  QNH  −5 PTS`. Comparación directa contra 1 013,25 hPa; no requiere METAR.
- **Diagnóstico de prefetch NavData** — al iniciar el vuelo, `LogNavDataPrefetch` registra en el log el conteo de pistas, calles, gates y aproximaciones por aeropuerto. Si todos los conteos son cero, avisa con `⚠️ NavData {ICAO}: sin datos`.
- **API key por defecto** — si `navdata_api_key` está vacía o ausente, `AppConfig` usa una key embebida como fallback; `App.Release.config` la incluye preconfigurada para nuevas instalaciones. *(Comportamiento eliminado en v0.9.8 — ver esa entrada. La key literal se retiró de este documento: exponerla aquí la comitea al repositorio.)*
- **Localización completa de mensajes de log** — todos los mensajes hardcodeados en `FlightManager.cs` y `MainViewModel.cs` migrados a claves de localización en `es.json` / `en.json` (70+ claves nuevas). Cubre: luces, fases, scoring, combustible, ILS, IVAO, NavData API, landing log, login, equipamiento del avión y gestión de PIREPs activos.

### Changed

- **QNH de llegada — gate basado en Transition Level** — si NavData provee el TL del destino, la comprobación de QNH de llegada se traslada a TL−1 000 ft MSL. Sin datos de TL, el fallback sigue siendo 1 000 ft AGL en `CheckStabilizedApproachGate`.
- **Validación de API key NavData (dos pasos)** — TEST en SettingsForm y comprobación al iniciar ACARS: (1) `/status/` verifica alcanzabilidad; (2) `/airport/LEMD/runways/` con key verifica validez (401/403 = rechazada). `LnmDbAvailable` se inicializa con `NavDataClient.IsKeyValid`.
- **`GetApproachFixes`** — firma cambiada de `(int approachId)` a `(string airport, string runway)` acorde a la API REST.
- **`RunwayService.cs`** — reducido a solo los tipos resultado (`RunwayTouchdownResult`, `RunwayEntry`, `HoldingPoint`, `ParkingSpot`, `IlsData`, `ApproachInfo`, `ApproachFix`). El código SQLite ha sido eliminado.
- **SettingsForm** — sección "NavMap Database" (SQLite) reemplazada por "NavData API" con label de estado y botón TEST con resultado de conectividad y AIRAC vigente.
- **AppConfig** — claves nuevas: `navdata_api_url`, `navdata_api_key`. Fallback hardcodeado en `??` para garantizar operación sin entrada de configuración.
- **Idioma desbloqueado** — `LocalizationService` respeta la preferencia de idioma configurada en `App.config`. La versión anterior forzaba `es` incondicionalmente.

### Fixed

- **Decodificación BCD de frecuencias de radio (NAV1 / COM1)** — `DecodeNav1Bcd()` usaba la fórmula incorrecta `d3×100 + d2×10 + d1 + d0×0.1`, que leía 110.70 MHz como 107.00 MHz. Fórmula corregida: `100 + d3×10 + d2 + d1×0.1 + d0×0.01`. El formato real de FSUIPC es `(freq − 100) × 100` como número BCD de 4 dígitos. El error provocaba que la comprobación de ILS penalizara con −3 pts incluso con el ILS correctamente sintonizado.
- **Penalización "Below Minimums" falsa positiva** — `_belowMinimums` se activaba al cruzar la DA/DH pero nunca se limpiaba cuando el avión finalmente aterrizaba. Todo aterrizaje normal (que cruza la DA y aterriza) era penalizado. Corregido: `RegisterTouchdown()` establece `_belowMinimums = false`. La penalización solo se aplica si el avión cruzó la DA sin hacer un touchdown posterior.
- **`[[Score_CritMinimums]]` y `[[Score_CritLocalizer]]` en el desglose del score** — ambas claves de localización faltaban en `es.json` y `en.json`. Añadidas: `Score_CritMinimums` y `Score_CritLocalizer`.
- **Criterio "On-Time Departure" sin traducir** — faltaba la entrada en el mapa de criterios → claves de FlightManager. Añadido `"On-Time Departure" → "Score_CritDeparture"`.
- **Endpoints NavData en plural** — todos los fetch usaban la forma `/airports/` (que devolvía cuerpo vacío). Corregidos a la forma singular `/airport/` en los 6 endpoints.

---

## [0.4.17] — 2026-05-15

### Added

- **Detección de taxiway con filtro de rumbo** — `NearestTaxiway()` en `RunwayService` ahora recibe el rumbo del avión. Los segmentos cuyo bearing difiere más de 50° del rumbo del avión reciben una penalización ×2,5 en la distancia efectiva, haciendo que los taxiways transversales (ej. R al cruzar A∩R) no ganen sobre el taxiway alineado. Todos los puntos de llamada públicos (`FindNearestTaxiway`, `FindNextIntersection`) propagan el heading.

- **Histéresis de cambio de taxiway (3 ciclos)** — `HandleTaxiPositionUpdate` en `MainViewModel` requiere 3 detecciones consecutivas del mismo taxiway nuevo antes de registrar el cambio en el log. Los cambios de "next intersection" dentro del mismo taxiway siguen siendo instantáneos. Elimina la oscilación A↔D al pasar por intersecciones y los blips puntuales de taxiways transversales.

### Changed

- **Idioma forzado a español** — `LocalizationService` carga `es.json` incondicionalmente al iniciar, ignorando la preferencia guardada en Settings. El fallback por defecto también cambia de `en.json` a `es.json`.

---

## [0.4.16] — 2026-05-14

### Added

- **Log de inicio — simulador y aeronave** — las dos primeras líneas del log al confirmar el inicio del vuelo ahora muestran el simulador en uso (`🖥️ MSFS 2020`) y el tipo de aeronave con el desarrollador del add-on si se detecta (`✈️ B738  [PMDG]`). La detección de desarrollador (`GetAircraftDeveloper()` en `FsuipcService`) cubre 33 add-ons conocidos (PMDG, ToLiss, Fenix, FlyByWire/A32NX, iniBuilds, Majestic, Leonardo, Zibo, iFly, Carenado, Aerosoft, FlightFactor, Rotate, JustFlight, Headwind, Black Square, etc.).

### Changed

- **Landing lights — tolerancia de 500 ft** — la penalización por landing lights apagadas se activa a **9 500 ft AGL** (antes 10 000 ft). El OSD reminder de aviso previo sigue en 10 500 ft, dejando una ventana de 1 000 ft desde el aviso hasta la penalización.
- **Pitch Angle ideal — ampliado a 7°** — el rango sin deducción pasa de 1°–5° a **1°–7°** nose-up en touchdown. El umbral de flare excesivo (> 8° → −5 pts) no cambia.

---

## [0.4.15] — 2026-05-13

### Added

- **OSD reminder de landing lights a 10 500 ft AGL** — durante la fase **Descent**, al cruzar los 10 500 ft AGL con las landing lights apagadas, el OSD muestra `LANDING LT OFF` (Warning). Dispara una sola vez por descenso (flag `_landingLightReminderSent`); se resetea si el AGL sube por encima de 10 500 ft (go-around) o al iniciar un nuevo vuelo. No aplica penalización — es un aviso previo al check de −5 pts que sigue activo al cruzar los 10 000 ft.

---

## [0.4.14] — 2026-05-12

### Added

- **OSD — penalizaciones en tiempo real** — cada penalización de luces, QNH, overspeed y aproximación no estabilizada genera inmediatamente un mensaje OSD (`Warning` o `Critical`), sin esperar al envío del PIREP. Mensajes: `PENALTY  NAV/TAXI/STROBE/LANDING LT  −5 PTS`, `PENALTY  QNH  −5 PTS`, `OVERSPEED  XXX KTS`, `UNSTABILIZED  −N PTS`.
- **OSD — GO AROUND** — la detección de go-around emite `GO AROUND` (Warning) en el overlay.
- **OSD — TOUCH AND GO** — ya existía en v0.4.6; confirmado que se dispara correctamente desde `FlightManager.OnOsdMessage`.
- **Evento `OnOsdMessage` en FlightManager** — `public event Action<string, OsdSeverity> OnOsdMessage` propagado por `MainViewModel` hacia el overlay OSD existente, sin duplicar lógica.

### Removed

- **Seatbelts — eliminación completa** — eliminado todo el código, offsets FSUIPC (`0x0EC6`), propiedades (`IsSeatBeltSignOn`, `SeatBeltSign`), labels UI (`_lblSeatBelt`), claves de localización (`Status_SeatbeltOn`, `Status_SeatbeltOff`) y referencias en todos los archivos.
- **`Debug.WriteLine` — eliminación completa** — eliminadas todas las llamadas `System.Diagnostics.Debug.WriteLine` (activas y comentadas) en `ApiService`, `FsuipcService`, `FlightManager`, `MainViewModel`, `LandingLogService`, `FlightPlannerForm`, `PhpVmsFlightService`, `SimbriefEnhancedService` y `UIService`. El panel de salida de VS ya no recibe tráfico de depuración en runtime.
- **Entradas `[[...]]` en el log de vuelo** — eliminadas todas las llamadas `OnLog?.Invoke` que usaban claves de localización inexistentes (`Log_BidRemoved`, `Log_InitialFuel`, `Log_TimerStarted`, `Log_AircraftTypeInfo`, `Log_PirepCreated`, `Log_PhaseChanged`, `Log_BlockOffPushback`, `Log_TaxiOutAfterPush`, `Log_ApproachInfo`, y otras). El log solo muestra mensajes con clave válida o hardcoded.

---

## [0.4.13] — 2026-05-11

### Added

- **Localización de logs** — Migración de mensajes hardcodeados en el log (`MainViewModel.cs`) a archivos de idioma dinámicos (`es.json` y `en.json`) usando el servicio de localización existente.

### Changed

- **Idioma por defecto** — La aplicación ahora ignora temporalmente la preferencia de idioma de usuario (`App.config`) y fuerza la carga del archivo de idioma `en.json` (Inglés) al iniciar.

### Fixed

- **Error de compilación CS1061** — Se solucionó un problema en `FlightManager.cs` al acceder a `GearIsDown` en vez de la propiedad correcta `GearDown` definida en `RawTelemetryData`.
- **Lógica duplicada y CS0103** — Se limpió un bloque redundante no localizado en la evaluación `CheckStabilizedApproachGate` de `FlightManager.cs`, el cual incluía la variable no declarada `_isApproachUnstable`.

---

## [0.4.12] — 2026-05-11

### Added

- **Penalización por ausencia de base LNM** — si al iniciar el vuelo no está disponible la base de datos LittleNavMap, se notifica en el log inmediatamente (`⚠️ −14 pts: Base de datos LNM no disponible`) y posteriormente se aplican **14 puntos** fijos de penalización al score durante `FilePirep()` (cubre los criterios TDZ + Centreline que dependen de LNM). La penalización se calcula en `ScoringService` vía el nuevo campo `LnmDbAvailable` en `FlightScoreData`, inicializado desde `RunwayService.IsAvailable` en `StartFlight()`.

---

## [0.4.10] — 2026-05-11

### Fixed

- **Panel METAR congelado en "fetching..."** — dos bugs en cascada: (1) `MetarService.DoFetchAsync` tragaba excepciones y jamás llamaba `OnMetarUpdated` si ocurría cualquier error, dejando la UI indefinidamente en estado Fetching; (2) al corregir (1), fallaba `BeginInvoke` con `TargetParameterCountException` porque `MetarData[]`, al ser asignable a `object[]` por covarianza de arrays, se desempaquetaba como argumentos individuales en `BeginInvoke(Delegate, params object[])` en lugar de como un solo argumento. **Fix:** wrappers `SafeFetch*` independientes + `OnMetarUpdated` en `finally` + `ParseMetarToken` en try/catch + `BeginInvoke(..., new object[] { metars })` para evitar el desempaquetado de array. Añadido evento `OnLog` al servicio.

---

## [0.4.9] — 2026-05-11

### Fixed

- **Detección errónea de pista en aproximación con giros base→final** — `RunwayService.GetRunwayThreshold` rediseñado: ya no acepta cualquier pista con heading delta < 45°. Ahora exige **simultáneamente** heading delta ≤ 15°, desviación lateral al eje extendido ≤ 2 NM, y posición *antes* del umbral. Si ninguna pista cumple, devuelve null y la captura se difiere. En SKCC (RWY 16, llegada con giro 355°→159°) ya no se selecciona la pista 03 durante el giro de base.
- **Captura de aproximación no se reevaluaba** — la adquisición del threshold se hacía una sola vez al entrar en fase Approach, fijando una pista posiblemente incorrecta. Ahora `OnRawDataUpdated` llama a `GetRunwayThreshold` cada ciclo mientras `_approachThreshold == null`, garantizando que se adquiere solo cuando el avión está alineado y lateralmente cercano. Eliminado el bloque de "refinamiento a 5 NM" y el flag `_approachThresholdLocked`, ahora innecesarios.
- **Logs de diagnóstico en `SaveLandingRecord`** — antes fallaba silenciosamente (`Debug.WriteLine` solamente). Ahora emite eventos `OnLog` con detalle: servicio no disponible, buffer insuficiente (<3 puntos), excepción en `SaveFlight`, o éxito con número de vuelo y conteo de puntos.

---

## [0.4.8] — 2026-05-10

### Fixed

- **"Collection was modified" al salir** — race condition en `FsuipcService.Stop()`: el timer de polling se destruía y se llamaba a `Disconnect()` → `FSUIPCConnection.Close()` inmediatamente, sin esperar a que un callback `OnPollingTick` ya en vuelo (ThreadPool) terminara su `FSUIPCConnection.Process()`. La librería FSUIPC itera internamente su lista de offsets con `foreach` en `Process()`; `Close()` la modificaba concurrentemente → `InvalidOperationException: Collection was modified`. **Fix:** spin-wait con `Volatile.Read(ref _isPolling)` antes de `Disconnect()`, usando el flag de reentrancia ya existente.

---

## [0.4.7] — 2026-05-09

### Added

- **Versión en log de inicio de PIREP** — la línea `⏱️ PIREP created at: HH:mm:ss UTC` ahora incluye la versión del cliente: `(v0.4.7)`. La versión se lee desde `AssemblyInformationalVersionAttribute` via `AppInfo.Version`.

### Fixed

- **Pista paralela incorrecta en trayectoria de aproximación** — el threshold de re-evaluación para pistas paralelas bajó de 6 NM a **5 NM**. A 5 NM el avión ya está establecido en final y su posición lateral discrimina correctamente entre 14L/14R (o cualquier par paralelo), eliminando el falso offset de ~4 500 ft en la desviación de centreline del logbook.
- **G-Force log mostraba valor post-impacto ("1.02g Perfect")** — el sensor FSUIPC `0x11BA` ya ha decaído a ~1.0g cuando el evento `TouchdownDetected` se procesa. El log de touchdown ahora usa `GForcePeak` (`Math.Max(_peakGforceApproach, CurrentGForce)`) en lugar de `GForceAtTouch`, mostrando el pico real capturado durante el approach/impacto. La calificación cualitativa (Perfect/Normal/Hard/Crash) usa el mismo valor.

---

## [0.4.6] — 2026-05-08

### Added

- **OSD Overlay** — nueva ventana `OsdOverlayForm` (TopMost, sin borde, sin barra de tareas) que muestra notificaciones en pantalla superpuestas al simulador. Soporta 4 niveles de severidad: Info (azul), Success (verde), Warning (dorado), Critical (rojo parpadeante). Animación de fade-in/fade-out configurable.
- **OSD en fases de vuelo** — mensajes automáticos en cada transición de fase: `TAXI OUT`, `TAKEOFF ROLL`, `CRUISE`, `DESCENDING`, `APPROACH`, `ON BLOCK`, `TOUCH AND GO`.
- **OSD en touchdown** — muestra calificación cualitativa (`BUTTER / SMOOTH / NORMAL LANDING / FIRM LANDING / HARD LANDING / SLAM LANDING`), tasa en fpm y G-force en el momento del aterrizaje.
- **OSD al iniciar vuelo** — `ACARS ACTIVE` (Success) al pulsar START y confirmar inicio.
- **OSD al enviar PIREP** — muestra la puntuación final (`PIREP FILED — SCORE: XX/100`).
- **Botón MENU** — nuevo botón en la barra principal. Abre un menú desplegable con submenú **Test OSD** para probar los 4 niveles de severidad (Info / Success / Warning / Critical) sin necesidad de volar.
- **Configuración OSD en Settings** — nueva sección **OSD** en SettingsForm con:
  - Checkbox `Enable OSD` para activar/desactivar globalmente.
  - `Duration (s)` — tiempo de visualización (1–30 s).
  - `Screen index` — índice de pantalla donde mostrar el OSD (0 = primaria).
  - `Opacity (%)` — opacidad del overlay (10–100 %).
- **App.config — claves OSD:** `osd_enabled` (true), `osd_duration_seconds` (4), `osd_screen_index` (0), `osd_opacity` (90).

### Fixed

- **Botón START no se reactivaba tras enviar PIREP** — `SetActivePlan()` ahora emite `OnButtonStateChanged("START", enabled=true)` al cargar un nuevo plan, reactivando el botón inmediatamente sin esperar al siguiente ciclo de validación.
- **UI bloqueada ~120 s tras aceptar OFP** — `TriggerMetarFetchAsync()` y `DownloadOFPPdfAsync()` se llamaban con `var __ = ...` desde el hilo UI, capturando el `WindowsFormsSynchronizationContext`. Las continuaciones de los 4+ requests HTTP (incluido el doble bucle de `FetchNearestAsync`) se acumulaban en el message pump. Corregido usando `Task.Run(() => ...)` en ambas llamadas para ejecutar toda la cadena async en el ThreadPool sin capturar el contexto UI.
- **OSD mal posicionado en modo ventana del simulador** — la posición solo se calculaba en el constructor. Ahora se recalcula en cada llamada a `ShowMessage()` usando `Screen.Bounds` (área completa de la pantalla) en lugar de `WorkingArea` (que excluye la barra de tareas), garantizando posicionamiento correcto tanto en modo ventana como fullscreen.

---

## [0.4.5] — 2026-05-07

### Added
- **COM1/NAV1 en barra de estado** — dos nuevas pills muestran en tiempo real la frecuencia activa de COM1 (`COM 118.50`) y NAV1 (`NAV 111.30/135`). El curso solo aparece cuando el OBS está configurado (≠ 0°). Offset nuevo: `0x034E` BCD para COM1.
- **Autopilot fallback MSFS** — `apMaster` ahora es `true` si `0x07BC != 0` **ó** `0x07CC != 0`. Los add-ons complejos de MSFS (iFly, PMDG, FBW) no escriben el offset maestro `0x07BC`; el offset de modo de navegación (`0x07CC`) actúa como fallback.

### Fixed
- **Pistas paralelas — identificación errónea** — el threshold de aproximación se capturaba una sola vez al entrar en fase Approach, a veces con el avión a > 10 NM y sin estar alineado. Ahora se re-evalúa automáticamente la primera vez que el buffer detecta distancia < 6 NM; si el resultado es una pista distinta se limpia el buffer y se recarga el procedimiento de ILS/aproximación.
- **Touch-and-go falso por rebote** — un rebote (< 1 s en tierra) disparaba la detección de T&G y transitaba a fase Climb sin retorno. Se añadió un guard mínimo de **5 segundos en tierra** (`_touchdownTimestamp`) antes de aceptar un T&G; los rebotes se ignoran.
- **Cuenta atrás de salida — lógica de colores** — nueva escala: rojo (> 10 min antes) → amarillo (5–10 min) → verde (ventana ±5 min) → amarillo (5–10 min de retraso) → rojo (> 10 min de retraso).
- **Penalización IVAO al iniciar TaxiOut** — el check de IVAO se trasladó al inicio de la fase TaxiOut (independientemente de la fase previa). El diálogo bloqueante de StartFlight se reemplazó por un simple aviso informativo en el log. La penalización de −5 pts se aplica únicamente si el piloto no está en IVAO al comenzar el rodaje.

---

## [0.4.4]

### Added

- **ILS detection** — `RunwayService.GetIlsForRunway(airport, runway)` queries the LittleNavMap DB for the ILS serving the landing runway, filtering LOC-only procedures via `gs_pitch > 0.1`. Returns frequency (MHz), localizer course, glideslope pitch, and threshold position.
- **Approach type identification** — `RunwayService.GetApproachType(airport, runway)` returns the best available approach procedure (ILS > RNAV > other) with an `HasVerticalGuidance` flag. Falls back to `runway_end_id` join when `approach.runway_name` is empty.
- **Approach fix waypoint sequencing** — `RunwayService.GetApproachFixes(approachId)` loads IF, FAF, and MAP fixes from `approach_leg`. During approach, FlightManager logs each fix as the aircraft passes within 0.5 NM.
- **NAV1 frequency reading** — FSUIPC offset `0x0350` (BCD-encoded, `Offset<short>`) decoded to MHz. Offset `0x0C4E` reads the OBS / ILS course. Both fields added to `RawTelemetryData`.
- **ILS tuning check** (at 1000 ft AGL gate) — if an ILS approach was detected, FlightManager verifies that NAV1 is tuned to the correct frequency (±0.05 MHz tolerance). Logs confirmation or warning; non-compliance increments `LocalizerViolations`.
- **Localizer alignment scoring** — monitors aircraft heading vs ILS course below 500 ft AGL. Deviations > 5° are counted (max 2). `ScoringService` deducts up to **−5 pts** combining ILS-not-tuned (−3) and heading deviations (−1 each, max −2).
- **Decision altitude (DA) and minimums check** — DA computed as threshold elevation + 200 ft. If the aircraft descends below DA without landing, `BelowMinimums` is flagged → **−5 pts** in scoring.
- **Approach data loaded in MainViewModel** — `LoadApproachData(airport, runwayName)` runs on `Task.Run` when the Approach phase starts, calling `_flightManager.SetApproachData(ils, approach, fixes)` to wire up all ILS/approach scoring.

### Changed

- `FlightScoreData` gains three new fields: `IlsTunedCorrectly` (bool, default `true`), `LocalizerViolations` (int), `BelowMinimums` (bool). Included in `FilePirep()` score assembly and `Reset()`.
- `ScoringService` gains two new criteria: **Localizer Alignment** (max −5 pts) and **Minimums Compliance** (−5 pts). Max raw deduction sum now 130 pts; final score still clamped to 0.
- `FlightManager.CheckStabilizedApproachGate` extended with ILS tuning verification (criterion 7); QNH check renumbered to criterion 9.
- Touch-and-go reset block extended to clear ILS/approach state for the second circuit.

## [0.4.3]

### Fixed

- **Logbook columnas vacías (Flight, Route, RWY, VS, G)** — `FilePirep()` llama internamente a `ResetFlightState()` que pone `_activePlan = null` y resetea todos los campos de touchdown antes de retornar. `SaveLandingRecord()` se ejecutaba después y encontraba todo vacío. Solucionado con `SnapshotLandingRecord()`, que captura el plan y los datos de touchdown **antes** de awaitar `FilePirep()`. El `Score` se añade después porque `LastFlightScore` es la única propiedad que `ResetFlightState()` no borra.

## [0.4.2]

### Added

- **Penalización por salida fuera de horario** — se descuentan 5 puntos si el vuelo despega con más de ±10 minutos respecto al STD (`sched_out`). El aviso se emite en el log en el momento del Blocks Off con el delta y la dirección (`early`/`late`). Se añade el criterio `On-Time Departure` al desglose del score.
- **AGL real en crucero (Enroute)** — el AGL durante la fase de crucero ahora se calcula restando la elevación real del terreno bajo el avión (offset FSUIPC `0x0020`) en lugar de la elevación del aeropuerto de origen. Corrección visible cuando se sobrevuela zonas montañosas.
- **QNH verificado en aterrizaje** — el QNH de destino ahora se comprueba en el gate de 1000 ft AGL (igual que la salida se comprueba en TakeoffRoll). Antes se comprobaba al entrar en la fase Approach (~20 NM del aeropuerto), demasiado pronto para que el piloto hubiera sintonizado el QNH local. La penalización máxima por QNH sube de 5 a **10 pts** (5 salida + 5 llegada independientes).
- **Recuperación Descent → Climb** — si en fase Descent el VS supera +500 fpm durante 20 s y el avión no está en zona de aproximación al destino, la fase vuelve automáticamente a Climb. Cubre el caso de una falsa transición por cambio de QNH en salidas con altitud restringida.

### Changed

- **Umbrales de detección Climb/Enroute → Descent más tolerantes** — el umbral de VS para iniciar el descenso sube de −100/−300 fpm a **−500 fpm**, y el debounce de 10 s a **20 s**, en ambas fases (Climb y Enroute). Evita que un cambio de QNH (~100 fpm de fluctuación aparente) dispare erróneamente la transición a Descent.

### Fixed

- **GEAR UP sin AGL** — la transición "Gear UP" no mostraba altitud AGL en el log. Se debía a una condición de carrera entre el evento `GearChanged` y la actualización de telemetría (`UpdateTelemetry`). Corregido leyendo `_fsuipc.CurrentAltitudeFeet` directamente en el handler, sin depender de `FlightManager.CurrentAGL`.
- **Pista paralela incorrecta en captura de aproximación** — `GetRunwayThreshold()` solo usaba el rumbo para identificar la pista, seleccionando 14L en lugar de 14R (SKBO) porque ambas tienen rumbos similares. Ahora se añaden `lat`/`lon` del avión como parámetros y se usa la distancia lateral al eje de cada pista como desempate, eligiendo la pista cuyo eje esté más cerca del avión.
- **Flight Planner mostraba solo la primera página de vuelos** — `GetAvailableFlightsFromAirport` ahora itera todas las páginas de `api/flights` (paginación Laravel igual que la flota), mostrando la lista completa de vuelos disponibles.
- **Columnas del Flight Planner no ordenaban** — el grid de vuelos disponibles ahora ordena por cualquier columna al hacer clic en el encabezado (segundo clic invierte el orden). El orden inicial al cargar es por número de vuelo ascendente.
- **App.config sobreescrito al compilar Release** — en configuración Release, MSBuild ya no copia `App.config` → `vmsOpenAcars.exe.config` (`<AppConfig></AppConfig>` en el PropertyGroup de Release), y se eliminó el PostBuildEvent que copiaba `App.Release.config`. El archivo de configuración de producción en `bin\Release\` queda intacto.

## [0.4.1]

### Fixed

- **Cuenta atrás ETD usa blocks-off real** — el countdown del panel FMA ahora cuenta hacia el tiempo de `sched_out` (blocks off / inicio de pushback) en lugar de `sched_off` (wheels off). La diferencia era exactamente el taxi_out de SimBrief (ej: 20 min), mostrando la hora de despegue en lugar de la hora de salida. `SimbriefPlan.ScheduledOutTime` mapea `times.sched_out`; `ScheduledOffTime` mantiene `times.sched_off` para la fecha en el FMA.

## [0.3.19]

### Added

- **Debounce en Spoilers** — se implementó un sistema de filtrado (debounce) de 1.5 segundos para el estado de los spoilers, evitando falsos positivos o parpadeos en el log y en el estado del vuelo por ruido en la señal del simulador.
- **Excepción Beacon para switch compartido** — la penalización de Beacon apagado en vuelo ya no aplica a aeronaves con switch único beacon/strobe (ej: Q400/Dash 8), donde encender strobes apaga automáticamente el beacon. La lista de excepción está en `BeaconStrobeSharedAircraft`.
- **Taxi position: calle actual + próxima intersección** — el log de rodaje ahora muestra la calle por la que se rueda y la siguiente intersección por delante. Ej: `↳ CALLE C, Próximo a B7`. Cuando no hay intersección a la vista, muestra solo la calle actual como antes. Implementado en `RunwayService.FindNextIntersection()`. Además, durante `AfterLanding` se detecta la calle por la que se abandona la pista (`🛬 PISTA DESOCUPADA por CALLE K7`) y se activan los updates de posición en rodaje de llegada.
- **Log de inicio de captura de aproximación** — al comenzar la captura de telemetría de aproximación (AGL < 3000 ft), se registra en el log la pista detectada, el AGL y la distancia al umbral. Ej: `📡 INICIO CAPTURA APROX: PISTA 24R | AGL 2850 ft | Dist 8.3 NM`.

### Changed

- **Refactor Debounce** — `DebounceLight` renombrado a `DebounceState` genérico, aceptando el tiempo de debounce como parámetro. Todas las luces y spoilers comparten ahora la misma lógica.

### Fixed

- **Falso touchdown en despegue** — la detección de tomacontacto ahora solo se activa en fases de Descent, Approach o Landing. Los flickers del flag `SimOnGround` de FSUIPC durante Takeoff/Climb (rebotes en rotación, glitches del simulador) ya no disparan una transición incorrecta a `AfterLanding`.
- **Detección de pista en aeropuertos con pistas paralelas** — `FindTouchdownRunway()` ahora verifica que la posición del avión esté dentro de la huella (`WithinFootprint`) de la pista. Si la pista más cercana por rumbo no contiene el punto de toma de contacto, busca otra pista con rumbo similar que sí lo contenga. Corrige falsos positivos en KLAX (24L/24R), LEBL (25L/25R), etc.

## [0.3.18]

### Added

- **FMA Line 3** — ahora muestra la ruta completa del vuelo extraída de SimBrief (`RTE ...`).
- **Tercer escenario de Blocks Off** — se añadió el registro automático del "Blocks Off" al encender motores durante la fase de `Boarding`. Esto permite capturar correctamente el inicio del vuelo en aviones pequeños o posiciones de parking que no requieren pushback.
- **Penalización luz Beacon** — si la luz Beacon se apaga en cualquier momento mientras el avión está en vuelo (AIRBORNE), se registrará una infracción en la telemetría y penalizará el puntaje final.
- **Scoring en el Landing Log** — la puntuación final de cada vuelo ahora se expone en `LastFlightScore` y se almacena correctamente en la base de datos `landing_log.sqlite` al registrar el aterrizaje.

### Fixed

- **Fallo en captura de telemetría de aproximación** — resuelto un problema crítico donde el filtro de captura dependía del radar altímetro nativo (el cual enviaba valores inválidos desde un offset erróneo). Ahora se utiliza el `CurrentAGL` interno (MSL − elevación del aeropuerto de destino), asegurando que los datos de aproximación (por debajo de 3000 ft) se registren siempre de forma fiable.
- **Detección fallida de pista en aproximación (Approach Threshold)** — el sistema antes comprobaba el rumbo del avión *únicamente* en el momento exacto en el que pasaba a fase de Aproximación. Ahora verifica continuamente hasta encontrar alineación, evitando que los datos de aterrizaje se pierdan si el avión entró a la aproximación volando en viento en cola o desviado.
- **Cálculo AGL en ascenso** — resuelto el bug en la fase de CLIMB donde el AGL calculado retornaba el MSL debido a que la elevación de origen no era provista adecuadamente por SimBrief.
- **Offset del Radar Altímetro** — se ha cambiado de `0x0234` (ADF2) al offset correcto `0x31E4` de FSUIPC, permitiendo leer la distancia radial real hacia el suelo en fases críticas.
- **Regla de 10,000 ft usando MSL** — la penalización de luces por debajo de los 10,000 pies ha sido actualizada para utilizar la altitud AGL real del terreno en lugar del MSL. Ya no penaliza falsamente al despegar de aeropuertos de gran altitud como Bogotá (SKBO).
- **AGL en modo Crucero** — el AGL en fase de vuelo crucero (`Enroute`) ahora reporta el MSL de forma predeterminada como lo solicitan los pilotos, en lugar de intentar leer el radar altímetro a grandes altitudes.
## [0.3.17]

### Added

- **Resumen del plan al inicio del log** — al pulsar START, el primer registro del log muestra los datos del plan de SimBrief: vuelo, ruta, aeronave, matrícula, fecha, PAX, combustible, nivel de crucero y carga. Mismo contenido que el panel FMA.
- **AGL en eventos de luces** — los cambios de NAV, STROBE, LANDING y BEACON ahora incluyen la altitud AGL cuando el avión está por encima de 50 ft. Ejemplo: `💡 LANDING lights ON (10 240 ft AGL)`.
- **AGL en cambios de tren de aterrizaje** — `🛬 Gear UP` y `🛬 Gear DOWN` incluyen la altitud AGL en las mismas condiciones.

### Fixed

- **Detección de taxiways y holding short no funcionaba** — `RunwayWidthScale` reducido de `1.5` a `1.0`. Con el multiplicador anterior, el footprint de detección de pista se extendía hasta los taxiways paralelos cercanos (p. ej. TWY A a 36 m del eje en SKBO), lo que hacía que el avión fuera detectado como "en pista" durante todo el rodaje y se saltara la detección de taxiways, holding short y entrada a pista.

---

## [0.3.16]

### Added

- **Landing Analysis** — nuevo sistema de historial de aterrizajes almacenado en una base de datos SQLite local (`landing_log.sqlite`).
  - Botón **LOGBOOK** en la pantalla principal abre el historial de vuelos.
  - Cada aterrizaje registra: vertical speed, G-force, distancia al umbral, desviación de centreline, score y METAR.
  - Durante la fase de aproximación (AGL < 3 000 ft) se captura automáticamente la trayectoria cada 2 segundos.
- **LandingAnalysisForm** — ventana de análisis con 4 gráficos interactivos:
  - *Vertical Profile*: AGL vs distancia al umbral, con línea de referencia de planeo 3°.
  - *Lateral Deviation*: desviación de centreline (±ft) con línea cero.
  - *IAS*: velocidad indicada con línea de Vref promedio.
  - *Vertical Speed*: VS en fpm con línea cero.
  - Suavizado Gaussiano aplicado a Lateral, IAS y VS para mejorar la visualización.
  - Eje X invertido: 5 NM a la izquierda → umbral a la derecha.
- **Modo comparación** — selecciona entre 2 y 5 vuelos en el LOGBOOK y pulsa **COMPARE** para superponer sus trayectorias en los 4 gráficos, cada vuelo con un color distinto.
- **Borrado de registros** — botón **DELETE** en el LOGBOOK con confirmación antes de eliminar (soporta selección múltiple).

### Setup — Landing Log database

> Esta configuración es necesaria la primera vez que se usa el LOGBOOK.

1. Abre **Settings** y ve a la sección **Landing Log**.
2. Haz clic en el botón **[...]** y selecciona un archivo `.sqlite` existente, o escribe un nombre nuevo (p. ej. `landing_log.sqlite`) para crearlo.
3. Guarda la configuración. La base de datos se crea automáticamente al registrar el primer aterrizaje.

La base de datos es un archivo SQLite estándar; puedes hacer copias de seguridad simplemente copiando el archivo.

### Fixed

- El selector de archivo de la base de datos de Landing Log usaba `SaveFileDialog` (pedía confirmación de reemplazo); reemplazado por `OpenFileDialog` con `CheckFileExists = false`.
- Error en runtime al comparar dos vuelos con el mismo callsign: nombre de serie duplicado en `SeriesCollection` — corregido añadiendo índice al nombre de cada serie.
- Botón **SEED DEMO DATA** ahora solo visible en builds Debug (`#if DEBUG`).
- Proyecto `Updater` no compilaba por `App.config` faltante.

---

## [0.3.15]

### Added

- Ground operations tracking feature added to vmsOpenAcars using the LittleNavMap DB.

## [0.3.14]

### Added

- LittleNavMap SQLite runway scoring
  (touchdown zone and centerline deviation), touch-and-go detection, and LNM DB availability checks

### Fixed

- METAR retrieval process indicator while awaiting server response
- Touch-and-go detection. So a second landing after liftoff from AfterLanding captures fresh touchdown data for scoringTouch-and-go detection and storage of the PIREP with the second landing

Resumen de todo lo implementado:

Db/RunwayService.cs — consulta LNM SQLite: encuentra el aeropuerto por ICAO, itera los runway ends, elige el que esté
dentro de ±45° del heading del avión, y proyecta el punto de touchdown sobre el eje de pista con geometría flat-earth
para calcular distancia al umbral y desviación de centreline.

FlightManager — captura CurrentHeading cada ciclo de telemetría; en RegisterTouchdown guarda lat/lon/heading del
momento exacto; SetRunwayTouchdownData() permite al ViewModel inyectar los resultados; todo se resetea en
ResetFlightState y al detectar touch-and-go.

MainViewModel — al recibir TouchdownDetected (que ya incluye lat/lon/heading precisos de FSUIPC), lanza Task.Run →
LookupRunwayData → log de resultados → SetRunwayTouchdownData en FlightManager.

ScoringService — dos criterios nuevos:

- Touchdown Zone: 0 pts ≤1500 ft · −3 pts 1500-2500 ft · −7 pts >2500 ft
- Centreline: 0 pts ≤10 ft · −3 pts 10-30 ft · −7 pts >30 ft

SettingsForm — nueva sección "NavMap Database" con campo de texto + botón "..." para seleccionar el archivo, guardado
en la clave lnm_db_path.

## [0.3.12]

### Added

- METAR feature fully implemented. Added MetarService state machine,4 panels (ORIG/DEST/ALT/ENRT), MetarDecodeForm decode popup, and 4-station
- IVAO online verification with score penalty

## [0.3.11]

### Added

- OFP basic data on FMA panel

### Fixed

- duplicate log events
- false takeoff detection after landing
- Phase self-transitions
- and fuel unit inconsistencies
- MSFS autopilot display fix. AP state changes now log to the visible flight log
- AGL cruise
- MACH under FL250
- Countdown:
  - Only visible when a plan is loaded and the phase is Idle or Boarding
  - Disappears when the block off is registered (phase changes to Pushback or later)
  - Green → More than 5 minutes remaining (H:MM if > 1 hour, MM:SS if < 1 hour)
  - Yellow → 5 minutes or less remaining
  - Red → Delayed, displays the +MM:SS of the delay

## [0.3.10]

### Fixed

- stabilized approach fixes
- Q400 vmo -> 285

## [0.3.2]

### Added

- METAR check on departure and arrival

### Fixed

- Fuel units (from simbrief plan)
- fUEL INI: 2115 KGS (REAL 4843, PARECE CONVIERTE A KG NUEVAMENTE, CREYENDO QUE ESTAN EN LBS)
- USADO: 0, ff 83KG (REAL 89.7)
- N2 EN CERO
- EGT 3493 (723 REAL)
- FF 41 KG/H (REAL 1.04)

## [0.3.0]

### Added

- Aircraft category detection
- Adaptive information layout by category

### Fixed

- DIST: 0/0. fixed
- Fuel units and fuel flow value 0. fixed
- AGL varies chaotically. Fixed
- Strobe appears ON when NAV is in the center/OFF position. Fixed

---

## [0.2.9] - 2026-04-20

### Added

- Real-time Flight Information Panel
- Flap indicator by aircraft type (Airbus/Boeing)
- Engine panel with N1/N2/EGT/FF
- Light detection (NAV, BEACON, LANDING, TAXI, STROBE)
- Autobrake detection by family

### Changed

- `CurrentFlapsPosition` from double to string
- `UpdateFlightInfoPanel()` now uses usa `FlapsLabel`

### Fixed

- Flaps always displaying "UP"
- Fuel_used set to zero in PIREP
- OnBlock without parking brake and engines off

