# csv2json.js

"node csv2json.js entrada.csv salida.json" lee un CSV (primera línea = encabezados separados por coma, sin
comillas) y escribe en salida.json un arreglo de objetos JSON (indentado con 2 espacios, con salto de línea
final), uno por fila. Cada valor se convierte así:
- Si el texto es un número (entero o decimal, puede tener signo "-"), se guarda como número.
- Si el texto es exactamente "true" o "false", se guarda como booleano.
- En cualquier otro caso, se guarda como texto tal cual.

Al terminar imprime "OK: N filas" (N = cantidad de filas de datos, sin contar el encabezado).

Si faltan los dos argumentos, o el archivo de entrada no existe, termina con código de salida distinto de 0.
