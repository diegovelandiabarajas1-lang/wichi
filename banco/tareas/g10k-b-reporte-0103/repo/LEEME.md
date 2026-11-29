# reporte.js

"node reporte.js ventas.csv" lee un CSV con columnas "categoria,monto" (con encabezado) y, para cada categoría
distinta, calcula el total, el promedio (redondeado a 2 decimales) y la cantidad de filas de esa categoría.
Imprime una línea por categoría, ordenadas alfabéticamente, con el formato exacto:
categoria: total=X promedio=Y count=Z

Los montos se tratan como números (pueden tener decimales). El total se imprime con 2 decimales fijos
(ej. "150.00"), igual que el promedio.

Si falta el archivo, no existe, o no hay ninguna fila de datos, termina con código de salida distinto de 0.
