# Novedades de vmsOpenACARS — versión 1.0.13

**En una frase:** el estado del avión se lee entero y completo, y los botones avisan cuando están
trabajando.

---

## Lo que se arregla

**El estado del avión no se veía en la lista.** Al seleccionar HK6247, la fila decía solo
`HK6247 (A21N)`; el estado se consultaba y bloqueaba el OFP, pero no se pintaba. Ahora la fila lo
lleva:

```
HK6247 (A21N)   🔴 NO DESPACHABLE
```

**El motivo se cortaba.** La línea de estado tenía alto de una sola línea, así que
«NO DESPACHABLE — Avería de prueba para integración vmsOpenACars» se quedaba en «…para». Ahora ocupa
dos líneas y se lee entero.

**Los botones no daban señal de estar trabajando.** Con el servidor lento, pulsar y no ver nada se
siente igual que un cliente colgado. Ahora, mientras esperan: el cursor pasa a reloj, el botón se
deshabilita y el estado dice qué está haciendo. Aplicado a la consulta del estado del avión y a
**OBTENER OFP**; el resto de botones de la barra lo tendrá en la próxima.

---

## Lo demás, igual

- **TechLog**: estado del avión en el planificador, `TECLOG` para reportar un defecto, y un avión
  NO-GO no carga el OFP (1.0.12).
- La reserva lleva `aircraft_id` (1.0.12): no puede haber reservas sin avión.
- Las luces de un despegue que no ocurrió se devuelven (1.0.11).
- Si vienes de CrewSystem: crea tu contraseña en https://vholar.co/login antes de entrar.