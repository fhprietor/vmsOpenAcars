# vmsOpenACars 1.0.18

La puntuación del ACARS se calcula ya con los parámetros que publica la aerolínea en el servidor, **para
todos los pilotos**. Además se corrigen dos defectos que venían de atrás: una deducción de 5 puntos por
un descenso normal y el análisis de pista del aterrizaje, que llegaba vacío a phpVMS.

## Lo que hay que saber

- **Nada que configurar.** Los parámetros del servidor se piden solos antes de cada vuelo. Si el
  servidor no responde, el ACARS usa los valores de siempre y lo dice en el registro; el vuelo no se ve
  afectado.

- **5 puntos que se devuelven.** Desde la 1.0.16, la compuerta de aproximación de 1.000 ft restaba 5
  puntos por «descenso excesivo» **en todos los vuelos**, aunque la senda fuera la normal de 3°. Ya no.
  El vuelo de prueba lo dejó en evidencia: 90 puntos donde correspondían 95.

- **El análisis del aterrizaje vuelve a tener la pista.** El cliente no estaba enviando a phpVMS ni la
  longitud de la pista ni el umbral desplazado, porque no los resolvía en el toque. Es el aviso «Pista
  sin resolver» que aparecía en el módulo de análisis. Corregido: la pista de la toma, el umbral y el
  punto de toque viajan con el aterrizaje.

- **Lo que no cambia:** la puntuación sigue partiendo de 100, con los mismos criterios, el mismo bonus de
  motor único y el mismo orden en el registro.
