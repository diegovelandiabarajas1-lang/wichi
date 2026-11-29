# conteo.js

"node conteo.js archivo.csv COLUMNA" lee un CSV (con encabezado) y cuenta cuántas veces aparece cada valor
distinto de la columna COLUMNA. Imprime en una sola línea el resultado como JSON (`JSON.stringify` sin
indentar) de un objeto { "valor": cantidad, ... }, con las claves en el orden: primero por cantidad descendente,
y en caso de empate, alfabético ascendente (el orden de las claves en el objeto importa y debe coincidir con
`JSON.stringify` de un objeto armado insertando las claves en ese orden).

Si falta algún argumento, el archivo no existe, o la columna no existe en el encabezado, termina con código de
salida distinto de 0.
