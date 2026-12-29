# Soporte a largo plazo: Wichi CLI 1.x

El CLI se distribuye como el archivo `wichi-cli.tgz` de cada release de Wichi. Tiene su propia versión (`package.json`).

## Qué entra en 1.x
- Correcciones de errores y de seguridad.
- Ajustes necesarios para que siga funcionando (cambios del proveedor de modelos, versiones de Node con soporte).

No entran funciones nuevas ni cambios de comportamiento. Lo nuevo irá en la versión 2.x.

La 1.1.0 y la 1.2.0 son la excepción: antes de estabilizar, el dueño del proyecto pidió archivos, comandos, razonamiento visible, la nueva pantalla (1.1.0) y `--actualizar`, la barra para escribir, detener con Esc y los adjuntos (1.2.0).

## Compatibilidad que se mantiene en 1.x
- **Órdenes y opciones** de `wichi` y sus códigos de salida (0 correcto, 1 error, 2 uso incorrecto).
- **Configuración:** `esquema: 1`. Se pueden añadir campos opcionales; no se quitan ni cambian de significado.
- **Variables de entorno** listadas en el README.
- **Node.js:** 22 o más nuevo.
- **Nodo remoto:** cualquier Wichinion que ofrezca `/api/info`, `/api/session`, `/api/session/active` y, por sesión, `prompt`, `message`, `permission` e `interrupt`.

## El núcleo
`nucleo/` es una copia sin cambios de `motor/src` (Wichi 0.5.82). No se sincroniza sola: cada actualización es deliberada y debe pasar `npm test`.
Las restricciones del CLI están en `src/nucleo.js`, que quita herramientas del registro y sustituye las instrucciones del agente. Si se actualiza el núcleo, la prueba 4 comprueba que sigan aplicándose.

## Al publicar una release de Wichi
1. Pasar `npm test` en la carpeta del CLI.
2. Si el CLI cambió, subir `version` en `package.json`.
3. Ejecutar `npm pack`, renombrar el resultado a `wichi-cli.tgz` y adjuntarlo a la release, con su suma en `SHA256SUMS.txt`.

Toda release marcada como `latest` debe llevar `wichi-cli.tgz`; si falta, el comando de instalación deja de funcionar.
