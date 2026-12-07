# vmsOpenACars 1.0.20

Se corrige un fallo que **podía impedir empezar el vuelo** cuando el servidor contestaba con una
respuesta vacía, y el tope del QNH pasa a 5 puntos.

## Lo que hay que saber

- **Un vuelo que no arrancaba.** El 07/12 el piloto del VHR07CA (KMEM→KMSP) no pudo iniciar: el
  servidor devolvió una respuesta vacía y el cliente se atascaba con un «error inesperado» de JSON.
  Ahora, si la respuesta no se puede leer, el ACARS lo dice en el registro con lo que contestó el
  servidor, **sigue funcionando** y se puede volver a pulsar INICIAR. Un fallo así ya no cuesta un
  vuelo.

- **Los parámetros del servidor se ven.** El registro enseña `✅ parámetros recibidos del servidor —
  revisión …` al cargar la política de puntuación, para saber de dónde salió la nota. Si el conjunto
  llega pero se rechaza, también lo dice.

- **El QNH, como mucho 5 puntos.** Un altímetro mal puesto en la salida **y** en la llegada es un solo
  problema: se descuentan 5, no 10. Con el servidor no cambia nada (sus tramos ya topaban en 5); el
  respaldo del cliente se alinea con esa política.

- **Nada que configurar.** Todo esto viaja dentro del cliente: no hay que tocar ficheros ni volver a
  iniciar sesión.
