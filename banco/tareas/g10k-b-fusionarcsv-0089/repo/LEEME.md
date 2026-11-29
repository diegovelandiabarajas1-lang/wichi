# fusionarcsv.js

"node fusionarcsv.js a.csv b.csv salida.csv" lee dos archivos CSV que deben tener EXACTAMENTE el mismo
encabezado (mismas columnas, mismo orden), y escribe en salida.csv un único CSV con ese encabezado una sola vez,
seguido de todas las filas de a.csv y luego todas las filas de b.csv, en ese orden. Imprime "OK: N filas" (N =
total de filas de datos de ambos archivos juntos).

Si falta algún argumento, alguno de los dos archivos no existe, o los encabezados son distintos, termina con
código de salida distinto de 0.
