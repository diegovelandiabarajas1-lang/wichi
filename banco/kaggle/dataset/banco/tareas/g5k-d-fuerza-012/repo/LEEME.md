# fuerza.js

"node fuerza.js CONTRASENA" clasifica la contraseña e imprime exactamente una de estas palabras: "débil", "media"
o "fuerte".

Reglas (se cuentan 4 "clases" posibles: minúscula, mayúscula, dígito, símbolo —cualquier carácter que no sea
letra ni dígito—):
- "fuerte": longitud >= 8 Y tiene las 4 clases.
- "media": no es "fuerte", pero longitud >= 6 Y tiene al menos 2 clases distintas.
- "débil": cualquier otro caso.

Si no se pasa ninguna contraseña, termina con código de salida distinto de 0.
