# FDA-ACARS Mobile — prototipo Android

Prototipo de la app móvil de **solo lectura** para el proxy local del ACARS. Consume el contrato
v1 de [`Docs/PROXY-MOVIL.md`](../../vmsOpenAcars/Docs/PROXY-MOVIL.md): QR de emparejamiento, TLS
fijado por huella, REST y WebSocket.

## Requisitos

- Android Studio con JDK 17 (o `JAVA_HOME` apuntando al JBR de Android Studio).
- Android SDK Platform 33 y Build-Tools 33.0.2. `sdkmanager` los instala así:

  ```powershell
  sdkmanager --sdk_root=C:\Users\fhpri\AppData\Local\Android\sdk `
    "platforms;android-33" "build-tools;33.0.2" "platform-tools"
  ```

- `local.properties` con `sdk.dir=...` (no se versiona; cada equipo lo crea).

## Compilar

```powershell
$env:JAVA_HOME = 'D:\Programas\Android\Android Studio\jbr'
.\gradlew.bat --no-daemon :app:assembleDebug
```

El prototipo va en **0.1.2**, `minSdk 26` y **`targetSdk 36`** (se compila aún con `compileSdk 33`
y AGP 7.3.0). Se subió de 33 a 36 porque Android 17 advierte o bloquea por SDK objetivo antiguo;
36 evita además activar `ACCESS_LOCAL_NETWORK`, que Android 17 solo exige desde `targetSdk 37`.
Con `targetSdk 36` Android 15+ fuerza edge-to-edge: la UI aplica `systemBarsPadding()` para que
el título y los botones no queden debajo de la barra de estado o de navegación.

El APK sale en `app/build/outputs/apk/debug/app-debug.apk`. Para la variante de release:
`.\gradlew.bat --no-daemon :app:assembleRelease`, que produce
`app/build/outputs/apk/release/app-release-unsigned.apk`; **ese release no se puede instalar
directamente porque está sin firmar**.

Para probar en un teléfono usa `app-debug.apk` (firmado con la clave de depuración). Si quieres
un release instalable para pruebas, se puede firmar con la misma clave:

```powershell
apksigner sign --ks "$env:USERPROFILE\.android\debug.keystore" `
  --ks-pass pass:android --ks-key-alias androiddebugkey --key-pass pass:android `
  --out app/build/outputs/apk/release/app-release-signed.apk `
  app/build/outputs/apk/release/app-release-unsigned.apk
```

Ese `app-release-signed.apk` sirve para probar, no para distribuir: la clave de depuración no es
una clave de publicación.

Si Android 17 sigue diciendo «No se instaló la app» incluso con el APK firmado de target 36,
revisa primero la **Protección avanzada** (puede bloquear la instalación de APK de origen
desconocido), Play Protect y la verificación de desarrolladores de Android 17; para un diagnóstico
exacto conecta el teléfono con depuración USB y ejecuta `adb install -r ...` (devuelve el código
de error real) o revisa `adb logcat`.

Se puede abrir la carpeta `Android/FdaAcarsMobile` directamente en Android Studio. Con un
teléfono conectado y depuración USB activada:

```powershell
adb install -r app/build/outputs/apk/debug/app-debug.apk
```

## Usar

1. En el PC: FDA-ACARS → **Ajustes** → **Proxy móvil** → activar y **Ver QR**.
2. En el móvil: abrir la app, pulsar **Escanear QR**. En el PC, el botón **Copiar JSON** de la
   ventana del QR copia el contenido al portapapeles para pegarlo en el campo de texto (útil en
   emulador o en un móvil sin cámara).
3. El QR caduca a los 5 minutos; si falla, pulsar **Nuevo QR** en el PC y repetir.
4. El móvil y el PC tienen que estar en la misma red local (o en el hotspot del PC).

La app muestra el vuelo, la telemetría, el estado del PC y los últimos eventos. Cuando el stream
se pierde, marca los datos como **desactualizados** y reintenta con espera creciente (2 s hasta
30 s). Cada reconexión vuelve a pedir `status`, `telemetry` y `flight` por REST.

## Qué hace

- Escanea el QR con ZXing (`ScanContract`) y valida `v`, URL HTTPS, `pairing_token` y la huella
  SHA-256. La caducidad se comprueba con un minuto de holgura para relojes desajustados; el
  servidor sigue siendo quien decide.
- Fija el certificado del PC comparando la huella SHA-256 del certificado hoja con la del QR.
  Si no coincide, no se envía el token.
- Canjea `pairing_token` en `POST /api/v1/pair` y guarda `device_token`, `device_id`, URL y
  huella cifrados con AES-GCM; la clave está en Android Keystore. El `pairing_token` nunca se
  persiste.
- Pide `GET /api/v1/status`, `telemetry` y `flight` y abre `WS /api/v1/stream` con
  `Authorization: Bearer`. Atiende `hello`, `telemetry`, `status`, `flight`, `phase`, `error` y
  `ping`.
- Detecta huecos de `seq` y resincroniza la telemetría con `GET /api/v1/telemetry`.

## Limitaciones del prototipo

- Solo lectura: no hay comandos, ajustes ni envío de ACARS.
- Sin mapa, sin `/plan`, sin logs; eso queda para fases posteriores.
- Probado en un teléfono Android 17 el 18/12/2026 contra el ACARS del PC; no se probó en
  emulador (virtualización desactivada en firmware) ni se guardó una traza de vuelo real para
  replay. La prueba de servidor ya está en la suite .NET.
- No incluye firma de release ni configuración de emulador.

## Estructura

| Archivo | Uso |
|---|---|
| `data/Models.kt` | DTO y parser del contrato v1 |
| `data/PinnedTls.kt` | Cliente OkHttp con certificado fijado por huella |
| `data/ProxyApi.kt` | REST y WebSocket |
| `data/SecureSessionStore.kt` | `device_token` cifrado con Android Keystore |
| `MobileViewModel.kt` | Emparejamiento, stream, reconexión y estado de la UI |
| `ui/MobileApp.kt` | Pantallas Compose |
