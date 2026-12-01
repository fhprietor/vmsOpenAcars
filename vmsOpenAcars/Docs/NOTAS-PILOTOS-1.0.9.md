# Novedades de vmsOpenACARS — versión 1.0.9

**En una frase:** el ACARS ya no rechaza un OFP correcto porque SimBrief y la aerolínea escriban el
mismo avión de dos formas distintas.

---

## El problema, con el caso real

Un piloto vuela un **MD-11 carguero**. La aerolínea lo tiene dado de alta como **MD11F**; SimBrief lo
publica como **MD11**. El plan era el correcto, pero el ACARS lo rechazaba con «OFP MISMATCH» y no
dejaba empezar el vuelo.

Es la segunda vez que pasa: con el **777F** ocurría lo mismo, porque SimBrief publica `B77L` (su
designador ICAO) mientras la flota decía `B77F`.

**La causa no era el avión: era la forma de escribir el nombre.** Un mismo avión puede llegar escrito
como `MD11`, `MD11F` o `MD-11F`, y hasta SimBrief usa un código propio para el subtipo de carga
(`MD1F`). Ninguno de esos es «el equivocado»: son notaciones distintas.

## Qué cambia

La comprobación ahora **entiende la notación**: ignora guiones y espacios, y trata la **`F` final como
lo que es, una marca de carga**. Así `MD11F`, `MD-11F` y `MD11` son el mismo avión, y lo mismo con
`B77F` y `B77L`.

**Y no se ha vuelto permisiva**: un **B777-300ER (`B77W`)** contra un plan de **777F/200LR** sigue
avisando, porque no es el mismo avión. Eso está fijado con una prueba para que no se pierda en el
futuro.

## Si vuelve a pasar

El aviso ahora **dice los dos lados** en el registro:

```
⛔ OFP MISMATCH — licitación: MD11F | OFP: icao_code=MD11, base_type=MD1F, …
```

Con eso se puede saber en un vistazo si es un problema de notación, de tipo o de plan equivocado.

## Nada más cambia

Ni la puntuación, ni los avisos, ni el vuelo. Es una comprobación que estaba rechazando planes
buenos.