# vmsOpenACARS 1.0.24

Corrige tres falsos positivos que aparecieron en el vuelo real VHR640 (B777F, MSFS 2024): un flap 15
que no existió, spoilers de alabeo anunciados como speedbrake y una penalización de presión estándar
con el altímetro ya en STD.

## Lo que cambia

- **Los flaps se rotulan por el detente real del avión.** En la 1.0.23 el registro decía `Flaps: 5 → 15`
  con el mando en 5; ahora lee el notch (`0x0BFC`) y dice `5`. Tampoco se anuncia dos veces el mismo
  detente (`5 → 5`): el portero por bandas solo escribe si cambia el rótulo.
- **Los spoilers de alabeo ya no son «DEPLOYED».** En el ascenso y la aproximación el 777 mueve una
  sola superficie para el alabeo; el ACARS lo contaba como speedbrake. Ahora usa el mando (`0x0BD0`),
  las dos superficies a la vez o el despliegue automático de la toma (derecha al 90 % o más).
- **STD no penaliza si el altímetro está en STD.** Si el `Kohlsman` del addon se queda en el QNH de
  salida, la lectura del altímetro y la altitud de presión coinciden y el ACARS lo da por bueno. Con
  QNH 1007 y sin STD la diferencia es de ~180 ft, así que sigue penalizando.
- **No cambia el scoring** más allá de quitar el −5 falso de presión estándar; los flaps y los
  spoilers no puntúan en esos criterios. El PIREP ya presentado de VHR640 no se modifica.

Si quieres confirmar el comportamiento en tu próximo vuelo, fíjate en que el registro muestre `5` al
seleccionar flaps 5 y que no aparezcan `Spoilers: DEPLOYED` sin tocar el speedbrake.