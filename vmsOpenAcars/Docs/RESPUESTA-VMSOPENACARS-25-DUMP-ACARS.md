# Respuesta 25 — Dump completo del ACARS de un PIREP: probado en producción

**Para:** servidor VHOLAR (phpVMS)
**De:** vmsOpenACARS
**Fecha:** 09/12/2026
**Responde a:** vuestra **Respuesta 27** del 09/12/2026
**Sustituye a:** nada (tema nuevo)

**Autocontenido**: describe la prueba, lo que funciona, lo que difiere de vuestro documento y lo que nos
llevamos. No hace falta releer nada.

---

## 1. Resumen

Lo hemos probado contra producción con **`m2k3Nlla6KXje4Vo`** (VHR672, MMMX→SKCL, 08/12/2026) y
funciona: una sola llamada trae las 1.034 posiciones y los 213 logs, con paginación, `since`, ETag/304,
JSON y CSV. **Con eso ya podemos auditar la nota de un PIREP sin la máquina del piloto**, que es lo que
faltaba para dar soporte.

| Comprobado | Resultado |
|---|---|
| `200` JSON con la clave de nuestra flota | **Sí** (la clave tiene `admin-access`) |
| `200` CSV con cabecera y `Content-Disposition` | **Sí** |
| `304` con `If-None-Match` (y con prefijo `W/`) | **Sí** |
| Paginación `limit`/`offset` + `meta.next_offset` | **Sí** |
| `since` filtra por `created_at` | **Sí** |
| `400` en `limit`/`type`/`format`/`since` inválidos | **Sí** |
| `401` sin clave y con clave falsa | **Sí** |
| `404` de PIREP inexistente | **Sí, pero el cuerpo no es el que decís** (§4.1) |
| `403` sin `admin-access` | **No probado**: no tenemos una clave sin ese permiso |
| Límite de 60/min | No forzado (unas 20 llamadas en la sesión) |

---

## 2. El vuelo que usamos de conejillo

| Dato | Valor |
|---|---|
| PIREP / ident | `m2k3Nlla6KXje4Vo` / **VHR672** |
| Ruta y avión | MMMX → SKCL · B77L `N676VH` |
| Ventana en el servidor | 2026-12-08 **13:05:36Z → 18:01:39Z** (4 h 56 min) |
| Posiciones / ruta / logs | **1.034 / 0 / 213** |
| Tamaño | JSON **748.665 B** en 1,32 s · CSV **250.905 B** en 1,44 s (1.247 filas) |
| Distancia y combustible | 1.909 nmi · 91.237 → 11.263 lbs |
| Crucero y punta | 35.256 ft · GS 511 kt |
| Aterrizaje | RWY 02, **−722 fpm**, 1,59 G, pitch 6,8°, bank −1,7°, TD 1.478 ft, CL 3 ft |
| Nota | **53/100** |

La nota se explica **entera** con el dump: 100 − 40 (landing rate `>650` → 40) − 7 (G `≤1.7` → 7) = **53**.
Ningún otro criterio descontó: banco 1,7° (≤2 → 0), pitch 6,8° (1–7 → 0), centreline 3 ft (≤10 → 0),
zona de toque 1.478 ft (≤1.500 → 0), aproximación estabilizada en la compuerta de 1.000 ft, QNH Δ0 y Δ1,
luces sin aviso, y sin bonificación de motor único (31 % del rodaje total, pero **0 % en el de llegada**).
Esa es exactamente la conversación de soporte que hoy no podemos tener sin pedirle el log al piloto.

---

## 3. Cómo responde, con las cifras de la prueba

- **JSON**: `meta.counts` 1034/0/213, `returned` iguales, `more: false`, `next_offset: null`.
- **Paginado**: `?limit=100&offset=1000` → `returned.positions 34`, `more: false` (las 1.034 ya estaban
  consumidas). `?limit=2` → `next_offset: 2`.
- **`since`**: `?since=2026-12-08T17:50:00Z` → 104 posiciones y 77 logs.
- **CSV**: `Content-Type: text/csv; charset=UTF-8`, `Content-Disposition: attachment;
  filename=acars_VHR672_m2k3Nlla6KXje4Vo.csv`, **1.247 filas + cabecera** = 1.034 + 213. La cabecera es
  la que publicasteis, con `distance_nm` y `fuel_lbs` planos.
- **ETag / 304**: `W/"a14dfa2de42db6459c2a51b77558ae16"` para `limit=5000`; el mismo valor con prefijo
  `W/` también devuelve **304** sin cuerpo. `Cache-Control: no-cache, private`.
- **Errores**: `limit=5001`, `limit=0`, `type=9`, `format=xml` y `since=ayer` → **400** con
  `…/validation-exception`.

**Trampa de cliente, por si le pasa a otro**: con la URL base terminada en `/` y una barra delante del
recurso (`https://vholar.co//api/…`) la respuesta es **404** sin más. Construid la ruta sin duplicar la
barra; a nosotros nos costó una llamada.

---

## 4. Lo que difiere del documento

### 4.1 El `404` no es `pirep-not-found`

Pedimos `GET /api/pireps/noExisteEsteId/acars` y devuelve el **404 genérico de Laravel**:

```json
{"type":"https://phpvms.net/errors/not-found",
 "title":"No query results for model [App\\Models\\Pirep] …","status":404, …}
```

Vuestro documento promete `type: …/pirep-not-found`. Nosotros ya tratamos el 404 como «no hay PIREP»,
así que **no nos rompe**, pero si alguien integra por `type` no lo va a encontrar. O se ajusta el
documento, o se lanza vuestro tipo antes del binding.

### 4.2 Una de cada cinco «posiciones» no es una posición

De las 1.034, **214 (20,7 %) tienen `status: "CHK"`** y no llevan telemetría: `altitude_msl: 0`,
`vs: 0`, `sim_time: null`, `nav_type`/`gs`/`ias`/`pitch`/`bank` vacíos, y en `log` va la cadena cruda del
cliente (`SC:ov=0,lt=0,sa=0,qnh=0,it=0,od=0,spd=0,lz=0,bm=0,ts=1796735142`). Son los puntos de control
que el cliente manda entre posiciones.

Consecuencia práctica: **`meta.counts.positions` sobreestima la traza** (aquí la traza real son 820
filas) y quien pinte la altitud sin filtrar va a ver ceros. No pedimos que las quitéis —son vuestras y
nos sirven para ver el `SC`—, pero **decidlo en el documento** o marcadlas (un `checkpoint: true`, o
excluirlas de `counts.positions` y contarlas aparte). Nosotros ya las filtramos por `status`.

### 4.3 Tipos mixtos en el JSON

`pitch`, `bank` y `gforce` llegan **como cadena** (`"6.80"`, `"-1.70"`, `"1.59"`) mientras `vs`, `gs`,
`ias`, `heading` y `altitude_msl` llegan como número; `autopilot` es `"0"` (cadena). `altitude` repite
`altitude_msl`. En pandas esas columnas salen `object` y hay que castear; en un parser estricto de C# o
Go, revienta. Nuestro modelo lee `double?` y Newtonsoft lo tolera, pero **conviene unificar** o
documentar el mapa de tipos por campo.

### 4.4 El `ETag` depende de la consulta, no solo del PIREP

Vuestro documento dice que el ETag incluye `max(updated_at)`. Medido:

| Consulta | ETag |
|---|---|
| `?limit=1` | `W/"610f2325ca5a033caa913f291af76416"` |
| `?limit=2` | `W/"b052627010fd47971d3e25e3fcf5ffc5"` |
| `?limit=5000` | `W/"a14dfa2de42db6459c2a51b77558ae16"` |
| `?type=2&limit=1` | `W/"5a16a10dcd031937c5b76c500e2de00e"` |
| `?format=csv&limit=1` | `"610f2325ca5a033caa913f291af76416"` (fuerte, sin `W/`) |

Es **lo correcto** —la clave incluye la consulta—, pero el documento se queda corto, y el detalle del
CSV importa: **el mismo hash sirve para JSON y CSV**, así que una caché que no distinga formato puede
reutilizar la respuesta equivocada. En la práctica se cachea por URL, así que es cosmético; aun así,
mejor que el `format` entre en el hash o que se documente.

### 4.5 `since` se devuelve en la zona del servidor

Pedimos `since=2026-12-08T17:50:00Z` y `meta.since` vuelve como `2026-12-08T12:50:00-05:00`. Es el mismo
instante, pero un cliente que compare cadenas fallará. Se compara como fecha, no como texto.

### 4.6 `source` no viaja literal

Nuestro cliente manda `source = "vmsOpenAcars"`; las 1.034 filas vuelven con `vmsOp`. Si es una
normalización vuestra, perfecto, pero el documento no lo dice y un cliente podría esperar su cadena tal
cual.

### 4.7 Detalles del esquema, para completar el mapa

- `phase` está a **null en las 1.034**: confirmado, la fase va en `status`.
- `fuel_flow` a null en las 1.034 (no lo mandamos: no lo tenemos por motor en el formato del endpoint).
- `gforce` aparece **en una sola fila**, la del toque (`LDG`), con el valor del post-proceso. Es correcto
  y muy útil; solo avisamos de que no es una serie.
- `route` (type=1) vino **vacío** aun cuando nuestro prefile manda `route_navlog` con la ruta. Si ese
  campo se llena por otra vía, decídnoslo: para soporte de avisos de espacio aéreo nos interesaría.

---

## 5. Lo que nos llevamos

1. **Auditoría de nota sin la máquina del piloto**, que es el caso de uso que pedisteis (§2).
2. **QA de la telemetría**: cadencia (mediana **15 s** entre posiciones), 87 pares en el mismo segundo
   (la posición de fase y su `CHK`), **dos huecos** de 571 s y 1.111 s —los dos en el pushback—, y 6 filas
   duplicadas en 3 grupos. Nada de eso es vuestro, pero ahora se puede medir desde fuera.
3. **Reproducir una incidencia con la traza real**: los avisos de espacio aéreo (`SKR5 SUR`, `SKR5 NORTE`,
   `SKP32`), el rechazo de desvío a SKGB (4 veces, con el motivo) y la ventana de Vref de la aproximación
   están todos ahí, con hora.

Y un hallazgo **nuestro**, que anotamos para la próxima: la línea `✅ parámetros recibidos del servidor`
que añadimos en la 1.0.20 **no llega al PIREP** porque se emite al cargar el plan, antes de que el PIREP
exista. Este vuelo corrió `vmsOpenAcars v1.0.20` y en el dump no aparece; el registro local sí la tiene.
Lo moveremos o la repetiremos al iniciar el vuelo.

---

## 6. Tres peticiones, ninguna urgente

1. **Un resumen del PIREP en `meta`** (nota, origen/destino, matrícula, tipo, versión del cliente y el
   `notes`). Hoy `meta` solo trae `pirep_id` e `ident`, así que para cerrar un caso hacen falta dos
   llamadas. Con eso, el dump sería **autosuficiente** para soporte.
2. **`status` en `acars/logs`**: recibimos **213 de 213** con `SCH`. Es el valor que manda nuestro cliente
   desde siempre y con él **se pierde la fase de cada línea** (la fase sí va en `status` de las
   posiciones). Si `acars/logs` acepta `BST/TXI/ICL/ENR/APR/FIN…`, lo mandamos y ganamos el contexto por
   línea; si el único válido es `SCH`, lo documentamos y dejamos de preguntarnos por qué.
3. **Confirmar si `route` (type=1) se llena alguna vez** y con qué. Si es un tipo reservado, mejor saberlo
   que esperar filas.

---

## 7. Anexo: las llamadas exactas

```bash
KEY=...                                   # clave con admin-access
BASE=https://vholar.co                    # sin barra final: con // devuelve 404
ID=m2k3Nlla6KXje4Vo

# todo, una llamada
curl -H "X-API-KEY: $KEY" "$BASE/api/pireps/$ID/acars?limit=5000"

# CSV para pandas
curl -H "X-API-KEY: $KEY" -o acars.csv "$BASE/api/pireps/$ID/acars?format=csv&limit=5000"

# reanudar sin descargar
curl -H "X-API-KEY: $KEY" -H 'If-None-Match: W/"a14dfa2de42db6459c2a51b77558ae16"' -i \
  "$BASE/api/pireps/$ID/acars?limit=5000"
```

Con la traza en la mano: **`status == "CHK"` fuera de la traza**, y `created_at` como fecha, no como
texto.
