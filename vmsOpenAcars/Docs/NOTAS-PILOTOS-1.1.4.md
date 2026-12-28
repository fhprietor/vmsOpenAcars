# vmsOpenACARS 1.1.4

Los avisos de la aerolínea (company NOTAMs) llegan al cliente: se muestran al arrancar y quedan
registrados en la pantalla del log.

## Lo que cambia

- **Al iniciar sesión con tu usuario y contraseña**, los avisos que publica tu aerolínea se
  muestran en una ventana al abrir la aplicación y, además, **quedan escritos completos en la
  pantalla del log**: severidad, título, referencia, vigencia, actualización y cuerpo del NOTAM.
  Puedes releerlos sin volver a iniciar sesión.
- **En los arranques siguientes** el cliente consulta los avisos al servidor aunque no hagas login.
  Si no hay conexión, reutiliza la última copia guardada y descarta los avisos ya caducados; la
  ventana y el log lo indican.
- **El orden y el filtro son los del servidor**: primero los críticos, luego precaución y luego
  información. Un aviso «ocultar a certificados» deja de aparecer cuando tienes la certificación
  OM-A vigente de la revisión actual; lo decide el servidor en cada consulta.
- **No cambia nada del vuelo ni de la puntuación**: la ventana de avisos es solo lectura y no
  bloquea el despacho ni el PIREP. La ventana usa la misma piel de la aplicación (barra de título
  propia, pantalla tipo MCDU y tecla de cierre), no una ventana gris de Windows.

## Lo que hay que saber

- Si no hay avisos vigentes, no se abre ninguna ventana y el log no se llena.
- Un aviso puede caducar, desactivarse o cambiar de audiencia en cualquier momento: la copia sin
  conexión es solo un respaldo y se actualiza en cuanto el servidor responde.
