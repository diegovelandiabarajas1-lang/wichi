# validarconfig.js

"node validarconfig.js config.json" lee un objeto JSON con los campos "puerto" (número), "host" (texto),
"maxConexiones" (número) y "modo" (texto), valida estas reglas:
- puerto: entero entre 1 y 65535.
- host: texto no vacío (sin contar espacios).
- maxConexiones: entero positivo (> 0).
- modo: uno de "produccion", "desarrollo", "pruebas".

Si todo cumple, imprime "válido" (código de salida 0, sin modificar el archivo).
Si algo no cumple, imprime "inválido: " seguido de los problemas encontrados separados por "; " (código 0, sin
modificar el archivo).

Con la bandera "--corregir" ("node validarconfig.js config.json --corregir"):
- Si el archivo ya era válido, imprime "ya era válido" y no lo modifica.
- Si no era válido, corrige cada campo problemático con un valor por defecto seguro (puerto fuera de rango o no
  entero -> 1 si es menor a 1 o no es entero válido, 65535 si es mayor a 65535; host vacío/inválido -> "localhost";
  maxConexiones inválido -> 1; modo inválido -> "produccion"), deja los campos correctos tal cual, reescribe el
  archivo con `JSON.stringify(datos, null, 2)` más un salto de línea final, e imprime "corregido".

Si falta el argumento del archivo, o el archivo no existe, termina con un código de salida distinto de 0.
