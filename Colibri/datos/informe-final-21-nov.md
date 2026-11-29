# Informe de la noche del 20 al 21-nov-2026 (Colibri optimizado + ALU)

## Causa raíz hallada
El MCP de la ALU nunca arrancaba en los benchmarks de razonamiento (perl con ruta relativa): ningún modelo tuvo la ALU. Arreglado en Wichinion (rutas absolutas y aviso si un MCP falla).

## Cambios hechos
- Wichinion v0.3.3: MOTOR_DISABLE_TOOLS, MOTOR_FORCE_FIRST_TOOL, MCP con rutas relativas + aviso, calentamiento con streaming.
- ALU (copia de D:\Wichi\Colibri\trabajo\herramientas): nueva herramienta alu_evaluar (expresión completa exacta, analizador propio) y modo ALU_COMPACTO=1 (esquemas más cortos). No se tocó la ALU compartida del ecosistema.
- Colibri (parche en D:\Wichi\Colibri\parches): kernel de atención GQA con AVX-512 (~15 % menos tiempo de atención a 1 k de contexto; Q36_ATTN_OLD=1 lo apaga). La atención con ~4 k de contexto cuesta ~250 ms/token: es el siguiente cuello.

## Resultados con la configuración optimizada (7 expertos, 4 bits densa, ruta por caché), problema suma k=1..32 de f(k)·((-1)^k)^f(k), correcto S = 12
| Prueba | Resultado | ALU | Nota (1-5) |
|---|---|---|---|
| t5 (primer paso forzado a herramienta, 30 min) | S = 12 (correcto) escrito paso a paso en texto; cortó por tiempo al decir "verifiquemos con alu_suma" | no llegó a usarla | 4 |
| t6 (45 min) | S = 14 (incorrecto): usó alu_suma bien con 32 números, pero escribió +1 en vez de -1 para k=1; también dio 66-42=24 y 14 en el mismo texto | sí (2 sumas correctas; 3 llamadas mal formadas antes) | 3 |
Las otras 3 configuraciones (referencia, solo ruta, solo 4 bits) NO se repitieron con la ALU funcionando por falta de tiempo.

## Pendiente
Repetir las 4 configuraciones con la ALU ya arreglada; reducir el coste de leer prompts (4-7 tok/s) y de la atención con contexto largo; que el modelo use la ALU sin forzarlo.

## Cubo de Rubik (21-nov, modelo rápido): verdad = 0 piezas bien colocadas/mal orientadas, 19 mal colocadas, orden 90
- Sin ALU: 12 / 0 / 10560 (335 s, nota 1/5, sin seguir ninguna pieza).
- Con ALU: 12 / 0 / 10080 (1501 s, nota 2/5): usó alu_mcm (6 llamadas, 4 correctas) pero con «longitudes de ciclos típicas» inventadas, no derivadas de la permutación real.

## ALU de dominio (21-nov, sin benchmark)
Se añadieron al MCP de la ALU (solo la copia de Colibri\trabajo\herramientas; la ALU compartida no se tocó) las herramientas `cubo_rubik` (simula pegatina a pegatina; orden, piezas bien/mal orientadas/mal colocadas, ciclos; parámetro `veces`) y `permutaciones` (composición de ciclos, orden, paridad, potencia). Código en `alu-cubo.pl`. Verificadas por stdio contra datos\rubik\verdad.py: la secuencia del problema da 0 mal orientadas / 19 mal colocadas / orden 90, igual que la verdad. AGENTS.md actualizado. Pendiente: medir si el modelo rápido las usa bien.
