# imc.js

"node imc.js PESO_KG ALTURA_M" calcula el IMC = PESO_KG / ALTURA_M^2 (redondeado a 1 decimal) e imprime
"IMC: X (categoria)" donde categoria es:
- "bajo peso" si IMC < 18.5
- "normal" si 18.5 <= IMC < 25
- "sobrepeso" si 25 <= IMC < 30
- "obesidad" si IMC >= 30

Si falta algún argumento, o PESO_KG/ALTURA_M no son números positivos, termina con código de salida distinto de 0.
