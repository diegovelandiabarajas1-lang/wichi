## Gestionar las apps del escritorio virtual desde la app (sin editar JSON ni PowerShell)

El escritorio virtual (VM «pantalla») solo deja abrir aplicaciones de un catálogo cerrado: el agente nunca elige de dónde
descarga nada, solo pide el `id` de algo que tú ya aprobaste. Hasta ahora, aprobar algo nuevo era editar un JSON a mano y
calcular su huella SHA-256 tú mismo. Ahora se gestiona desde Mi PC → Escritorio virtual (VM):

- **Crear** la VM desde la app si aún no existe (antes había que ir a PowerShell).
- **Aplicaciones instalables**: lista con lo que ya tienes, botón «Quitar», y «+ Agregar aplicación» con un formulario
  (nombre, descripción, dirección https, qué archivo abrir, argumentos, tamaño máximo). La huella SHA-256 la calcula la
  propia app descargando el archivo una vez — nunca te la pide.
- Funciona igual uses Wichinion «Con Docker» o «Sin Docker»: la VM siempre es su propio contenedor Docker.

Solo escritorio (Windows y Mac, mismo código); Android y la PWA no tienen escritorio virtual.

Archivos: AI-Mobile.apk (Android, sin cambios en esta versión), Wichi-win-x64.zip, Wichi-win-x64-local.zip (con Wichinion
y la pasarela, sin Docker) y Wichi-macOS.tar.gz.
