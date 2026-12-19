# El shell de `dsh` deja de ejecutar comandos en Windows — diagnóstico del 08/10/2026

Nota de entorno, **no** una incidencia del cliente ACARS. Se escribe aquí porque el repo es lo
único que sobrevive al reinicio del servidor: sin esto, el síntoma («el agente dice que no puede
ejecutar nada») se diagnostica otra vez desde cero.

Versión del cliente al escribir esto: **v0.9.36** · sin tocar una sola línea de código.

---

## 1. Síntoma

Cualquier comando del agente —incluido `pwsh -Command "Get-Location"`— devuelve, sin ejecutar
nada y en los **dos** modos de acceso (workspace-write y full access):

```
sandbox-local windows-acl temp grant materialization failed and its cleanup also failed
```

No falla una ruta concreta ni un comando concreto: falla **el arranque del proceso**.

## 2. Causa raíz

El sandbox de Windows de `dsh` no encierra el proceso por directorios, sino por **permisos**: crea
un SID de capacidad (`S-1-4-x-y`) por workspace y otro por sesión, y los aplica como entradas de
permiso en el directorio del workspace y en un directorio temporal privado
(`%TEMP%\dsh-<aleatorio>`). Además de la entrada de permiso, escribe una **etiqueta de integridad
obligatoria** (la parte «de auditoría» del descriptor de seguridad) para bajar el proceso a
integridad baja.

Esa etiqueta se escribe con `SetNamedSecurityInfoW`, y **exige el privilegio `SeSecurityPrivilege`
del token**: no lo cubre ser el propietario del objeto. Comprobado con una sonda que reproduce la
misma llamada del sandbox:

| Token | `whoami /priv` | Resultado de la concesión |
|---|---|---|
| Consola **sin elevar** (la que sirve esta sesión) | **sin** `SeSecurityPrivilege` | `SetNamedSecurityInfoW failed (Win32 5)` → acceso denegado |
| Consola **elevada** (UAC) | `SeSecurityPrivilege` presente (deshabilitado, se habilita al usarlo) | concesión aplicada, `dispose` y limpieza correctos |

El proceso `dsh web` que sirve la sesión se lanzó **sin elevar** (`node ... dsh web`, PID padre
`powershell.exe`), así que su token es el filtrado de un administrador: sin grupo de
administradores y **sin** `SeSecurityPrivilege`. De ahí el fallo, y de ahí que el script de
diagnóstico del arnés (`diagnose-windows-sandbox-acl`) dictamine `NOT_THIS_CLASS`: los permisos del
workspace y de sus ancestros **están bien**, no hay nada que reparar con `icacls`.

**Detalle que despista:** el workspace conserva una concesión de capacidad *permanente*, creada por
una sesión anterior que sí pudo escribir la etiqueta. Eso hace que las primeras llamadas del
diagnóstico funcionen y parezca que el entorno está sano; lo que falla siempre es la concesión
**temporal** (nueva en cada sesión), que es la que necesita todo comando confinado.

## 3. Reparación

**Arrancar `dsh` desde una consola elevada** (PowerShell o cmd «Ejecutar como administrador»):

```bash
# en la consola de Administrador, desde la carpeta del repo
npx @deepseek-ai/dsh@0.1.5-rc.3 web
```

Con eso el token del servidor tiene `SeSecurityPrivilege` y las concesiones temporales se
materializan; el shell confinado vuelve a funcionar.

> **Contrapartida, dicha en claro:** en modo elevado el agente hereda ese token, así que sus
> comandos corren como administrador. Es el precio de que el sandbox pueda aplicar la etiqueta en
> Windows; no hay variable de entorno ni opción del cliente que lo evite.

### Consecuencia para los binarios compilados en el workspace (18/12/2026)

La misma etiqueta de integridad se hereda a los `.exe` que se compilan en la carpeta del proyecto.
Si después se ejecuta el binario desde el escritorio, Windows lo arranca a **integridad baja** y
puede negar el acceso al almacén de claves, a `%TEMP%` y a otros recursos del usuario. Se vio en
`vmsOpenACars.exe`: el proxy móvil fallaba al importar la clave privada con
`CryptographicException: Access denied.` aunque el mismo código funcionaba en un proceso de prueba
con el mismo usuario.

Comprobación y reparación (con el usuario dueño del workspace):

```powershell
icacls bin\Debug\vmsOpenACars.exe
# si aparece "Mandatory Label\Low Mandatory Level", subir la carpeta de salida
icacls . /setintegritylevel "(OI)(CI)Medium"
icacls bin\Debug /setintegritylevel "(OI)(CI)Medium"
icacls bin\Release /setintegritylevel "(OI)(CI)Medium"
# reconstruir para que el nuevo .exe herede Medium
```

El `icacls` sobre los hijos exige `WRITE_DAC`/`WRITE_OWNER`; si el workspace no lo hereda, primero
se repara con el script `diagnose-windows-sandbox-acl`. No es un fallo del cliente ACARS.

## 4. Cómo verificar que quedó reparado

```powershell
# 1) el shell vuelve a responder (sin aprobaciones de por medio)
pwsh -Command "Get-Location"

# 2) el token del servidor sí trae el privilegio (desde una consola elevada)
whoami /priv | Select-String SeSecurityPrivilege

# 3) build y suite, como manda CLAUDE.md
msbuild vmsOpenAcars.sln /p:Configuration=Debug
vstest.console.exe vmsOpenAcars.Tests\bin\Debug\vmsOpenAcars.Tests.dll
```

## 5. Residuo que se puede borrar sin miedo

Las carpetas `%TEMP%\dsh-*` (`dsh-spill-*`, `dsh-subprocess-*`, `dsh-workspace-changes-*`,
`dsh-acl-skill-*`) son restos de sesiones anteriores; el arnés no las reutiliza. Se pueden borrar
cuando no haya ninguna sesión viva de `dsh`.

---

## 6. Errata del 11/10/2026 — el mismo síntoma, **otra causa**: es el portátil, no el PC de casa

Reproducido en el **portátil** (`D:\Desarrollo\Projects\vmsOpenAcars`) tras un `git pull`, y **la
causa no era la de arriba**. Cualquier comando fallaba, pero el mensaje **nombra otra ruta**:

```
SetNamedSecurityInfoW failed (Win32 5): grantWrite(D:\Desarrollo\Projects\vmsOpenAcars)
```

No dice `temp grant materialization failed`: dice **`grantWrite` sobre la raíz del workspace**. Y aquí
el script `diagnose-windows-sandbox-acl` **sí tenía algo que reparar**: dictaminó **`PRECONDITION`**
sobre esa carpeta, con `WRITE_DAC = true` pero **`WRITE_OWNER = false`** (el dueño ya era el usuario;
lo que faltaba era el derecho de propietario). El script concedió control total al usuario en la raíz
del workspace, lo **verificó** releyendo la carpeta y dejó su respaldo y su comando de vuelta atrás en
`D:\Desarrollo\Projects\dsh-acl-recovery\`.

**El shell confinado volvió a funcionar sin elevar nada.** Es decir: en este segundo caso la
reparación de permisos **sí** resuelve el problema, y arrancar `dsh` como administrador no habría
hecho falta.

| | PC de casa (§1–§4) | Portátil (§6) |
|---|---|---|
| Qué nombra el error | el directorio **temporal** de la sesión | la **raíz del workspace** |
| Qué dice el script de diagnóstico | `NOT_THIS_CLASS` (los permisos están bien) | **`PRECONDITION`** (falta `WRITE_OWNER`) |
| Reparación | arrancar `dsh` **elevado** (`SeSecurityPrivilege`) | **la propia reparación del script**, sin elevar |

**Cómo distinguirlos sin adivinar:** lanzar el script de diagnóstico una vez y leer su veredicto — es
barato y decide entre los dos caminos. Si dice `NOT_THIS_CLASS`, es el privilegio del token y toca
relanzar el servidor elevado; si dice `PRECONDITION`, repara él y no hay que elevar nada.
