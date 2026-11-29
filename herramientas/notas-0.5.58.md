## Los archivos e imágenes que adjuntas ahora sí llegan al modelo, y pegar una imagen funciona

Dos bugs reales, reportados por Diego:

- **El modelo nunca veía lo que adjuntabas.** El motor guardaba el archivo o la imagen en el mensaje, pero al armar
  lo que de verdad se envía al modelo solo mandaba el texto — el adjunto se perdía en silencio. Esto afectaba a
  **todos los clientes** (escritorio, Android, PWA, VS Code), porque el bug estaba en el servidor. Arreglado: las
  imágenes llegan de verdad (la app cambia sola a un modelo que ve imágenes si hace falta); si el modelo no ve
  imágenes, o el archivo no es una imagen, al menos se le avisa por su nombre en vez de desaparecer sin dejar rastro.
- **Escritorio: pegar (Ctrl+V) una imagen o un archivo copiado no hacía nada.** El cuadro de mensaje solo sabía pegar
  texto. Ahora, si el portapapeles trae un archivo o una imagen, se adjunta solo (igual que con el clip o arrastrando);
  si no, pega el texto como siempre.

Archivos: AI-Mobile.apk (Android, sin cambios en esta versión), Wichi-win-x64.zip, Wichi-win-x64-local.zip (con
Wichinion y la pasarela, sin Docker) y Wichi-macOS.tar.gz.
