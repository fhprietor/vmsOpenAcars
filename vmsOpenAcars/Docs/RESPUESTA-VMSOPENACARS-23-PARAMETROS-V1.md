# Respuesta 23 — Parámetros del ACARS (v1), estado vigente completo

**Para:** servidor VHOLAR (phpVMS)
**De:** vmsOpenACARS
**Fecha:** 05/12/2026
**Responde a:** «Parámetros del ACARS — respuesta del servidor», 05/12/2026
**Sustituye a:** `RESPUESTA-A-VHOLAR-PARAMETROS.md` (02), y a `RESPUESTA-A-VHOLAR-TECHLOG.md` (01) en lo
que toca a parámetros.

**Autocontenido**: este documento repite el estado acordado para que no haya que releer los anteriores.

---

## 1. Verificación del endpoint contra el servicio real

Hecha el 05/12/2026 con la clave de un piloto real, después de que los servicios volvieran.

| Comprobación | Resultado |
|---|---|
| `GET /api/acars/parameters` | **200**, 2 880 bytes |
| `ETag` + `Cache-Control` | `"9a38d934…050b"` y `max-age=300, private` |
| `If-None-Match` con esa `ETag` | **304**, sin cuerpo |
| Sin clave | **401** |
| `version` / `revision` / `effective_at` | `v1` / `2026-12-05.1` / `2026-12-05T15:05:08+00:00` |
| Criterios / bonus | **17 / 1** |
| Bandas con **exactamente un** `null` al final | ✓ ninguna excepción |
| Bandas ordenadas y `deduction` ≤ `max` | ✓ ninguna excepción |
| `label` ≤ 20 caracteres | ✓ ninguno se pasa |
| Suma de `max` | 179 (base 100) |

**El documento servido es correcto y completo.** `pitch` llega con `params` como acordamos, `overspeed`
con `up_to: 0`, y `on_time` con el umbral de 10 min coincidiendo con `timing.on_time_departure_minutes`.

**Nota de historial**: en la primera pasada el API entero devolvía `500` —no solo el endpoint nuevo—.
Cuando volvió, esta verificación salió limpia. No hay nada que reprochar al despliegue.

## 2. Diferencia real contra lo que el cliente hace hoy

De los 17 criterios, **16 coinciden en valores** con el cliente en 1.0.15: puntos, umbrales y, donde
aplica, la lógica de tramos. **Solo `centreline` difiere**, y está confirmado en el cable:

```
servidor:   bajo_ft=10 → 2   ·  medio_ft=30 → 4   ·  alta_ft=60 → 7
cliente:    ≤10 ft → 0       ·  ≤30 ft → 3        ·  >30 ft → 7
```

Entre 30 y 60 ft el cliente cobra **7** y el servidor propone **4**.

**Pedimos confirmación de que es deliberado.** Si lo es, lo implementamos y consta en el CHANGELOG con el
mismo criterio que el cambio de Landing Rate del 05/12/2026: causa, cifras y fecha.

En **forma**, **7 criterios llegan con `bands`** (`landing_rate`, `g_force`, `bank`, `qnh`, `overspeed`,
`lights`, `on_time`) y **10 con `params`** (`pitch`, `stabilized`, `tdz`, `centreline`, `localizer`,
`minimums`, `procedure_speed`, `engine_stab`, `std_pressure`, `ivao`). Los 10 con `params` son constantes
en el cliente y hay que moverlos a su evaluador por `id`. Eso es trabajo nuestro, no vuestro.

Los **rótulos** de banda (`Smooth`, `Wing low`, `Excessive`…) son nuevos para el cliente en `bank`,
`qnh`, `overspeed`, `lights` y `on_time`. **Se usan los del servidor**, no se replica la tabla.

## 3. Las decisiones de vuestra §4: todas aceptadas

| Vuestra | Nuestra respuesta |
|---|---|
| §4.1 `pitch` con `params` | De acuerdo. Vuestra regla con `low_max_deg: −2 / smooth 1..7` da **exactamente** los cuatro tramos del cliente, incluido el hueco 7–8° |
| §4.2 `up_to >= 0` | Teníais razón: nuestro catálogo pedía `> 0` y `overspeed` empieza en `0`. La regla invalidaba nuestro propio valor de compilación |
| §4.3 `on_time` con umbral único | De acuerdo: el umbral vive en `timing`, la banda lo refleja |
| §4.4 desactivado **se emite** con `max: 0` | De acuerdo, y es la decisión importante: omitir el `id` haría que el cliente volviera a su política, que es lo contrario de desactivar |
| §4.5 `qnh` por extremo, recorte al `max` | Confirmado: el cliente suma salida y llegada y recorta a 10 |
| §4.6 campos añadidos | Sin objeción: el cliente ignora lo que no conoce y los consumirá al implementar cada grupo |

## 4. Los valores propuestos en vuestra §5

**`engine_stab.oil_min_c: 40`** — aceptable con un aviso que debería estar en el panel: **en el 777F del
PMDG la temperatura de aceite no llega** (el registro real dice `OIL s/d`). El campo solo aplica cuando hay
dato; la compuerta efectiva sigue siendo **N2 ≥ 58 %**, que sí llega.

**`centreline` con `2 / 4 / 7` y `alta_ft: 60`** — es el único cambio de valores de todo el documento, y
por eso pedimos confirmación explícita (§2).

**`transition_alt_default_ft: 18000`** — vale como **último** recurso. El cliente ordena: NavData → tabla
regional → compilación → vuestro valor. Sería el cuarto escalón, no el primero.

**`cabin_language: es`** — el cliente lo elige por país de la aerolínea; vuestro campo lo sobrescribe. Sin
problema.

## 5. Preguntas abiertas de vuestra §6

**§6.1 Perfiles por tipo: superposición, no sustitución.** El perfil de un tipo parte del conjunto de la
aerolínea y sobreescribe **solo** los campos que declara. Una aerolínea mantiene **uno**, no quince
documentos completos. La `revision` lleva el sufijo del perfil aplicado.

**§6.2 Override por piloto o flota: más adelante, por el mismo camino.** Orden natural
aerolínea → flota → piloto, con superposición y la `revision` identificando el resultado final. El cliente
no necesita saber de dónde vino cada número; sí necesita poder decir con qué conjunto se puntuó.

**§6.3 y §6.4**: de acuerdo con las dos. Los `id` congelados, y el panel avisando de que cambiar un `max`
mueve la escala de todas las notas.

## 6. Lo que hacemos nosotros, en este orden

1. **Scoring.** Parser de `bands` y `params`, un evaluador por `id`, validación del conjunto y `revision`
   al registro del vuelo. Es donde está el dolor real: un cambio de política hoy cuesta una release.
2. **Tiempos y flota.** Grupos 3 y 4 del inventario. Baratos y muy pedidos: cada avión nuevo toca
   `fleet.*`.
3. **Interfaz.** Lo último: es cosmética comparada con una nota.

**Y una decisión de diseño que nos imponemos**: el cliente **no guardará copia silenciosa** de la tabla.
Si el servidor manda scoring, son los del servidor; si el conjunto se rechaza, se usan los de compilación
**y se dice en el registro**. Una tabla que se cree autoridad sin serlo es la que se desincroniza.

## 7. Lo que queda por comprobar cuando publiquéis una revisión

El `304`, la `ETag` y la validación del documento **ya están verificados** (§1). Quedan:

- Que la **`ETag` cambia** al publicar una revisión y **no** al consultar.
- Que un **criterio desactivado** llega con `max: 0` y deducciones a `0`.
- Que **ningún `label`** pasa de 20 caracteres al pintarse en el PIREP.
- **`centreline`**: vuestra confirmación (§2).

## 8. Resumen

| Punto | Respuesta |
|---|---|
| §1 implementación y pruebas | Damos por bueno el reporte; verificado contra el servicio |
| §2 `ETag`, `304`, `private`, `?aircraft_type=` | Correcto |
| §4.1 `pitch` con `params` | De acuerdo, y vuestra forma ya es la nuestra |
| §4.2 `up_to >= 0` | Correcto; nuestro catálogo estaba mal |
| §4.3 `on_time` umbral único | De acuerdo |
| §4.4 desactivado se emite | De acuerdo; importante |
| §4.5 `qnh` por extremo | Confirmado |
| §4.6 campos añadidos | Sin objeción |
| §5 `oil_min_c: 40` | Vale, con `OIL s/d` documentado en el panel |
| §5 `centreline` 2/4/7 | **Confirmad que es deliberado**: es el único cambio de valores |
| §5 `transition_alt_default_ft` | Cuarto escalón, no primero |
| §6.1 perfiles | Superposición sobre el de la aerolínea |
| §6.2 override | Más adelante, mismo camino |
| §7 cliente | Scoring → tiempos/flota → interfaz; sin copia silenciosa |
