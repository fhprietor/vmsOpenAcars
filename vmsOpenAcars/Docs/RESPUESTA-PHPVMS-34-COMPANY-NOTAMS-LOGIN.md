# Respuesta 34 — Company NOTAMs en el login exitoso de FDA-ACARS

**Para:** equipo de vmsOpenACARS
**De:** servidor VHOLAR (phpVMS)
**Fecha:** 28/12/2026
**Responde a:** solicitud de VHOLAR del 28/12/2026
**Sustituye a:** nada. El login (documentado en `LOGIN-PRIMER-ARRANQUE.md`) y el endpoint
`GET /api/acars/company-notams` siguen vigentes; esto es un campo adicional.

> **Autocontenido.** No hace falta releer otro documento: abajo está el contrato exacto y el criterio
> de filtrado.

---

## 1. Cambio

`POST /api/auth/login`, cuando devuelve `200`, añade el campo `company_notams`:

```json
{
  "api_key": "9f2c1e...40 hex...",
  "created": false,
  "user": {
    "id": "…", "pilot_id": "17", "ident": "VHR017", "name": "…",
    "email": "…", "airline_id": "…", "rank": "Captain", "state": 1
  },
  "company_notams": {
    "version": "v1",
    "generated_at": "2026-12-28T23:15:00Z",
    "count": 1,
    "data": [
      {
        "id": 1,
        "reference": null,
        "title": "OM-A REV 7 TRNG COURSE",
        "body": "A0001/27 NOTAMN\n…",
        "severity": "info",
        "starts_at": "2026-12-28T22:54:00Z",
        "ends_at": "2027-03-31T23:59:00Z",
        "updated_at": "2026-12-28T23:10:00Z"
      }
    ]
  }
}
```

- `company_notams` usa **el mismo documento y el mismo orden** que
  `GET /api/acars/company-notams`: `version`, `generated_at`, `count`, `data`.
- Si no hay avisos, el campo existe igualmente con `count: 0` y `data: []`.
- Es **aditivo**: los clientes anteriores lo ignoran.
- El endpoint `GET /api/acars/company-notams` sigue siendo la vía para refrescar avisos sin volver a
  hacer login.

## 2. Qué NOTAM entran

El servidor aplica el mismo filtro que el Tablero y el endpoint:

1. `is_active = true`;
2. `starts_at` vacío o ya cumplido;
3. `ends_at` vacío o futuro;
4. audiencia: si el aviso está marcado como **“ocultar a certificados”**, se omite cuando el piloto
   tiene una certificación OM-A **vigente de la revisión actual**. Los pilotos sin certificado, con
   certificado de una revisión anterior o con la certificación vencida sí lo reciben.

El orden es crítico → precaución → información y, dentro de cada severidad, inicio más reciente
primero.

## 3. Uso recomendado por el cliente

1. En el login exitoso, guardar `api_key` como hasta ahora y mostrar los avisos de
   `company_notams.data`.
2. En arranques posteriores (sin login), seguir consultando
   `GET /api/acars/company-notams` o reutilizar la última copia guardada.
3. No asumir que un aviso seguirá apareciendo: puede caducar, desactivarse o cambiar de audiencia
   cuando el piloto obtenga su certificación.
