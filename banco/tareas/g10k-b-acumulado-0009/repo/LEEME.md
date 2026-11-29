# acumulado.js

"node acumulado.js archivo.csv COLUMNA" lee un CSV (con encabezado) e imprime en stdout el mismo CSV con una
columna nueva al final llamada "acumulado": para cada fila (en el orden en que aparecen), el valor es la suma de
COLUMNA desde la primera fila hasta esa fila (incluida), redondeada a 2 decimales fijos (ej. "150.00").

Si falta algún argumento, el archivo no existe, la columna no existe, o algún valor de esa columna no es un
número válido, termina con código de salida distinto de 0.
