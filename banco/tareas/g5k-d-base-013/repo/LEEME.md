# base.js

"node base.js NUMERO BASE_ORIGEN BASE_DESTINO" interpreta NUMERO (texto, solo dígitos/letras válidos para esa base,
sin signo) en la base BASE_ORIGEN y lo imprime convertido a la base BASE_DESTINO, en minúsculas. Las bases van de
2 a 36 (como en los sistemas posicionales estándar: 0-9 y luego a-z).

Si falta algún argumento, alguna base no es un entero entre 2 y 36, o NUMERO tiene caracteres inválidos para
BASE_ORIGEN, termina con código de salida distinto de 0.
