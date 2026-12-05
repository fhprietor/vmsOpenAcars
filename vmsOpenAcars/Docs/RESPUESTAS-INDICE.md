# Índice de respuestas a phpVMS / VHOLAR

**Regla, desde el 05/12/2026:** cada respuesta es un **documento nuevo y autocontenido**. No se actualiza
uno anterior. Un documento enviado **no se toca nunca**: si algo cambia, sale el siguiente número y el
anterior queda como histórico.

- **Nombre:** `RESPUESTA-VMSOPENACARS-NN-TEMA.md`, con `NN` consecutivo **global** de dos dígitos.
- **Cada uno repite el estado vigente completo**, para que phpVMS no tenga que releer nada.
- El índice se actualiza en el mismo cambio que el documento.

---

## Serie

| NN | Documento | Fecha | Tema | Estado |
|---|---|---|---|---|
| 01 | `RESPUESTA-A-VHOLAR-TECHLOG.md` | 05/12/2026 | TechLog v1: integración, verificación y dos hallazgos | **Enviado** |
| 02 | `RESPUESTA-A-VHOLAR-PARAMETROS.md` | 05/12/2026 | Parámetros del ACARS: verificación del endpoint y diff contra el cliente | **Enviado** |
| 03 | `RESPUESTA-VMSOPENACARS-03-PARAMETROS-V1.md` | 05/12/2026 | Parámetros del ACARS v1 — estado vigente completo, conforme a la convención | **Vigente** |

Los **01** y **02** se escribieron antes de esta convención y conservan su nombre original: ya salieron y
no se renombran. El **03** es el primero con el nombre nuevo y **sustituye a ambos como referencia viva**
de lo que está acordado.

---

## Qué queda pendiente de VHOLAR, a día del 03

| Punto | Qué necesitamos |
|---|---|
| `centreline` | Confirmar que `2 / 4 / 7` con `alta_ft: 60` es deliberado: cambia la escala actual del cliente |
| `ETag` | Comprobar que cambia al publicar una revisión y no al consultar |
| Criterio desactivado | Ver uno real: debe llegar con `max: 0` y deducciones a `0`, no ausente |
| `oil_min_c` | Que el panel advierta de que el PMDG no publica temperatura de aceite (`OIL s/d`) |
