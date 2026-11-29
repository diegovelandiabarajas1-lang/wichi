# rellenar.js

"node rellenar.js archivo.csv COLUMNA VALOR" lee un CSV (con encabezado) e imprime en stdout el mismo CSV con
todos los valores VACÍOS (texto vacío) de la columna COLUMNA reemplazados por el texto VALOR. Las demás columnas
y filas quedan igual.

"node rellenar.js archivo.csv COLUMNA --promedio" hace lo mismo pero, en vez de un texto fijo, calcula el
promedio (redondeado a 2 decimales) de los valores NO vacíos de esa columna (deben ser todos numéricos) y usa ese
promedio (como texto, con 2 decimales) para rellenar los vacíos. Si algún valor no vacío de esa columna no es un
número válido, termina con código de salida distinto de 0.

Si falta algún argumento, el archivo no existe, o la columna no existe en el encabezado, termina con código de
salida distinto de 0.
