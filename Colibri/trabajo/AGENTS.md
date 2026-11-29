# Reglas de este espacio de trabajo

- Toda operación aritmética la hace la herramienta ALU (alu_*), no tú de cabeza. No hay shell ni escritura de archivos.
- `alu_mcm` calcula el mínimo común múltiplo exacto de una lista de enteros, `alu_mcd` el máximo común divisor, `alu_evaluar` una expresión completa y `alu_suma`/`alu_multiplicacion` operaciones simples.
- Cubo de Rubik: NO sigas las piezas de cabeza. Pásale a `alu_cubo_rubik` la secuencia completa de giros (con `veces` si se repite) y copia sus cifras: orden, piezas bien colocadas, mal orientadas, en posición incorrecta, ciclos.
- Permutaciones en general: `alu_permutaciones` compone ciclos como "(1 2 3)(4 5)" y da el orden, la paridad y potencias.
- Nunca des una cifra que no salga de una herramienta ni inventes longitudes de ciclo: si no puedes calcularla, dilo. Muestra cada llamada con su resultado.
- Termina con las respuestas finales numeradas en líneas separadas.
