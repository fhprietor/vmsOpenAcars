# FDA-ACARS 1.1.1

Dos novedades: la **aproximación circular** ya no se mide con la compuerta de recta y el ACARS puede
compartir el vuelo con la app Android **FDA-ACARS Mobile** en la misma red local (apagado por
defecto).

## Aproximación circular

Si a 1.500 ft AGL vienes con más de 30° respecto al eje de la pista de aterrizaje de tu OFP y sigues
así al cruzar la compuerta (1.000 ft jets / 500 ft ligeros), el ACARS lo trata como **circular**:

- evalúa la estabilización a **400 ft AGL**;
- **no** te cobra velocidad ni tasa de descenso;
- el alabeo máximo sancionable es **30°** para todas las clases.

Solo se aplica si el OFP trae pista de aterrizaje y el METAR del destino no dice IMC. La recta
sigue exactamente como estaba.

## Proxy móvil (opcional)

- **Ajustes → Proxy móvil**: casilla **apagada por defecto**. Al encenderla aparece un QR de
  emparejamiento que caduca a los 5 minutos.
- La app Android **FDA-ACARS Mobile** (prototipo en `Android/FdaAcarsMobile`) se empareja escaneando
  el QR y muestra vuelo, telemetría, estado y eventos en **solo lectura**. TLS con huella del
  certificado; no puede enviar comandos ni modificar nada.
- El móvil y el PC tienen que estar en la misma red local. No se abre ningún puerto en el router y
  no se exponen claves, configuración, base de datos ni rutas del disco.

## Lo que hay que saber

- Los parámetros de scoring del servidor (`2026-12-19.1`) ya incluyen los cinco campos de circular;
  si no llegan, el cliente usa 400 / 30 / 30 / 1500 / 10.
- El proxy móvil no cambia el vuelo ni la nota.
- El servidor y el prototipo Android se probaron en un teléfono Android 17; falta guardar una traza
  de vuelo real para el replay (fase 2 pendiente).
- Una circular todavía no se ha validado con un PIREP real; si la usas, avísanos.
