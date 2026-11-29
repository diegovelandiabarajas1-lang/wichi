# clave.js

"node clave.js N" genera e imprime una contraseña aleatoria de exactamente N caracteres que cumple SIEMPRE:
- Al menos una letra mayúscula (A-Z).
- Al menos una letra minúscula (a-z).
- Al menos un dígito (0-9).
- El resto de los caracteres (si N > 3) son mayúsculas, minúsculas o dígitos, en cualquier combinación.

N debe ser un entero mayor o igual a 4. Si no se pasa N, o N no es un entero, o N < 4, termina con un código de
salida distinto de 0.
