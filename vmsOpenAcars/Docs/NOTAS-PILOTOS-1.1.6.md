# vmsOpenACARS 1.1.6

El AGL del panel Flight Information te avisa de las landing lights: se pone ámbar cuando el OSD te
pide encenderlas, rojo cuando ya se cobra la penalización y vuelve a la normalidad al encenderlas.

## Lo que cambia

- **Fila AGL del panel Flight Information**: se resalta con fondo **ámbar** en descenso al entrar
  en los 10.500 ft AGL con las luces apagadas —el mismo instante del aviso «LANDING LT OFF» del
  OSD— y en **rojo** por debajo de 9.500 ft AGL, cuando ya cuenta como infracción. Al encender las
  luces vuelve al verde normal de la cifra.
- **Crucero**: en `Enroute` por encima de 10.000 ft AGL con las luces todavía encendidas la fila se
  pone ámbar como recordatorio de apagarlas; al apagarlas vuelve a la normalidad.
- Solo es un aviso visual: no cambia la puntuación ni lo que se envía al PIREP. Las cifras del
  aviso son las mismas que las del OSD y del scoring.

## Lo que hay que saber

- En tierra (rodaje, estacionamiento) la fila no se resalta aunque las luces estén apagadas.
- Con las luces encendidas no hay ningún aviso en descenso, aproximación ni aterrizaje.
- Si no hay simulador conectado, el panel no inventa ningún aviso.
