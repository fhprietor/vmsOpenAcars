# Novedades de vmsOpenACARS — versión 1.0.12

**En una frase:** el planificador te dice si el avión que vas a volar se puede despachar, y puedes
reportar un defecto desde el propio cliente.

---

## El avión, antes de subir

Al elegir la aeronave en el planificador, junto a su matrícula aparece su estado:

```
HK6247 (A21N)   🔴 NO DESPACHABLE
```

Y en la línea de estado, el motivo completo. Los tres estados:

| Qué ves | Qué significa |
|---|---|
| 🟢 Despachable | Todo en regla |
| 🟡 Con avisos | Se puede volar, pero conviene saberlo (por ejemplo, neumáticos degradados) |
| 🔴 No despachable | Hay un defecto abierto que lo impide, con su motivo |

Si es rojo, el aviso te dice además si **puedes pedir un override al staff**.

**Un avión rojo tampoco carga el OFP**: el botón queda deshabilitado, para que no te sientes a planificar
un vuelo que no vas a poder presentar.

**El cliente no te bloquea el vuelo**: la decisión es del servidor, que rechazará el vuelo si no se
puede. Esto es para que lo sepas antes, no para ponerte una puerta.

## Reportar un defecto

Con la tecla **TECLOG** de la barra, una vez cargado el plan. Con el sistema (ATA), la descripción y una
casilla **NO-GO**:

- Un reporte normal queda **pendiente** para mantenimiento.
- **NO-GO pide confirmación aparte**, porque abre una entrada inmediata, **bloquea el avión** y avisa
  al staff. No es un clic distraído.
- Hay un límite de **3 reportes al día**. Si el envío falla, el texto no se pierde y se te avisa de que
  **puede que el reporte ya esté creado**: mira el estado del avión antes de reintentar.

## Y una reserva, un avión

El cliente reservaba el vuelo **sin** aeronave, y phpVMS creaba una «reserva fantasma». Desde ahora la
reserva lleva **el avión que elegiste**, y no se reserva sin él. Es lo que ha permitido que un avión
NO-GO dejara de colarse.

---

## Lo demás, igual

- Las luces de un despegue que no ocurrió se devuelven (1.0.11).
- El N2 real de los motores (1.0.10), la aproximación por clase de avión (1.0.6) y el beacon en tierra
  (1.0.7).
- Si vienes de CrewSystem: crea tu contraseña en https://vholar.co/login antes de entrar.