# vmsOpenACARS 1.0.22

El ACARS ya no te dice que no estás en el aeropuerto cuando sí lo estás.

## Lo que hay que saber

- **La comprobación de posición mira las coordenadas reales del aeropuerto.** Hasta ahora tomaba la
  ficha del aeropuerto de phpVMS, que no se mantiene a mano y se desactualiza; ahora toma la de
  **NavData**, la misma fuente que el cliente ya usa para pistas, aproximaciones y espacio aéreo.

- **El caso que lo destapó: SVTM (Tumeremo).** La ficha de phpVMS tenía la longitud desplazada
  **5,7 NM**. Con el avión aparcado en el campo, el ACARS avisaba `YOU SHOULD BE AT SVTM (5.4 NM)`.
  Con la coordenada de NavData la distancia es **0,42 NM** y la validación es correcta.

- **Si NavData no tiene el aeropuerto o no está disponible**, se sigue usando phpVMS como respaldo: no
  se inventan coordenadas y el vuelo nunca se bloquea por esto.

- **Nada más cambia**: ni la puntuación, ni los avisos, ni el vuelo, ni hay que configurar nada.