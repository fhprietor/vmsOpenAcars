# Novedades de vmsOpenACARS — versión 1.0.8

**En una frase:** el ACARS ya no se puede abrir dos veces, y por el camino se han cerrado tres
formas de perder datos que aparecían justo cuando había dos copias abiertas.

---

## 1. Una sola instancia

Si abres el ACARS con otra copia ya abierta, **la ventana que ya tienes viene al frente** y la nueva
se cierra sola. No hay mensaje de error ni nada que configurar.

Esto importaba más de lo que parece. Con dos copias abiertas:

- **Se mandaban dos PIREP del mismo vuelo.** Las dos leían el simulador, las dos veían el mismo
  aterrizaje y las dos presentaban el informe. Para la aerolínea es un vuelo duplicado.
- **El análisis del aterrizaje se perdía sin avisar**: las dos escribían en el mismo archivo y una
  se quedaba fuera.
- **La configuración podía borrarse**: si una guardaba Ajustes justo cuando la otra arrancaba, la
  que arrancaba podía copiar la plantilla encima de tu configuración y dejarte sin URL ni claves.

Los tres ya no pueden pasar: hay una sola instancia, y aunque algo se solapara, las escrituras de
configuración y de las bases de datos ahora son seguras.

## 2. Lo que no cambia

Nada visible del vuelo: ni puntuación, ni avisos, ni anuncios, ni la tarjeta del aterrizaje. Y
guardar Ajustes sigue reiniciando la aplicación como hasta ahora, con el margen necesario para que
la copia nueva espere a que la vieja termine.

## Una cosa importante

**Esto protege a partir de esta versión.** Si en tu equipo queda una copia antigua del ACARS (por
ejemplo un acceso directo a una carpeta anterior), esa copia **no** conoce la regla y podría seguir
abriéndose a la vez que la nueva. Si alguna vez ves dos ventanas, comprueba que las dos sean 1.0.8.