# Novedades de vmsOpenACARS — versión 1.0.10

**En una frase:** el ACARS deja de descontar −5 puntos por la estabilización de motores leyendo un dato
que no era el N2 —y que en los trimotores fallaba en todos los vuelos—.

---

## El problema, con el caso real

Un piloto voló el **MD-11F** (EIDW→BGSF, 01/12/2026). Al entrar en pista el ACARS descontó **−5
puntos** por «Estabilización de Motores», y el registro solo decía `[sin estabilizar]`, sin un número.
En el panel, el motor 2 se veía en amarillo.

La causa no era el avión ni el piloto: el cliente leía el N2 en una dirección de FSUIPC **que no es el
N2** (es el consumo de combustible del motor 3). En un bimotor esa dirección vale 0 y el criterio se
omitía en silencio; **en un trimotor el motor 3 sí existe**, y el criterio se evaluaba con basura: en
ese vuelo el N2 guardado va de **65.515 % a 13.025.521 %**, y el del motor 2 siempre 0.

## Qué cambia

- El N2 se lee de donde está de verdad (el bloque de cada motor). Con eso el criterio mide lo que dice
  medir.
- Si un motor no publica su N2 —o su aceite—, **se omite solo para ese motor**. Antes, el que no
  publicaba quedaba sancionado por el dato del otro.
- La línea de la entrada en pista **dice las cifras y el umbral**:

```
Motor: ENG1 idle 1174s [STAB ✓ N2 59% · OIL 62°C/45PSI]  ENG2 idle 1099s [N2 0% < 58%]  OAT 15°C
⚠️ MOTORES NO ESTABILIZADOS al entrar en pista (ENG2 N2 0% < 58%) — −5 pts
```

## Lo que hay que saber

- **Los PIREP ya enviados no cambian**: conservan sus puntos.
- **El umbral del 58 % no se ha tocado.** Ahora que el dato es real se podrá comprobar en vuelo si es
  el número correcto; si tu avión marca un N2 de ralentí por debajo, mándanos esa línea del registro.
- El panel de motores sigue coloreando el N1 con el veredicto de N2/aceite; lo que cambia es que ese
  veredicto ya es una medida.
