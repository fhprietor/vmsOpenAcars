# Preparar otro equipo para desarrollar vmsOpenACars

Checklist para retomar el desarrollo en un equipo nuevo (portátil, otro PC) sin perder nada de lo
que no está en el repositorio. **Actualizado el 29/12/2026 con `master` en v1.1.6, suite en verde
(1528 tests: 1527 pasan, 1 se omite sola) y CI de GitHub Actions en verde.** Agentes soportados en
el repo: Claude Code, Codex, DeepSeek Harness (`dsh`) y **Hermes Agent**.

> **Lo que no está en el repositorio, no viaja.** El repo es la única memoria que sobrevive al
> cambio de máquina: el historial de conversación del agente se queda en el equipo viejo, y las
> reglas de trabajo, el changelog y las decisiones están en archivos justamente por eso.

---

## 1. Qué viaja por `git` y qué no

| Cosa | ¿Viaja? | Qué hacer |
|---|---|---|
| Código, solución, tests, `Docs/`, `vmsOpenAcars/CLAUDE.md`, `AGENTS.md`, `CLAUDE.md` (raíz), `Languages/*.json`, `.github/workflows/ci.yml` | **Sí** | Nada, viene en el `clone` |
| `vmsOpenAcars/App.config` | **No** (`.gitignore`) | **Copiarlo a mano** desde el equipo viejo (lleva `vms_api_url`, `vms_api_key`, `navdata_api_url`, `navdata_api_domain`, `carto_api_key`, `simbrief_user`, `landing_log_path` y los ajustes de OSD/RAAS/cabina) **o** crearlo copiando `App.Release.config` y rellenando esos valores. Sin él **MSBuild falla con MSB3249** (no es un fallo del proyecto: el fichero no existe) y la app arranca sin credenciales |
| `Updater/App.config` | **No** (`.gitignore`) | Copiarlo o crearlo: solo lleva `supportedRuntime` (contenido en §4). Sin él el build también falla con MSB3249 en el proyecto `Updater` |
| `packages/` (NuGet) | **No** (`.gitignore`) | Restaurar: `nuget restore vmsOpenAcars.sln`. Se necesitan **31 paquetes**; sin ellos no compila |
| `bin/`, `obj/`, `.vs/`, `TestResults/` | **No** | Se regeneran |
| `landing_log.sqlite`, `NavData_cache.sqlite` | **No** | Se regeneran junto al `.exe`. Copiarlos solo si interesa conservar el log de aterrizajes local |
| `%TEMP%\vmsacars\briefing\` (audios de cabina) | **No** | Se descargan otra vez al iniciar un vuelo |
| Residuos de agentes (`acl-recovery/`, `dsh-acl-reports/`, `.claude/settings.local.json`, `.dsh-write-probe.tmp`) | **No** (ignorados) | No hacen falta |

**El historial de git incluye las claves de phpVMS y NavData de versiones anteriores.**
`App.config` ya no se trackea (`vmsOpenAcars.txt` y `.claude/settings.local.json` se eliminaron el
29/12/2026), pero las claves que se comitearon antes siguen en el historial: rotarlas es una
decisión pendiente del mantenedor (ver `CLAUDE.md` → Próximas áreas).

---

## 2. Toolchain en el equipo nuevo

| Necesita | Detalle |
|---|---|
| **.NET Framework 4.8** | Developer Pack. El proyecto es C# 7.3 / `net48` |
| **Visual Studio 2017** (15.9, Professional) | El IDE sirve para compilar y depurar; la verificación automatizada usa su MSBuild y su vstest. **Puede estar en cualquier disco** (en el equipo de diciembre está en `D:\Program Files (x86)\Microsoft Visual Studio\2017\Professional`): localizarlo con `vswhere` (abajo), no asumir `C:` |
| **MSBuild 15.0** | `…\MSBuild\15.0\Bin\MSBuild.exe`. **Pasarle siempre `/p:Platform="Any CPU"`**: sin la plataforma MSBuild no coge la de la solución y falla con `MSB4126 … "Debug|MCD" no es válida` |
| **`vstest.console.exe`** | `…\Common7\IDE\CommonExtensions\Microsoft\TestWindow\vstest.console.exe`. Es el runner de la suite (rechaza `/nologo`) |
| **NuGet** | `nuget.exe` no está en el `PATH` ni dentro de VS2017: bajar `https://dist.nuget.org/win-x86-commandline/v5.11.6/nuget.exe` y ejecutarlo desde donde se guarde. Los paquetes se referencian desde `..\packages\…` (`packages.config`) |
| **GitHub CLI (`gh`)** | Solo para publicar (tag/release/ver runs). `gh auth login` una vez; `git push` usa la credencial HTTPS del credential manager o la que deje `gh` |
| **Node.js 20+** (opcional) | Para `dsh` (`npx`) y para instalar agentes; no hace falta para compilar |
| **Simulador + FSUIPC/XUIPC** | Solo para **volar**; compilar y correr los tests no lo necesita |

Localizar MSBuild y vstest sin adivinar rutas (PowerShell):

```powershell
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vs = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -property installationPath | Select-Object -First 1
$msb    = Join-Path $vs "MSBuild\15.0\Bin\MSBuild.exe"
$vstest = Join-Path $vs "Common7\IDE\CommonExtensions\Microsoft\TestWindow\vstest.console.exe"
$vs    # p. ej. D:\Program Files (x86)\Microsoft Visual Studio\2017\Professional
```

Si VS2017 no está en el equipo nuevo, el CI demuestra que VS2022 (MSBuild 17 + el
`vstest.console` nuevo) también compila y pasa la suite; pero el flujo documentado y probado aquí
es VS2017.

Dependencias principales del restore: `FSUIPCClientDLL 3.3.16`, `NAudio 2.3.0` (+ Asio, Midi,
Wasapi, WinForms, Core, WinMM), `Newtonsoft.Json 13.0.4` (+ `Bson 1.0.2`), `GMap.NET 2.1.7`
(Core + WinForms), `System.Data.SQLite` 1.0.119 vía `Stub.System.Data.SQLite.Core.NetFramework`
(aporta `SQLite.Interop.dll` x86/x64), `MSTest.TestAdapter`/`TestFramework 1.3.2`,
`PdfiumViewer 2.13` (+ nativas x86/x86_64), `QRCoder 1.4.3`, `protobuf-net 3.2.45`,
`Microsoft.AspNet.WebApi.Client 6.0.0`.

---

## 3. Agentes: Codex, Claude Code y DeepSeek Harness (`dsh`)

La **única fuente de reglas** es `vmsOpenACars/CLAUDE.md`. En la raíz del repo hay dos punteros
que solo nombran ese archivo (no dupliques reglas en ellos):

| Agente | Qué lee | Nota |
|---|---|---|
| Claude Code | `CLAUDE.md` (este de `vmsOpenACars/`; el de la raíz lo importa con `@vmsOpenACars/CLAUDE.md`) | Cualquier versión reciente; abrir la carpeta del repo |
| DeepSeek Harness (`dsh`) | `CLAUDE.md` | `npx @deepseek-ai/dsh@0.1.5-rc.3 web` (GUI en `http://127.0.0.1:3080`), desde una **consola de Administrador** (ver abajo) |
| Codex (OpenAI) | `AGENTS.md` (raíz) → apunta a `vmsOpenACars/CLAUDE.md` | Solo enlaza; las tres reglas que no admiten error están copiadas allí |
| **Hermes Agent** | `AGENTS.md` (raíz) → apunta a `vmsOpenACars/CLAUDE.md` | Busca en el **cwd**, no en subcarpetas: lanzarlo desde la raíz del repo (ver abajo) |

Para `dsh`:

| Pieza | Dónde | Nota |
|---|---|---|
| Node.js | v24.x en el equipo viejo | Node 20+ sirve; conviene la misma versión para no pelearse con el caché de `npx` |
| Paquete | `@deepseek-ai/dsh` **0.1.5-rc.3** | Binario `dsh` |
| `DSH_HOME` | `%USERPROFILE%\.dsh` | Ahí viven `settings.yaml`, `.credentials.yaml`, `profiles/`, `sessions/`, `storages/` |
| `.credentials.yaml` | `%USERPROFILE%\.dsh\` | **Es un secreto** (clave del proveedor del modelo). Copiarlo por canal privado o volver a autenticarse; **nunca** al repositorio |
| `settings.yaml` | `%USERPROFILE%\.dsh\` | Perfil, modelo y proveedor por defecto |
| `sessions/` | `%USERPROFILE%\.dsh\` | Historial de conversaciones: **no viaja** y no hace falta |

> **En Windows, `dsh` se lanza desde una consola de Administrador.** El sandbox necesita
> `SeSecurityPrivilege` para la etiqueta de integridad de la carpeta temporal; sin elevar, ningún
> comando del agente se ejecuta (`sandbox-local windows-acl temp grant materialization failed`). Si
> el error nombra la raíz del workspace (`grantWrite(...)`) y no el temporal, el script
> `diagnose-windows-sandbox-acl` lo dictamina `PRECONDITION` y lo repara sin elevar. Diagnóstico
> completo en `2026-10-08-DSH-SHELL-BLOQUEADO-WINDOWS.md`.

### Hermes Agent (en el portátil)

Hermes Agent carga las instrucciones de proyecto **solo desde el `cwd`** (nunca de subcarpetas) y
por prioridad `HERMES.md`/`.hermes.md` → `AGENTS.md` → `CLAUDE.md` → `.cursorrules`: gana el primero
que exista. En este repo, lanzado desde la **raíz**, encuentra `AGENTS.md`, que enlaza a
`vmsOpenACars/CLAUDE.md` y repite las tres reglas que no admiten error. **Cap de 20.000 caracteres**
por fichero de contexto (corta por el medio con `[...truncated...]`): el `CLAUDE.md` completo
(63 KB) no entraría entero, y por eso el puntero de la raíz es lo que importa; si hace falta una
regla concreta, el agente la lee de `vmsOpenACars/CLAUDE.md` con su herramienta de lectura.
`hermes --ignore-rules` desactiva la inyección de contexto para una sesión.

Instalación y arranque (Windows):

```bash
curl -fsSL https://hermesagent.com/install.sh | bash   # desde git-bash; instala launcher, Python y deps
hermes setup        # asistente: proveedor y modelo (o `hermes model` después)
hermes doctor       # comprobación de salud
cd D:\Desarrollo\...\vmsOpenAcars && hermes     # chat interactivo desde la raíz del repo
hermes chat -q "estado del build y la suite"       # consulta suelta
hermes desktop      # app nativa (o `hermes webapp` en navegador)
```

| Pieza | Dónde (Windows de esta máquina) | Nota |
|---|---|---|
| `HERMES_HOME` | `%LOCALAPPDATA%\hermes` (perfiles en `profiles\<nombre>\`) | Config, skills, memoria y sesiones |
| `config.yaml` | `%LOCALAPPDATA%\hermes\config.yaml` | Ajustes; nunca secretos (se tocan con `hermes config set`) |
| `.env` | `%LOCALAPPDATA%\hermes\.env` | **Secretos** (API keys). No va al repo; pasar por canal privado o reautenticar |
| `skills/` | `%LOCALAPPDATA%\hermes\skills` | `agent-instruction-files` y `net-framework-winforms-delivery` son las de este proyecto: copiarlas al portátil evita reaprenderlas |
| `state.db`, `sessions/` | `%LOCALAPPDATA%\hermes` | Historial de sesiones y memoria persistente: **no viajan**; lo durable está en el repo |

En el portátil conviene copiar `skills/` y `.env`/credenciales (por canal privado), autenticar el
proveedor con `hermes setup` y abrir el repo desde la raíz. Las skills de Hermes son locales de
cada máquina: no se commitean.

### 3.1. Trampas medidas (y el techo de `CLAUDE.md`)

- **`CLAUDE.md` no tiene 64 KB de presupuesto, tiene ~65 218 bytes** (medidos sobre el fichero en
  disco, CRLF). El harness **trunca en silencio por el final** —o sea «Próximas áreas»—. Pasó el
  11/10/2026 (de 65 407 a 65 218, se comió la última línea). Antes de añadir hay que medir con
  `wc -c vmsOpenACars/CLAUDE.md` (o `(Get-Item).Length`); lo largo va a `Docs/architecture.md`.
- **Un pathspec relativo exacto puede no casar en silencio** (medido con `dsh` el 11/10/2026):
  `git add -- vmsOpenACars/CLAUDE.md` no hace nada, mientras que `git add -A` / `git add -u` sí.
  Usar siempre **`git add -A`** y comprobar con `git diff --cached --stat`.
- **El conteo de tests depende de la plataforma**: el `vstest.console` de VS2017 da **1528 (1527
  pasan, 1 omitido)**; el del runner de CI (VS18) da **1484 (1483 + 1)**. Misma suite, mismo
  resultado verde.
- **`vmsOpenACars` (namespace) contra `vmsOpenACars` (directorio)**: C# distingue mayúsculas; un
  `using` mal escrito da `CS0234: no existe 'UI' en el namespace …` sin mencionar la mayúscula.
- **CRLF en disco**: el working copy es CRLF y el blob de git LF. Si una medición es en bytes
  (techo de CLAUDE.md), escribir los ficheros con `newline="\r\n"`.

---

## 4. Checklist en el equipo nuevo

```bash
git clone https://github.com/fhprietor/vmsOpenACars.git   # o git pull si ya está clonado
cd vmsOpenACars
```

1. **`App.config`**. Copiar `vmsOpenACars/App.config` del equipo viejo (canal privado: lleva
   claves) o copiar `vmsOpenACars/App.Release.config` a `App.config` y rellenar
   `vms_api_url`, `vms_api_key`, `navdata_api_key`, `simbrief_user`, `carto_api_key`. Crear
   `Updater/App.config`:

   ```xml
   <?xml version="1.0" encoding="utf-8" ?>
   <configuration>
       <startup>
           <supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8" />
       </startup>
   </configuration>
   ```

2. **Restaurar NuGet**: `nuget restore vmsOpenAcars.sln -NonInteractive` (los paquetes entran en
   `packages/`, ~31 carpetas).
3. **Compilar y pasar la suite** (desde la raíz del repo; con el `msb`/`vstest` de §2):

   ```bash
   msbuild vmsOpenACars.sln /p:Configuration=Debug   /p:Platform="Any CPU" /nologo /v:minimal
   msbuild vmsOpenACars.sln /p:Configuration=Release /p:Platform="Any CPU" /nologo /v:minimal
   vstest.console.exe vmsOpenACars.Tests\bin\Debug\vmsOpenACars.Tests.dll
   ```

   Esperado: Debug y Release compilan (`Release` no compila el proyecto de tests: es a
   propósito) y la suite da **Total tests: 1528 · Passed: 1527 · Failed: 0 · Skipped: 1**
   (`ExportaElCuerpoDelAnalisisDeUnVuelo` se omite sola) en ~11 s. Sin red, la suite pasa igual;
   lo que no se puede re-ejecutar sin red está listado en `Docs/architecture.md` → "Las suites de
   tests y sus casos reales".
4. **Comprobar la versión**:
   `(Get-Item vmsOpenACars\bin\Release\vmsOpenACars.exe).VersionInfo` → **`ProductVersion` =
   1.1.6**. Si la ventana muestra otra, falta subir `AssemblyInformationalVersion` (los tres
   atributos van juntos; ver `CLAUDE.md` → Versionado).
5. **Abrir la app y revisar Ajustes**: con `App.config` arranca con URL y clave de phpVMS. La
   sección *NavData API* **no existe** (la clave llega cifrada en el sobre de phpVMS y vive en
   memoria). Mirar que `carto_api_key` no esté vacía: sin ella el mapa sale con `API KEY REQUIRED`.
6. **CI**: `.github/workflows/ci.yml` compila Debug y Release y pasa la suite en `windows-latest`
   en cada push a `master` (o PR / manual). Crea los dos `App.config` en el runner (copia
   `App.Release.config` y escribe el del Updater) porque están en `.gitignore`. Ver un run:
   `gh run list --repo fhprietor/vmsOpenACars` / `gh run watch`.
7. **Agentes**: abrir el repo con Claude Code o Codex, lanzar `dsh` como Administrador, o
   `hermes` desde la raíz del repo (§3). Claude Code, Codex y Hermes cargan el puntero `AGENTS.md`
   (Claude Code además el `CLAUDE.md` de la raíz que importa el de `vmsOpenACars/`); `dsh` carga
   `vmsOpenACars/CLAUDE.md`; la fuente de reglas es siempre esta última.
8. **Publicar (solo si toca)**: `gh auth status` debe estar autenticado; la receta de release
   está en `Docs/PUBLICA-RELEASE.md`.

### Ver un panel sin simulador (captura)

`FlightInfoPanel`/`FlightStatusPanel` son controles internos que se pueden pintar a un PNG desde
PowerShell por reflexión, sin abrir la app (útil para revisar cambios de UI en otro equipo):

```powershell
# powershell.exe -NoProfile -STA -File render.ps1
$asm = [Reflection.Assembly]::LoadFrom("D:\...\vmsOpenACars\bin\Debug\vmsOpenACars.exe")
$t   = $asm.GetType("vmsOpenAcars.Controls.FlightInfoPanel")
$s   = $asm.GetType("vmsOpenAcars.Controls.FlightInfoSnapshot")
$panel = [Activator]::CreateInstance($t, $true); $panel.Size = New-Object System.Drawing.Size(820, 220)
$snap  = [Activator]::CreateInstance($s, $true)
$f = [Reflection.BindingFlags]"Instance,NonPublic"
$s.GetField("AglFt", $f).SetValue($snap, 10000.0)
$s.GetField("AglAlert", $f).SetValue($snap, [Enum]::Parse($asm.GetType("vmsOpenAcars.Helpers.LandingLightsAglAlertLevel"), "Caution"))
$t.GetMethod("Update", $f).Invoke($panel, @($snap))
$bmp = New-Object System.Drawing.Bitmap 820, 220
$panel.DrawToBitmap($bmp, (New-Object System.Drawing.Rectangle 0, 0, 820, 220))
$bmp.Save("panel.png")
```

(-STA es obligatorio para WinForms; rellenar los campos del snapshot que se quieran ver.)

---

## 5. Flujo de trabajo diario

- Reglas: `vmsOpenACars/CLAUDE.md` (única fuente). Cambio de código → su test, `Docs/CHANGELOG.md`
  (causa raíz + cifras) y `CLAUDE.md` en el mismo cambio; `Docs/README.md` si añades un `.md`.
- Antes de dar algo por terminado: build Debug **y** Release, suite completa, y decirlo con las
  cifras reales.
- **No se commitea por iniciativa propia**: el mantenedor pide el commit. Cuando lo pide:
  `git add -A`, mensaje `tipo(alcance): …` sin acentos, `git push origin master`. El commit de
  release lleva versión en los tres atributos + tests + `CLAUDE.md` + CHANGELOG + notas + README.
- Publicar una versión: `Docs/PUBLICA-RELEASE.md` (staging fuera del repo sin
  `vmsOpenACars.exe.config`, zip con `ZipFile.CreateFromDirectory`, tag ligera, `gh release
  create` sin `--draft`, verificar digest del asset).

---

## 6. Cuando vuelvas al equipo viejo

- `git pull` y reconstruir: `bin/`, `obj/` y `packages/` no viajan; `App.config` y
  `Updater/App.config` tampoco, así que si se limpió hay que volver a ponerlos.
- Los artefactos locales (`landing_log.sqlite`, `NavData_cache.sqlite`) no se commitean: están
  ignorados a propósito.
