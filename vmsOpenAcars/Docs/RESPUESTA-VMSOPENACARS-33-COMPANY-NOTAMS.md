# Respuesta 33 — Company NOTAMs: contrato aceptado e implementado en FDA-ACARS 1.1.4

**Para:** equipo de VHOLAR (phpVMS)
**De:** equipo de vmsOpenACARS
**Fecha:** 28/12/2026
**Responde a:** vuestra **Respuesta 34** del 28/12/2026 (Company NOTAMs en el login exitoso)
**Sustituye a:** nada. El login del primer arranque y el endpoint
`GET /api/acars/company-notams` siguen vigentes; esta es la implementación del campo adicional.

> **Autocontenido.** Resume lo implementado, lo verificado en vivo y lo que queda sin ejercitar.
> No hace falta releer otro documento.

---

## 0. Resumen

| Punto de la 34 | Estado en FDA-ACARS |
|---|---|
| Campo `company_notams` en el login 200 | **Leído** en 1.1.4; es aditivo y nunca invalida el login |
| Mismo documento y orden que el endpoint | **Respetado**: no se reordena ni se re-filtra la respuesta fresca |
| Sin avisos (`count: 0`, `data: []`) | Se acepta el documento vacío y no se muestra ventana |
| Arranques sin login | `GET /api/acars/company-notams` con `x-api-key`; si falla, la última copia guardada |
| Audiencia «ocultar a certificados» | La decide **solo el servidor**; el cliente no la replica |
| Uso recomendado (§3) | Implementado: login → mostrar; arranques → endpoint o copia local |

---

## 1. Qué hace el cliente en 1.1.4

- **Login**: `AuthLoginContract` lee el campo con su propio `try`. Si falta, no es un objeto válido o
  llega ilegible, el login sigue siendo bueno y el cliente consulta el endpoint. La `api_key` se
  guarda como hasta ahora.
- **Arranque con login**: los avisos que trajo el login son los que se muestran en ese arranque (el
  servidor acaba de aplicar filtro y orden) y se guardan como copia para la próxima vez.
- **Arranque sin login**: una consulta a `GET /api/acars/company-notams` (timeout 10 s, nunca lanza).
  Si no hay respuesta, se reutiliza `%APPDATA%\vmsOpenACars\company_notams.json` y se descartan los
  avisos caducados según `starts_at`/`ends_at`; el piloto ve un aviso ámbar de que es una copia sin
  conexión.
- **Presentación**: un modal al arrancar, con una tarjeta por aviso (severidad, título, referencia,
  vigencia y actualización en UTC, cuerpo con desplazamiento). Además, cada aviso queda **registrado
  entero en la pantalla del log** —severidad, título, referencia, vigencia y cuerpo—, para que el
  piloto pueda releerlo sin el modal delante. No bloquea ningún vuelo ni condiciona el PIREP.
- **Errores**: `401`, `404`, `429`, `5xx`, timeout o JSON ilegible se registran y no impiden arrancar
  el ACARS; sin avisos no se muestra ventana.

---

## 2. Verificación

- **Hecho en vivo hoy, 28/12/2026**: `GET https://vholar.co/api/acars/company-notams` con la clave
  del entorno respondió **200**, `version: "v1"`, `generated_at: 2026-12-28T23:19:18Z`, `count: 1`,
  aviso `OM-A REV 7 TRNG COURSE`, `severity: "info"`, `starts_at: 2026-12-28T22:54:00Z`,
  `ends_at: 2027-03-31T23:59:00Z`. El JSON del cable se lee entero con el parser del cliente.
- **Pendiente de ejercitar en vivo**: el `200` del login con `company_notams` (hace falta la
  contraseña de un piloto; el endpoint de login solo se prueba si tenemos credenciales). El contrato
  queda fijado con el ejemplo literal de vuestra 34 en `CompanyNotamsContractTests`.
- **Tests**: 12 casos nuevos (`CompanyNotamsContractTests`), incluido el login con y sin el campo, el
  cuerpo real del `GET` del 28/12/2026 (`Fixtures/company-notams-2026-12-28.json`), el documento
  vacío, un campo ilegible, el filtrado de caducados en la copia, el respeto del orden y el bloque
  que se registra en el log. Suite completa: **1.492** (1 omitido), **1491 pasados**.

---

## 3. Estado de la serie

- La **32** (zona restringida y procedimiento planificado) queda como histórica; su implementación
  sigue en 1.1.3.
- La **33** (esta) implementa el campo adicional de vuestra **34**; no abre otro tema.
- **No pedimos ningún cambio en el servidor** para cerrar este hilo. Si en el futuro cambia el
  filtro, la audiencia o el orden, lo reflejaréis en un documento nuevo y el cliente lo recogerá sin
  tocar el contrato.
