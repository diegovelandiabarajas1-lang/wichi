# validarini.js

"node validarini.js config.ini" lee un archivo de texto con líneas "clave=valor" (ignora líneas vacías y las que
empiezan con "#"), y valida:
- Debe existir la clave "nombre" con un valor no vacío.
- Debe existir la clave "edad" cuyo valor sea un entero entre 0 y 120.
- Debe existir la clave "activo" cuyo valor sea exactamente "si" o "no".

Si las 3 claves cumplen, imprime "válido" (código 0). Si no, imprime "inválido: " + la lista de problemas
encontrados separados por "; " (código 0 también: detectar que es inválido no es un error de la herramienta).

Si falta el argumento del archivo, o el archivo no existe, termina con un código de salida distinto de 0.
