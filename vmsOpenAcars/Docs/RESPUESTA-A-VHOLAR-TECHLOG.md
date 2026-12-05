# Respuesta a VHOLAR — TechLog v1 integrado en vmsOpenACARS

**Para:** equipo de desarrollo de VHOLAR (operaciones / desarrollo)
**De:** vmsOpenACARS
**Asunto:** TechLog v1 integrado (1.0.12 y 1.0.13) — verificación, hallazgos y dos preguntas

---

## 1. Está implementado

El módulo está integrado y **publicado** en el cliente, en dos versiones:

- **1.0.12** — la integración completa.
- **1.0.13** — dos defectos de interfaz que salieron al probarla.

**Lo que hace el cliente:**

- **`GET /api/techlog/aircraft/{id}`** al elegir el avión en el planificador y antes de prefilar. El
  estado se pinta **junto a la matrícula** —`HK6247 (A21N)  🔴 NO DESPACHABLE`— y el `blockers[0].message`
  completo en la línea de estado. Caché de **60 s**.
- **`POST /api/techlog/aircraft/{id}/report`** desde una tecla del cliente: sistema ATA (vacío → `"00"`),
  descripción de 10–1.000 caracteres con contador, y **NO-GO con confirmación aparte**, porque bloquea
  el avión de inmediato.
- **Interruptor `techlog_enabled`**, **encendido por defecto** y **ausente = encendido**, para que una
  aerolínea lo apague sin recompilar.
- **Un avión no despachable no planifica**: `SIMBRIEF` y `OBTENER OFP` se deshabilitan con el badge rojo.
- **No bloquea el vuelo**: como pedisteis en §1, la autoridad es el servidor. El cliente avisa y
  facilita la decisión; no impone nada.

Todo aditivo: no se ha tocado ningún endpoint de ACARS, PIREPs ni telemetría.

## 2. Verificación contra vuestro servicio

Con la clave de un piloto real, sobre vuestros ejemplos y sobre el avión de pruebas:

| Prueba | Resultado |
|---|---|
| `GET` de un avión sano (N676VH, `id` 94) | **200**, forma exacta al contrato |
| `GET` del avión con NO-GO (HK6247, `id` 4, entrada **#5 TEST-NOGO**) | **200** con `blockers[]` y `open_entries[]` |
| `GET` de un avión ajeno | **403** `Aircraft is not available to this pilot` |
| `GET` sin clave / con clave inventada | **401** |
| `GET` de un `id` inexistente | **404** |
| `POST` con descripción de 5 caracteres | **400** `errors.description[]`, **sin crear nada** (verificado con un `GET` después) |
| `POST` válido y `no_go: false` | **201** `{"report_id":1,"status":"pending","entry_id":null,"dispatchable":false}` |

El `dispatchable: false` de ese `201` **no lo puso el reporte**: era el blocker previo del avión. Bien.

**Un reporte de prueba queda pendiente en vuestro lado**: `report_id: 1`, sobre **HK6247**, sin NO-GO.
Lo dejo para que mantenimiento lo cierre o lo borre con la restauración del avión.

## 3. Lo que el contrato no dice y el cable sí

Cuatro cosas que anotamos para quien venga detrás:

1. **`aircraft.type` no sirve para identificar el avión.** N676VH devuelve `B77F` en el techlog y su
   PIREP dice `B77L`. Es el mismo avión con dos nombres. Comparamos por `id`.
2. **El `message` del blocker ya trae el código entre paréntesis** —«… (TEST-NOGO)»—. Si el cliente
   añade `open_entries[].code` al lado, se repite: pintamos solo el `message`.
3. **`health_pct: 50` con `fh_total: 0`** en el avión de pruebas. Lo tratamos como «célula sin
   historial», no como avería: el badge **no** se pone rojo por salud, manda `dispatchable`.
4. **Los 429 tienen dos cuerpos** (`{"error":"report_limit_reached"}` y `{"message":"Too Many
   Attempts."}`). Los dos se tratan igual: esperar y avisar, **sin reintentar**.

## 4. El `bid` sin avión, que ya corregisteis

Antes de vuestro cambio, `POST /api/user/bids` sin `aircraft_id` creaba una **reserva fantasma**: el
vuelo quedaba asignado **sin aeronave**, así que no había nada sobre lo que aplicar la regla del NO-GO.
Lo vimos con HK6247: reserva **1279** creada a las **19:12:36 UTC del 04/12/2026** con el avión en
`dispatchable: false`.

El cliente **ya manda `aircraft_id`** con el avión elegido y **no reserva sin él**. El `400
aircraft-required` que añadisteis no debería llegar desde nuestra parte; si llega, es un fallo nuestro
y queremos el cuerpo literal para verlo.

## 5. Dos preguntas

**1. ¿Se rechaza ya el `bid` de un avión no despachable?** El contrato dice que «reservar (`bid`) o
prefilar un avión no despachable se rechaza igualmente». Con el `aircraft_id` en la reserva, la regla
ya tiene sobre qué aplicarse. ¿Está activa en el servidor? Si no lo está, el cliente puede seguir
avisando pero no puede impedirlo, y un piloto verá el rojo y aun así tendrá la reserva.

**2. ¿Confirmáis que `health_pct: 50` es «sin historial»?** Si algún día significa «salud al 50 %» y
eso bloquea o avisa, necesitamos saberlo: ahora no lo interpretamos como señal de nada.

## 6. Lo que nos queda a nosotros

- **Aviso de «trabajando»** en los botones que esperan al servidor (`ENTRAR`, `DESPACHO`, `BITÁCORA`,
  `OBTENER OFP`). Con vuestra VPS lenta se nota: un botón que no cambia de estado se percibe como un
  cliente colgado. `INICIAR` y la consulta del estado ya lo tienen.
- **Retirar el reporte de prueba** de HK6247 cuando nos confirméis que lo podéis cerrar vosotros.

Gracias por el contrato y por el avión de pruebas: la parte de `blockers[]` y `open_entries[]` no se
pudo verificar hasta tener uno, y es la que más se usa.

Quedamos atentos a las dos respuestas.
---

## 7. Respuestas recibidas (05/12/2026) y lo que hacemos con ellas

**1. El `bid` de un avión no despachable ya se rechaza.** Con HK6247 en NO-GO, `POST /api/user/bids` con `aircraft_id: 4` devuelve **`400 aircraft-not-dispatchable`** con `blockers[]` y `override_available`. Y el agujero de la reserva **1279** esta cerrado: sin `aircraft_id` ya no se crea (**`400 aircraft-required`**).

- **Efecto en el cliente**: ninguno que anadir. No reservamos sin avion y no dejamos planificar un avion con el badge rojo, asi que esos dos 400 no deberian llegar. Si llegan, es un fallo nuestro y pedimos el cuerpo literal.
- **Lo que si queda**: el cliente no puede conceder el override —eso es del staff— pero el `400 aircraft-not-dispatchable` trae `override_available`, que es lo que el piloto necesita para saber que **puede pedirlo**.

**2. `health_pct` no es «sin historial»: es el minimo de vida restante entre componentes.** 50 significa que la pieza mas gastada va por la mitad; en HK6247 es la linea base de la flota y `fh_total: 0` quiere decir que ningun PIREP se ha aplicado al libro todavia. **No bloquea ni avisa por si solo** —los degradados salen en `warnings` por debajo del **15 %**— y manda `dispatchable`.

- **Correccion nuestra**: en la 1.0.12 se documento en el codigo como «celula sin historial». Era **incorrecto**. La **conclusion practica no cambia** —el badge nunca se pone rojo por salud, y hay un test que lo fija—, pero el porque ya esta corregido en `Helpers/TechLogContract` y en su test.
- **Lo que sigue en pie**: el cliente **no** usa `health_pct` para decidir nada. Si algun dia la salud pasa a bloquear, sera una `blocker` y `dispatchable` lo dira.

Gracias por cerrar las dos.
