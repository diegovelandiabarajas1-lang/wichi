# ini2json.js

"node ini2json.js archivo.ini salida.json" lee un archivo de texto con líneas "clave=valor" (ignora líneas
vacías y las que empiezan con "#") y escribe en salida.json un objeto con esas claves. Si el valor es un número
entero (puede llevar signo "-", sin decimales), se guarda como número; en cualquier otro caso se guarda como
texto. Se escribe con `JSON.stringify(obj, null, 2)` más un salto de línea final. Imprime "OK: N claves".

Si faltan los dos argumentos, o el archivo de entrada no existe, termina con código de salida distinto de 0.
