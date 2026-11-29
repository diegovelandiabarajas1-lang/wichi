# validar.js

"node validar.js archivo.json" dice si el archivo tiene JSON válido:
- Si es válido, imprime "válido" y termina con código 0.
- Si NO es válido, imprime "inválido: <motivo breve>" y termina con código 0 (determinar que es inválido es un
  resultado válido de la herramienta, no un error).

Con la bandera "--formatear" ("node validar.js archivo.json --formatear"):
- Si el JSON es válido, reescribe el archivo con indentación de 2 espacios (igual a `JSON.stringify(datos, null, 2)`
  más un salto de línea final), imprime "formateado" y termina con código 0.
- Si el JSON es inválido, NO toca el archivo, imprime "inválido: <motivo>" y termina con un código de salida
  distinto de 0.

Si no se pasa ningún archivo, o el archivo no existe, termina con un código de salida distinto de 0.
