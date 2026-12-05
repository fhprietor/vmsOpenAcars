# Notas para los pilotos — v1.0.17

**Fecha:** 05/12/2026

Versión para la **prueba de los parámetros del servidor**. No cambia nada para nadie más.

---

## Para el piloto de la prueba (id 41)

No tienes que tocar ningún fichero. Al cargar el plan de vuelo, el ACARS se conecta al servidor y trae
la tabla de puntuación. En el registro verás, al cargar el plan:

```
🧪 parámetros del ACARS: prueba piloto (id 41)
✅ parámetros del ACARS 2026-12-05.2 (17 criterios)
```

y al presentar el PIREP, en el `notes`, una línea así:

```
| Parámetros 2026-12-05.2
```

Eso último es lo que demuestra que el vuelo se puntuó con la tabla del servidor.

### Qué hace falta que compruebes

1. Que las **dos líneas del registro** salgan al cargar el plan de vuelo.
2. Que la **nota del vuelo sea la misma** que habrías sacado antes. La tabla publicada coincide en
   valores con la del cliente, así que **no debe cambiar nada**. Si cambia, es un error mío y quiero
   saberlo.
3. Que el `notes` del PIREP lleve `| Parámetros …`.

Si algo de eso no sale, o si aparece un aviso `⚠️ parámetros: rechazados …`, dime el texto exacto.

## Para todos los demás

Esta versión es la 1.0.16 más ese interruptor. **Si no eres el piloto 41, tu puntuación no cambia**: el
ACARS no consulta nada y se comporta igual que antes.

## Lo que hay que saber

- La puntuación puede venir del servidor: si Operaciones cambia un umbral, se aplica sin que actualices
  el ACARS. La revisión con la que se puntuó queda escrita en el PIREP.
- Si el servidor no contesta, o manda algo que el cliente no puede aplicar, **el vuelo sigue** y se
  puntúa con los valores de siempre. Nunca te quedas sin nota por esto.