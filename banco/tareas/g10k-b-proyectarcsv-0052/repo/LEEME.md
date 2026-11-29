# proyectarcsv.js

"node proyectarcsv.js archivo.csv col1,col2,..." lee un CSV (con encabezado) e imprime en stdout un nuevo CSV
con SOLO las columnas listadas (separadas por coma, sin espacios), en el orden dado, tanto en el encabezado como
en cada fila.

Si falta algún argumento, el archivo no existe, o alguna columna de la lista no existe en el encabezado, termina
con código de salida distinto de 0.
