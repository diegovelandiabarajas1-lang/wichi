# notas.js

Mini base de datos de notas de línea de comandos, guardada en "notas.json" (un arreglo de textos) en el directorio
donde se corre. Si el archivo no existe, se trata como una lista vacía.

- "node notas.js agregar TEXTO": agrega TEXTO al final de la lista, guarda el archivo e imprime "Agregada: TEXTO".
  Si falta TEXTO, termina con código distinto de 0.
- "node notas.js listar": imprime cada nota en una línea, con el formato "N. texto" (N empieza en 1). Si no hay
  notas, imprime "(sin notas)".
- "node notas.js borrar N": borra la nota con índice N (empezando en 1), guarda el archivo e imprime
  "Borrada: texto-que-tenía". Si N no es un índice válido (no existe esa nota), termina con código distinto de 0
  y NO modifica el archivo.
- Cualquier otro comando, o ninguno, termina con código distinto de 0.
