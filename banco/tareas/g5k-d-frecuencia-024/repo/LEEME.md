# frecuencia.js

"node frecuencia.js archivo.txt K" imprime las K palabras más frecuentes del archivo, una por línea, con el
formato "palabra: conteo". Las palabras se comparan en minúsculas, separadas por cualquier espacio en blanco (se
ignoran signos de puntuación simples pegados: . , ; : ! ?). Se ordenan de mayor a menor conteo; en caso de empate,
por orden alfabético. Si hay menos de K palabras distintas, se imprimen todas las que haya.

Si falta el archivo o K, el archivo no existe, o K no es un entero positivo, termina con código distinto de 0.
