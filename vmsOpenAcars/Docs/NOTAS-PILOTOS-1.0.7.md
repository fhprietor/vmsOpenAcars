# Novedades de vmsOpenACARS — versión 1.0.7

**En una frase:** encender motores sin el beacon ahora cuesta 5 puntos, como debe ser. Y seguir en
*hotel mode*, liberar la hélice o llevar el beacon apagado tiene reglas claras.

---

## Qué estaba mal

Un piloto reportó que «si enciendo el motor sin las beacon ni las nav no penaliza». Tenía razón, y era
un fallo del cliente por partida doble: las luces solo se revisaban **en el aire** —cuando el beacon ya
no sirve de nada— y el chequeo que existía miraba el **instante** del arranque, que se perdía si los
motores ya estaban en marcha al empezar el vuelo (el caso «pre-arrancado»).

## Cómo queda

| Situación | ¿Penaliza? |
|---|---|
| Motor en marcha en tierra, **beacon apagado** | **Sí, 5 puntos** |
| Motor en marcha en tierra, beacon encendido | No |
| Aparcado, motores apagados | No |
| **Hotel mode** (freno de hélice puesto), beacon apagado | **No**: el motor gira sin hélices |
| **Liberar la hélice** con el motor en marcha, beacon apagado | **Sí, 5 puntos**: las hélices giran |
| Aeronave con switch único beacon/strobe (DH8D) con strobes on | No: el beacon se apaga por hardware |

El aviso sale en el registro y en pantalla: **BEACON apagado con el motor en marcha**. Se cobra **una
vez** por maniobra; si lo enciendes y lo vuelves a apagar, cuenta otra vez.

## Qué tienes que hacer

**Nada.** Actualiza y enciende el beacon **antes** de arrancar. El criterio de luces tiene un techo de
10 puntos, así que una maniobra no te puede costar más que eso.

---

## Lo demás, igual

- La aproximación estabilizada por clase de avión (1.0.6).
- El actualizador funciona desde la 1.0.5.
- Si vienes de CrewSystem: crea tu contraseña en https://vholar.co/login antes de entrar.