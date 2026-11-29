# ordenar.js

"node ordenar.js archivo.txt [--numerico] [--invertido]" imprime las líneas no vacías del archivo ordenadas, una
por línea.
- Por defecto el orden es alfabético (lexicográfico).
- Con "--numerico", cada línea se trata como un número y se ordena numéricamente; si alguna línea no es un número
  válido, termina con código distinto de 0.
- Con "--invertido", el orden (alfabético o numérico) se invierte.

Si falta el archivo o no existe, termina con código distinto de 0.
