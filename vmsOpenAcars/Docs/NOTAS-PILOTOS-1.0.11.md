# Novedades de vmsOpenACARS — versión 1.0.11

**En una frase:** si el cliente te cobra luces en un despegue que **no ocurrió**, ahora te las
devuelve.

---

## Qué pasaba

Rodando por una calle de rodaje, una velocidad sostenida por encima de 30 kt puede hacer que el ACARS
crea que estás despegando. En ese momento comprueba las luces de despegue y cobra lo que falte. Si
segundos después se da cuenta de que seguías en la calle y vuelve a «TAXI OUT», **la fase se
corrige pero el cobro se quedaba**.

Le pasó a un 777F en Bogotá: `−5` por landing lights y `−5` por strobes con el avión a 19 ft AGL en la
calle K, y su despegue real fue por la 14R **cuatro minutos después**, con las luces ya encendidas.

## Cómo queda

- Si la fase **revierte** a TAXI OUT sin que el avión despegue, **se devuelven** las infracciones de
  luces de ese falso despegue y el despegue de verdad se vuelve a evaluar.
- El registro lo deja escrito: «Luces de despegue devueltas: la fase revirtió a TAXI OUT».

**No cambia nada más**: los strobes que sí faltaban en el despegue real se siguen cobrando, porque el
criterio de luces mide lo que pasó, no lo que el ACARS creyó durante ocho segundos.

## Qué tienes que hacer

**Nada.** Actualiza y sigue volando.

---

## Lo demás, igual

- El `OFP MISMATCH` del 777F (1.0.4), el actualizador (1.0.5), la aproximación estabilizada por clase
  (1.0.6), el beacon en tierra (1.0.7) y el N2 real de los motores (1.0.10).
- Si vienes de CrewSystem: crea tu contraseña en https://vholar.co/login antes de entrar.