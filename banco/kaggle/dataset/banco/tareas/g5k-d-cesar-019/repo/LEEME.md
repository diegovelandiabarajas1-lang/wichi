# cesar.js

"node cesar.js TEXTO DESPLAZAMIENTO [--descifrar]" aplica el cifrado César: cada letra de TEXTO se desplaza
DESPLAZAMIENTO posiciones en el alfabeto (a-z y A-Z por separado, dando la vuelta al llegar al final; DESPLAZAMIENTO
puede ser negativo o mayor que 26). Los caracteres que no son letras (espacios, números, signos) quedan igual. Con
"--descifrar", se aplica el desplazamiento contrario (equivalente a cifrar con -DESPLAZAMIENTO).

Si falta TEXTO o DESPLAZAMIENTO, o DESPLAZAMIENTO no es un entero, termina con código de salida distinto de 0.
