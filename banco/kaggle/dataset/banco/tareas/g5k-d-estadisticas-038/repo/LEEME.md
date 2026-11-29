# estadisticas.js

"node estadisticas.js archivo.txt" lee un número por línea (se ignoran líneas vacías o solo con espacios) e
imprime exactamente 4 líneas, en este orden:
Media: X
Mediana: X
Máximo: X
Mínimo: X

Media y mediana se redondean a 4 decimales. La mediana es: con cantidad impar de números, el del medio tras
ordenar; con cantidad par, el promedio de los dos del medio.

Si el archivo no existe, no tiene ningún número válido, o alguna línea no vacía no es un número, termina con
código de salida distinto de 0.
