# fusionarjson.js

"node fusionarjson.js a.json b.json salida.json" lee dos archivos JSON, cada uno un arreglo de objetos con un
campo "id" (número), y escribe en salida.json un arreglo con un objeto por cada "id" distinto que aparezca en
cualquiera de los dos: si un "id" aparece en ambos, se usa el objeto de b.json (b.json tiene prioridad). El
arreglo final se ordena por "id" ascendente y se escribe con `JSON.stringify(datos, null, 2)` más un salto de
línea final. Imprime "OK: N registros" (N = cantidad de ids distintos en el resultado).

Si falta algún argumento, o algún archivo no existe, termina con código de salida distinto de 0.
