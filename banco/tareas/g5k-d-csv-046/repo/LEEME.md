# csv.js

"node csv.js archivo.csv COLUMNA --suma|--promedio" lee un CSV con encabezado en la primera línea (separado por
comas, sin comillas ni comas dentro de los valores) y calcula la suma o el promedio (redondeado a 4 decimales) de
los valores de la columna COLUMNA (buscada por nombre exacto en el encabezado) en todas las filas. Imprime solo el
número resultante.

Si falta algún argumento, el archivo no existe, la columna no existe en el encabezado, o algún valor de esa
columna no es numérico, termina con código de salida distinto de 0.
