# Novedades de vmsOpenACARS — versión 1.0.6

**En una frase:** un avión liviano ya no se juzga con el criterio de un jet. La aproximación
estabilizada se mide a la altura que corresponde a tu avión.

---

## Qué cambia

La compuerta de aproximación estabilizada estaba **fija en 1.000 ft** para todo el mundo, y el alabeo
máximo en **7°**. Eso es el criterio de la aviación comercial por instrumentos, y está bien para un
jet; en un bimotor ligero en un circuito visual castigaba maniobras normales.

Ahora depende de la clase de avión:

| Tu avión | Se evalúa a | Alabeo máximo |
|---|---|---|
| **Jet** | 1.000 ft | 15° (sin cambios) |
| **Turbohélice** | **500 ft** | **20°** |
| **Pistón / helicóptero** | **500 ft** | **30°** |

**500 ft** es la compuerta real de la aproximación estabilizada en condiciones visuales (AC 120-71B);
**30°** es el alabeo máximo que admite esa misma referencia. El jet se queda exactamente como estaba:
ahí el criterio sí es el suyo.

## Por qué

Un piloto preguntó por qué su vuelo en **BE58** (SKLC → SKSM) había sido sancionado por aproximación
desestabilizada. La respuesta era incómoda: se le estaba midiendo con la regla de un 777.

## Qué tienes que hacer

**Nada.** Actualiza y sigue volando. Si vuelas avión ligero, a partir de ahora la evaluación llega
**antes** —a 500 ft, cuando aún puedes corregir— y tu alabeo en los virajes del circuito deja de
contar como inestabilidad.

---

## Lo demás, igual

- El `OFP MISMATCH` del 777F quedó arreglado en la 1.0.4.
- El actualizador funciona desde la 1.0.5 (antes el cliente se quedaba abierto con «Colección
  modificada» y no llegaba a copiar).
- Si vienes de CrewSystem: crea tu contraseña en https://vholar.co/login antes de entrar.