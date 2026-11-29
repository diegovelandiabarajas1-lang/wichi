# extraer.js

"node extraer.js entrada.txt CLAVE" lee un archivo de texto donde cada línea tiene pares "clave=valor" separados
por punto y coma (ej. "usuario=ana;accion=login;ip=10.0.0.1"), e imprime, una línea por cada línea del archivo, el
valor asociado a CLAVE en esa línea, o el texto "(ninguna)" si esa línea no tiene esa clave.

Si faltan los dos argumentos, o el archivo no existe, termina con código de salida distinto de 0.
