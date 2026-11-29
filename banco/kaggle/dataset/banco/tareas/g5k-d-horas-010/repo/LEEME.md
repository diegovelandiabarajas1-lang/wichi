# horas.js

"node horas.js archivo.txt" lee una duración "HH:MM" por línea no vacía (HH puede tener cualquier cantidad de
dígitos, MM va de 00 a 59) y suma todas las duraciones, imprimiendo el total con el formato "Total: HH:MM" (HH sin
ceros a la izquierda, puede superar 24; MM con dos dígitos).

Si el archivo no existe, no tiene ninguna línea válida, o alguna línea no vacía no tiene el formato "HH:MM" con
minutos entre 00 y 59, termina con código de salida distinto de 0.
