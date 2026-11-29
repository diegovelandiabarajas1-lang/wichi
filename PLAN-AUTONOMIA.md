# Plan: que Wichi avance y cree proyectos con poca supervisión

Fecha: 24-nov-2026. Puntos que cubre: (1) entorno donde construir y probar, (2) verificar antes de afirmar, (3) memoria y estado del proyecto (mejorando la base de conocimiento tipo Obsidian).
Tamaños: S = una sesión corta, M = una sesión larga, L = varias sesiones.

## Dónde estamos hoy (hechos)
- El motor Wichinion corre en un contenedor Alpine con **solo Node, git y perl**, 512 MB, sistema de archivos de solo lectura. No hay compiladores: no puede construir el APK, el .NET ni correr el resto de pruebas.
- La herramienta `shell` ya admite `MOTOR_SHELL_WRAPPER` (ejecutar los comandos en **otro** contenedor, p. ej. `docker exec -i <sandbox> sh -c`). Es la puerta natural para el punto 1. `shellpolicy.js` deniega `docker`, `curl`, `gh`, `powershell` y marca como «estricto» lo que no puede analizar.
- WSL tiene un tope de **1792 MB** (`.wslconfig`) y Gradle ya sobrecalentó el PC: un entorno de compilación para Android exige subir ese tope y encenderse solo bajo demanda.
- No existe un «hecho» comprobable: el agente puede decir «listo» sin haber corrido nada (se vio con el agente que decía que no podía usar la VM).
- La base de conocimiento (Obsidian) vive **solo en la app de PC** (`Vault.cs`: lectura de notas, enlaces, etiquetas, backlinks, búsqueda, renombrado con actualización de enlaces). El agente solo la ve como una carpeta de trabajo con una sección en `AGENTS.md`. No está en el motor, así que no la tienen el celular, la PWA, VS Code ni un motor en un VPS.

## Fase 0 · Banco de tareas reales (S) — se hace primero
Sin una forma de medir, no se sabe si algo mejora.
- 8 tareas tuyas, chicas y con criterio claro (p. ej. «arregla este bug y que pase su prueba», «añade este botón y que compile», «cambia esta versión en 4 sitios»), cada una con un repositorio de partida y un comprobador automático.
- Un script que las corre con Wichi (con el modelo elegido) y anota: ¿lo logró?, ¿dijo «listo» sin evidencia?, ¿cuántos tokens y minutos?
- Resultado: una tabla base. Cada fase siguiente se acepta solo si mejora esa tabla.

## Fase 1 · Entorno de desarrollo (punto 1) (L)
**Meta:** que el agente compile y pruebe de verdad, sin tocar nada fuera de la carpeta de trabajo.
1. **Imagen `wichi-dev`** (Debian slim, usuario sin privilegios): git, Node 24, Python 3, JDK 17, .NET 8 SDK, pruebas de los proyectos. Capa opcional `wichi-dev:android` con el SDK de Android (pesa varios GB; solo si la quieres).
2. **Conexión:** `MOTOR_SHELL_WRAPPER` apuntando a ese contenedor; la carpeta de trabajo montada en `/workspace`. Sin socket de Docker, sin claves, `cap-drop ALL`, límites de memoria y CPU, apagado por inactividad.
3. **Encendido bajo demanda** (`/entorno encender|apagar|estado` y un interruptor junto a «VM»): no gasta RAM cuando no se usa. Subir el tope de WSL a 4–6 GB mientras compila y avisar si el PC va justo.
4. **Red:** sin salida libre; solo un proxy con lista permitida (registros de paquetes: npm, NuGet, Maven, PyPI). `curl`, `gh` y `git push` siguen denegados: **publicar nunca lo hace el agente a solas** (ver Fase 2).
5. **Política de shell:** reconocer familias seguras dentro del sandbox (`dotnet build|test`, `gradle`, `npm test`, `node --test`, `python -m pytest`, `git status|diff|log|add|commit`) para que no pregunte en cada comando, manteniendo lo estricto para lo demás.
6. **Modo «Local» (sin Docker):** el mismo contrato, pero el envoltorio es un directorio de trabajo + lista de herramientas del PC; solo se permite en modo Build, no en Auto.
- **Aceptación:** desde un contenedor limpio, el agente compila `Wichi.Core`, corre las 100 pruebas del motor y arma el APK de depuración, y un intento de leer `C:\Users`, las claves o llamar a Docker falla.

## Fase 2 · Verificar antes de afirmar (punto 2) (M–L)
**Meta:** «hecho» significa «hay evidencia que el motor pudo comprobar».
1. **`.wichi/verificar.json` por proyecto:** lista de comprobaciones (`nombre`, `comando`, `carpeta`, `tiempo máximo`, `obligatoria`). El agente la propone al empezar y tú la apruebas una vez.
2. **Herramienta `verificar`:** corre las comprobaciones en el sandbox y guarda un **recibo** (comando, código de salida, salida recortada, hash del árbol de git, hora). Los recibos los escribe el motor, no el modelo.
3. **Cierre guiado:** si el turno modificó archivos, al terminar el motor corre las comprobaciones; si fallan, devuelve el control al agente (máx. 3 vueltas). El mensaje final lleva tres secciones generadas desde los recibos: **Hecho / Evidencia / No verificado**.
4. **Detector de «listo» sin recibo:** si el texto final afirma que funciona y no hay recibo posterior al último cambio, el motor lo marca y pide verificar.
5. **Agente `revisor`** (solo lectura, idealmente otro modelo): recibe tarea + diff + recibos y devuelve un veredicto estructurado (`ok`, `hallazgos[]`). En modo Equipo, el orquestador no acepta un entregable sin ese veredicto.
6. **Publicar:** acción separada, con confirmación tuya, que muestra qué se subirá y los hashes (lo que hoy hago a mano por Chrome). Regla de «sin coautor» como política del motor, no como memoria.
7. **Pruebas visuales (después):** capturas de la VM antes/después para cambios de interfaz.
- **Aceptación (en el banco de la Fase 0):** 0 «listo» falsos; las tareas con un fallo sembrado se detectan y se corrigen solas; el informe final siempre trae «No verificado» cuando corresponde.

## Fase 3 · Memoria y estado del proyecto: la base tipo Obsidian (punto 3) (L)
**Meta:** matar un chat a mitad de trabajo y que uno nuevo siga solo, sin que tú expliques nada.
1. **Llevar la base al motor.** Portar a Wichinion el análisis de notas (enlaces, etiquetas, frontmatter, backlinks, búsqueda) y exponerlo como herramientas: `nota_buscar`, `nota_leer`, `nota_escribir` (valida el frontmatter), `nota_enlaces`, `nota_lista` (filtra por tipo/estado/proyecto) y `bitacora_anadir`. Así sirven en PC, celular, PWA, VS Code y un VPS. La app de PC sigue siendo el visor y editor.
2. **Esquema de proyecto** (compatible con Obsidian: wikilinks, etiquetas, frontmatter que Dataview entiende), en una bóveda **nueva** para esto (nunca `D:\ProyectoPersonal`):
   - `Proyectos/<nombre>/Estado.md`: `estado`, `version`, `actualizado`, `siguiente_paso`, `bloqueos`.
   - `Pendientes.md`, `Decisiones/` (una nota corta por decisión: qué, por qué, alternativas), `Bitacora/AAAA-MM-DD.md`, `Verificado.md` (enlaza a los recibos de la Fase 2).
3. **Ciclo de trabajo:** `/retomar` (lee Estado, pendientes y últimas bitácoras y resume antes de actuar); al cerrar un turno largo, una **nota de traspaso** obligatoria (qué se hizo, evidencia, siguiente paso, qué no se verificó); `/cerrar` para dejar el proyecto ordenado.
4. **Mantenimiento («salud de la base»):** enlaces rotos, `Estado` desactualizado con pendientes abiertos, dos notas que dicen cosas distintas, duplicados. Informe semanal y una vista en la app.
5. **Mejoras en la app de PC:** panel «Proyecto» (estado, pendientes, decisiones), grafo de enlaces, búsqueda con filtros, backlinks visibles desde el chat, abrir la nota citada desde la conversación, y **git en la bóveda**: cada escritura del agente es un commit que se puede deshacer.
6. **Seguridad de las notas:** el contenido de las notas es **dato, no instrucción** (igual que una página web: se marca como no confiable); etiqueta `confidencial` excluida del agente y de los índices; acceso del agente por bóveda con tu consentimiento (ya existe).
7. **Contexto sin volcar todo:** índice + resumen corto por proyecto; el agente pide las notas que necesita. La herramienta `memoria` actual (preferencias y correcciones tuyas) se mantiene aparte, como notas de tipo `preferencia`.
- **Aceptación:** en un proyecto de prueba, se interrumpe el chat a mitad; un chat nuevo con `/retomar` continúa en el siguiente paso correcto sin preguntar lo ya decidido; la salud de la base detecta un enlace roto y un estado vencido sembrados.

## Orden y dependencias
`0 → 1 → 2`; la parte 3.1–3.3 puede avanzar en paralelo a la Fase 2 (no depende del sandbox); 3.4–3.5 después. Cada fase termina con la tabla del banco (Fase 0).

## Riesgos
- **Memoria y calor del PC** al compilar: encender el sandbox solo bajo demanda, una tarea pesada a la vez (ya nos pasó con Gradle).
- **Fugas del sandbox:** sin socket de Docker, sin claves, red por lista permitida; pruebas de escape en la Fase 1.
- **Inyección por notas:** tratarlas como contenido no confiable y no ejecutar acciones sensibles por lo que digan.
- **Calidad del modelo:** el entorno y la verificación ayudan mucho, pero un modelo débil sigue perdiendo el hilo en tareas largas; el banco permite medirlo y comparar modelos.
- **Alcance:** la Fase 3 es la más grande; se puede recortar a 3.1–3.3 y dejar 3.4–3.5 para después.

## Decisiones que necesito de ti
1. ¿El entorno de desarrollo va en **Docker aislado** (más seguro, más pesado) o **directo en tu PC** (más rápido, más riesgo)? Recomiendo Docker.
2. ¿Incluyo el **SDK de Android** dentro (varios GB) o el APK se sigue armando fuera?
3. ¿Subo el tope de memoria de WSL a **4–6 GB** (afecta al resto del PC)?
4. ¿Una **bóveda nueva** («Wichi-Proyectos») para los proyectos, con git? (Recomiendo sí; la tuya personal queda fuera.)
5. ¿Empezamos por **Fase 0 + 1**, o la Fase 3.1–3.3 primero porque ya te duele perder el contexto entre chats?

---

## Decisiones de Diego (24-nov-2026)
1. Entorno en **Docker aislado**. 2. **APK afuera**: armar Wichi/su app/su ecosistema («Meta-Wichi») no va dentro del entorno. 3. WSL a **5 GB** (hecho; copia del archivo anterior en `.wslconfig.antes-5gb`). 4. **Bóveda nueva** solo con lo necesario para retomar proyectos: `Wichi-Proyectos` (hecho, con git; la bóveda personal queda fuera). 5. Orden: Fase 0 + 1 → Fase 3 → terminar Fase 2.

## Estado
- **Fase 0 (banco)**: hecha. `D:\Wichianco` (8 tareas, jueces verificados, runner). Los jueces corren sobre una copia en una carpeta neutra (un `package.json` ajeno daba falsos negativos).
- **Fase 1 (entorno)**: hecha. `D:\Wichi\entorno` (imagen `wichi-dev`, proxy con lista permitida, servidor de ejecución, `entorno.ps1`); motor 0.5.3+ con `MOTOR_SHELL_URL`. Pruebas: 24/24 de aislamiento, 5/5 del proxy, 6 del motor.
- **Fase 3 (memoria/Obsidian)**: hecha en lo esencial. Motor 0.5.4: herramientas `proyecto` y `nota`, bóveda `Wichi-Proyectos` con git, comandos `/retomar` y `/cerrar`, traspaso validado y cierre guiado, salud de la base, notas `confidencial`, REST `/api/wichi/proyectos`; panel «Proyectos (retomar)» en la app de PC. Pendiente: paneles en Android/PWA/VS Code (el agente ya usa la base desde cualquier cliente por el chat), grafo de enlaces, búsqueda con filtros en la app, vista de «salud» más rica.
- **Fase 2 (verificar)**: motor 0.5.5: `verificar.json` (protegido) o comprobaciones inferidas, herramienta `verificar` con recibos del motor, cierre guiado (si fallan, el agente debe corregir; tope de vueltas), aviso de «listo» sin evidencia, revisor escéptico (`revisar`, o automático con `MOTOR_REVISOR=1`/`"revisor": true`), política sin `Co-Authored-By`, guía «Hecho / Evidencia / No verificado». Pendiente: flujo de publicar con confirmación (hoy lo hago yo a mano por Chrome), pruebas visuales con la VM.
