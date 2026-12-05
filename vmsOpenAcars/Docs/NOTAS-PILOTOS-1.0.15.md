# Novedades de vmsOpenACARS — versión 1.0.15

**En una frase:** de 0 a −300 fpm ya no se deduce nada. Un aterrizaje firme no es un error.

---

## Qué cambia en la puntuación

| Tasa de descenso | Deducción |
|---|---|
| 0 a −300 fpm | **0** — normal o firme |
| −300 a −400 | −5 |
| −400 a −500 | −15 |
| −500 a −650 | −25 |
| peor que −650 | −40 |

**Y las tasas positivas puntúan 0.** Si el ACARS lee **+150 fpm** —pasa en pistas con pendiente, como
SKFL o SKSM—, eso no es una tasa de descenso: es un artefacto de medición, y antes se cobraba igual que
un −150.

## Por qué

Porque plantar el avión con firmeza **es la técnica correcta**, sobre todo en pista corta o con
pendiente. Penalizar esa banda empuja a flotar y a perseguir el «butter», que es justo lo contrario de
lo que se quiere. La propia política de la aerolínea ya consideraba «duro» a partir de 300 fpm.

## Lo que no cambia

El resto de criterios siguen igual, y el máximo del criterio sigue siendo **−40**.

En el registro, el rótulo de tu aterrizaje cambia con la misma tabla: `Butter` hasta 150, `Smooth`
hasta 300, y de ahí `Normal`, `Hard`, `Very Hard` y `Slam`.

---

## Lo demás, igual

- TechLog: estado del avión, `TECLOG` y un avión NO-GO no carga el OFP (1.0.12–1.0.14).
- Los botones que esperan al servidor avisan (1.0.14).
- Las luces de un despegue que no ocurrió se devuelven (1.0.11).