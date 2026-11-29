---
name: "espanol-like"
description: "Ñ (antes Español-Like) — lenguaje propio en español con verificador de tipos, VM de bytecode y JIT a JavaScript. Leer antes de tocar el motor, el JIT o de integrarlo con Bloques."
---

# Historia
- el 27-sep-2026 compartió un `index.html` v3.0 (español→Python por sustitución de palabras) y dijo que la idea le parecía buena
- esa v3 no ejecutaba ninguno de sus 5 ejemplos; el diagnóstico está en el artefacto "Español-Like frente al estado del arte"
- pidió mejorarlo «olímpicamente» hacia un superlenguaje y **hacer un motor de bytecode**, dejando la integración con Bloques para después

# v4 — lo que existe hoy (artefacto "Español-Like")
- reescritura completa: lexer → parser → verificador de tipos → compilador a bytecode → VM de pila → JIT
- 4 módulos fuente (~2.200 líneas) que se empaquetan en un `bundle.js`; el IDE es un HTML de ~145 KB sin dependencias
- API: `globalThis.EspanolLike.crearMotor({salida, host, limiteInstr, jit, umbralJIT})` con `.analizar(src)` y `.ejecutar(src)`
- 135 pruebas automatizadas en Node, todas en verde

# Auditoría y fase 0 (28-sep-2026, artefacto "Auditoría del Motor Español-Like")
- auditoría con 12 hallazgos; 3 altos reproducidos ejecutando sondas, no leyendo (`motor\sondas.js`)
- pidió ejecutar solo la fase 0; hecha: A-1 ciclos en `iguales()` (Set de pares en curso, semántica de Python), A-2 `vm.cobrar(n)` para que las nativas paguen su trabajo, A-3 canario de `new Function` con `vm.jitBloqueado`/`motivoJIT`, M-2 Map en la tabla de constantes, M-6 `Propiedad` propaga el tipo valor de `dic<K,V>`
- verificado sirviendo el IDE bajo CSP sin `unsafe-eval`: el JIT se apaga, el programa tarda 1.102 ms en vez de ~50 y ahora lo avisa
- constantes: 4.000 pasaron de 126,8 ms a 33,7 ms
- pendiente del roadmap: fase 1 serializar el bytecode (protos en árbol como Lua, no en constantes), fase 2 excepciones (pila primero, tabla después, como CPython). OSR descartado; clases y módulos solo si Bloques los pide

# Aislamiento (28-sep-2026)
- advirtió que serializar antes de aislar podría abrir huecos de seguridad y fijó el orden: **aislamiento → serializar el bytecode**
- hecho: el IDE es ahora dos documentos. `padre.html` (editor, paneles, puente) no contiene ni una línea del motor; `hijo.html` lleva motor, consola, lienzo y página dentro de un `<iframe sandbox="allow-scripts" srcdoc>`, con origen opaco
- comprobado en navegador: desde el programa, `parent.document`, el editor, `localStorage` (propio y del padre), las cookies y `top.location` dan `SecurityError`; `eco()` sigue sin filtrar HTML y eso ya es una decisión, no un agujero
- el puente es `postMessage` con solo datos; los errores viajan aplanados porque los prototipos no sobreviven al clonado estructurado
- **`srcdoc` hereda la CSP del padre**: aislar NO rescata al JIT bajo una política estricta, el canario A-3 sigue haciendo falta
- **el marco comparte hilo con el padre**: medido, la interfaz se congela 3–4 s con `mientras verdadero {}`. Puse un botón «Detener» y lo quité tras medirlo. Lo que corta un programa desbocado es el presupuesto de instrucciones, como antes
- ensamblado en dos capas: `bundle.js`→`hijo.html`, y el hijo en base64 dentro de `padre.html` (+33 % de tamaño, archivo final 202 KB)
- pruebas: `prueba-aislado.js` (40) y `prueba-ejemplos.js` (los 10 ejemplos por el puente), además de las 135 del motor. `ide.html` monolítico retirado

# Fase 1 — serialización del bytecode (28-sep-2026)
- pidió hacerla justo después del aislamiento
- `05-serial.js`: formato `.elb`, cabecera `ESLB` + versión + **huella de la tabla de opcodes calculada sola** (si cambia un opcode, los archivos viejos se rechazan; no hay número de versión que olvidar actualizar)
- funciones anidadas en árbol dentro del pool de quien las declara, como los prototipos de Lua: sin ciclos, sin tabla de objetos vistos
- **el AST no se serializa nunca**, así que lo cargado no puede llegar al JIT; comprobado por bandera `deDisco` y por ausencia de AST, con prueba que lo fija (1 función compilada desde fuente, 0 desde bytecode, mismo resultado)
- cambié mi propia propuesta: **quité el `{confiable:true}`**. Siempre se verifica; una bandera para saltarse las comprobaciones acaba puesta en verdadero por comodidad
- seis comprobaciones al cargar, no cuatro: cabecera, operandos que caben, índices al pool con el tipo correcto, slots locales dentro de `maxSlots` (añadido al compilador para esto), descriptores de captura completos, y **todo salto al principio de una instrucción** + el código termina en RET
- probado con 14 archivos falsificados a mano, todos los prefijos truncados, y 48.000 archivos con 1–4 bytes cambiados al azar: 0 errores internos. Salió un fallo real: el descodificador UTF-8 dejaba escapar un `RangeError` de JavaScript; ahora es estricto
- el bytecode ocupa ~108 % del fuente: es para portar y cargar sin recompilar, no para comprimir
- en el IDE: **Exportar .elb** e **Importar y ejecutar** en el panel Bytecode. En el artefacto publicado el navegador no deja descargar `.elb`, así que se guarda el mismo contenido en base64 dentro de un `.txt` (capacidad `downloads`); cargar acepta las dos formas
- el lenguaje sigue **sin** `cargar()` ni nada que lea archivos: serializar y cargar son del anfitrión, no del programa
- pruebas: `prueba-serial.js` (54) y `prueba-aislado.js` (49)

# Biblioteca estándar (28-sep-2026, artefacto "Biblioteca de Español-Like")
- pidió la biblioteca estándar; 98 funciones + 3 constantes en diez áreas
- la página se **genera** (`generar-referencia.js`) desde tres fuentes: la tabla de globales del motor, los textos de ayuda de `04-stdlib.js` y la salida real de ejecutar `ejemplos-stdlib.js` (un ejemplo por entrada, 101, todos en verde)
- escribir los ejemplos destapó un fallo: `rellenar` pasaba el valor por `repr()` y entrecomillaba el texto (`rellenar("x",5,"-")` → `--"x"`). Corregido, con prueba en `test.js` (ahora 136)
- gotchas comprobados y documentados: `{` en un texto abre interpolación y se escapa `\{`; `//` y `%` se comportan como en Python (`-7//2 = -4`, `-7%3 = 2`); `redondear` parte el empate hacia +∞; `agregar`/`quitar`/`quitarEn`/`insertar`/`borrar` modifican, `ordenar`/`invertir`/`mapear`/`filtrar`/`rebanar`/`aplanar`/`copiar` devuelven copia; las nativas variádicas no las comprueba el verificador; `==` compara en profundidad; el texto se indexa como lista

# DSL web jerárquico (28-sep-2026)
- pidió «haz jerárquico el DSL del web»; le ofrecí bloques con función (mi recomendación) o nodos como valores, y **eligió nodos como valores**; también eligió **escapar** el contenido
- como su elección perdía la ayuda del verificador, le di al nodo **tipo propio en el motor**: `ObjNodo` en la VM con su clase, recorrido por el GC, `tipo()` lo nombra, y `nodo` es tipo estático anotable
- `etiqueta`, `boton`, `entrada`, `tabla` y `crudo` devuelven nodo y ya no pintan; **solo `pintar()` toca la página**. Cambio incompatible con la forma plana anterior
- una función que devuelve `nodo` es un componente y se compone; `mapear` sobre datos da una lista de nodos que se pasa como hijos
- arreglo de fondo en el verificador: al llamar a una función variádica **descartaba el tipo de retorno** y devolvía `cualquiera`. Ahora lo conserva; aprovecha a toda la biblioteca. Hubo que declarar `maximo`/`minimo` como `cualquiera` porque también comparan texto
- el texto entra como nodo de texto de verdad y los atributos por `setAttribute`: un dato con `<b>` se ve con sus signos. Rechazados los atributos `on*`, las direcciones `javascript:` y las etiquetas `script`/`style`/`iframe`. `crudo()` es la puerta explícita; `eco()` sigue para HTML al margen del árbol
- el anfitrión lleva pila de inserción (`abrir`/`cerrar`/`texto`), así un botón dentro de un div queda dentro; el cierre va en `finally`
- pruebas: `prueba-web.js` (42). Reescritos los ejemplos «Página web dinámica» e «Interactividad» del IDE

# Fase 2 — excepciones (28-sep-2026)
- el lenguaje **ahora se llama Ñ**; quiere ir hacia «núcleo Linux + Ñ como runtime del userland», para poder escribir aplicaciones de Linux en Ñ, y pidió hacer la fase 2 de inmediato
- `intentar { } capturar (e) { } finalmente { }` y `lanzar`. Se puede lanzar cualquier valor, como en Lua; los fallos del motor llegan como **tipo propio `error`** (`ObjError`) con `tipo`, `mensaje` y `linea`
- tres opcodes (`TRY`/`FIN_TRY`/`LANZAR`) y **pila de manejadores por marco**, el diseño de CPython ≤3.10; la tabla de rangos de la 3.11 queda para si el coste llega a notarse
- el bucle de despacho va envuelto en un `try` de JavaScript: ahí es donde un error del motor se vuelve capturable. Sin eso, la mitad de la función no existiría
- `finalmente` se **emite dos veces** (como CPython ≥3.11), y al salir por `devolver`/`romper`/`continuar` el compilador emite ahí mismo la copia y los `FIN_TRY`: si no, los manejadores quedan colgando y un fallo posterior salta a un sitio muerto
- **el límite de instrucciones no se puede capturar** (marcado fatal): con un `intentar` en un bucle infinito se anularía la única red. El desbordamiento de pila sí
- el JIT rechaza funciones con `intentar`/`lanzar`; añadir los opcodes cambió la huella y los `.elb` viejos se rechazan solos, que es la fase 1 funcionando
- probado: 48 pruebas dirigidas + **1.600 programas generados al azar**, cero fugas de pila o de marcos, cero errores internos
- salió un defecto viejo: las expresiones dentro de una interpolación se analizan aparte y salían numeradas desde su línea 1; ahora se reubican. `test.js` va por 137

# Fuera del navegador (28-sep-2026)
- verificado: el motor corre **sin cambios sobre QuickJS**, binario de 1 MB. 135/136 pruebas pasan; la que falla es que el desbordamiento de pila nativo de QuickJS salta antes que el guardia del motor
- medido: mismo trabajo 52 ms en Node contra 756 ms en QuickJS (~14×); Node pesa 124 MB, qjs 1 MB
- `motor\n.js` es un intérprete de línea de órdenes: `qjs --std n.js programa.esl`
- le advertí el patrón histórico: los SO de un lenguaje mueren cuando el hardware genérico y un runtime portable los hacen innecesarios; el orden sensato es hacer valioso el lenguaje (E/S, procesos, FFI) y luego el SO

# El estilo como valores (28-sep-2026)
- planteó la disyuntiva «¿librería, DSL nuevo o hardcodear?» para el estilo; le dije **librería** y eligió construirla, «bien hecho, potencialmente como SCSS y con capacidad de SCSS Modules»
- `estilo({…}, otroEstilo, …)` devuelve tipo **`estilo`** (`ObjEstilo` en la VM, recorrido por el GC). El motor solo aporta el tipo: sin él, `etiqueta("div", {…})` es ambiguo porque ya recibe un diccionario de atributos
- anidamiento como el `&` de SCSS con `dentro`, `alPasar`, `alEnfocar`, `alActivar`, `alVisitar`, `siDeshabilitado`, `primero`, `ultimo`, `impares`, `pares`, `antes`, `despues`; medios con `enPantalla(min, max?, …)`; `estiloGlobal` es el `:global`; `fotogramas` devuelve el nombre de la animación
- **variables de SCSS = variables de Ñ; mixins = funciones que devuelven `estilo`**. Ninguna sintaxis nueva
- clases locales: nombre `s` + huella FNV-1a **del contenido**, emitido una sola vez; dos estilos iguales comparten clase y el nombre no se escribe nunca en dos sitios
- al componer **gana el de la derecha**, resuelto al fusionar y no por la cascada (modelo de Plumeria y StyleX)
- ~60 propiedades con nombre en español; el resto pasa con su nombre CSS y `fontSize`→`font-size`. Números → px salvo `opacidad`/`capa`/`interlineado`/`grosor`; lista → separada por espacios; `--x` = variable CSS
- un valor con `{`, `}`, `;` o `</` se rechaza al construir: los datos no pueden romper la hoja. `cssCrudo()` es la puerta de atrás, simétrica a `crudo()`
- el viejo `estilo(texto)` pasó a llamarse `cssCrudo`; cambio incompatible. Pruebas: `pruebas/estilos.js` (41)

# Organización del proyecto (28-sep-2026)
- pidió organizar todo el código. Árbol nuevo en `D:\ProyectosJS`: `LEEME.md` índice, `ejemplos\`, y `motor\` con `src\`, `ide\`, `util\`, `pruebas\`, `archivo\`
- las rutas salen de `motor/rutas.js`, resueltas desde `__dirname`: los scripts corren desde cualquier carpeta y el proyecto se puede mover
- `motor/pruebas/todas.js` pasa las 7 suites (386 pruebas) en ~29 s
- reorganizar destapó un fallo real: **el HTML de disco no declaraba codificación** (empezaba en `<title>`, sin `<head>` ni `<meta charset>`, porque estaba escrito para el envoltorio de claude.ai) y el navegador adivinaba mal al cambiar el tamaño → acentos rotos. Ahora se emiten dos salidas: la de disco con esqueleto y `motor/publicar-*.html` sin él
- **no puedo borrar archivos en su disco**, solo escribir: quedó `limpiar.cmd` que lista y borra los duplicados y la carpeta `Claude outputs\`

# Auditoría de la web (28-sep-2026, artefacto "Auditoría Web de Ñ")
- pidió `/planificadora` para mejorar la implementación web. 15 hallazgos, todos reproducidos ejecutando sondas
- **C-1, defecto crítico del JIT**: los operadores binarios generados comprobaban el tipo *dentro* del `&&`, así que el cortocircuito se saltaba la asignación del segundo operando. Desde la 9.ª llamada: `"x" + texto(i)` daba error falso, `==` de listas daba `falso` sin avisar, y los efectos del segundo operando se perdían (12 de 12). Arreglado con el operador coma en 4 sitios de `src/03-vm-jit.js`; 4 regresiones nuevas, `pruebas/motor.js` en 141 y las 7 suites en verde (390)
- altos verificados: repintar destruye foco, texto tecleado y scroll (1500→0); `boton`/`entrada` no aceptan estilo; `entrada` no tiene valor inicial; solo dos eventos; un segundo diccionario se pinta como texto visible; `fotogramas` se pierde con `limpiarPagina`; sin almacenamiento (`SecurityError`) ni temporizadores
- medios: atributos por `repr` (`value="nulo"`), `enPantalla` solo por ancho, 300 estilos dinámicos → 300 clases, sin `type` ni etiqueta accesible, las funciones tapan a las nativas en silencio
- después pidió hacer las fases restantes en orden ascendente; **las cinco están aplicadas**

# Fases 1–4 de la web (28-sep-2026)
- **A-1 resuelto sin reconciliar**: el anfitrión sella cada nodo con identidad (camino desde la raíz, o la `clave` que declare el programa) y cada turno de interacción es guardar → repintar → reponer foco, selección, desplazamiento y lo tecleado. Síncrono: al devolver el manejador la página ya está repuesta
- la regla de quién gana es la de los campos controlados: si el nodo **declara** su valor manda el programa siempre; si no lo declara, lo escrito es del usuario. **Llegué a esta regla por un fallo que salió usando la aplicación**, no leyendo: con la primera regla («gana el usuario mientras el programa no cambie de valor») escribir tres tareas seguidas daba «Comprar cafLlamar a Anaé»
- controles: `boton`, `entrada`, `areaTexto`, `casilla`, `desplegable`, todos con aridad variable, estilo, atributos y valor inicial. El rótulo es un `<label>` que envuelve al campo, sin ids inventados
- eventos por lista blanca de once, pasados como función en el diccionario de atributos (`{"alHacerClic": f}`); el nombre desconocido se rechaza al construir y `on…` sigue prohibido. El manejador recibe tipo, valor, marcada, tecla, x, y
- atributos: todos los diccionarios se fusionan y gana el de la derecha; `nulo`/`falso` quitan, `cierto` pone; nombres en español (`tipo`, `valor`, `clase`, `pista`…) como ya pasaba en el estilo
- memoria: `guardar`/`recuperar`/`olvidar`/`guardados`. El almacén vive en el padre (`n:alm:`) y en la zona hay un espejo en memoria, así que el programa lo ve síncrono sin ceder aislamiento; los valores viajan etiquetados, no como JSON pelado
- temporizadores: `luego(ms, fn)` y `cada(ms, fn)` con `detener(id)`; 64 vivos como tope, 15 ms mínimos, y todos se paran al empezar la siguiente ejecución. `despues` ya era el `::after` del estilo, por eso `luego`
- **el presupuesto de instrucciones se renueva en cada turno**: antes se acumulaba desde el arranque y una aplicación abierta un rato se moría por el límite
- fase 4: `enOscuro`/`enClaro`/`enImpresion`/`enMovimientoReducido`/`enAlto`; una clave `--x` sale como variable de CSS del nodo (300 barras distintas, una sola clase); aviso al tapar un nombre de la biblioteca con una función y error claro con una variable; documentado y probado que el navegador reequilibra el HTML de `crudo`
- ejemplo nuevo en el IDE, «Una aplicación de verdad»: lista de tareas con filtro en vivo, casillas, barra de progreso, reloj de un segundo y persistencia
- pruebas: suite nueva `pruebas/interaccion.js` (46) con reloj de mentira, `estilos.js` 46, `aislado.js` 69 (incluye teclear en una caja que filtra una lista, en Chromium). **8 suites, 447 pruebas**, ~32 s. El motor sigue corriendo sin cambios sobre QuickJS

# Poder crear apps (28-sep-2026)
- preguntó cuál era el siguiente paso para poder crear apps; le di tres —salir del IDE, red, fuera del navegador— y eligió «los tres, en ese orden». Los tres están hechos
- **exportar app**: un solo HTML de ~200 KB que se abre solo, sin editor ni marco aislado. No lleva marco a propósito: el marco protege *al editor* del programa que se edita, y en una app exportada no hay editor que proteger, así que corre directo y gana origen propio y `localStorage`. La arma la zona aislada con sus propias piezas (motor y anfitrión leídos de sus `<script>`), así que el IDE solo crece 6 KB
- el anfitrión (página, lienzo, tiempo, red) salió a `ide/anfitrion.js`, compartido por el IDE y las apps: con dos copias, la lógica de guardar y reponer se habría separado
- **dos fallos que solo se ven usando la app**, escribiendo tres tareas con un reloj repintando cada segundo: (1) el elemento se reemplazaba a media palabra —ahora el control enfocado no se destruye, se aparta y se vuelve a colocar, y los oyentes leen el descriptor del último pintado en vez de quedarse con la función; (2) **quitarlo del DOM disparaba `change`** (el blur implícito) y ese change llamaba al manejador del programa en mitad del repintado. Ahora los turnos se ignoran durante el desmontaje
- **red**: `pedir(url, opciones?, funcion)` no devuelve la respuesta, la entrega — la respuesta llega como un turno, igual que un clic, así que no hizo falta inventar promesas. Con `deJson`/`aJson`
- el permiso lo da quien está delante, una vez por sitio, en un cartel fuera de `#pagina`; se recuerda por sesión en el IDE y bajo `n:perm:` en una app (prefijo que el programa no alcanza, solo escribe en `n:app:`). Límites: 4 a la vez, 15 s, 2 MB, `credentials: 'omit'`, cabeceras con salto de línea rechazadas. Desde el IDE el origen es opaco: solo responden los servicios con `Access-Control-Allow-Origin: *`, y está probado como tal
- **fuera del navegador**: `leerTexto`, `escribirTexto`, `agregarTexto`, `existeArchivo`, `esCarpeta`, `listar`, `crearCarpeta`, `borrarArchivo`, `tamanoArchivo`, `argumentos`, `entorno`, `ejecutar`, `leerLinea`, `salir`. Nada de esto existe en una página: lo ofrece el anfitrión y el de la zona aislada no lo tiene
- dos intérpretes de consola con el mismo anfitrión: `util/n.js` (QuickJS) y `util/n-node.js` (Node, nuevo). Las órdenes se lanzan **sin shell** —orden y argumentos por separado— y hay prueba de que un dato con `;` no se convierte en otra orden
- los errores del mundo de fuera llegan como `error` de tipo `archivo`/`sistema`, no `motor`; `vm.error` acepta ahora el tipo
- ejemplo nuevo `ejemplos/informe.esl`: lee un CSV, lo resume y escribe el informe al lado
- el guardia nuevo de la referencia destapó que **14 funciones de estilo llevaban tiempo sin salir en el catálogo** (se declaran por ayudantes, no por `def`). La referencia pasó de 113 a 151 entradas
- **9 suites, 524 pruebas**, ~47 s. Suite nueva `pruebas/fuera.js` (46): corre cada caso por Node y por QuickJS y compara

# Módulos y FFI, en paralelo (29-sep-2026)
- preguntó si Ñ ya sirve para apps avanzadas «como C# o C++». Medí: mandelbrot 600×400×200 → C `gcc -O2` 49,3 ms · JS 62,0 · **Ñ con JIT 90,7 (×1,84 sobre C)** · Python 1473,3. La velocidad no era el problema; 2.400 líneas compilan y corren en 148 ms; y objetos con cierres que devuelven un dic de funciones dan encapsulación, herencia y polimorfismo sin tocar el lenguaje (lo que se pierde es el verificador: `p["nrma"]()` salta al ejecutar, no al compilar)
- observó «o sea hicimos otro Electron». Le concedí la parte de la interfaz web y medí la diferencia: Electron empaqueta el navegador (~150 MB/app), aquí se empaqueta el lenguaje (172 KB) y el navegador lo pone quien abre. Pero lo que de verdad lo separa: **Electron es web + acceso total al SO en un proceso; la app exportada tiene web y CERO acceso al SO**, y el intérprete de consola tiene acceso total y ninguna interfaz. Las dos mitades están separadas a propósito
- pidió módulos y FFI a biblioteca gráfica **en paralelo con subagentes**. Dos copias aisladas del árbol, dos agentes, y la fusión la hice yo
- **módulos**: `usar "lib/x.esl" como m` y `usar nombre de "…"`, con `publico` para exportar. **Ninguna palabra reservada nueva** (se reconocen por la forma de la sentencia, como ya pasaba con `y`/`o`), **cero opcodes nuevos** —`usar` compila a una nativa `' usar'`—, así que los `.elb` viejos siguen valiendo. Enlace en tiempo de compilación por prefijo `ruta\0nombre`; se descartó envolver cada módulo en una función porque habría convertido cada función del nivel superior en captura y **apagado el JIT en silencio**. Verificación de tipos cruzando archivos. Los ciclos los resuelve la elevación de funciones que ya existía. Sin cargador en el navegador, a propósito: traer código por la red sería el `cargar()` que la fase 1 decidió no tener
- **FFI**: `nativa(biblioteca, simbolo, retorno, [tipos])` devuelve un `ObjNativa` normal —`tipo()` dice `funcion`, se pasa a `mapear`, la máquina comprueba la aridad—; más `cargarNativa`, `descargarNativa`, `bibliotecasNativas`, `estructuraNativa` y `hayNativo`. Sobre **koffi** (binarios precompilados, `npm install` sin compilador); QuickJS se queda fuera porque exigiría compilar. Un puntero es un entero, una estructura es un dic por valor
- biblioteca gráfica elegida: **raylib** (DLL de 1,9 MB, solo dependencias del sistema) frente a SDL3 (2,7 MB + SDL_ttf aparte)
- verifiqué los dos ejecutando, y después **la integración que ninguno de los dos podía probar**: un módulo que envuelve raylib y exporta cinco funciones en español, más un panel de barras dibujado en una ventana nativa de verdad bajo Xvfb
- **el hallazgo que importa del FFI**: llamé a `MeasureText` después de `CloseWindow` y el proceso entero murió con `Segmentation fault` — sin error de Ñ, sin traza, sin `intentar` que valga. Todo lo que protege al programa se acaba en el borde del FFI. Lo que sí se comprueba antes de cruzar: aridad, tipos, biblioteca y símbolo, y llamar a una función cuya biblioteca se descargó
- los dos agentes encontraron **por separado el mismo defecto viejo**: `parseTipo` devolvía `T.lista`/`T.dic` sin construir, así que anotar `fn f(): dic` decía «debe devolver undefined»
- **11 suites, 735 pruebas**, ~57 s. Suites nuevas `modulos.js` (150) y `nativo.js` (55)
- el árbol fusionado ya está escrito en `D:\ProyectosJS` (29-sep)

# Tres fallos que salieron escribiendo una app de verdad (29-sep-2026)
- pidió «un código para convertirlo a app». Escribí `ejemplos/gastos.esl` (192 líneas: control de gastos con categorías, filtro, borrado, totales, barras por categoría, validación y persistencia), y **usarlo destapó tres defectos**
- **los valores de estilo no se traducían**: las propiedades iban en español desde el principio pero `{"fondo": "transparente"}` salía como `background: transparente` —CSS inválido que el navegador tira sin decir nada—. Mis propios ejemplos de la referencia («mostrar»: «ninguno», «color»: «blanco») llevaban tiempo rotos. Ahora hay diccionario de ~90 valores (colores, disposición, texto, cursores) traducidos palabra por palabra, saltándose `content`, `font-family` y las variables de CSS, donde el valor es texto libre
- **`#pagina button` le ganaba a la clase del programa**: id+elemento (0,1,0,1) contra clase (0,0,1,0), así que el estilo que escribías en un botón o una caja de texto no se veía. Las reglas base van ahora dentro de `:where(...)`, que anula la especificidad del id
- **`desplegable(…, {"valor": x})` no seleccionaba**: el anfitrión lo ponía como *atributo* del `<select>`, y en HTML eso no selecciona nada. Ahora pone la propiedad
- además, el exportador nombraba el archivo según el ejemplo elegido en el desplegable, no según el programa: en cuanto pegabas tu código el nombre era mentira. Ahora sale de la primera línea de comentario
- pruebas nuevas en `estilos.js` (58) y `aislado.js` (92), incluidas las que miden el estilo calculado en Chromium de verdad

# Decisiones de diseño
- eligió **JIT a JavaScript** para sustituir la cualidad «velocidad de C++», que le avisé que no era alcanzable en el navegador
- el JIT compila desde el AST, no desde el bytecode; el bytecode queda como formato base portable
- el JIT **rechaza los cierres** (funciones con upvalues): se quedan en el intérprete para no confundir capturas con globales
- escalonado: una función con bucles se compila en su primera llamada; el resto espera al umbral de llamadas
- bloques con llaves `{}`, no indentación, para no repetir el fallo de la v3
- `y`/`o` son operadores lógicos **y** nombres válidos: se decide por línea y por el token siguiente
- `//` es división entera; los comentarios son `#` y `/* */`

# Rendimiento medido (Node, 27-sep-2026)
- fib(30) 52 ms · bucle 20M 111 ms · criba 200k 42 ms · mandelbrot 300×200 36 ms
- más rápido que CPython 3.11 en los cuatro (×1,8 a ×10); entre ×2,8 y ×6,9 más lento que JavaScript nativo
- mejora del JIT frente al propio intérprete: ×7,7 a ×34

# Mejorar Ñ como lenguaje de propósito general (16-oct-2026)
- ecosistema, herramientas y madurez frente a JS los da por imposibles de ganar; pidió llevar al nivel de JS la expresividad, el rendimiento (lo más posible), el acceso al sistema/FFI y el trato de datos, y un plan para plataformas
- regla: clonar una versión de E8 y experimentar ahí; el original se mantiene como LTS; los cambios pasan al original solo si todo funciona, no se rompe nada y **él dice que se hagan**
- eligió registros + métodos (sin herencia) para los objetos, y empezar por rendimiento
- en motor-exp el anfitrión **ya no repinta la página completa en cada turno** (26-oct-2026)
- pidió añadir **arrastrar y soltar** a motor-exp, antes de rehacer [[codeblocks-pro]] en Ñ (26-oct-2026); lado motor hecho en `04-stdlib.js` (eventos `alArrastrar`/`alTerminarArrastre`/`alEntrarArrastre`/`alSalirArrastre`/`alSoltar`, atributos `arrastrable`/`datoArrastre`); lado `ide/anfitrion.js` también entregado (`dato` en el manejador, preventDefault de dragover sin turno); **ya está añadido en motor-exp y probado por Claude Code** (`pruebas/aislado.js` parte 13 en Chromium/Edge; `prepararArrastre()` en la raíz llena `dataTransfer`); espec en ARRASTRAR.md y en EXPERIMENTAL.md
- fase P6 hecha (26-oct-2026): Ñ corre en cualquier página con `<script type="text/ñ">` (o `src="app.esl"`, `data-destino="#app"`), motor `motor-exp/n-web.js` por jsDelivr (`…/Espanol-Like@motor-exp/motor-exp/n-web.js`; jsDelivr tarda hasta 12 h en ver un commit, y `@<commit>` lo fija); con `file://` solo vale el código dentro de la etiqueta. Fase P7: `irAPagina(ruta)`, `usar` heredado entre páginas de la misma carpeta y memoria (`guardar`) por carpeta; ÑGestión (`motor-exp/app/`, 10 HTML) es la app de ejemplo

# Pendiente
- integrar con [[codeblocks-pro]] como modo texto — dijo que eso va después, no ahora
- el JIT no alcanza los bucles de nivel superior (solo funciones): por eso los ejemplos pesados meten el trabajo en una función

# Publicación y visión
- va a publicar el proyecto y eligió licenciarlo con **Apache-2.0** (29-sep-2026)
- su visión: que cualquiera use Ñ para lo que quiera, y que **los eDSLs sean opcionales según a qué te dediques** — «si eres matemático no hace falta saber el del web, ni el de estilos, ni los otros, y viceversa»
- los llama **eDSLs**, no DSLs: van dentro de la gramática de Ñ, sin sintaxis propia
- llama **«el libro»** a `referencia-stdlib.html`, la página generada de la biblioteca estándar (30-sep-2026)
- llama **E6** al Ñ normal «hardcodeado» (ningún eDSL activado) y **E8** al motor con los eDSLs activables; si un archivo no activa ninguna librería usa E6, y si activa una pasa a E8. Ojo: E8 es su nombre, nada que ver con el V8 de JavaScript
- llama **C1EÑ** («Cuda 1 Engine of Ñ») al motor para correr Ñ en GPU (las T4 ×2 de Kaggle) (13-oct-2026); también quiere que C1EÑ sea un **motor/perfil propio** con `numerico` y NEÑ abiertos nativamente, sin tener que activarlos con `usar` — hecho como perfil del mismo motor (`bundle-c1en.js`, `c1en.html`, `--c1en`), no como copia
- llama **NEÑ** («Numeric Extension for Ñ») al mega eDSL de matemáticas para C1EÑ (tensores, resolucionador de fórmulas, álgebra lineal, Fourier…), «sin perder el estilo de Ñ y su verbalización» (13-oct-2026); existe como eDSL `nen`, ver claude/n-nen-c1en.md en el proyecto
- corrió el cuaderno de C1EÑ en Kaggle con las dos T4 (13-oct-2026): el camino GPU funcionó en hardware real
- para competir en velocidad eligió que C1EÑ tenga **su propio «cuBLAS» y núcleo de CPU propio**, sin depender de cuBLAS/cuFFT de NVIDIA ni de OpenBLAS/MKL (20-oct-2026)
- eligió **compatibilidad con el modo anterior en vez de mudanza limpia**, así que no hay que migrar los nombres que ya existen (29-sep-2026)
- el nicho al que más alcance le ve para Ñ es **el primer semestre de programación en universidades** (donde hoy está PSeInt); también le gusta mucho la idea de bloques→texto conectando [[codeblocks-pro]] con Ñ (4-oct-2026)
- pidió «un micro motor para PSeInt» en `D:\ProyectosJS\PSeInt\` (5-oct-2026): existe como front-end —la notación de PSeInt corre en el motor de Ñ, traducida línea a línea, `node PSeInt\correr.js programa.psc`— sin tocar la gramática de Ñ; le preocupaba si eso obligaba a licenciar en GPL: no, no lleva código de PSeInt y Ñ sigue Apache-2.0. Todavía no está en el IDE (se escribe en un editor cualquiera y se corre desde consola)

# Dónde vive
- pidió guardarlo en "D:\ProyectoJS"; la carpeta real en disco es `D:\ProyectosJS` (en plural) — él la nombra en singular
- ahí quedaron `espanol-like-v4.html`, su `index.html` de la v3 sin tocar, y `motor\` con `src\`, pruebas, LEEME y scripts de build
- en GitHub: `github.com/diegovelandiabarajas1-lang/Espanol-Like` (su usuario es `diegovelandiabarajas1-lang`; el repo conserva el nombre antiguo del proyecto y ya tenía historia propia antes del primer push de la versión actual, oct-2026)
- quiere el repo en tres ramas (20-oct-2026): `main` = la LTS, `c1en` y `motor-exp`, cada una con el repo completo; lo de `motor-exp` se fusiona a la LTS periódicamente, cuando él lo decide
- la rama `c1en` (`motor-c1en/`) es **la LTS de C1EÑ**: toda la experimentación de C1EÑ va en `motor-exp`, y a `c1en` solo pasa cuando él lo dice (21-oct-2026)
- quiere Ñ en cualquier página web con `<script type="text/ñ">` (también `text/n`), cargando el motor (`n-web.js`) desde jsDelivr desde su GitHub (21-oct-2026)
- lo que no pertenece al proyecto Ñ ni al motor pero vale la pena guardar va a `D:\ProyectoPersonal`; lo que toca borrar, a `D:\ProyectosJS\borrar` (21-oct-2026)
- se pasa a trabajar Ñ con Claude Code (corre la CLI en su PC); el contexto para retomar Ñ va en `D:\ProyectoPersonal\ContextoD`, que Claude Code lee (21-oct-2026)
- para las apps de Ñ prefiere el modelo de **motor instalado una vez en el PC** (como Python/Java), con cada app siendo solo su programa, en vez de empaquetar el motor dentro de cada app (15-oct-2026); orden acordado: `.elb` de varios archivos → `empaquetar.js --ligero` → instalador que registre `.esl`/`.elb`
- probó `empaquetar.js --ventana` en su Windows (15-oct-2026): el `.exe` se generó y corrió (sin consola, con cuadro de error); solo faltaba `raylib.dll` junto al ejecutable
- para bibliotecas externas (p. ej. SQLite) prefiere **no integrarlas y hacer un eDSL propio de Ñ que cubra la necesidad**; la base de datos será un almacén propio (4-nov-2026)
