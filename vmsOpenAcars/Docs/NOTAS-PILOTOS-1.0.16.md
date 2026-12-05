# Notas para los pilotos — v1.0.16

**Fecha:** 05/12/2026

Esta versión trae un cambio de fondo: **la puntuación del vuelo puede venir del servidor**. No cambia
nada por sí sola, pero conviene saber cómo funciona.

---

## Qué cambia

Hasta ahora los umbrales de la nota (el Landing Rate, el G, el descenso, la zona de toque…) estaban
**dentro del ACARS**: cambiar uno costaba una versión nueva y que todos actualizaran.

Desde la 1.0.16 el ACARS **pregunta esos valores al servidor** al cargar el plan de vuelo, antes de
prefilar. Si el servidor los publica, se usan los del servidor; si no, los de siempre.

**En esta versión el interruptor viene APAGADO**, así que el comportamiento es idéntico al de la 1.0.15.

## Lo que NO cambia

- **Los criterios son los mismos diecisiete.** No hay penalizaciones nuevas ni se quita ninguna.
- **La nota se calcula igual**: 100 menos las deducciones, más el bonus de motor único.
- **El vuelo se envía igual.** No hay que hacer nada distinto en cabina.
- **La revisión de los parámetros va en el PIREP**: verás en el `notes` algo como
  `| Parámetros 2026-12-05.2`. Sirve para que, si un día la nota no cuadra, se pueda saber con qué
  tabla se puntuó.

## Lo que verás en el registro

Si el interruptor está encendido, al cargar el plan sale una línea:

```
✅ parámetros del ACARS 2026-12-05.2 (17 criterios)
```

Y si el servidor no contesta, o manda algo que no se puede aplicar:

```
⚠️ parámetros: rechazados (revision X) — … · se usan los de compilación
```

En los dos casos **el vuelo sigue**. Nunca se queda sin puntuar por esto.

## Lo que hay que saber de verdad

**Una nota puede cambiar sin que actualices el ACARS.** Es la consecuencia de que los valores estén en el
servidor: si Operaciones ajusta un umbral, se aplica en el siguiente vuelo de todo el mundo. Ya pasó con
el Landing Rate el 05/12/2026 (de `≤300 → 0`).

Cuando eso ocurra, se avisará. Y si ves una nota que no entiendes, **el primer sitio donde mirar es el
`notes` del PIREP**: dice con qué revisión de parámetros se puntuó.

## Cómo encenderlo (solo si te lo piden)

En `vmsOpenACars.exe.config`, dentro de `<appSettings>`:

```xml
<add key="acars_parameters_enabled" value="true" />
```

Sin eso, la 1.0.16 se comporta como la 1.0.15. **No lo cambies si la aerolínea no te lo ha pedido.**