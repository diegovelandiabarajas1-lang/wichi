# dedup.js

"node dedup.js archivo.csv" lee un CSV (con encabezado) e imprime en stdout el mismo encabezado seguido de las
filas de datos SIN duplicados: si dos o más filas tienen exactamente el mismo contenido (misma línea de texto),
solo se conserva la primera aparición, en el mismo orden original.

Si falta el archivo o no existe, termina con código de salida distinto de 0.
