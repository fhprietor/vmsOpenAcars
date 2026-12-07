# vmsOpenACars 1.0.19

Se corrigen cinco criterios de la puntuación que leían mal la política del servidor. El que se notaba:
**todo vuelo limpio perdía 5 puntos por luces**, incluso sin una sola infracción.

## Lo que hay que saber

- **Los 5 puntos de luces, devueltos.** El aviso decía «0 infracciones» y aun así descontaba: la tabla
  del servidor no tiene el tramo de cero y el cliente cogía el primero. Ahora, sin infracciones, no
  hay descuento. Con una, siguen siendo 5; con dos, 10.

- **El QNH vuelve a costar.** Si el altímetro no coincidía con el aeropuerto, el criterio **no cobraba
  nada** porque se le pasaba el número de fallos en vez de la diferencia en hPa. Con la diferencia
  real, un QNH equivocado vuelve a descontar sus 5 puntos.

- **Tres criterios más leen ya su política del servidor** (puntualidad, presión estándar y conexión
  IVAO) y los mínimos también. Hoy los valores coinciden con los de siempre, así que **no cambia nada
  de lo que veas**; cambia que, si la aerolínea los ajusta en el panel, se aplican de verdad.

- **Nada que configurar.** Todo esto viaja dentro del cliente: no hay que tocar ficheros ni volver a
  iniciar sesión.
