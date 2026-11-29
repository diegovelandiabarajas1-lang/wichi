# ordenarcsv.js

"node ordenarcsv.js archivo.csv COLUMNA [--numerico] [--invertido]" lee un CSV (con encabezado) e imprime en
stdout el mismo CSV (encabezado igual, filas reordenadas) ordenado por la columna COLUMNA.
- Por defecto el orden es alfabético (lexicográfico) sobre el texto de esa columna.
- Con "--numerico", el valor de esa columna se trata como número y se ordena numéricamente.
- Con "--invertido", el orden resultante (alfabético o numérico) se invierte.

Si falta el archivo o la columna, el archivo no existe, o la columna no está en el encabezado, termina con
código de salida distinto de 0.
