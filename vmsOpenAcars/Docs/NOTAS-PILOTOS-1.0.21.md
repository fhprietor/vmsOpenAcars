# vmsOpenACars 1.0.21

Dos mejoras de **registro**, ninguna de puntuación: cada línea del vuelo viaja con su **fase** y la
**política de puntuación** del vuelo queda escrita en el PIREP.

## Lo que hay que saber

- **Cada línea del registro, con su fase.** Hasta ahora todas las líneas llegaban al servidor marcadas
  igual (`SCH`), así que al revisar un vuelo no se sabía si un aviso era de rodaje, de crucero o de
  aproximación. Ahora cada una lleva su fase (`BST`, `TXI`, `ICL`, `ENR`, `APR`, `FIN`, `LDG`, `ARR`…),
  y desde el servidor se puede leer la secuencia del vuelo sin cruzar datos.

- **El registro dice con qué política se voló.** Al iniciar el vuelo aparece
  `📋 Política de puntuación del vuelo: <revisión>`, la versión de las reglas que el servidor aplicó a
  ese vuelo. Antes solo quedaba en el resumen del PIREP; ahora también en el registro.

- **Nada cambia en la nota ni en lo que ves volando.** No hay que configurar nada ni volver a iniciar
  sesión: las dos cosas viajan dentro del cliente y se aplican solas.

- **La puntuación sigue con el tope de QNH en 5** y con las reglas del servidor, como en la 1.0.20.
