# json2csv.js

"node json2csv.js entrada.json salida.csv" lee un archivo JSON con un arreglo de objetos planos (todos con las
mismas claves, sin comas dentro de los valores) y escribe en salida.csv una primera línea con los nombres de las
claves del primer objeto (separados por coma) y luego una línea por objeto, en el mismo orden de claves. Los
valores se escriben así: números con `String(numero)`, booleanos como "true"/"false", y texto tal cual.

Al terminar imprime "OK: N filas" (N = cantidad de objetos).

Si faltan los dos argumentos, el archivo de entrada no existe, o el arreglo está vacío, termina con código de
salida distinto de 0.
