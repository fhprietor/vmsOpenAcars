# Índice de respuestas a phpVMS / VHOLAR

**Regla, desde el 05/12/2026:** cada respuesta es un **documento nuevo y autocontenido**. No se actualiza
uno anterior. Un documento enviado **no se toca nunca**: si algo cambia, sale el siguiente número y el
anterior queda como histórico.

- **Nombre:** `RESPUESTA-VMSOPENACARS-NN-TEMA.md`, con `NN` consecutivo **global** de dos dígitos.
- **El `NN` continúa desde el más alto que exista en `Docs/`**, no desde uno propio de esta serie. Antes de
  crear uno: listar `Docs` filtrando por `RESPUESTA*` y mirar el número mayor.
- **Cada uno repite el estado vigente completo**, para que el destinatario no tenga que releer nada.
- El índice se actualiza **en el mismo cambio** que el documento.

---

## Serie

| NN | Documento | Fecha | Tema | Estado |
|---|---|---|---|---|
| 01–20 | `RESPUESTA2-…` … `RESPUESTA20-PHPVMS-AGL-FUNCIONAL-2026-11-18.md` | sept–nov 2026 | Serie anterior: NavData (rutas, tiles, empalmes, TCH), phpVMS (flare, ventana Vref, AGL funcional) y conectividad | Histórico |
| 21 | `RESPUESTA-A-VHOLAR-TECHLOG.md` | 05/12/2026 | TechLog v1: integración, verificación y dos hallazgos | Enviado |
| 22 | `RESPUESTA-A-VHOLAR-PARAMETROS.md` | 05/12/2026 | Parámetros del ACARS: verificación del endpoint y diff contra el cliente | Enviado |
| 23 | `RESPUESTA-VMSOPENACARS-23-PARAMETROS-V1.md` | 05/12/2026 | Parámetros del ACARS v1 — estado vigente completo | **Vigente** |

La **23** queda como histórico: la **24** repite el estado completo con la revision `2026-12-05.2` verificada.

**Nota de la numeración**: las respuestas **21** y **22** se escribieron antes de fijar la regla del
nombre y conservan el suyo, porque ya salieron. El **23** es el primero con el formato nuevo y
**sustituye a los anteriores como referencia viva** de lo acordado sobre parámetros.

---

## Qué queda pendiente de VHOLAR, a día del 23

| Punto | Qué necesitamos |
|---|---|
| `centreline` | Confirmar que `2 / 4 / 7` con `alta_ft: 60` es deliberado: cambia la escala actual del cliente |
| `ETag` | Comprobar que cambia al publicar una revisión y no al consultar |
| Criterio desactivado | Ver uno real: debe llegar con `max: 0` y deducciones a `0`, no ausente |
| `oil_min_c` | Que el panel advierta de que el PMDG no publica temperatura de aceite (`OIL s/d`) |