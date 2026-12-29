# Wichi CLI (LTS)

Wichi en la terminal: ligero, sin ventanas y sin Docker. Trabaja con los archivos de tu carpeta. Para Windows, macOS y Linux.

## Instalar

Necesitas [Node.js](https://nodejs.org) 22 o más nuevo. En Windows: `winget install OpenJS.NodeJS.LTS`.

```
npm install -g https://github.com/diegovelandiabarajas1-lang/wichi/releases/latest/download/wichi-cli.tgz
```

No hace falta Git ni descargar el repositorio: el CLI es un archivo de cada release de Wichi. Para actualizar: `wichi --actualizar` (o `wichi --update`). Para quitarlo: `npm uninstall -g wichi-cli`.
Todavía no está en el catálogo de `winget`.

En Linux, si `npm` pide permisos, usa un Node instalado para tu usuario o `npm config set prefix ~/.local`.

## Usar

Abre la terminal **en la carpeta donde quieras trabajar**:

```
wichi clave                 # una vez: tu clave gratuita de https://build.nvidia.com
wichi                       # conversación; /salir para terminar
wichi "crea un package.json para este proyecto"
wichi --actualizar          # instala la versión más reciente
wichi help                  # guía de todas las órdenes (también aparece si aún no hay clave)
```

### La barra, detener y adjuntar

Escribes en un recuadro: `Enter` envía, `Alt+Enter` o `Ctrl+J` hacen un salto de línea y las flechas recuperan mensajes anteriores.

**Detener:** pulsa `Esc` mientras Wichi trabaja (o responde `d` cuando pida permiso). La conversación se conserva. Lo que ya se hubiera ejecutado no se deshace.

**Adjuntar archivos:** `/adjuntar ruta`, escribir `@archivo` dentro del mensaje, arrastrar el archivo a la ventana y pulsar `Enter`, o `wichi -a archivo "pregunta"`.
Admite texto (hasta 200 KB) e imágenes (hasta 4 MB; solo las ve un modelo con visión). PDF, Word y comprimidos todavía no. El contenido se envía al proveedor del modelo.

En la conversación verás el **razonamiento** del modelo (si el modelo lo entrega), cada herramienta que usa y cada cambio en tus archivos.
Órdenes: `/ayuda`, `/nuevo`, `/razonamiento` (mostrar u ocultar), `/estado`, `/salir`.

## Archivos, comandos y permisos

| Sin preguntar | Pregunta antes |
|---|---|
| Calcular, buscar en la web | Crear, editar, mover o renombrar archivos |
| Leer y buscar en la carpeta actual | Ejecutar comandos (PowerShell en Windows, `sh` en macOS y Linux) |

Antes de aceptar ves el cambio. Respuestas: `s` sí, `n` no, `v` ver completo, `t` aceptar el resto de cambios de archivos de esta conversación (los comandos y los cambios delicados siguen preguntando). Sin terminal interactiva se rechaza.

- Las herramientas de archivos **no salen de la carpeta donde abres `wichi`**, y no leen `.env`, claves privadas ni la carpeta de Wichi.
- **Un comando aprobado sí puede tocar cualquier cosa** a la que tenga acceso tu usuario: léelo antes de aceptarlo.
- Lo que Wichi lee de tus archivos se envía al proveedor del modelo como parte de la conversación.
- Después de leer algo de la web, abrir otra página también pregunta.

## Qué corre aquí y qué se delega

| En tu equipo | En el nodo remoto (opcional) |
|---|---|
| Wichinion (solo escucha en 127.0.0.1, puerto al azar) | Base de conocimiento, proyectos y notas |
| Archivos y comandos de la carpeta actual | Procesos pesados |
| ALU: suma, resta, multiplicación, división, potencia entera, raíz, módulo, comparación | Conectores y agentes del Wichinion completo |
| Búsqueda web, lectura de páginas y compresión de contexto | |

**Límites del CLI**

- **No hay base de conocimiento local**, ni memoria permanente, proyectos, notas, skills o `AGENTS.md`.
- Sin escritorio virtual, puente de Chrome, conectores, subagentes ni voz.
- La ALU no calcula logaritmos ni trigonometría.
- Cada conversación empieza de cero al volver a abrir el CLI. No hay «deshacer» de los cambios: usa Git si lo necesitas.
- El modelo corre en el proveedor (NVIDIA u otro compatible con OpenAI): hace falta internet.
## Nodo remoto (VPS)

El nodo es un Wichinion completo. En el VPS, con Docker:

```
curl -LO https://github.com/diegovelandiabarajas1-lang/wichi/releases/latest/download/wichi-cli.tgz
tar -xzf wichi-cli.tgz
cd package/ejemplos/vps
cp .env.ejemplo .env     # rellena dominio, contraseña y clave
docker compose up -d --build
```

En tu equipo:

```
wichi remoto conectar https://wichi.tu-dominio.example
wichi remoto estado
wichi "busca en mi base qué decidimos sobre el proyecto X"   # delega solo lo necesario
wichi --remoto "revisa los pendientes"                        # todo en el nodo
```

- Se exige HTTPS fuera de tu red privada o Tailscale.
- `remoto conectar` guarda la contraseña en `~/.wichi-cli/config.json` (solo legible por tu usuario en macOS y Linux). Para no guardarla, usa `claveEnv` como en `ejemplos/config.remoto.json`.
- Al delegar, la tarea que redacta el modelo sale hacia tu nodo sin preguntarte. Lo que el nodo pida permiso para hacer te lo pregunta el CLI; si no hay terminal interactiva, se rechaza.
- Si el nodo no responde, el CLI lo dice y sigue con lo que puede hacer solo. Las lecturas se reintentan; los envíos no, para no ejecutar dos veces la misma tarea.

## Configuración

`~/.wichi-cli/config.json` (ejemplos en `ejemplos/`). `WICHI_HOME` cambia la carpeta. Las variables mandan sobre el archivo:
`NVIDIA_API_KEY`, `WICHI_MODELO`, `WICHI_MODELO_URL`, `WICHI_REMOTO_URL`, `WICHI_REMOTO_USUARIO`, `WICHI_REMOTO_CLAVE`.

La clave guardada con `wichi clave` va cifrada con un secreto que está en la misma carpeta: evita que se lea de un vistazo, no protege de quien ya accede a tu usuario.
