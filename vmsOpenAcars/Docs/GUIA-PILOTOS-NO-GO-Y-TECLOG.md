# Aviones NO-GO y el reporte de defectos (TECLOG)

**Para pilotos.** Dos cosas que ahora hace el cliente y conviene entender antes de sentarse a volar.

---

## 1. Un avión puede no estar despachable

El avión de la aerolínea lleva su **tech log**: horas, ciclos, defectos abiertos y vencimientos de
mantenimiento. Con eso el servidor sabe si se puede volar. Cuando **no** se puede, el avión está
**NO-GO**.

**Dónde lo ves**: en el planificador, al elegir la aeronave, junto a su matrícula.

```
HK6247 (A21N)   🔴 NO DESPACHABLE
```

Y debajo, en la línea de estado, **el motivo**: «Tren de aterrizaje fuera de servicio», «Avería de
prueba para integración»… Ese motivo es el que pone mantenimiento.

| Lo que ves | Qué significa | Qué puedes hacer |
|---|---|---|
| 🟢 **Despachable** | Todo en regla | Volar |
| 🟡 **Con avisos** | Se puede volar, pero conviene saberlo | Volar leyendo el aviso |
| 🔴 **No despachable** | Hay un defecto abierto que lo impide | Elegir otro avión, o pedir un override al staff |

**Qué pasa si es rojo**: `SIMBRIEF` y `OBTENER OFP` se quedan **deshabilitados**, para que no
planifiques un vuelo que no vas a poder presentar. El aviso te lo dice antes de perder el tiempo.

**Importante**: el cliente **no te bloquea el vuelo**. La decisión es del **servidor**, que rechaza
la reserva o el prefile si el avión no está despachable. Lo que hace el cliente es avisarte antes, no
ponerte una puerta.

> Si el estado te parece equivocado —un defecto que ya se cerró, un avión que sí vuela—, manda al
> staff el **avión**, el **PIREP** y el mensaje que te dio el cliente. Con eso lo revisan.

---

## 2. Reportar un defecto: la tecla TECLOG

Cuando veas algo raro —rodando, en cabina, en vuelo— puedes reportarlo **desde el cliente**, con la
tecla **TECLOG** de la barra principal. Se abre un formulario con tres campos:

| Campo | Qué poner |
|---|---|
| **Sistema (ATA)** | El capítulo afectado, 2–8 caracteres. **Si no lo sabes, déjalo vacío**: se envía como `00` |
| **Descripción** | Qué has visto, de 10 a 1.000 caracteres. Cuanto más concreto, mejor |
| **NO-GO** | Marca solo si crees que **el avión no debe volar** |

**Un reporte normal** queda **pendiente** para que mantenimiento lo revise. No bloquea nada.

**Un reporte NO-GO** abre una entrada **inmediata**, **bloquea el despacho del avión** y avisa al staff
por Discord. Por eso el cliente te pide **confirmación aparte**: es la única acción del cliente que
deja el avión en tierra, y no puede ser un clic distraído.

**Tres cosas más que conviene saber**:

- Hay un límite de **3 reportes al día**.
- Si el envío falla, **el texto no se pierde** y se te avisa de que **puede que el reporte ya esté
  creado**. Antes de reenviar, mira el estado del avión: si la entrada aparece, no lo mandes otra vez.
- El reporte va **asociado al avión del plan**. Sin plan cargado, la tecla te lo dice y no abre el
  formulario.

---

## En una línea

**Mira el estado del avión antes de planificar; si algo se rompe, repórtalo con `TECLOG` y, si de
verdad no debe volar, márcalo NO-GO.**
