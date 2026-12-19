# Proxy local para la app móvil (FDA-ACARS Mobile) — contrato v1

**Estado:** contrato v1; **fase 1 implementada** (servidor, QR/TLS, ajustes y prototipo Android; 18-19/12/2026). Las fases 2 y 3 siguen pendientes (ver §8).
**Alcance:** primera versión de **solo lectura** para Android; iOS después sobre el mismo contrato.
La app de escritorio sigue siendo la que habla con el simulador (FSUIPC/XUIPC) y con phpVMS; el móvil
solo consume el proxy local. No se requiere WASM ni plugin de X-Plane.

## 1. Arquitectura

```
MSFS / X-Plane
      │ FSUIPC / XUIPC
      ▼
FDA-ACARS escritorio (Windows, .NET 4.8)
      │ HTTP + WebSocket en la LAN
      ▼
Android / iOS  ──  opcional en fases posteriores: consultas a phpVMS a través del PC
```

- El PC conserva la API Key, el `App.config`, la base de datos y las rutas locales.
- El móvil no lee offsets de FSUIPC ni llama a phpVMS en la v1.
- La app de escritorio debe estar abierta y el proxy habilitado. Si el PC se cierra, el móvil queda
  sin datos; no hay historial en la nube.
- El contrato es independiente de la fuente de telemetría: si algún día se migra a SimConnect/WASM o
  a datarefs de X-Plane, el móvil no cambia.

## 2. Emparejamiento y seguridad

- El proxy está **desactivado por defecto** y se enciende desde Ajustes.
- Al encenderlo, el PC muestra un **QR** con la URL actual, el puerto, un `pairing_token` de un solo
  uso (caduca a los 5 minutos) y la **huella SHA-256** del certificado.
- El móvil hace `POST /api/v1/pair` con el `pairing_token` y un nombre de dispositivo; el PC responde
  con un `device_token` de larga duración. El móvil lo guarda en Android Keystore / iOS Keychain.
  El servidor guarda solo su hash y puede revocar dispositivos.
- Las peticiones y el WebSocket usan `Authorization: Bearer <device_token>`.
- **TLS obligatorio en la v1** (`https`/`wss`): certificado autofirmado generado por instalación y
  fijado por huella en el móvil. No hay caída a HTTP salvo en una prueba explícita de laboratorio.
- El servidor escucha solo en la interfaz y el puerto elegidos, rechaza peticiones que no vengan de
  la LAN y limita el tamaño de los mensajes. No se abre ningún puerto en el router.
- No se exponen: `vms_api_key`, `App.config`, rutas del disco, `landing_log.sqlite`, el PDF del OFP,
  offsets de FSUIPC, `source_name` ni `User-Agent` internos.
- La v1 **no tiene comandos**: no puede arrancar/cerrar vuelos, ni enviar mensajes ACARS, ni cambiar
  ajustes. El proxy a phpVMS y los comandos quedan para una fase posterior, con su propio análisis
  de autorización.

## 3. Convenciones

- Base: `/api/v1`. Cambios incompatibles van a `/api/v2`.
- JSON UTF-8; campos en `snake_case`; fechas ISO-8601 UTC con `Z`; unidades en el nombre del campo
  (`_ft`, `_kt`, `_fpm`, `_deg`, `_pct`, `_lbs`, `_hpa`, `_nm`).
- Respuesta de error uniforme:
  ```json
  { "error": { "code": "UNAUTHORIZED", "message": "..." } }
  ```
- Cada evento de stream lleva `v` (versión del esquema), `type`, `seq`, `utc` y `data`.
  `seq` es monótono dentro de una sesión; `session_id` se entrega en `hello` y cambia al reiniciar
  el servidor. El móvil usa `seq` para detectar huecos y resincronizar con `GET /telemetry`.
- `GET /health` no requiere token; el resto sí.

## 4. Endpoints v1

| Método | Ruta | Uso |
|---|---|---|
| `GET` | `/api/v1/health` | Estado mínimo del proxy y versión del esquema; sin datos del vuelo |
| `POST` | `/api/v1/pair` | Canjear `pairing_token` por `device_token` |
| `GET` | `/api/v1/status` | App, simulador, conexión, vuelo activo y fase |
| `GET` | `/api/v1/flight` | Vuelo activo y resumen del plan (sin waypoints) |
| `GET` | `/api/v1/plan` | Plan completo: ruta y waypoints |
| `GET` | `/api/v1/telemetry` | Última instantánea de telemetría |
| `WS` | `/api/v1/stream` | Telemetría y eventos; autenticación por cabecera |

Fase 2 (no v1): `GET /logs`, `WS` eventos `log`, `GET /weather`, `GET /airspace`, y después
`POST` de comandos/ACARS con otra autorización.

### 4.1 `POST /api/v1/pair`

```json
{ "pairing_token": "q3...", "device_name": "Pixel 9" }
```

```json
{
  "device_token": "d3...",
  "device_id": "dev_7f3c...",
  "server": {
    "name": "FDA-ACARS",
    "version": "1.1.0",
    "schema": 1,
    "session_id": "b8e1..."
  }
}
```

### 4.2 `GET /api/v1/status`

```json
{
  "v": 1,
  "utc": "2026-12-18T22:31:05Z",
  "session_id": "b8e1...",
  "data": {
    "app": "FDA-ACARS",
    "version": "1.1.0",
    "simulator": "MSFS 2024",
    "connected": true,
    "flight_active": true,
    "pirep_id": "MKal0Z40olvm8ayq",
    "phase": "Approach",
    "flight_started_utc": "2026-12-18T21:23:34Z",
    "last_telemetry_utc": "2026-12-18T22:31:04Z"
  }
}
```

`connected=false` es una respuesta válida: el simulador se desconectó. `last_telemetry_utc` permite
al móvil mostrar «desactualizado» sin inventar valores.

### 4.3 `GET /api/v1/telemetry`

```json
{
  "v": 1,
  "seq": 1842,
  "utc": "2026-12-18T22:31:04Z",
  "data": {
    "lat": 4.701594,
    "lon": -74.146947,
    "altitude_msl_ft": 8532,
    "altitude_agl_ft": 184,
    "radio_altitude_ft": 171,
    "vertical_speed_fpm": -61,
    "ground_speed_kt": 141,
    "ias_kt": 141,
    "heading_true_deg": 125.0,
    "heading_mag_deg": null,
    "pitch_deg": 5.5,
    "bank_deg": -2.2,
    "g_force": 0.99,
    "on_ground": false,
    "phase": "Landing",
    "flaps_pct": 83.34,
    "flaps_index": 5,
    "flaps_label": "FLAPS 25",
    "gear_down": true,
    "spoilers_deployed": false,
    "fuel_lbs": 11841,
    "qnh_hpa": 1027,
    "std_pressure_applied": false,
    "autopilot_engaged": false,
    "transponder": 1200
  }
}
```

- `heading_true_deg` es el rumbo verdadero, que es lo que hoy publica el cliente.
  `heading_mag_deg` queda `null` hasta que la fuente lo dé sin ambigüedad; no se rellena con el
  verdadero.
- `flaps_index` y `altitude_agl_ft` pueden ser `null` si el dato no está disponible; `null` no es
  cero.
- Los campos numéricos no se inventan cuando el simulador está desconectado: `data` puede faltar y
  el `status` lo indica.

### 4.4 `GET /api/v1/flight`

```json
{
  "v": 1,
  "utc": "2026-12-18T22:31:05Z",
  "data": {
    "active": true,
    "pirep_id": "MKal0Z40olvm8ayq",
    "flight_number": "640",
    "pilot": { "id": "55", "name": "..." },
    "aircraft": {
      "title": "777F",
      "registration": "N676VH",
      "icao": "B77L",
      "model": null
    },
    "plan": {
      "origin": "MPTO",
      "destination": "SKBO",
      "alternate": "SKCL",
      "route": "DCT IRATA DCT ILTUR UQ122 TIRTO TIRT5E",
      "cruise_altitude_ft": 35000,
      "distance_nm": 505.0,
      "origin_runway": null,
      "destination_runway": "14R",
      "sid": null,
      "star": null,
      "vref_kt": 150
    }
  }
}
```

`GET /api/v1/plan` devuelve lo mismo más `waypoints` con `ident`, `type`, `lat`, `lon`, `airway`,
`alt_ft`, `stage` y `is_sid_star`. No incluye `LocalPdfPath`, `PdfUrl` ni rutas locales.

### 4.5 `WS /api/v1/stream`

Secuencia:

1. El servidor envía `hello` con `session_id`, `v` y `latest_seq`.
2. El móvil puede pedir `GET /api/v1/status` y `GET /api/v1/telemetry` para arrancar.
3. Llegan eventos:
   - `telemetry`: cada **1 s** por defecto (máximo 2 Hz); el último se puede pedir también por REST.
   - `status`: cambio de conexión, fase, vuelo o plan.
   - `phase`: cambio de fase.
   - `flight`: inicio, cambio o cierre de vuelo.
   - `error`: error no fatal del proxy.
   - `pong`: respuesta a un `ping` del móvil (el servidor manda `ping` cada 15 s).
4. Si el móvil se desconecta, al volver recibe un `hello` nuevo y resincroniza con REST; no se
   guarda un historial de eventos.

Los eventos `telemetry` y `status` comparten el esquema de `data` de los endpoints REST.

## 5. Limitaciones de la v1

- **Solo lectura.** Sin comandos, sin cambiar ajustes, sin enviar ACARS.
- **Solo PC encendido y con FDA-ACARS abierto.** No hay acceso a internet ni historial remoto.
- **Una red local de confianza.** El PC puede cambiar de IP; se re-escanea el QR. El aislamiento de
  clientes de algunas redes Wi-Fi puede impedir la conexión; el hotspot del PC o una red doméstica
  la evita.
- **Sin mapa en el contrato.** El móvil tendrá que dibujar el mapa con sus propias teselas; el proxy
  solo dará posición, plan y waypoints.
- **Una fuente de verdad.** Si el PC cierra el vuelo, el móvil se entera por `status`.

## 6. Android e iOS

- El contrato es el mismo; Android primero con Kotlin + Compose y iOS después con SwiftUI. Si el
  equipo prefiere C#, se puede evaluar .NET MAUI; los DTOs van en una librería `netstandard2.0`
  compartida. La UI y el mapa son nuevos en cualquier caso.
- Android: permiso `INTERNET`; escaneo de QR; guardar `device_token` en Keystore; WebSocket con
  reconexión y backoff; red local sin cleartext salvo que se acepte HTTP en laboratorio.
- iOS: `NSLocalNetworkUsageDescription` para red local, ATS/`NSAppTransportSecurity` para el
  certificado local, certificado fijado por huella y token en Keychain. Evaluar `URLSessionWebSocketTask`
  o una librería equivalente.
- El móvil muestra el último estado aunque el proxy no responda, marcado como **desactualizado** por
  `last_telemetry_utc`/`utc`.

## 7. Implicaciones en el código

- Nuevo `Services/MobileProxyService` (o proceso auxiliar) que **lee** `FlightManager`/`RawTelemetryData`
  y construye un `MobileTelemetrySnapshot`; no debe exponer tipos de FSUIPC ni tocar WinForms desde el
  hilo de telemetría.
- Un adaptador DTO separado de los modelos internos; el contrato se versiona y se prueba con un
  **vuelo real grabado** (replay) además de la suite actual.
- Evaluar si el servidor va **embebido** en la app .NET 4.8 o en un **proceso .NET 8** aparte:
  - embebido: una sola instalación, pero hay que resolver HTTP/WebSocket y TLS en .NET Framework
    (y el `HttpListener` de la LAN suele pedir reserva de URL/administrador);
  - proceso aparte: ASP.NET Core/Kestrel moderno, TLS y WebSocket sencillos, pero un ejecutable más
    y un IPC con el cliente.
  El contrato no cambia sea A o B.
- Ajustes nuevos: `mobile_proxy_enabled` (ausente = apagado), puerto, dispositivos emparejados y
  revocación. Nada de esto se añade al `.config` de forma obligatoria: `App.Release.config` no lo
  lleva; el valor por defecto es apagado.
- Pruebas: contrato JSON, emparejamiento (token caducado/reutilizado/revocado), reconexión,
  autenticación, límites y `status` con simulador desconectado. El replay de un vuelo real ata los
  valores a una traza conocida.

## 8. Fases

| Fase | Entrega | Estado |
|---|---|---|
| 0 | Este contrato aprobado y el `MobileTelemetrySnapshot` probado con datos de un vuelo real (captura/replay; hoy no hay una traza completa en el repo) | Snapshot, adaptador y tests con la captura real de VHR640; falta la traza completa |
| 1 | Servidor de solo lectura (`health`, `pair`, `status`, `telemetry`, `flight`, `stream`), QR/TLS y prototipo Android | Servidor, QR/TLS, ajustes y prototipo Android implementados; probados en un teléfono Android 17 el 18/12/2026; falta guardar una traza de vuelo real para replay |
| 2 | `plan` con waypoints, logs, iOS, reconexión/offline pulida | Pendiente |
| 3 | Consultas phpVMS a través del PC, comandos y/o relay en la nube, con autorización aparte | Pendiente |

## 9. Decisiones que hay que tomar antes de implementar

1. **Alcance v1**: solo lectura (recomendado) o incluir ya el proxy a phpVMS.
2. **Servidor**: embebido en la app .NET 4.8 (una instalación) o proceso .NET 8 aparte (mejor
   HTTP/WebSocket/TLS, dos procesos). El contrato es el mismo.
3. **Seguridad**: TLS autofirmado con huella + token (recomendado) o HTTP + token solo para una
   prueba de laboratorio en LAN aislada.
4. **App móvil**: Android nativo (Kotlin/Compose) primero, o plataforma cruzada (.NET MAUI/Flutter/
   React Native) desde el inicio; iOS después.
5. **Descubrimiento**: QR en la v1 (recomendado); mDNS/Bonjour más adelante.
6. **Datos v1**: confirmar la lista de campos de `telemetry`/`flight` y qué se deja para la fase 2
   (logs, mapas, weather, espacios aéreos).

Con estas decisiones se puede implementar la fase 0 sin tocar la app Android todavía.

## 10. Traspaso a la sesión dedicada — fase 0

La **sesión principal** de `vmsOpenACars` sigue siendo la del desarrollo general. El proxy móvil se
trabaja en una **sesión aparte del mismo workspace**; no hace falta reiniciar el Host. El contrato
de este documento es el punto de partida, junto con `CLAUDE.md` y las reglas del repo.

Si la sesión principal va a seguir editando a la vez, lo más seguro es un **worktree/branch propio**
(por ejemplo `feature/mobile-proxy`) para que no se pisen los cambios. Para la fase 0 no hace falta
una app móvil ni un servidor: solo el snapshot, el adaptador y las pruebas.

**Prompt para la sesión nueva:**

> Trabaja en la **fase 0 del proxy móvil de FDA-ACARS**. Lee `CLAUDE.md` y
> `Docs/PROXY-MOVIL.md`; la sesión principal queda para el desarrollo general y no debes tocar nada
> fuera del proxy móvil. Decisiones aprobadas: v1 de solo lectura, servidor embebido en la app
> (salvo que la prueba de concepto justifique un agente .NET 8), TLS autofirmado con huella,
> Android con Kotlin + Compose y emparejamiento por QR.
>
> Objetivo de la fase 0: crear el `MobileTelemetrySnapshot` separado de FSUIPC y su adaptador desde
> `FlightManager`/`RawTelemetryData`, y probarlo con datos de un vuelo real. No hay hoy una traza
> completa de vuelo en el repo: si hace falta, pídela o captúrala; no inventes datos. No implementes
> todavía el servidor HTTP/WebSocket ni la app Android. No commitees ni publiques sin pedirlo. Usa
> datos reales en los tests, comenta en español el porqué, y corre build Debug/Release y la suite
> completa antes de dar la fase por terminada. Al final, di lo que quedó verificado, lo que no, y los
> archivos que tocaste.

## 11. Fase 0 implementada (18/12/2026)

**Entregado:** el DTO del contrato y su adaptador, sin servidor ni app móvil.

| Pieza | Archivo |
|---|---|
| DTO del contrato v1 (`snake_case`, campos anulables) | `Models/Mobile/MobileTelemetrySnapshot.cs` |
| Adaptador desde `RawTelemetryData`/`FlightManager` | `Services/MobileProxy/MobileTelemetryAdapter.cs` |
| Tests del contrato (4 casos) | `vmsOpenACars.Tests/MobileTelemetryContractTests.cs` |
| Captura real de VHR640 (`MKal0Z40olvm8ayq`) | `vmsOpenACars.Tests/Fixtures/mobile-telemetry-vhr640-2026-12-18.json` |

**Decisiones que quedan fijadas en código:**

- `heading_mag_deg` viaja siempre `null`; no se copia `heading_true_deg`.
- `altitude_agl_ft` sale de `FlightManager.TraceAglFt`: es `null` si el plan no trae elevación
  (licitación o vuelo retomado), no el 0 que fuerza `CurrentAGL` en tierra.
- `flaps_index` y `altitude_agl_ft` se serializan como `null` (la clave no se omite); un `null` no
  es un cero.
- `spoilers_deployed` y `autopilot_engaged` salen del estado ya debounceado de `FlightManager`;
  es lo mismo que ven el log y la puntuación.
- `radio_altitude_ft` es el radioaltímetro **crudo** del simulador (`RadarAltitudeFeet`). La altura
  de ruedas del PIREP (`radio_alt_ft`, con el cero del addon restado) es otra magnitud y su cero
  vive en `TelemetryCoordinator`.
- Sin muestra del simulador el adaptador devuelve `null`; no hay instantánea con ceros.

**Verificación:** build Debug y Release y suite completa: **1427 tests, 1426 pasan, 1 se omite**.
La captura real es el ejemplo de §4.3 de este documento (un único instante del vuelo VHR640): no
hay en el repositorio una traza completa de varios minutos, así que una repetición con la traza
completa sigue pendiente de que el piloto la capture o la pida. HTTP/WebSocket, QR, TLS y Android
no se tocan en esta fase.

## 12. Fase 1 implementada (18/12/2026)

**Entregado:** servidor de solo lectura embebido en la app .NET 4.8, con TLS, emparejamiento y
ajustes. **No** se implementó el prototipo Android ni `/plan` (fase 2).

### Transporte: embebido, sin `HttpListener`

La prueba de concepto descartó `HttpListener` para HTTPS en LAN: en .NET Framework exige reserva de
URL y enlace del certificado en http.sys, normalmente con administrador. Se implementó
`TcpListener` + `SslStream` con HTTP/1.1 mínimo y WebSocket RFC 6455 sobre TLS 1.2 (solo GET/POST,
una petición por conexión REST y stream persistente). Resultado: **una sola instalación**, sin
proceso .NET 8, sin reserva de URL y sin privilegios de administrador.

### Piezas

| Pieza | Archivo |
|---|---|
| Servicio, sesión, secuencia, emparejamiento y eventos | `Services/MobileProxy/MobileProxyService.cs` |
| Transporte TLS/HTTP/WebSocket | `Services/MobileProxy/MobileProxyServer.cs` |
| Certificado autofirmado persistente (DPAPI) | `Services/MobileProxy/MobileProxyCertificate.cs` |
| Dispositivos (solo hash SHA-256, revocación) | `Services/MobileProxy/MobileProxyDeviceStore.cs` |
| Adaptadores `status`/`flight`/`telemetry` | `Services/MobileProxy/Mobile*Adapter.cs` |
| QR (QRCoder) y ventana | `Services/MobileProxy/MobileProxyQr.cs`, `UI/Forms/MobileProxyForm.cs` |
| Ajustes | `SettingsForm` (interruptor + QR) y `AppConfig` |
| Tests | `MobileTelemetryContractTests.cs` (adaptadores y seguridad) y `MobileProxyServerTests.cs` |

### Endpoints

`GET /api/v1/health` (sin token), `POST /api/v1/pair` (sin token), `GET /api/v1/status`,
`GET /api/v1/telemetry`, `GET /api/v1/flight` y `WS /api/v1/stream` (Bearer en todos salvo health y
pair). `/plan` queda para la fase 2.

### Seguridad y límites

- TLS 1.2 obligatorio; certificado autofirmado por instalación en
  `%APPDATA%\vmsOpenAcars\mobile-proxy\certificate.pfx` (DPAPI, `CurrentUser`). La huella SHA-256
  (mayúsculas separadas por `:`) viaja en el QR y el móvil la fija.
- `pairing_token` de un solo uso, 5 minutos; el QR se serializa como JSON
  (`v`, `url`, `port`, `pairing_token`, `fingerprint_sha256`, `expires_utc`). Un QR nuevo invalida
  el anterior.
- `device_token` aleatorio; el servidor guarda solo su hash SHA-256. Revocar borra la entrada.
- Solo clientes de LAN (loopback, 10/8, 172.16/12, 192.168/16, 169.254/16, IPv6 enlace local y
  unique local). Cabeceras ≤16 KB, cuerpo ≤4 KB, mensaje WebSocket ≤4 KB, 16 conexiones.
- `mobile_proxy_enabled` ausente = apagado; no se añade a `App.Release.config`. Puerto por defecto
  8443; interfaz automática (se prefieren las IPv4 privadas enrutables 10/8, 172.16/12 y 192.168/16
  antes que las de enlace local 169.254/16) o elegida en la ventana del QR.

### Comportamiento del stream

`hello` lleva `session_id` y `latest_seq` en el nivel superior y en `data`; los demás eventos
llevan `v`, `type`, `seq`, `utc`, `data`. El ciclo de lectura es de 1 Hz (máximo del contrato 2 Hz),
`telemetry` solo se emite con simulador conectado, y `status`/`phase`/`flight` solo cuando cambian
(`last_telemetry_utc` no cuenta como cambio de estado). `ping`/`pong` no avanzan `seq`. Sin
historial: al reconectar, `hello` y resincronización por REST.

### Verificación

Build **Debug** y **Release** y suite completa: **1452 tests, 1451 pasan, 1 se omite**. Incluye 29
casos nuevos del proxy (contrato, adaptadores, seguridad y servidor real sobre loopback con TLS,
Bearer, límites y WebSocket). El prototipo Android y el replay con una traza completa siguen
pendientes.

## 13. Prototipo Android (fase 1, 18/12/2026)

**Entregado:** proyecto Android nativo en `Android/FdaAcarsMobile`, Kotlin + Jetpack Compose,
versión **0.1.2** con `minSdk 26` y `targetSdk 36`. Compilan APK Debug y Release (este último sin
firmar) con JDK 17, Android SDK Platform 33 y Build-Tools 33.0.2; Gradle 7.5 y Android Gradle
Plugin 7.3.0. El `targetSdk` se subió de 33 a 36 para que Android 17 no lo trate como una app de
un SDK obsoleto; con 36 todavía no se exige `ACCESS_LOCAL_NETWORK` (se exige desde 37).
**Probado el 18/12/2026 en un teléfono Android 17**: el QR se leyó, el emparejamiento y el
WebSocket conectaron y el mantenedor confirmó que la app funciona con el simulador. El emulador
no se pudo usar en este equipo por la virtualización desactivada en firmware. No se guardó una
traza de vuelo real para replay.

### Qué implementa

- Escaneo del QR con ZXing (`ScanContract`) y alternativa de pegar el JSON del QR.
- Validación de `v`, URL HTTPS, `pairing_token`, huella SHA-256 y caducidad (con un minuto de
  holgura para relojes desajustados; el servidor sigue validando).
- TLS fijado por huella: se compara el SHA-256 del certificado hoja con el del QR y, si coincide,
  se acepta el certificado autofirmado. El nombre del certificado no se usa como frontera de
  seguridad porque el certificado persistente no cambia cuando el PC cambia de IP.
- `POST /api/v1/pair`, guardado de `device_token`, `device_id`, URL y huella con AES-GCM y la
  clave en Android Keystore. El `pairing_token` no se persiste.
- Carga inicial por REST (`status`, `telemetry`, `flight`) y stream WebSocket con
  `Authorization: Bearer`.
- Eventos `hello`, `telemetry`, `status`, `flight`, `phase`, `error` y `ping`; `pong` de vuelta.
- Reconexión con espera creciente de 2 s a 30 s y resincronización REST en cada vuelta.
- Detección de huecos de `seq` y resincronización de telemetría por `GET /api/v1/telemetry`.
- UI Compose: emparejamiento, vuelo, telemetría, estado del PC, eventos recientes y aviso de
  datos desactualizados cuando se pierde el stream. Con `targetSdk 36` Android 15+ fuerza
  edge-to-edge; `systemBarsPadding()` evita que el título quede bajo la barra de estado.
- En la prueba del 18/12/2026 en un teléfono Android 17, el QR se leyó, el emparejamiento y el
  WebSocket conectaron, y la app mostró «Conectado al proxy» y «sin simulador»; después el
  mantenedor confirmó que funciona con el simulador. La prueba en emulador quedó bloqueada por la
  virtualización del equipo.

### Lo que falta

- Guardar una traza de vuelo real para replay; el flujo QR/emparejamiento/stream y la app con el
  simulador ya están probados en un teléfono Android 17. El emulador local sigue pendiente de
  activar SVM en BIOS/UEFI.
- No hay mapa, logs, `/plan` ni comandos: son fases 2/3 del contrato.
- Firma de release, icono y pulido visual quedan fuera del prototipo.

### Verificación

`.\gradlew.bat --no-daemon :app:assembleDebug` y `:app:assembleRelease` terminan en
`BUILD SUCCESSFUL` y generan `Android/FdaAcarsMobile/app/build/outputs/apk/debug/app-debug.apk`
(7.3 MB, firmado con la clave de depuración) y `app-release-unsigned.apk`. El release de Gradle
está **sin firmar** y Android no lo instala; para pruebas se firmó una copia con la clave de
depuración (`app-release-signed.apk`, 5.0 MB) y el `app-debug.apk` sigue siendo la opción normal.
La compilación no enlaza el proyecto .NET ni necesita el simulador.

La ventana del QR del PC añade **Copiar JSON** para pegar el emparejamiento en un emulador o en un
móvil sin cámara. Se instalaron el emulador 37.3.10, imágenes `android-33/default/x86_64`,
`android-28/default/x86_64` y `android-26/default/x86` y sus AVD, pero **no se pudo probar en
emulador**: el equipo tiene `Virtualization Enabled In Firmware: No` (AMD SVM desactivado) y
`emulator -accel-check` falla. El modo software forzado (`ANDROID_I_WANT_MY_TCG=yes`, `-accel off`)
dejó la API 33 en `offline` sin consumo de CPU y la API 28 salió con código 1; la ARM64 ni
siquiera es soportada por el emulador en host x86_64. Falta habilitar SVM en BIOS/UEFI o usar un
teléfono. El APK 0.1.2 se instaló manualmente en el teléfono Android 17 y se ejecutó; no se hizo
la prueba por ADB porque el teléfono no estaba conectado por USB.

**Entorno de este equipo:** no había Android SDK; se instalaron `cmdline-tools`, Platform 33,
Build-Tools 33.0.2 y platform-tools en `C:\Users\fhpri\AppData\Local\Android\sdk` y se usó el JBR
17 de Android Studio. `local.properties` es local y no se versiona.
