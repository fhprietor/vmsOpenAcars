# Novedades de vmsOpenACARS — versión 1.0.4

**En una frase:** si tu plan de SimBrief te avisaba de que el avión no coincidía y el avión era el
correcto, esto lo arregla.

---

## El aviso que te bloqueaba el vuelo

Al cargar un OFP podía salir:

```
OFP MISMATCH
The fetched OFP does not match the selected flight/aircraft.
Expected: SKBO → KMIA (B77F)
Got:      SKBO → KMIA (B77L)
```

Y era el **mismo avión**. El **777F** comparte el código de tipo de la OACI con el 777-200LR, así que
SimBrief escribe **`B77L`** en un campo, mientras que en los otros tres dice **`B77F`**, que es el
nombre con el que tu aerolínea lo licita. El ACARS miraba solo el primero.

Ahora los mira **todos**, y el aviso sigue saltando cuando de verdad hay un avión distinto: un
**B77W** (el 777-300ER) no es un 777F y te lo seguirá diciendo.

## Qué tienes que hacer

**Nada.** Actualiza el ACARS con el actualizador de siempre, abre el mismo plan y vuelve a cargarlo.
Tu configuración y tu acceso no se tocan.

---

## Lo demás, igual que en la 1.0.3

- El cliente usa la clave que te da el inicio de sesión (el 401 del primer arranque ya no ocurre).
- La contraseña no se guarda y la clave va cifrada en tu equipo.
- Si vienes de CrewSystem: crea tu contraseña en https://vholar.co/login antes de entrar. Está en la
  [guía de primeros pasos](GUIA-PILOTO-PRIMEROS-PASOS.md).