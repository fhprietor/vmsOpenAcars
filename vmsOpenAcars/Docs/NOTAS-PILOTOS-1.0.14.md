# Novedades de vmsOpenACARS — versión 1.0.14

**En una frase:** los botones que esperan al servidor ya avisan de que están trabajando.

---

## Qué cambia

Con el servidor lento, pulsar un botón y no ver nada se siente igual que un cliente colgado. Ahora,
mientras esperan, el cursor pasa a reloj, el botón se deshabilita y el estado dice qué está haciendo:

| Botón | Lo que verás |
|---|---|
| **ENTRAR** | cursor de espera mientras autentica |
| **DESPACHO** | «Comprobando PIREPs abiertos…» |
| **INICIAR** | «Iniciando vuelo…» (la espera más larga: prefile + conexión) |
| **OBTENER OFP** | cursor de espera mientras descarga el PDF |

El botón deshabilitado no es cosmético: impide pulsar dos veces la misma petición.

---

## Y dos documentos nuevos

- **`GUIA-PILOTOS-NO-GO-Y-TECLOG.md`**: qué es un avión no despachable, cómo se ve en el planificador,
  y cómo reportar un defecto con `TECLOG`.
- **`RESPUESTA-A-VHOLAR-TECHLOG.md`**: la respuesta al contrato de TechLog, con la verificación contra
  el servicio real.

---

## Lo demás, igual

- **TechLog** completo: estado del avión, `TECLOG` para reportar y un avión NO-GO no carga el OFP (1.0.12
  y 1.0.13).
- La reserva lleva `aircraft_id`: no puede haber reservas sin avión.
- Las luces de un despegue que no ocurrió se devuelven (1.0.11).
- Si vienes de CrewSystem: crea tu contraseña en https://vholar.co/login antes de entrar.