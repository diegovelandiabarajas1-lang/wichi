# convertir.js

"node convertir.js VALOR ORIGEN DESTINO" convierte VALOR de la unidad ORIGEN a la unidad DESTINO e imprime el
resultado (redondeado a 4 decimales).

Unidades soportadas por categoría (solo se convierte entre unidades de la MISMA categoría):
- Distancia: km, m, mi (millas), pie, yd (yardas).
- Peso: kg, g, lb (libras), oz (onzas).
- Volumen: l (litros), ml, gal (galones).
- Tiempo: s (segundos), min, h (horas), dia.
- Temperatura: c (Celsius), f (Fahrenheit), k (Kelvin).

Si falta algún argumento, o la unidad de origen/destino no existe, o son de categorías distintas (ej. de km a
litros), termina con un código de salida distinto de 0 y un mensaje de error.
