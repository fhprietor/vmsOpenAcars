# Documentación de FDA-ACARS

> **Marca:** la aplicación se presenta como **FDA-ACARS**. El nombre técnico (`vmsOpenAcars`/`vmsOpenACars`) se conserva para el repo, la solución, namespaces, ejecutable/config, AppData, `source_name`, `User-Agent` y cifrado NavData (ver `CHANGELOG.md` 1.1.0).

Los archivos **`.md` son la única fuente de verdad**. No se guardan artefactos generados
(PDF, HTML, PNG, JPEG) en el repositorio: pesaban ~12,5 MB, se quedaban desactualizados en
silencio y llegaron a publicarse versiones con 5 releases de retraso.

| Documento | Para quién | Contenido |
|---|---|---|
| `BRIEFING.md` | **Pilotos** | Guía de usuario: configuración, flujo de vuelo, scoring, mapa, LOGBOOK |
| `PRIMEROS_PASOS.md` | **Pilotos nuevos** | Alta en phpVMS, API key, descarga e instalación |
| `NOTAS-PILOTOS-1.1.6.md` | **Pilotos** | El AGL del panel Flight Information avisa de las landing lights apagadas: ámbar al acercarse a 10.000 ft en descenso (como el aviso del OSD), rojo al cobrar la penalización por debajo de 9.500 ft, verde normal con luces encendidas y ámbar en crucero mientras las apagas |
| `NOTAS-PILOTOS-1.1.5.md` | **Pilotos** | Panel de vuelo con indicadores analógicos (arcos de motor, cintas, barra de combustible, escala de flaps por avión) y tarjeta superior con ruta, OFP, fase y viento/OAT/ISA; ventana ajustada a pantallas de 768 px |
| `NOTAS-PILOTOS-1.1.4.md` | **Pilotos** | Los avisos de la aerolínea (company NOTAMs) se muestran al arrancar y quedan registrados completos en la pantalla del log; sin conexión se reutiliza la última copia y se descartan los caducados |
| `NOTAS-PILOTOS-1.1.3.md` | **Pilotos** | La entrada en una zona restringida dentro del corredor del procedimiento planificado (SID/STAR del navlog, ≤ 5 NM) avisa pero no marca el PIREP para revisión (VHR5555, SKCC) |
| `NOTAS-PILOTOS-1.1.2.md` | **Pilotos** | Guía de rodaje: hold-short solo en la calle activa, lado del giro correcto, banda por punto de espera y «fuera de ruta» a la calle siguiente del plan (VHR4908, SKBO) |
| `NOTAS-PILOTOS-1.1.1.md` | **Pilotos** | Aproximación circular (compuerta 400 ft, sin velocidad ni descenso, alabeo 30°) y proxy móvil opcional para la app Android **FDA-ACARS Mobile** |
| `NOTAS-PILOTOS-1.1.0.md` | **Pilotos** | La aplicación pasa a mostrarse como **FDA-ACARS** en pantallas, registros y mensajes; el nombre técnico y la configuración se conservan |
| `NOTAS-PILOTOS-1.0.24.md` | **Pilotos** | Flaps por el detente real (`0x0BFC`), spoilers de alabeo sin `DEPLOYED` y STD por altitud de presión; corrige falsos positivos de VHR640 |
| `NOTAS-PILOTOS-1.0.23.md` | **Pilotos** | Los flaps se muestran por el **detente del avión** (`1/5/15/20/25/30` en el 777) y no por el porcentaje del mando; el cambio 25→30 deja de perderse |
| `NOTAS-PILOTOS-1.0.22.md` | **Pilotos** | La validación de posición toma las coordenadas del aeropuerto de **NavData** (con phpVMS de respaldo): se acaba el falso `YOU SHOULD BE AT ...` cuando la ficha de phpVMS está desactualizada (caso SVTM) |
| `NOTAS-PILOTOS-1.0.21.md` | **Pilotos** | Cada línea del registro viaja con su **fase** y la **política de puntuación** del vuelo queda escrita en el PIREP. Nada cambia en la nota |
| `NOTAS-PILOTOS-1.0.20.md` | **Pilotos** | Un fallo que podía **impedir empezar el vuelo** cuando el servidor contestaba con una respuesta vacía (ya no cuesta un vuelo), los parámetros recibidos se ven en el registro y el tope del **QNH** baja a 5 |
| `NOTAS-PILOTOS-1.0.19.md` | **Pilotos** | Vuelven los 5 puntos que cobraba **cualquier vuelo limpio** por luces, el **QNH** vuelve a costar cuando toca, y puntualidad/presión estándar/IVAO/mínimos leen ya su política del servidor |
| `NOTAS-PILOTOS-1.0.18.md` | **Pilotos** | **Los parámetros del servidor son la política de todos** (se retira la beta por piloto), vuelven los 5 puntos que cobraba el falso «descenso excesivo» y el análisis del aterrizaje vuelve a recibir la pista |
| `NOTAS-PILOTOS-1.0.7.md` | **Pilotos** | **Beacon con motor en marcha**: arrancar sin beacon ahora penaliza 5 puntos (antes el chequeo solo corría en el aire). Incluye la tabla con hotel mode, liberación de hélice y switch compartido |
| `NOTAS-PILOTOS-1.0.8.md` | **Pilotos** | Una sola instancia del ACARS (la segunda trae al frente la que ya está) y escrituras seguras de configuración y bases de datos |
| `NOTAS-PILOTOS-1.0.9.md` | **Pilotos** | El OFP de un carguero se acepta aunque SimBrief y la flota lo escriban distinto (`MD11F`/`MD11`, `B77F`/`B77L`), y un rechazo dice ahora los dos códigos |
| `NOTAS-PILOTOS-1.0.17.md` | **Pilotos** | Beta por piloto: el 41 prueba los parámetros del servidor sin tocar el `.config` |
| `NOTAS-PILOTOS-1.0.16.md` | **Pilotos** | La puntuación puede venir del servidor: qué cambia, qué no, y cómo se enciende |
| `NOTAS-PILOTOS-1.0.15.md` | **Pilotos** | **Landing Rate**: de 0 a −300 fpm sin deducción, y las tasas positivas puntúan 0 |
| `NOTAS-PILOTOS-1.0.14.md` | **Pilotos** | Los cuatro botones que esperan al servidor ya avisan (cursor, botón deshabilitado y mensaje) |
| `NOTAS-PILOTOS-1.0.13.md` | **Pilotos** | El estado del avión **en la fila** (faltaba `FormattingEnabled`), el motivo sin cortar y los botones que avisan mientras trabajan |
| `NOTAS-PILOTOS-1.0.12.md` | **Pilotos** | **TechLog**: el estado de aeronavegabilidad junto a la matrícula en el planificador (🟢🟡🔴 con motivo), el formulario de reporte con NO-GO y el `bid` que ya lleva `aircraft_id` |
| `NOTAS-PILOTOS-1.0.11.md` | **Pilotos** | **Luces de un despegue que no ocurrió**: si la fase revierte a TAXI OUT, se devuelven las infracciones de luces y el despegue real se reevalúa. Caso del 777F en Bogotá |
| `NOTAS-PILOTOS-1.0.10.md` | **Pilotos** | **La estabilización de motores leía un dato que no era el N2**: en el MD-11F descontaba −5 en cada vuelo con el motor 2 en amarillo. Ahora el N2 es una medida, cada motor se juzga con su propio dato y el registro escribe la cifra y el umbral |
| `NOTAS-PILOTOS-1.0.6.md` | **Pilotos** | **La aproximación estabilizada, por clase de avión**: compuerta a 500 ft y alabeo 30° en aviones ligeros, 1.000 ft y 15° en jets. Explica el caso del BE58 sancionado con la regla de un 777 |
| `NOTAS-PILOTOS-1.0.5.md` | **Pilotos** | **El actualizador ya actualiza**: `Application.Exit()` en el camino de actualización lanzaba «Colección modificada», el cliente se quedaba abierto y el Updater no podía copiar. Incluye la instrucción de actualizar una vez a mano |
| `NOTAS-PILOTOS-1.0.4.md` | **Pilotos** | **El `OFP MISMATCH` con el avión correcto**: la licitación pedía B77F y el OFP publica ese 777F como B77L en `icao_code` y B77F en su familia. Se explica el falso aviso y que ahora se aceptan los cuatro identificadores |
| `NOTAS-PILOTOS-1.0.3.md` | **Pilotos** | **El 401 del primer arranque**: el cliente mandaba al servidor el marcador `your_phpvms_apikey` porque leía la clave del `.config` en vez de la guardada por el login. Se explica qué pasaba y que no hay que tocar nada |
| `NOTAS-PILOTOS-1.0.2.md` | **Pilotos** | **El error al guardar era el reinicio**, no el guardado: se explica qué pasaba y que el acceso se guarda **por usuario**, así que reinstalar en otra carpeta no vuelve a pedir el login |
| `NOTAS-PILOTOS-1.0.1.md` | **Pilotos** | **Guardar Ajustes vuelve a funcionar** (el «Colección modificada» de la 1.0.0 y los comentarios que se perdían), la ventana de login arreglada (el `SALIR` cortado y los errores debajo de los botones) y el marcador de SimBrief |
| `NOTAS-PILOTOS-1.0.0.md` | **Pilotos** | **El cliente sale de beta**: no cambia nada de lo que haces —mismos avisos, misma puntuación, mismo actualizador—, y qué hay detrás de la 1.0.0: por qué se saltan la 0.9.82–0.9.99, qué respalda la declaración y qué notarás si vienes de antes de la 0.9.80 |
| `PRESENTACION-PILOTOS.md` | **Pilotos** | **Presentación para pilotos nuevos** (no es un changelog): qué hace el ACARS solo, las cuatro piezas que no hace un ACARS normal (traza del flare a 10 Hz, análisis del toque con flaps y corte de potencia, revisión de ruta antes de despegar, RAAS con guía), los 17 criterios de puntuación, la cabina, el mapa y la privacidad |
| `ADMIN-PARAMETROS-PANTALLAS.md` | **VHOLAR / panel** | Las seis pantallas de administración, el catálogo de campos con unidad y rango, lo que hay que impedir y el simulador de nota |
| `CONTRATO-PARAMETROS-ACARS.md` | **VHOLAR / dev** | Contrato del endpoint `/api/acars/parameters`, **en vigor**: forma del JSON, **la magnitud que se pasa a cada banda** (§2.4, lo que faltaba), validación en cliente, caché y degradación. Revisión verificada `2026-12-07.3` |
| `PARAMETROS-ADMINISTRABLES.md` | **Diseño** | Inventario de los parámetros del cliente candidatos a administrarse desde el servidor, por grupos y con su riesgo. Sin código |
| `RESPUESTAS-INDICE.md` | **VHOLAR / dev** | Índice y convención de la serie de respuestas: numeradas, autocontenidas y sin tocar las enviadas |
| `RESPUESTA-VMSOPENACARS-33-COMPANY-NOTAMS.md` | **VHOLAR / dev** | **33** — Company NOTAMs: contrato de la respuesta 34 aceptado e implementado en 1.1.4 (login, endpoint, copia sin conexión y verificación en vivo) |
| `RESPUESTA-PHPVMS-34-COMPANY-NOTAMS-LOGIN.md` | **Equipo de phpVMS** | **34** — Respuesta a nuestra solicitud: `company_notams` en el login exitoso, mismo documento y orden que el endpoint, filtro y audiencia; uso recomendado por el cliente |
| `RESPUESTA-VMSOPENACARS-32-ZONA-RESTRINGIDA-PROCEDIMIENTO.md` | **VHOLAR / dev** | **32** — Zona restringida y procedimiento planificado: la marca de SKR50 en el PIREP `NnBoVyqDoQrenRwO`; SKR50 (GND–18.000 ft) y la STAR DIMI2F se solapan; el ACARS 1.1.3 no marca en vuelo dentro del corredor del SID/STAR (≤ 5 NM); cuatro preguntas |
| `RESPUESTA-VMSOPENACARS-31-APROXIMACION-CIRCULAR.md` | **VHOLAR / dev** | **31** — Aproximación circular: modo circular de la compuerta estabilizada (400 ft, sin velocidad ni descenso, alabeo 30°) y los cinco campos nuevos en `stabilized.params` que tiene que publicar phpVMS |
| `RESPUESTA-PHPVMS-33-ZONA-RESTRINGIDA-PROCEDIMIENTO.md` | **Equipo de phpVMS** | **33** — Respuesta a la 32: `restricted_airspace` manda el PIREP a revisión (PENDING, sin tocar la nota); el PIREP `NnBoVyqDoQrenRwO` ya se aceptó el 26/12 (VHR035); el corredor del prefile se hace en el cliente (aviso informativo, sin `route_ack`); etiqueta `AGL` y ciclo 2612 a NavData |
| `RESPUESTA-PHPVMS-32-PARAMETROS-CIRCULAR.md` | **Equipo de phpVMS** | **32** — Respuesta a la 31: los cinco campos de circular aceptados y publicados en `stabilized` (revisión `2026-12-19.1`, 400 / 30 / 30 / 1500 / 10), con el estado vigente del documento |
| `RESPUESTA-VMSOPENACARS-30-MANTENIMIENTO-AEROPUERTOS.md` | **VHOLAR / dev** | **30** — La tabla de aeropuertos se desactualiza: caso SVTM, propuesta de consulta a NavData **a demanda** y el reporte del ACARS como detector opcional |
| `RESPUESTA-VMSOPENACARS-29-DUMP-ACARS-RUTA.md` | **VHOLAR / dev** | **29** — Ruta materializada verificada (41 puntos, `order` contiguo, idéntica en `/route`) y los dos cambios de la 1.0.21 en producción |
| `RESPUESTA-VMSOPENACARS-28-DUMP-ACARS-CIERRE.md` | **VHOLAR / dev** | **28** — Cierre del hilo del dump: sin cambios en la 30, lo que se comprobará en el primer vuelo prefiliado y los dos pendientes nuestros de la 1.0.21 |
| `RESPUESTA-VMSOPENACARS-27-DUMP-ACARS-REV29.md` | **VHOLAR / dev** | **27** — Revisión 29: fechas en `Z` y ETag verificados; la ruta materializada queda pendiente del primer vuelo; backfill y re-prefile, decididos |
| `RESPUESTA-VMSOPENACARS-26-DUMP-ACARS-REV28.md` | **VHOLAR / dev** | **26** — Revisión 28 del dump verificada: `checkpoint`, `meta.pirep`, tipos y ETag; el `since` sigue en `-05:00`; decisiones sobre `autopilot`, `status` y `route` |
| `RESPUESTA-VMSOPENACARS-25-DUMP-ACARS.md` | **VHOLAR / dev** | **25** — Dump del ACARS de un PIREP: probado en producción con VHR672, lo que difiere del contrato y tres peticiones |
| `RESPUESTA-VMSOPENACARS-23-PARAMETROS-V1.md` | **VHOLAR / dev** | **23** — Parámetros del ACARS v1: estado vigente completo (vigente) |
| `RESPUESTA-A-VHOLAR-PARAMETROS.md` | **VHOLAR / dev** | Respuesta numerada al servidor: las seis decisiones, los valores propuestos y las preguntas abiertas. El API estaba caído, así que sin verificar |
| `RESPUESTA-A-VHOLAR-TECHLOG.md` | **VHOLAR / dev** | Respuesta al contrato de TechLog v1: lo implementado, la verificación contra el servicio real, cuatro hallazgos del cable y dos preguntas |
| `GUIA-PILOTOS-NO-GO-Y-TECLOG.md` | **Pilotos** | Avión no despachable (badge, motivo, OFP bloqueado) y cómo reportar un defecto con `TECLOG`, incluido el NO-GO |
| `GUIA-PILOTO-PRIMEROS-PASOS.md` | **Pilotos** | **Primeros pasos de la 1.0.0**: qué instalar, el **inicio de sesión** (usuario, contraseña y por qué la clave ya no se copia), qué tocar en Ajustes el primer día, el primer vuelo y los cuatro fallos que se resuelven solos |
| `NOTAS-PILOTOS-0.9.25-a-0.9.27.md` | **Pilotos** | La clave de NavData **deja de viajar en el `.config`** (llega en un sobre desde phpVMS), el **combustible en las unidades que espera la web** y la retirada de la URL/clave de NavData del formulario |
| `NOTAS-PILOTOS-0.9.30-a-0.9.33.md` | **Pilotos** | Zona de toma **proporcional a la pista**, la guía de rodaje que se puede apagar, la **meteorología del aterrizaje** en el logbook y el análisis del **flare** (traza fina a 10 Hz, window propia y closeup) |
| `NOTAS-PILOTOS-0.9.34.md` | **Pilotos** | La traza fina del flare **se medía y se tiraba antes de guardarse**: qué falló, qué **no** se vio afectado y qué no se puede recuperar |
| `NOTAS-PILOTOS-0.9.35-a-0.9.36.md` | **Pilotos** | Los **flaps** y el **corte de potencia** en el analisis del aterrizaje (y por que la etiqueta de flaps a veces lleva `~`), y la **cabecera de datos para compartir el grafico del flare** con su boton PNG y el **LTOW** |
| `NOTAS-PILOTOS-0.9.37.md` | **Pilotos** | La traza del flare **ya guarda el tramo de la frenada** (antes caía en `dist = 0`) y mide desde el **mismo umbral** que la toma —496 ft de desfase en la 17 de SKBG, **sin volar todavía**—, y la cadencia real de la traza: **~8 Hz, no 10** |
| `NOTAS-PILOTOS-0.9.43.md` | **Pilotos** | El vuelo que **no se podía enviar** (el falso touch-and-go del rebote en la toma, la fase que se quedaba en el aire y el AGL medido contra el origen) con el **ON BLOCK manual** como salida, por qué el motor único **no dio los +5** (46 % contra el 50 %), y las tres cosas que cobraban o avisaban **sin motivo** (luces de taxi del pushback, tope del pushback y el aviso de otro aeropuerto) |
| `NOTAS-PILOTOS-0.9.44.md` | **Pilotos** | Los **botones** del aviso de confirmación, en tu idioma: estaban escritos a mano en inglés dentro del popup que usa toda la aplicación (el de «¿Salir de la aplicación?» se leía con YES y NO debajo) |
| `NOTAS-PILOTOS-0.9.45.md` | **Pilotos** | Los botones como **teclas encendidas de MCDU** (y por qué hubo que aclarar los colores: de 1,75:1 a 4,29:1 de contraste, por debajo del 4,5:1 que se pide), la **carcasa y las pantallas** del MCDU —que se apagan con `mcdu_look`— y los **28 rótulos** que seguían en inglés con la traducción ya escrita |
| `NOTAS-PILOTOS-0.9.49.md` | **Pilotos** | En X-Plane el tipo de avión se lee del propio avión (no del nombre de la carpeta): el A320neo deja de figurar como A320 y deja de avisar de discrepancia contra tu OFP, qué pasa si el fichero no se puede leer y por qué el aviso de un CEO real sigue apareciendo |
| `NOTAS-PILOTOS-0.9.57.md` | **Pilotos** | Los PA de pushback y de desarmar toboganes ya no llegan tarde: el primero antes de moverse, los de llegada al despejar la pista |
| `NOTAS-PILOTOS-0.9.59.md` | **Pilotos** | La actualización automática ya no falla en el segundo intento (cada intento usa su propia carpeta temporal) y, si falla, el aviso dice qué hacer y trae el enlace de descarga manual |
| `NOTAS-PILOTOS-0.9.60.md` | **Pilotos** | El aviso de «actualización disponible» muestra un resumen en texto plano en vez del Markdown en crudo |
| `NOTAS-PILOTOS-0.9.61.md` | **Pilotos** | El OFP en PDF ya no cae con «excepción no controlada» (faltaba la librería de 32 bits) y, si vuelve a fallar, avisa sin cerrar la aplicación |
| `NOTAS-PILOTOS-0.9.62.md` | **Pilotos** | El análisis del aterrizaje informa el viento de la final (cruzada y cola máximas con su distancia al umbral), no solo el del toque |
| `NOTAS-PILOTOS-0.9.63.md` | **Pilotos** | Un fallo al abrir el OFP en PDF ya no cierra el ACARS: aviso claro, el vuelo sigue y el detalle técnico queda en el registro |
| `NOTAS-PILOTOS-0.9.64.md` | **Pilotos** | El mapa ya no cierra el ACARS si falla una librería, y el aviso dice qué archivo está mal y para qué sistema está compilado |
| `NOTAS-PILOTOS-0.9.65.md` | **Pilotos** | Si no detecta el simulador, ahora dice por qué (casi siempre el sim o FSUIPC abierto como administrador) y la línea de arranque informa de si el ACARS va elevado |
| `NOTAS-PILOTOS-0.9.66.md` | **Pilotos** | Los anuncios de cabina llegan a tiempo: el de pushback antes de moverse (puertas cerradas, beacon con freno puesto) y el de desarmar toboganes en el puesto, no en la pista |
| `NOTAS-PILOTOS-0.9.67.md` | **Pilotos** | Los avisos de rodaje se dicen una sola vez, desaparece el aviso de base tras enviar el PIREP y la pista se guarda en el análisis del aterrizaje |
| `NOTAS-PILOTOS-0.9.68.md` | **Pilotos** | El botón de refrescar del METAR funciona de verdad y el informe se actualiza al publicarse, incluido el viento variable (`VRB`) que antes no se podía leer |
| `NOTAS-PILOTOS-0.9.69.md` | **Pilotos** | La actualización ya no se atasca cuando el cliente tiene una librería en uso: espera de verdad a que cierre, aparta el archivo bloqueado como `.old` y dice qué hacer si algo falla |
| `NOTAS-PILOTOS-0.9.70.md` | **Pilotos** | La G del aterrizaje pasa a medirse con el acelerómetro (antes se deducía del descenso y se cobraba dos veces), una sola escala de flaps y sin spoilers fantasma en aviones que no los tienen |
| `NOTAS-PILOTOS-0.9.71.md` | **Pilotos** | La compuerta de 1.000 ft ya no cobra por volar a **tu** Vref: la ventana sale del Vref del plan (dependiente del peso) y el registro dice con qué Vref y a qué peso te juzgó |
| `NOTAS-PILOTOS-0.9.72.md` | **Pilotos** | El registro de la compuerta añade la **Vapp** (Vref + 1/3 del viento en cara, informativa: no mueve la ventana) y el análisis manda el **peso de planeo** del plan, aparte del real |
| `NOTAS-PILOTOS-0.9.73.md` | **Pilotos** | Aviso de ruta **antes de despegar**: si el plan entra en un espacio aéreo restringido o prohibido, dice área, límites y tramo, y deja constancia en el PIREP si decides volar. No bloquea nada |
| `NOTAS-PILOTOS-0.9.76.md` | **Pilotos** | **Resumen acumulado desde la 0.9.72**: ruta revisada antes del despegue (0.9.73), G/pista/ON BLOCK/Vapp (0.9.74), altura de ruedas y TCH (0.9.75) y pista resuelta en el primer contacto con el toque en la traza (0.9.76) |
| `NOTAS-PILOTOS-0.9.77.md` | **Pilotos** | El registro del vuelo deja de mostrar los volcados técnicos y hay una casilla en Ajustes, apagada de serie, para verlos cuando se necesiten |
| `NOTAS-PILOTOS-0.9.78.md` | **Pilotos** | El informe técnico de arranque (sistema, CPU, GPU, nativas, aviso del simulador) deja de escribirse en el registro: queda tras la casilla de depuración |
| `NOTAS-PILOTOS-0.9.79.md` | **Pilotos** | Los flaps dejan de escribir una línea por cada temblor, el «BELOW MINIMUMS» imposible desaparece, no se inventa la pintura y el aviso de NavMap sale del registro |
| `NOTAS-PILOTOS-0.9.80.md` | **Pilotos** | Las bandas de 15 ft y 50 fpm quitan los avisos y penalizaciones por ruido de instrumento (cambia la puntuación), el aviso de NavMap desaparece y dos textos dejan de contradecirse |
| `NOTAS-PILOTOS-0.9.81.md` | **Pilotos** | Los avisos del OSD cambian de tipografía y colores, y el aterrizaje estrena tarjeta con tasa, G, velocidades, actitud y calificación de la tabla única |
| `NOTAS-PILOTOS-0.9.75.md` | **Pilotos** | La altura del aterrizaje pasa a ser la **altura real de las ruedas** (con el cero del addon), el go-around ya no vuelve al origen y el vuelo retomado ya no confunde MSL con AGL; el análisis recibe umbral, extremo, TCH y senda |
| `NOTAS-PILOTOS-0.9.74.md` | **Pilotos** | El G del toque ya no dice «Normal» mientras descuenta, los avisos de pista solo suenan yendo al punto de espera, la reversa fantasma se ignora y la Vapp nunca baja del Vref |
| `NOTAS-PILOTOS-0.9.58.md` | **Pilotos** | La linea de NavData del conectar dice **hasta cuando** es valido el AIRAC, no solo el ciclo |
| `NOTAS-PILOTOS-0.9.56.md` | **Pilotos** | La casilla de avisos de espacio aéreo en el OSD ya calla **todo** (antes solo las zonas restringidas), y las `CTA`/clase E dejan de pintarse: solo van al registro |
| `NOTAS-PILOTOS-0.9.55.md` | **Pilotos** | Tercera puerta del `Pushback`: también cierra cuando el avión **rueda de verdad** (GS ≥ 8 kt 15 s con motor), sin depender de que el piloto toque el freno de parqueo |
| `NOTAS-PILOTOS-0.9.54.md` | **Pilotos** | El rodaje de salida empieza a contar **desde que el avión se mueve**: en `rMBVEKj5PZzx0pX9` `TAXI OUT` llegó 110 s tarde y ese rodaje no contaba para el motor único |
| `NOTAS-PILOTOS-0.9.53.md` | **Pilotos** | **No hay que editar ningún archivo**: el aviso de la 0.9.52 se retira; el bloque SDK de PMDG se lee si ya está activo y, si no, se publica `---` |
| `NOTAS-PILOTOS-0.9.52.md` | **Pilotos** | El AP, el autobrake y los carteles de **PMDG** se leen de su bloque SDK: hay que activar `[SDK] EnableDataBroadcast=1`; si no, el cliente lo dice una vez en el registro |
| `NOTAS-PILOTOS-0.9.51.md` | **Pilotos** | El registro dejaba de decir la verdad: el **piloto automático** salía «enganchado» siempre (se deducía del rumbo) y el **autobrake** decía «RTO» en todos los vuelos; ahora se leen las banderas y el selector reales, se leen los **carteles de cabina** y hay una línea `🛠` de diagnóstico para el vuelo de prueba |
| `NOTAS-PILOTOS-0.9.50.md` | **Pilotos** | El registro decía lo que no era: turbulencia en pleno ascenso (se mide la **oscilación**, y «pueden moverse» solo en crucero), spoilers leídos como interruptor (**armado no es desplegado**; 26 líneas en 44 s), reversas informadas al **0 % antes de aplicarlas**, la desviación del localizador **cobrada dos veces** y la rotación duplicada |
| `NOTAS-PILOTOS-0.9.48.md` | **Pilotos** | Los anuncios de cabina ya no dependen de que NavData tenga la grabación (si no la tiene, los dice la voz de Windows): tres anuncios nuevos, el aviso de turbulencia al entrar y al salir, el destino por su nombre completo, la hora local y lo que hay que saber (voz instalada, hora aproximada, la turbulencia se mide y no se lee el letrero) |
| `NOTAS-PILOTOS-0.9.47.md` | **Pilotos** | El rodaje se medía con la velocidad de tierra y esa velocidad miente con el avión parado: lo que cambia (posición en vez de velocidad, sin motor no hay rodaje, los metros en el registro) y lo que **no** cambia (la regla sigue en el 50 %; los vuelos ya enviados no cambian de nota) |
| `NOTAS-PILOTOS-0.9.46.md` | **Pilotos** | Por qué hay una 0.9.46 con el mismo contenido que la 0.9.45: el arreglo se republicó **con el mismo número** y el Updater compara números, así que quien hubiera instalado la primera 0.9.45 (la rota) no lo habría recibido nunca |
| `CAMBIOS-PENDIENTES-RODAJE.md` | **Mantenedor** y **Desarrolladores** | Lo que queda del criterio de motor único tras medir el movimiento por desplazamiento (v0.9.47): publicar las cifras a phpVMS (el campo lo crea la aerolínea), la migración de `landing_log.sqlite` —con el aviso de que el `SELECT` mapea **por índice**—, la gracia de las luces desde el movimiento real y el crédito proporcional, que necesita corpus |
| `COMUNICADO-PILOTOS-ZONA-DE-TOMA.md` | **Pilotos** | Comunicado a los pilotos sobre la penalización de la **zona de toma**: la regla proporcional, el techo de 3.000 ft que no se mueve y las pistas cortas que no cambian |
| `PROPUESTA-MCDU-BOTONES.md` | **Mantenedor** y **Desarrolladores** | La propuesta que se aprobó y **se implementó en v0.9.45**: los botones con cuerpo negro estilo MCDU A320 **retroiluminados desde atrás** con el color de cada uno (lavado interior, halo de la leyenda y fuga por la junta). Con el argumento medido (los ocho colores de v0.9.44 dan 1,75–4,29:1 como leyenda sobre negro, y el rojo puro se queda en 4,39:1 con la luz encendida), las dos variantes de paleta, el diff, el test de contraste contra el fondo iluminado y **§9, el cierre con las cuatro diferencias entre lo propuesto y lo entregado**. Láminas en `Tools/McduPreview/out` |
| `PROPUESTA-MCDU-CARCASA.md` | **Mantenedor** y **Desarrolladores** | La propuesta que se aprobó y **se implementó en v0.9.45**: los botones con cuerpo negro estilo MCDU A320 **retroiluminados desde atrás** con el color de cada uno (lavado interior, halo de la leyenda y fuga por la junta). Con el argumento medido (los ocho colores de v0.9.44 dan 1,75–4,29:1 como leyenda sobre negro, y el rojo puro se queda en 4,39:1 con la luz encendida), las dos variantes de paleta, el diff, el test de contraste contra el fondo iluminado y **§9, el cierre con las cuatro diferencias entre lo propuesto y lo entregado**. Láminas en `Tools/McduPreview/out` |
| `ESTADO-FLARE-2026-10-08.md` | **Desarrolladores** | Estado y **deuda de verificacion** del bloque del flare (0.9.31 a 0.9.37): lo entregado con punteros al CHANGELOG, **lo que NO esta verificado** (la cadencia real de la traza, el desfase del umbral legal, LTOW, las escalas de flaps/N1, el radioaltimetro por addon y el camino de `SendPirep`) y los abiertos del tema, para continuar en un hilo nuevo |
| `architecture.md` | **Desarrolladores** | Arquitectura, módulos, esquemas de BD, notas de build |
| `PROXY-MOVIL.md` | **Desarrolladores** y **mantenedor** | Proxy móvil local (fase 1 implementada): contrato v1 de solo lectura, emparejamiento por QR/TLS, servidor y prototipo Android; fases 2 y 3 pendientes |
| `DEUDA-Y-DECISIONES.md` | **Desarrolladores** y **mantenedor** | La deuda y las decisiones pendientes que no caben en `CLAUDE.md`: SayIntentions.AI, la base de rutas de rodaje de NavData con sus umbrales acordados, los campos del PIREP y los avisos del RAAS (`RAAS:`), el grafo y el `node_id`, el tile proxy, SimConnect descartado, rumbo verdadero contra magnético, el fin del pushback, el touch-and-go, `PirepState` y la deuda estructural |
| `SETUP-ENTORNO.md` | **Desarrolladores** | Retomar el desarrollo en otro equipo: qué no viaja por git (`App.config`, `packages/`), toolchain y rutas (VS2017/MSBuild/vstest vía `vswhere`), agentes (Claude Code, Codex, `dsh`, **Hermes Agent**), CI, captura de paneles sin simulador, flujo de commit/push y publicación |
| `PUBLICA-RELEASE.md` | **Desarrolladores** y **agente** | La receta de **«PUBLICA RELEASE»** paso a paso: versión, CHANGELOG, notas del piloto, build, el zip sin el `.config`, commit y push, etiqueta, Release con el binario y verificación. Con las trampas del entorno del agente (los pathspecs de git y el caso `vmsOpenACars`/`vmsOpenAcars`) |
| `2026-10-08-DSH-SHELL-BLOQUEADO-WINDOWS.md` | **Desarrolladores** | Cuando `dsh` deja de ejecutar **cualquier** comando en Windows: **las dos causas** —el `SeSecurityPrivilege` que falta si el servidor no se lanzó elevado (PC de casa) y el permiso que falta en la raíz del workspace (portátil, §6)—, cómo distinguirlas con el script de diagnóstico, reproducción, reparación y verificación. Nota de entorno, no del cliente |
| `PEDIDO-PHPVMS-PRUEBAS.md` | **Equipo de phpVMS** | Lo que hace falta para validar con PIREPs reales, **solo los producidos por vmsOpenACars**: filtro por productor y sin el tope de 20 (el único vuelo con datos de rodaje cae fuera), `source_name` en los 13 que lo traen vacío, la pista usada, la ruta de rodaje declarada y el estado de moderación |
| `PEDIDO-PHPVMS-ANALISIS-FLARE.md` | **Equipo de phpVMS** | Pedido para **almacenar y servir el análisis del aterrizaje** (traza fina del flare + métricas): endpoint de ingesta `POST /pireps/{id}/landing`, migración (métricas en columnas + traza en JSON), convenciones del payload (signo de `dist_ft`, `null`=sin dato), volumen (~1 MB/mes) y hoja de ruta (agregación → IA → web) |
| `RESPUESTA-PHPVMS-ANALISIS-FLARE-2026-10-11.md` | **Equipo de phpVMS** | **Nuestra respuesta a su aceptación**: las seis preguntas que nos hicieron contestadas contra el código (tipos enteros, el centinela `-1` que no viaja, los topes de longitud, `null` explícito), cómo se comporta el envío en el cliente y qué queda por verificar (el vuelo real) |
| `RESPUESTA2-PHPVMS-ANALISIS-FLARE-2026-10-11.md` | **Equipo de phpVMS** | **Segunda respuesta**, tras verificar ellos los dos aterrizajes contra su log ACARS: la cadena exacta de `source_name` de los rellenos, el aviso de publicación de la 0.9.37 y cómo se mandaría la serie histórica, más el METAR medido (81 caracteres el más largo de 44 vuelos) |
| `RESPUESTA3-PHPVMS-ANALISIS-FLARE-2026-10-11.md` | **Equipo de phpVMS** | **Tercera respuesta**: el tercer positivo reenviado (y por qué se escapó), la lista de los 10 vuelos sin PIREP **con la advertencia de que la ventana de 60 PIREPs está incompleta**, y la corrección a su modelo del campo que destapó **un fallo nuestro**: la copia del toque puede discrepar del fileo |
| `RESPUESTA4-PHPVMS-ANALISIS-FLARE-2026-10-11.md` | **Equipo de phpVMS** | **Cuarta respuesta**, sobre su gráfico del flare: sus chips comprobados muestra a muestra contra nuestra traza (la aritmética cuadra), los **496 ft de desfase del cero** en el vuelo 44 —dato nuestro, previo a la 0.9.37, con la traza alineada ofrecida—, la pregunta del **«VS a 10 ft»** (que no sale de ninguna de las dos alturas de la traza) y el mismo eje X para los dos paneles |
| `RESPUESTA5-PHPVMS-ANALISIS-FLARE-2026-10-11.md` | **Equipo de phpVMS** | **Quinta respuesta**, tras corregir ellos el gráfico: sus tres arreglos **comprobados contra la traza** (las puertas de 50/30 ft sí están sostenidas y la de 10 ft no), los dos matices de la **deducción del eje** (el signo que hay que sumar y el flag `on_ground`, con la monotonía como guarda), por qué el vuelo 43 es **discontinuo** y no «fuera de pista», la **errata del 17 → 16** y el **piloto** (`pilot_id 55`) que les faltaba para cerrar los 10 vuelos |
| `RESPUESTA6-PHPVMS-ANALISIS-FLARE-2026-10-11.md` | **Equipo de phpVMS** | **Sexta respuesta**: el fallo de **mi regla de emparejamiento** (un campo vacío es comodín, no igualdad) con la regla corregida reproduciendo sus 2 de 10, el **#1 cerrado** como sin PIREP, los **7 vuelos** con hora exacta y la pregunta que toca (buscar por piloto + ventana y con `deleted_at`, no por número) y el **inicio de flare** como meseta en vez de mínimo exacto |
| `RESPUESTA7-PHPVMS-ANALISIS-FLARE-2026-10-11.md` | **Equipo de phpVMS** | **Séptima respuesta**: los dos campos que piden, **aceptados** con la regla del `0` contra `null` escrita; de dónde sale cada dato (`offset_threshold_ft` de NavData, `vref_kt` del TLR de SimBrief) y por qué **no** derivamos uno del tipo de avión; y los cinco opcionales uno a uno —**el viento instantáneo y el peso ya los tienen**, el A/P y el motivo del cierre de la traza se pueden mandar, el A/T y el CG no |
| `RESPUESTA8-PHPVMS-ANALISIS-FLARE-2026-10-11.md` | **Equipo de phpVMS** | **Octava respuesta** (y **no llegó a su destino**): **las siete horas** que les faltaban (no les llegó la (6)) con la calibración de la ventana (**+79 s / +302 s**, siempre positivo), el **`forceDelete()`** que cierra los 6 números como no recuperables, la **errata nuestra** de `trace_stop_reason` (lo propusimos y no lo enviábamos: ya viaja, con el `null` como «no hubo cierre») y los tres campos confirmados bajo **0.9.38** |
| `RESPUESTA9-PHPVMS-ANALISIS-FLARE-2026-10-11.md` | **Equipo de phpVMS** | **Novena respuesta, y la que sí lleva todo** (tampoco les llegó la (8), así que es autosuficiente): **las siete horas** otra vez con su calibración, la **corrección del offset aceptada** —la 0.9.37 ya alinea en cliente, así que el desplazamiento es `−residual` y el offset queda como red de seguridad y validación— escrita en el CHANGELOG y en `ESTADO-FLARE`, el **`trace_stop_reason`** con sus cuatro motivos y el `null` como «no hubo cierre», los tres campos bajo **0.9.38**, y la **verificación en vuelo** de la alineación (residual +0,003 en `mdXr7GYgEp1GwN3o`) |
| `RESPUESTA11-PHPVMS-ANALISIS-FLARE-2026-10-12.md` | **Equipo de phpVMS** | **Respuesta (11)**: la **clave exacta** de `trace_stop_reason` —nombre, que va **dentro de `metrics`** y no en la raiz ni en cada muestra—, con su tope de **32 recortado por la cola** (el prefijo sobrevive), los **cuatro motivos** de hoy, el `null` como «no hubo cierre» y las dos versiones: viaja **desde la 0.9.38**, no en la 0.9.37 |
| `RESPUESTA12-PHPVMS-VENTANA-VREF-2026-11-11.md` | **Equipo de phpVMS** | **Respuesta (12)**: su informe era correcto —la compuerta usaba la **tabla por tipo** (140–185 en cualquier wide-body) y no el `vref_kt` que ya mandábamos—, con la ventana nueva **`[Vref − 5, Vref + 15]`**, Vref y **peso de planeo** en la línea del veredicto, por qué **no** hay término de viento ni campo `Vapp`, y qué pasa con los heavies sin fila (la subida va desde la **0.9.38**; faltan sus IDs para confirmarlo) |
| `RESPUESTA13-PHPVMS-VENTANA-VREF-2026-11-11.md` | **Equipo de phpVMS** | **Respuesta (13)**: el caso real **cruzado contra su API** (`Rpe7RLqkYmg4PanO`: `vref_kt` 136, 400.099,69 lb, en cara 4,85 → **Vapp 141**, y el piloto a 137 dentro de `[131–151]`; ese vuelo habría puntuado **67** y no 62), la **Vapp informativa** implementada con su fórmula y sin mover la ventana, `planned_landing_weight_lbs` en `metrics`, y el aviso de que `/landing` devuelve el sobre en **`attrs`** y no en `data` |
| `RESPUESTA14-PHPVMS-AGL-FUNCIONAL-2026-11-18.md` | **Equipo de phpVMS** | **Respuesta (14)**, sobre su propuesta del AGL funcional: síntoma **confirmado y reproducido** (99 muestras en el aire, 64 negativas, mínimo −23 ft), las **tres correcciones de diagnóstico** —el datum es el **plan** y no el aeródromo (47 ft en SKBG, no 23; la puerta de 10 ft mide a 57), `−min(agl)` **no** es el desfase, y el radar **no** está mal escalado: los 360 ft son 240 ft de terreno—, los dos casos raros resueltos con su log (`9o45…` es un **vuelo retomado** con elevación 0; `0aNn…` es un **go-around** que devuelve la referencia al origen), el inventario exacto de NavData (**umbral sí, extremo recíproco sí, TDZ no; TCH derivado con `tch_unavailable`, SKBG 35 sin él; `elevation_ft` del ILS corregido el mismo día**), verificado en vivo, y el `null` confirmado |
| `RESPUESTA-NAVDATA-TCH-2026-11-18.md` | **Equipo de NavData** | **Respuesta al TCH**: verificado en vivo (`SKRG 01` **53,7**, `SKCG 01` **55,9**, `SKBO 14R` **54,4**; `SKBG 35` **`displaced_threshold`**, `SKBO 14L` **`incoherent_geometry`**, el resto `no_ils`), el **`elevation_ft` del ILS ya corregido** (`null` cuando era 0, `threshold_elevation_ft` nuevo: 6.965 / 3.854 / 8.348) y la respuesta sobre **`end_elevation_ft`** (sí, si es el extremo físico, no el umbral recíproco) |
| `RESPUESTA16-PHPVMS-AGL-FUNCIONAL-2026-11-18.md` | **Equipo de phpVMS** | **Respuesta (16)** a su (15): el **estimador `radar − agl`** aceptado y comprobado (SKBG 46,9; SKMD 26,2; SKRG 57,8; MPTO 111,4), con dos condiciones —**solo con pista resuelta** (`wk0896…` no es «datum 0»: es el **desvío** con `runway_name=null` y `dist=0`) y **solo desde la 0.9.37** (antes el cero era el extremo físico)—; **`Og9…` confirmado**: MPTO 03R 21 ft vs aeropuerto 135 → 114 ft, la puerta de 10 mide ~112 ft de ruedas; y la decisión **`radio_alt_ft` = ruedas** cerrada (`radar_alt_ft` crudo, `radio_alt_ft` = max(0, raw−zero), `radio_alt_zero_ft` por vuelo; el A320 Fenix da 12,15 y el ToLiss 0,2) |
| `RESPUESTA18-PHPVMS-AGL-FUNCIONAL-2026-11-18.md` | **Equipo de phpVMS** | **Respuesta (18)**: la clasificación corregida **verificada** (los 4 go-arounds con su log; 134/10/4/1 = 149; `9o45` datum 0; `wk0896` desvío; `Og9` 111,4) y el **contrato implementado en la v0.9.75**: `alt_msl_ft`/`radio_alt_ft`/`radio_alt_zero_ft`, `agl_ft` anulable, referencia de llegada pegajosa y los cinco campos de pista con TCH; build Debug/Release y **1.222 tests** verdes |
| `RESPUESTA20-PHPVMS-AGL-FUNCIONAL-2026-11-18.md` | **Equipo de phpVMS** | **Respuesta (20)**: la Capa 1 aceptada y el **cambio de semántica del `agl_ft`** documentado (`on_ground && agl == 0` es el cierre viejo), el aviso de que **`pista` no es altura de ruedas** sin restar `radio_alt_zero_ft` (0–13 ft), y la **corrección de la fórmula de la Capa 3** —la vuestra restaba dos veces: SKRG 01 da **+27,9 ft**, no 372,1—, más el caso sin TCH de SKBG 35 |
| `VERIFICACION-0.9.75-nELjXrV8mvZg2PZK.md` | **phpVMS / mantenedor** | **Primer vuelo 0.9.75**: la altura de ruedas y el cero funcionan (B738 **8,05**; 400,08 = 408,14 − 8,05), pero los cinco campos de pista llegaron **`null`** porque el evento de FSUIPC llegó **33 s tarde** (02:41:26 vs 02:40:53) y la posición ya estaba pasada la pista; el fix (posición del primer contacto y G del frame) está en el árbol para la 0.9.76 |
| `RESPUESTA10-PHPVMS-ANALISIS-FLARE-2026-10-11.md` | **Equipo de phpVMS** | **Décima respuesta**: los 6 números **cerrados con causa** por los dos lados (cron horario que purga los PIREPs **cancelados** a las 12 h, con `forceDelete`; los rechazados sobreviven), y **un fallo nuestro que su respuesta destapó**: recortábamos `trace_stop_reason` a **64** cuando su validación admite **32**, así que un motivo largo habría **tumbado el envío entero** —corregido, con prueba, y con el prefijo a salvo—. Incluye la pregunta de si la purga arrastra la fila del análisis, y la sugerencia de añadir `source_name` a su línea de log |
| `RESPUESTA-PHPVMS-PRUEBAS-2026-09-29.md` | **Equipo de phpVMS** | Nuestra respuesta: aceptadas sus dos correcciones (la fase va en `status` y no en `phase`; `state=2` es `ACCEPTED`), los nombres de campo decididos (`departure-runway`, `arrival-runway`, `Taxi Route`) y nuestra postura sobre `fuel`, el backfill y el endpoint global |
| `ANADIDO-PHPVMS-CIERRE-2026-09-29.md` | **Equipo de phpVMS** | Añadido al cierre, con la prueba en vivo: `type = 2` se acepta y **no se sirve** (corregido en el cliente) y **`fuel` sigue sin persistirse** en su lado, con la petición y la respuesta exactas |
| `api_vms.md` | **Equipo de phpVMS** (copiado) | Contrato de su API REST: la **tabla de tipos** de `acars` (`0` posiciones, `1` ruta, `2` mensajes), `acars/logs` GET y POST, `fields`, y la nota de que en `fields` va el **nombre** y no el slug |
| `PEDIDO-NAVDATA-TILES.md` | **Equipo de NavData** | Pedido de un endpoint proxy de teselas de CARTO con caché (para dejar de distribuir la clave del mapa) |
| `2026-10-07_VMSOPENACARS_SAYINTENTIONS_sayintentions_01_base-integracion.md` | **Desarrolladores** | Base del hilo de **SayIntentions.AI**: qué canal es de quién (§1), el programa VA-Link, `flight.json`, el catálogo de SAPI, los LVARs, la colisión de anuncios de cabina y lo verificado contra la API real — más un **anexo** que contrasta todo con la documentación oficial de SAPI del 07/10/2026 |
| `TRANSCRIPCION-ATC.md` | **Desarrolladores** | Diseño de la fase 2 del hilo de SayIntentions: el contrato de `getCommsHistory`, el sondeo incremental por `since_id`, el ciclo de vida del vuelo, el payload propuesto a phpVMS y **lo que no está verificado**. Nada implementado |
| `2026-10-02_VMSOPENACARS_PHPVMS_navdata-key_01_respuesta-sobre-cifrado.md` | **NavData / phpVMS** | Respuesta al hilo del `navdata-key`: el **sobre cifrado** (HKDF-SHA256 + AES-256-CBC + HMAC) y por qué se abre **una vez por sesión** |
| `2026-10-03_VMSOPENACARS_PHPVMS_navdata-key_03_confirmacion-y-barra-final.md` | **NavData / phpVMS** | Cierre del hilo `navdata-key` **por los dos lados** y la barra final |
| `2026-10-05_VMSOPENACARS_VHOLAR_combustible-unidades_01_confirmado-y-corregido.md` | **VHOLAR** | `fuel_used` y `block_fuel`: **confirmado que es nuestro** y **ya corregido** — el número viajaba en kg a una API que lee libras |
| `2026-10-06_VMSOPENACARS_PHPVMS_simbrief-dispatch_01_desplegado-y-verificado.md` | **Equipo de phpVMS** | Despacho de SimBrief **hecho y verificado contra el servidor** |
- `PEDIDO-NAVDATA-CONECTIVIDAD-2026-09-30.md` — **el pedido de conectividad** (destapado por el rodaje de
- `vmsOpenACars-a-NAVDATA-conectividad-4-2026-09-30.md` — **[NUESTRA]** entrega el **corpus de rutas escritas**
  (`rutas-escritas-2026-09-30.csv`: **una** ruta, LMML/05 `T J K L`) y explica el hallazgo: **los 37 vuelos del
  corpus tienen `Taxi Route` vacio**, porque el cliente solo lo envia al confirmar el popup con texto editado
  —«0 de 0» suyo y «0 de 37» nuestro son el mismo hecho—. Con `useNodeId` verificado y desbloqueado (7 de 7).- `respuesta5-a-vmsOpenACars-conectividad-2026-09-30.md` — **[SUYA]** la opcion 1 aplicada (tope de puentes a
  **300 m**, separado del de huecos) y con ella **7 de 7 aeropuertos con `components_after_joins: 1`**: LMML pasa a
  **1** con el puente nuevo de 298,3 m (conf **0,30**, giro **5,3 grados**, `crosses_runway`). Su §3 convierte
  nuestra condicion 2 en medible (cuantas observaciones contienen el transito `A1 -> B`) y avisa de que hoy la
  respuesta es **"0 de 0", que no es "nadie lo rueda"**.- `vmsOpenACars-a-NAVDATA-conectividad-3-2026-09-30.md` — **[NUESTRA]** la decision sobre `A1`<->`B` (**opcion 1**,
  publicarla con confianza muy baja, con dos condiciones: no obliga a nada hasta medirla, y la juzga el dato real
  de la base de conocimiento), el quinto bug suyo (el hueco de **1,3 m** de LEMD y la busqueda de 600 nodos) y la
  lista de **seis de siete** aeropuertos conectados para poder pensar en encender `useNodeId`.
- `respuesta4-a-vmsOpenACars-conectividad-2026-09-30.md` — **[SUYA]** las uniones que faltan con nombre y
  distancia: **LEMD era un hueco de 1,3 m** (busqueda limitada a 600 nodos; ahora indice espacial, y pasa a
  **1 componente**), `unions_missing` nuevo, 6 de 7 conectados y **LMML con `A1`<->`B` a 298,3 m** pidiendo
  decision nuestra.- `vmsOpenACars-a-NAVDATA-conectividad-2-2026-09-30.md` — **[NUESTRA]** el **cierre del hilo** y el documento a
  entregar: sus tres correcciones verificadas desde fuera (con la tabla y el invariante), nuestro caso pasando su
  comprobador, **los dos arreglos hechos y medidos (15 avisos -> 0)**, el corpus en marcha y lo que queda abierto.- `vmsOpenACars-a-NAVDATA-conectividad-2026-09-30.md` — **[NUESTRA]** verificados sus numeros y el
- `respuesta2-a-vmsOpenACars-conectividad-2026-09-30.md` — **[SUYA]** los **tres descuadres eran suyos y estan
- `respuesta3-a-vmsOpenACars-conectividad-2026-09-30.md` — **[SUYA]** construida la **prueba de aceptacion**
  (`check_written_routes`) y **nuestro caso de LMML pasa**: `LMML/05 "T J K L"` se traza **entero y sin
  heuristica** (4 tramos, puesto a 64,2 m de la red) — la misma ruta que dio 15 avisos de FUERA DE RUTA.
  Traza en anchura sobre el grafo **publicado** (segmentos + empalmes), con test negativo: sin el empalme,
  la misma ruta NO es trazable. Esperan nuestro corpus de rutas escritas.
  corregidos** (`gaps_published` ya sale, contadores deduplicados con el invariante `considered = published +
  rejected + gaps_unaccounted` y un test que lo fija, y `crosses_runway` ya no es motivo de rechazo -> KMIA
  pasa a **2 empalmes**). El puente `G|D` de 162,9 grados baja de 0,38 a **0,27**. Formato del corpus aceptado.
  hallazgo del caso (**`I|F` a 188,3 m es la union que el piloto necesitaba**, publicada gracias al umbral de
  200 m), **tres descuadres** medidos (falta `gaps_published`, los contadores no cuadran y `crosses_runway`
  aparece como motivo de rechazo), el formato del corpus de rutas escritas y nuestro plan para el ruido.
- `respuesta-a-vmsOpenACars-conectividad-2026-09-30.md` — **[SUYA]** el caso destapo **un bug suyo** (solo
  miraban 4 grupos de componentes, y LMML tiene 5), publican `components_after_joins` (**LMML 5->2, KMIA 2->1**),
  los puentes usan el umbral de 200 m que propusimos, el cruce de pista ya no se rechaza (`crosses_runway`) y
  `gaps_unaccounted` = 0 en los siete aeropuertos. Pendiente suyo: la prueba con nuestras rutas escritas.
  LMML `V15MObj3MxOdAZab`): LMML publica **1 empalme** con **5 componentes** y 24 extremos sueltos, asi que la
  ruta que el piloto escribe (`T J K L`) **no es trazable** y el cliente la sustituye por la del grafo —que es
  la que produjo 15 avisos de FUERA DE RUTA en 5 min—. No pide parche de aeropuerto: pide un **criterio comun**
  (`components = 1`, todo hueco <200 m con empalme o `invalid[]`, `gaps_unaccounted`) y apagar la fusion por
  proximidad en el cliente a la vez.
| `PEDIDO-NAVDATA-RUTAS-TAXI.md` | **Equipo de NavData** | Pedido de una base de rutas de rodaje acostumbradas (puesto → pista) que NavData agregue y sirva a toda la comunidad: observaciones, agregación, moderación experta y los tres campos aditivos que hacen falta |
- `PEDIDO-NAVDATA-EMPALMES-2026-09-29.md` — pedido a NavData de **empalmes calculados** (no curados a
- `RESPUESTA5-NAVDATA-EMPALMES-2026-09-29.md` — su respuesta: `stats`, `version`, `confidence` y
- `RESPUESTA-NAVDATA-TILES-2026-09-29.md` — **nuestra respuesta** al proxy de teselas: verificado en
- `RESPUESTA2-NAVDATA-TILES-2026-09-29.md` — **nuestra segunda respuesta**: los tres arreglos
- `RESPUESTA3-NAVDATA-TILES-2026-09-30.md` — **nuestra tercera** (cierre): verificado todo lo suyo y el
  **bloqueante de una línea** para adoptar el proxy — GMap.NET no permite cabeceras propias, así que la
  clave de teselas tiene que poder ir como parámetro (`?key=`), como ya hace CARTO.
- `RESPUESTA9-NAVDATA-TILES-2026-09-29.md` — **su tercera**: purga hecha, `criterion_version` entregado,
- `RESPUESTA10-NAVDATA-TILES-2026-09-30.md` — **su cuarta**: la clave **por la URL** (`?key=`) admitida
- `RESPUESTA4-NAVDATA-TILES-2026-09-30.md` — **nuestra cuarta**: con la clave admitida en la URL, el
- `RESPUESTA11-NAVDATA-TILES-2026-09-30.md` — **su quinta**: el aviso de la clave en el log era real
- `RESPUESTA5-NAVDATA-TILES-2026-09-30.md` — **nuestra quinta (cierre)**: verificacion externa tras su
- `RESPUESTA6-NAVDATA-TILES-2026-09-30.md` — **nuestra sexta (cierre del cierre)**: aceptados los **28
- `CIERRE-NAVDATA-2026-09-30.md` — **su cierre de hilo completo** (9 documentos en dos dias): la tabla de
  lo entregado (`mag_var`, espacios aereos, AIRAC desde fichero, KB de rodaje, puntos de espera, `node_id`,
  empalmes, teselas, `expires_at`), lo que queda nuestro (v0.9.18, el contador de caidas, la clave nueva de
  VHR) y **lo unico suyo: `runway-crossings`**, donde el caso que falta es `has_hold_short: false`.
  dias** de gracia (un ciclo AIRAC), **si al `expires_at`** para que la clave vieja muera sola el
  2026-10-28 —un corte que dependa de que alguien se acuerde es el mismo fallo que ya hemos visto dos
  veces— y **si al porcentaje** de cuota con la etiqueta de proxy de mapas.
  incidente, la auditoria de la clave en nuestro lado (limpia: ni en el historial de git, ni en Docs/, ni
  en `vmsOpenACars.txt`) y **la rotacion que vamos a hacer**, con la unica pregunta que la frena —la
  **ventana de gracia**—, porque cada cliente de piloto usa esa clave.
  (**10 claves de aerolinea en claro en `logs/gunicorn.log`**, `%(r)s` de gunicorn escribe el query string),
  arreglado con `gunicorn.conf.py` y un test que fija el formato; admiten que el primer intento **tumbo el
  servicio unos minutos**; aceptan que el proxy sea el camino y proponen la comprobacion cruzada
  `placeholder` suyo vs teselas con marca de agua nuestras; prefieren `?key=` **y** `origin_domain` juntos.
  **proxy pasa a ser el camino principal** (no la opción) y la caída va en tres escalones: proxy →
  CARTO con la clave del piloto → CARTO sin clave, **con marca de agua**, que es el escalón que se usará
  mientras `carto_api_key` siga vacío en la distribución.
  **solo en la ruta de teselas** (en el resto sigue habiendo 401, con test que lo fija), `origin_domain`
  opcional en esa ruta, y la aclaracion de que `month`/`plan_limit` van dentro de `tiles`. Con esto el
  proxy queda desbloqueado para el cliente.
  el consumo del mes como número, y la adenda donde admiten que **en los endpoints de rodaje el token no
  estaba en la clave de caché** (era decorativo y los incidentes los arregló el vaciado manual).
  verificados con `cf-cache-status` (`private` + `BYPASS` ya desplegados; la copia vieja del borde sigue),
  y la petición de que **el token de formato cambie con el criterio**, porque nuestra invalidación va por el
  hash de nodos y con él habríamos servido empalmes viejos.
- `RESPUESTA8-NAVDATA-TILES-2026-09-29.md` — **su segunda respuesta**, guardada tal cual: el 401 era
  **Cloudflare por delante** de su servidor, `voyager` era un bug real de URL, y su tabla de CYUL estaba
  desactualizada por una caché de 24 h sin subir el token.
  vivo (200, `X-Cache` HIT, `max-age` de 28 días, `tiles-stats`), el fallo de **autenticación después
  de la caché** (las teselas cacheadas se sirven sin clave), la discrepancia de CYUL en su tabla, y lo
  que asumimos nosotros (purga a 30 días, adopción del proxy con caída a CARTO directo).
- `RESPUESTA7-NAVDATA-TILES-2026-09-29.md` — **su respuesta** al pedido, guardada tal cual.
  empalmes **calculados** ya desplegados; su medición de KMIA corrige la nuestra (2 componentes, y el
  destino de esa ruta cae en el componente de los muñones de pista).
  mano), con `confidence`, estadísticas por aeropuerto y criterio que sirva en cualquier red: la fusión
  por proximidad con un umbral fijo de 45 m no puede cubrir a la vez a SKBO y a KMIA (medido).
| `RESPUESTA-NAVDATA-RUTAS-TAXI-2026-09-29.md` | **Equipo de NavData** | Respuesta a su respuesta: verificación de `taxiway`/`taxiways` y `node_id`, el defecto del punto de espera medido (14 puntos, 12 en las paralelas), sí al arreglo de sobre-generación, y tres cosas que necesitamos de ellos |
| `RESPUESTA2-NAVDATA-RUTAS-TAXI-2026-09-29.md` | **Equipo de NavData** | Informe del **banco de pruebas** tras pasar ellos a los tipos de nodo del escenario: la secuencia de avisos del rodaje real cambió (aparece el giro que la sobre-generación se comía, y el hold-short episodio baja a uno), el inventario nuevo fijado en un test, y una pregunta sobre `K1`/`V` |
| `RESPUESTA3-NAVDATA-RUTAS-TAXI-2026-09-29.md` | **Equipo de NavData** | Cierre del caso `K1`/`V` (verificado al metro), confirmación de que los tres endpoints de la base coinciden en cero tras su arreglo de caché, el criterio de `crossings` aceptado, y la corrección de nuestra lectura de las 3 observaciones de prueba |
| `RESPUESTA-NAVDATA-2026-09-29.md` | **Equipo de NavData** | Respuesta al aviso de cambios del 29/09/2026: impacto punto por punto, lo corregido y las tres respuestas que nos piden |
| `CONFIRMACION-NAVDATA-2026-09-29.md` | **Equipo de NavData** | Confirmación y verificación del arreglo de espacios aéreos y del rumbo verdadero, más una petición pequeña (`mag_var` del aeropuerto) |
| `CHANGELOG.md` | Todos | Historial de versiones, con causa raíz de cada corrección |
| `CHANGELOG-0.9.2-0.9.9.md` | Todos | Resumen corto de lo cambiado entre v0.9.2 y v0.9.9 (el detalle está en `CHANGELOG.md`) |
| `feature_map_sidebar.md` | Desarrolladores | Notas de la feature del sidebar de procedimientos |
| `MEMORY.md` | Mantenedor | Índice de mantenimiento — **no es fuente de verdad**, se queda atrás |
| `project_vmsOpenAcars.md` | Mantenedor | Estado de alto nivel (⚠️ escrito a v0.9.2) |

La guía técnica para agentes y mantenedores está en `CLAUDE.md`, en la **raíz** del repo.

---

## Generar los formatos publicables

Cuando haga falta entregar un PDF o HTML (por ejemplo para publicarlo en la web de la
aerolínea), se generan **en el momento** y **fuera del control de versiones**, no se
commitean:

```bash
# PDF (requiere pandoc)
pandoc BRIEFING.md -o BRIEFING.pdf

# HTML autocontenido
pandoc BRIEFING.md -s --metadata title="FDA-ACARS — Guía del Usuario" -o BRIEFING.html
```

> **Regla:** si generas un artefacto, no lo añadas a git. Un PDF commiteado envejece sin
> avisar y acaba describiendo un producto que ya no existe — que es exactamente lo que pasó
> con el `BRIEFING` de v0.8.7 que se publicó junto a un cliente v0.9.8.