# vmsOpenAcars — reglas para agentes (Codex)

La fuente de verdad de las reglas del proyecto es **`vmsOpenAcars/CLAUDE.md`**: léelo entero antes de
tocar nada. Este archivo existe solo porque Codex busca `AGENTS.md` en la raíz del repo; no dupliques
reglas aquí — si cambia una, se cambia en `vmsOpenAcars/CLAUDE.md` (y en `vmsOpenAcars/Docs/CHANGELOG.md`
en el mismo cambio).

Lo que no admite error:

- **No commitear por iniciativa propia**: el mantenedor pide el commit.
- **No commitear `App.config`** (credenciales locales) ni artefactos generados; `App.Release.config` solo con marcadores `your_*`.
- **Antes de dar algo por terminado**: build Debug y Release con MSBuild 15.0 de VS2017 (`/p:Platform="Any CPU"`) y la suite con `vstest.console.exe vmsOpenACars.Tests\bin\Debug\vmsOpenACars.Tests.dll`. El proyecto de tests no se compila en Release.
- **Comentarios y mensajes en español**, explicando el *por qué* con las cifras reales; un helper puro por regla, con su test.
- **Reproducir contra el servicio real** (phpVMS / NavData / SimBrief) antes de corregir; lo que no se pudo verificar se dice y se anota en «Próximas áreas».
- **`vmsOpenACars/CLAUDE.md` tiene techo de 65.218 bytes** y el harness trunca en silencio por el final («Próximas áreas»): lo largo va a `vmsOpenAcars/Docs/architecture.md`.

Documentación: `vmsOpenAcars/Docs/CHANGELOG.md` (canónico), `vmsOpenAcars/Docs/architecture.md`,
`vmsOpenAcars/Docs/DEUDA-Y-DECISIONES.md`. `Docs/MEMORY.md` y `Docs/project_vmsOpenAcars.md` **no** son
fuente de verdad.
