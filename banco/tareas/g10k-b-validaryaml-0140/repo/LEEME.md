# validaryaml.js

"node validaryaml.js config.yaml" lee un archivo de texto con líneas "clave: valor" (un espacio después de los
dos puntos; ignora líneas vacías y las que empiezan con "#"), y valida:
- Debe existir la clave "puerto" cuyo valor sea un entero entre 1 y 65535.
- Debe existir la clave "entorno" cuyo valor sea uno de: "produccion", "pruebas", "desarrollo".

Si ambas cumplen, imprime "válido" (código 0). Si no, imprime "inválido: " + la lista de problemas encontrados
separados por "; " (código 0).

Si falta el argumento del archivo, o el archivo no existe, termina con un código de salida distinto de 0.
