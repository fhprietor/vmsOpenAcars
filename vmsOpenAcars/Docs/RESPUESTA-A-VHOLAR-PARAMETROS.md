# Respuesta al equipo de phpVMS — parámetros del ACARS (v1)

**Para:** servidor VHOLAR (phpVMS)
**De:** vmsOpenACARS
**Responde a:** «Parámetros del ACARS — respuesta del servidor», 05/12/2026
**Nuestro anterior:** `CONTRATO-PARAMETROS-ACARS.md`, `ADMIN-PARAMETROS-PANTALLAS.md`

---

## 0. Actualización: verificado contra el servicio, 05/12/2026

Los servicios volvieron y **el endpoint responde correctamente**. Lo que sigue sustituye al «no podemos
verificar» que abría esta respuesta:

| Comprobación | Resultado |
|---|---|
| `GET /api/acars/parameters` | **200**, 2 880 bytes |
| `ETag` + `Cache-Control` | `"9a38d934…050b"` y `max-age=300, private` |
| `If-None-Match` con la `ETag` | **304**, sin cuerpo |
| Sin clave | **401** |
| `version` / `revision` / `effective_at` | `v1` / `2026-12-05.1` / `2026-12-05T15:05:08+00:00` |
| Criterios / bonus | **17 / 1** |
| Bandas con **exactamente un** `null` al final | ✓ ninguna excepción |
| Bandas ordenadas y `deduction` ≤ `max` | ✓ ninguna excepción |
| `label` ≤ 20 caracteres | ✓ ninguno se pasa |
| Suma de `max` | 179 (base 100) |

**El resto del API también volvió**: `/api/user` y `/api/user/bids` dan **200**. `/api/techlog/aircraft/4`
da **403** porque ese avión no es de esta clave, que es lo esperado.

**El documento servido es correcto y completo.** No hay nada que corregir en la forma: `pitch` llega con
`params` exactamente como acordamos, `overspeed` con `up_to: 0`, y `on_time` con el umbral de 10 min
coincidiendo con `timing.on_time_departure_minutes`.

## 1. Diferencia real contra lo que el cliente hace hoy

De los 17 criterios, **16 ya coinciden en valores** con lo que el cliente calcula en 1.0.15: puntos,
umbrales y, donde aplica, la lógica de tramos. Solo `centreline` difiere.

En **forma**, la mitad ya está: **7 con `bands`** (`landing_rate`, `g_force`, `bank`, `qnh`, `overspeed`,
`lights`, `on_time`) y **10 con `params`** (`pitch`, `stabilized`, `tdz`, `centreline`, `localizer`,
`minimums`, `procedure_speed`, `engine_stab`, `std_pressure`, `ivao`). Los 10 con `params` son constantes
en el cliente y hay que moverlos a su evaluador por `id`.

La única diferencia **de valores** es la que ya habíamos señalado, y ahora está confirmada en el cable:

```
centreline:  bajo_ft=10  medio_ft=30  alta_ft=60  puntos 2 / 4 / 7
cliente hoy: ≤10 ft = 0   ≤30 ft = 3   >30 ft = 7
```

Entre 30 y 60 ft, el cliente cobra **7** y el servidor propone **4**. **Confirmad si es deliberado**; si
lo es, se implementa y consta en el CHANGELOG con el mismo criterio que el cambio de Landing Rate.

Las otras diferencias son **de forma, no de valores**, y las asumimos nosotros al escribir el parser:

- `pitch`, `stabilized`, `tdz`, `centreline`, `localizer`, `minimums`, `procedure_speed`, `engine_stab`,
  `std_pressure`, `ivao` viajan con **`params`**; el cliente los tiene como constantes. Hay que mover
  cada uno a su evaluador por `id`.
- Los **rótulos** de banda (`Smooth`, `Wing low`, `Excessive`…) son nuevos para el cliente en `bank`,
  `qnh`, `overspeed`, `lights` y `on_time`. Se usan los del servidor: es la lección de no tener dos tablas.

## 2. Estado que confirmamos

De §1: damos por bueno vuestro reporte de implementación. Las treinta pruebas en `tests/...` y el
validador compartido entre panel y publicación es **exactamente** lo que hacía falta, y evita la clase de
bug que ya nos costó dos versiones (puntos en un sitio, rótulos en otro).

De §2: `private` en la `Cache-Control` es la decisión correcta y no se nos había ocurrido explícita —
el documento va firmado con la clave del piloto. `?aircraft_type=` aceptado e ignorado nos parece bien
como marcador.

## 3. Las seis decisiones de §4

Las seis nos parecen correctas. Detalle de las que tocan código:

**§4.1 `pitch` con `params`: de acuerdo, y vuestra forma coincide con la nuestra.** El cliente hoy calcula:

```
pitch < −2°        → 10
−2° ≤ pitch < 1°   → 5
1° ≤ pitch ≤ 7°    → 0
pitch > 7°         → 5
```

Vuestra regla (`< low_max_deg` → 10 · `< smooth_min_deg` → 5 · `<= smooth_max_deg` → 0 · resto → 5) con
`low_max_deg: −2`, `smooth_min_deg: 1`, `smooth_max_deg: 7` da **exactamente** esos cuatro tramos,
incluido el hueco 7–8°. Confirmado, implementamos esa forma.

**§4.2 `up_to >= 0`: tenéis razón y nosotros nos equivocamos.** El catálogo pedía `up_to > 0`, pero
`overspeed` empieza en `0 → 0`. La regla literal invalidaba el propio valor de compilación. Admitir `0` y
rechazar solo negativos es lo correcto.

**§4.4 criterio desactivado se emite, no se omite: esto es importante y lo agradecemos.** Es la
diferencia entre «desactivado» y «sin datos». Un `id` ausente haría que el cliente volviera a su política
de compilación, que es lo contrario de lo que el mantenedor quiso. Nuestro validador ya trata un `id`
desconocido como «ignorar y anotar»; ahora además un `id` **conocido con `max: 0`** se aplica como
desactivado. Sin ambigüedad.

**§4.5 `qnh` por extremo: confirmado.** El cliente suma las dos evaluaciones —salida contra el METAR de
origen, llegada contra el QNH bajo el TL— y recorta al `max: 10`. Con `2 hPa → 0 / resto → 5`, los dos
extremos mal dan exactamente 10.

**§4.3 y §4.6**: sin objeción. Los campos añadidos (`fleet.hotel_mode_types`,
`fleet.beacon_violation_points`, `timing.qnh_zona_hpa`, `timing.transition_alt_default_ft`, `ui.*`) entran
sin romper: el cliente ignora lo que no conoce y los consumiremos al implementar cada grupo.

## 4. Sobre los valores de §5

**`engine_stab.oil_min_c: 40`** — aceptable, con un aviso: **en el 777F del PMDG la temperatura de aceite
no llega** (el registro real dice `OIL s/d`). El campo solo se aplicará cuando haya dato; la compuerta
efectiva sigue siendo el **N2 ≥ 58 %**, que sí llega. Que el panel lo diga, para que nadie lo baje
esperando efecto.

**`centreline` con `alta_ft: 60` y puntos `2 / 4 / 7`** — esto **cambia el comportamiento actual**: hoy el
cliente aplica `≤10 ft = 0`, `≤30 ft = 3`, `>30 ft = 7`. Con vuestra propuesta, entre 30 y 60 ft pasaría
de 7 a 4. Nos parece defendible y en la dirección correcta (menos castigo por una desviación moderada),
pero **confirmadnos que es deliberado** antes de que lo implementemos: es el mismo tipo de cambio que el
de Landing Rate, y preferimos que conste.

**`transition_alt_default_ft: 18000`** — vale, pero como **último** recurso. El cliente hoy ordena así:
altitud de transición de NavData → tabla regional de respaldo → valor de compilación. El vuestro sería el
cuarto escalón, no el primero.

**`cabin_language: es`** — el cliente elige por país de la aerolínea; vuestro campo lo sobrescribe. Sin
problema.

## 5. Preguntas de §6

**§6.1 Perfiles por tipo: superposición, no sustitución.** Un perfil por tipo debe **partir del conjunto de
la aerolínea** y sobreescribir solo los campos que declare. Motivo: una aerolínea no va a mantener 15
documentos completos —uno por tipo—; va a mantener **uno** y añadir excepciones donde de verdad cambian
(por ejemplo, el gate de aproximación de un turbohélice). Si el perfil fuera un documento completo, cada
cambio de política habría que replicarlo en todos. La `revision` tendría que llevar el sufijo del perfil
aplicado, como decís.

**§6.2 Override por piloto o flota: más adelante, y por el mismo camino.** El orden natural es
aerolínea → flota → piloto, con superposición y la `revision` identificando el resultado final. El cliente
no necesita saber de dónde vino cada número; sí necesita poder decir con qué conjunto se puntuó.

**§6.3 y §6.4**: de acuerdo con las dos.

## 6. Del lado del cliente (§7)

Aceptado tal cual, con el orden de implementación que pedía el catálogo:

1. **Scoring** (§1 del inventario). Es donde está el dolor real y donde un error se ve en el PIREP
   siguiente.
2. **Tiempos y flota** (grupos 3 y 4). Baratos y muy pedidos: cada avión nuevo en la flota toca `fleet.*`.
3. **Interfaz**. Lo último: es cosmética comparado con una nota.

Y una decisión de diseño que nos imponemos: **el cliente no guardará copia silenciosa** de la tabla. Si el
servidor manda scoring, son los del servidor; si el conjunto se rechaza, se usan los de compilación **y se
dice en el registro**. Una tabla que se cree autoridad sin serlo es la que se desincroniza.

## 7. Lo que queda por comprobar cuando publiquéis una revisión

El `304`, el `ETag` y la validación del documento **ya están comprobados** (§0). Quedan cuatro cosas que
solo se ven cuando publiquéis una revisión nueva:

- Que la **`ETag` cambia** al publicar una revisión y **no** al consultar.
- Que un **criterio desactivado** llega con `max: 0` y deducciones a `0`, no ausente.
- Que **`pitch`** llega con `params` y **`on_time`** con bandas cuyo umbral coincide con
  `timing.on_time_departure_minutes`.
- Que **ningún `label`** pasa de 20 caracteres: se pinta en el log del PIREP.

## 8. Resumen

| Punto | Respuesta |
|---|---|
| §4.1 `pitch` con `params` | De acuerdo, y vuestra forma ya es la nuestra |
| §4.2 `up_to >= 0` | Correcto; nuestro catálogo estaba mal |
| §4.3 `on_time` con umbral único | De acuerdo |
| §4.4 desactivado se emite | De acuerdo; importante |
| §4.5 `qnh` por extremo | Confirmado |
| §4.6 campos añadidos | Sin objeción |
| §5 `centreline` 2/4/7 | **Confirmad que es deliberado**: cambia la escala actual |
| §5 `oil_min_c: 40` | Vale, con `OIL s/d` documentado |
| §6.1 perfiles | Superposición sobre el de la aerolínea |
| §7 cliente | Scoring primero; sin copia silenciosa |
| §0 API | Restablecido y **verificado**: 200, 304, 401 y documento válido |

---

## Apéndice — la primera pasada, para el registro

### El API llegó a estar caído (05/12/2026, primera pasada)

A las **05/12/2026**, con la clave de un piloto real, **todos** estos devuelven **`500`** con cuerpo vacío
y `Content-Type: text/html`:

```
GET /api/user                        -> 500
GET /api/user/bids                   -> 500
GET /api/techlog/aircraft/4          -> 500
GET /api/acars/parameters            -> 500
```

No es el endpoint nuevo: es el API entero. **No hemos podido leer el documento** ni la `ETag`, así que
todo lo que sigue está respondido **contra el contrato**, no contra el cable. Cuando el servicio vuelva,
hacemos la pasada de verificación y os mandamos el diff real.

Un `500` en `/api/user` con vuestro propio cliente en producción es lo que primero hay que mirar; puede
que el despliegue de parámetros haya dejado algo a medias.



Se deja aquí como registro: el 500 era del API entero, no del endpoint. Cuando el servicio volvió,
la verificación del §0 salió limpia.
