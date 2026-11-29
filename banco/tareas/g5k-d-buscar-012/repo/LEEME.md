# buscar.js

"node buscar.js PATRON archivo.txt" imprime, una por línea, las líneas del archivo que contienen PATRON como
subcadena literal (sensible a mayúsculas/minúsculas), con el formato "N:línea" (N = número de línea, empieza en 1).
Si ninguna línea contiene el patrón, no imprime nada (stdout vacío) y termina con código 0.

Si falta el patrón o el archivo, o el archivo no existe, termina con un código de salida distinto de 0.
