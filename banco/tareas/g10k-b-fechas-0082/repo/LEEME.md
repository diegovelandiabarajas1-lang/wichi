# fechas.js

"node fechas.js archivo.csv COLUMNA" lee un CSV (con encabezado) e imprime en stdout el mismo CSV con la columna
COLUMNA normalizada: cada valor está escrito como "dd/mm/yyyy" o "dd-mm-yyyy" (día y mes pueden tener 1 o 2
dígitos; año de 4 dígitos) y se convierte al formato ISO "yyyy-mm-dd" (día y mes con 2 dígitos, con cero a la
izquierda si hace falta).

Si falta algún argumento, el archivo no existe, la columna no existe, o algún valor de esa columna no tiene el
formato dd/mm/yyyy o dd-mm-yyyy, o el día no está entre 1 y 31, o el mes no está entre 1 y 12, termina con código
de salida distinto de 0 (y no imprime ningún CSV).
