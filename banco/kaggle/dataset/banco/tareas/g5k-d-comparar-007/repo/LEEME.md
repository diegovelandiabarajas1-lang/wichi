# comparar.js

"node comparar.js a.txt b.txt" compara los dos archivos línea por línea (por posición: línea 1 con línea 1, línea
2 con línea 2, etc.) e imprime "N diferencias" donde N es la cantidad de posiciones donde las líneas no son
exactamente iguales. Si un archivo tiene más líneas que el otro, las líneas que sobran cuentan todas como
diferentes (comparadas contra una línea vacía inexistente).

Si falta algún archivo, o alguno de los dos no existe, termina con código de salida distinto de 0.
