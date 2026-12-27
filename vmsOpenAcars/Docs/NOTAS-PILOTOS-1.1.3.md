# vmsOpenACARS 1.1.3

Corrige la marca de espacio aéreo restringido en el vuelo real VHR5555 (SKCG→SKCC, 26/12/2026,
PIREP `NnBoVyqDoQrenRwO`): la STAR DIMI2F nace dentro de SKR50 y volarla a los mínimos de la carta
marcaba el PIREP como incursión en zona restringida.

## Lo que cambia

- **Dentro del corredor del procedimiento planificado ya no se marca el PIREP.** Si la entrada en una
  zona restringida o prohibida ocurre a ≤ 5 NM del SID o de la STAR de tu navlog —el procedimiento que
  presentaste—, el ACARS sigue avisando en pantalla y en el registro, pero no marca el vuelo para
  revisión. Fuera del corredor se marca igual que antes. Sin plan o sin procedimiento, no se excusa
  nada.
- **Por qué no era un error tuyo ni de NavData.** SKR50 es GND–18.000 ft y su polígono es el del AIP
  (lo confirmamos contra la carta reglamentaria de Aerocivil y la lista DoD). La STAR DIMI2F empieza en
  DIMIL, 7,7 NM dentro de la zona, con mínimos de 13.000 ft en DIMIL, 10.000 en CC805, 8.000 en CC804
  y 6.000 en CC803, así que cumplirla obliga a bajar de 18.000 ft dentro de SKR50. Pasaste DIMIL a
  14.993 ft y CC805 a 10.611: en o por encima de los mínimos. La autorización es de ATC y el ACARS no
  la ve.
- **El aviso de ruta del prefile ahora también tiene en cuenta el corredor** (lo acordamos con
  phpVMS, respuesta 33): si el cruce cae dentro de tu procedimiento planificado, se registra como
  informativo y ya no sale la ventana de «RUTA REVISADA» ni se manda `route_ack`. Fuera del corredor,
  el aviso de siempre.
- **No cambia la puntuación**: los 17 criterios no incluyen espacio aéreo.

## Lo que hay que saber

- El PIREP de VHR5555 ya presentado no se modifica (la marca estaba en sus datos); esta versión solo
  evita que se repita en vuelos futuros.
- La regla es geométrica: si te sales del corredor de la STAR o del SID (más de 5 NM) y entras en una
  zona restringida, se sigue marcando.
