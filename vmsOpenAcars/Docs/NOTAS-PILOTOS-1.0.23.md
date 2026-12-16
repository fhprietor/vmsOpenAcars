# vmsOpenACARS 1.0.23

Las líneas de flaps ya dicen el detente del avión —`1`, `5`, `15`, `20`, `25`, `30` en el 777— y no el
porcentaje del mando; además deja de perderse el último paso, `25 → 30`.

## Lo que hay que saber

- **El registro y el aterrizaje hablan como el panel.** En un 777F el ACARS escribía
  `Flaps: 33% → 50%` donde la palanca marca `5 → 15`; ahora escribe `5 → 15`. El `notes` del PIREP
  dice `FLAPS 30` y no `FLAPS 100%`.
- **Ya no falta el 25 → 30.** La banda que agrupaba los cambios metía 83% y 100% en el mismo cajón y
  la transición no se anunciaba; se separan (y el 737 gana también su 30 → 40).
- **Si el simulador no publica el tipo**, se deduce del título (`777F`); si no se reconoce, se sigue
  mostrando el porcentaje, sin inventar un detente.
- **No cambia la nota ni el scoring**; solo lo que se lee.