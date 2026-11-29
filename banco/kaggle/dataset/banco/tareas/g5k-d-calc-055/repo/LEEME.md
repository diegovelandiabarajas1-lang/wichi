# calc.js

"node calc.js EXPRESION" evalúa una expresión aritmética con los operadores +, -, *, / (sin paréntesis), respetando
la precedencia normal (primero * y /, después + y -), e imprime el resultado en stdout. Si el resultado no es
entero, se redondea a 4 decimales.

Casos de error (código de salida distinto de 0, mensaje por stderr):
- No se pasa ningún argumento, o la expresión está vacía o son solo espacios.
- La expresión contiene caracteres no permitidos (solo se permiten dígitos, espacios, ".", "+", "-", "*", "/").
- La expresión es sintácticamente inválida (ej. "3 + + 2", "* 5").
- División por cero.
