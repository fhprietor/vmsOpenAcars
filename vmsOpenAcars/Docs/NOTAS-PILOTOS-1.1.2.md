# vmsOpenACARS 1.1.2

Corrige cuatro avisos de la guía de rodaje (RAAS) que oíste en el vuelo real VHR4908 (SKBO→SKCG,
20/12/2026) rodando por N hasta la 14L: el «aproximando pista 14L» falso antes de cruzar A, el «gire a
la izquierda» hacia A3 —que está a la derecha—, el hold-short de A3 que no se anunciaba hasta
sobrepasarlo y el «fuera de ruta, vuelve a K» cuando el ATC te mandó a N.

## Lo que cambia

- **El aviso de punto de espera solo sale para la calle por la que vas.** El punto de espera `D` de la
  14L (a 1,4 km del umbral) entraba en el cono de morro de 45° a 147 m mientras rodabas por N hacia
  cruzar A, y anunciaba «aproximando pista 14L» sin que fueras a tomar esa calle. Ahora el punto tiene
  que estar en tu calle activa (o a ≤ 45 m de su eje); la llegada real por V al punto K1 de la 14R
  sigue avisando, porque V toca el nodo.
- **Lado del giro correcto.** El tramo de A que llega al cruce con A3 está guardado hacia el sureste y
  el avión sube al noroeste; el rumbo se toma ahora en el sentido de la marcha, así que A3 se anuncia
  a la derecha.
- **El hold-short se anuncia antes de llegar y no se calla por un nodo de la misma pista.** La banda
  «aproximando» (150 m) se guarda por punto de espera (lat,lon), no por pista: el nodo D ya no gasta
  la del nodo del umbral A3. Ojo: con el avión parado (GS < 2 kt) no se anuncia, y el «espera antes
  de pista» final es a 40 m; si te paras a 87 m del punto como en VHR4908, oirás el «aproximando» y
  el «espera» solo al reanudar la marcha.
- **Fuera de ruta nombra la calle que toca, no la primera del plan.** Con el plan `K P A A3` y el
  ATC mandándote a N, el aviso decía «vuelve a K» (la salida, a más de 600 m); ahora dice «vuelve a
  A», la siguiente del plan (el cruce N/A a 340 m). Si la guía no sabe por dónde ibas, mantiene la
  primera del plan como antes.
- **No cambia el scoring.** El PIREP de VHR4908 ya presentado no se modifica.

Si quieres confirmar el comportamiento en tu próximo rodaje, fíjate en que no aparece «aproximando
pista» mientras vas por una calle que no lleva al punto de espera, que el giro dice el lado correcto y
que un desvío por instrucción de ATC te manda a la calle siguiente del plan, no a la salida.
