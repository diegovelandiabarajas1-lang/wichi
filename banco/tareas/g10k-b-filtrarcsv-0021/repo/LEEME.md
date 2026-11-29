# filtrarcsv.js

"node filtrarcsv.js archivo.csv COLUMNA OP VALOR" lee un CSV (con encabezado) e imprime en stdout el mismo
encabezado seguido de las filas donde el valor de COLUMNA cumple "valorDeLaFila OP VALOR". OP es uno de:
=, !=, >, <, >=, <=

Si tanto el valor de la fila como VALOR son números válidos, la comparación es numérica; en caso contrario se
comparan como texto (con los mismos operadores, en orden lexicográfico para >, <, >=, <=).

Si no queda ninguna fila, se imprime solo el encabezado.

Si falta algún argumento, el archivo no existe, la columna no existe en el encabezado, o OP no es uno de los
listados, termina con código de salida distinto de 0.
