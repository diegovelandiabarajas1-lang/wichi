# tareas.js

Lista de tareas de línea de comandos guardada en "tareas.json" (arreglo de objetos `{ texto, hecha }`) en el
directorio donde se corre. Si el archivo no existe, se trata como lista vacía.

- "node tareas.js agregar TEXTO": agrega una tarea pendiente ({texto, hecha:false}), guarda, imprime
  "Agregada: TEXTO". Si falta TEXTO, código distinto de 0.
- "node tareas.js listar": imprime cada tarea en una línea: "[ ] N. texto" si está pendiente, "[x] N. texto" si
  está hecha (N empieza en 1). Si no hay tareas, imprime "(sin tareas)".
- "node tareas.js completar N": marca la tarea N como hecha, guarda, imprime "Completada: texto". Si N no existe,
  código distinto de 0 y no modifica el archivo.
- Cualquier otro comando, o ninguno, código distinto de 0.
