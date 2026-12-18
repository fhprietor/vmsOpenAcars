# FDA-ACARS 1.1.0

La aplicación ahora se presenta como **FDA-ACARS** en la pantalla, los registros y los mensajes.

## Lo que verás

- Títulos de las ventanas, bandeja del sistema, login, avisos de error, salida y actualización, y el
  OSD al iniciar el vuelo.
- El registro de arranque (`FDA-ACARS v1.1.0`), el OSD (`FDA-ACARS ACTIVE`), la cabecera del
  aterrizaje y las notas del PIREP (`FDA-ACARS Report`).
- Los textos de idioma español e inglés que antes decían `vmsOpenACARS` o `ACARS` a secas.

## Lo que no cambia

- **El vuelo y la puntuación**: es un cambio de nombre visible, sin cambios de criterios ni de
  telemetría.
- **El ejecutable y la configuración** siguen llamándose `vmsOpenAcars.exe` y
  `vmsOpenACars.exe.config` para que la actualización conserve la API Key y los ajustes del piloto.
- **El repo y el identificador técnico** de los PIREP (`vmsOpenACars/1.1.0`) se mantienen: phpVMS los
  usa para la procedencia del vuelo y la auditoría de NavData. Por eso pueden seguir apareciendo en
  el panel de administración de phpVMS; no es un error de la marca.