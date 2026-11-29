---
name: wichi-alu
description: ALU simulada de Wichi: herramientas MCP (suma, resta, multiplicación, división, raíz cuadrada, logaritmo, módulo, comparación; perl, 15 decimales, hasta 128); dónde está y cómo se probó.
metadata:
  type: project
---

El agente de Wichi tiene una ALU simulada propia (18-nov-2026): servidor MCP «alu» en `D:\Wichi\render\cowork-render\workspace\herramientas\alu-mcp.pl` (8 herramientas; + `alu-lib.pl` núcleo exacto con fracciones de Math::BigInt, `alu.pl`/`alu.sh` línea de comandos, skill `alu` y comando `/alu`). 15 decimales por defecto, hasta 128; redondeo al más cercano.

**Why:** los modelos fallan haciendo cuentas; con la ALU el agente local acertó (22/7 a 40 decimales) y antes con JS float se equivocó.
**How to apply:** probado contra Python Decimal (612 casos aritméticos + 790 de raíz, logaritmo, módulo y comparación, 0 diferencias) en el contenedor smanx/opencode (solo perl). En el PC local ya está activa (D:\ProyectNona\OpenCode\opencode.json → mcp.servers.alu; copia de seguridad opencode.json.bak-antes-alu). En Render falta subir/desplegar el commit. Ver [[wichi-carpeta]].
