# Novedades de vmsOpenACARS — versión 1.0.5

**En una frase:** el actualizador ya actualiza. Antes decía «No se pudo completar la actualización»
con el detalle «Colección modificada», y era un fallo del cliente, no de tu conexión.

---

## Qué pasaba

Al aceptar una versión nueva, el cliente **lanzaba el actualizador** y luego intentaba cerrarse. Ese
cierre fallaba por dentro, así que el ACARS **se quedaba abierto** y el actualizador no podía
reemplazar un programa que estaba en uso. De ahí el aviso en cada intento.

**No era tu equipo ni tu red**, y no hacía falta cerrar ventanas ni borrar nada: era el cliente.

## Qué tienes que hacer

**Actualizar una vez a mano**, porque quien tiene este fallo es precisamente quien no puede
actualizarse solo. Descarga el zip desde la página de releases, descomprímelo **encima** de tu
carpeta —sin borrarla— y abre el ACARS. Tu configuración y tu acceso se conservan.

A partir de ahí el actualizador funcionará como siempre.

## Lo demás, igual

- El `OFP MISMATCH` del 777F quedó arreglado en la 1.0.4.
- El cliente usa la clave del inicio de sesión; el 401 del primer arranque ya no ocurre.
- Si vienes de CrewSystem: crea tu contraseña en https://vholar.co/login antes de entrar.