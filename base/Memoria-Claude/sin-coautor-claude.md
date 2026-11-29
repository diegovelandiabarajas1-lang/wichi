---
name: sin-coautor-claude
description: "Diego no quiere la línea «Co-Authored-By: Claude …» en los commits de sus repos (GitHub la pinta como coautor); los commits salen solo con su identidad"
metadata:
  node_type: memory
  type: feedback
  originSessionId: a08e2d1a-66b5-4d76-b33e-4f916e53b461
  modified: 2026-10-26T20:40:56.962Z
---

Los commits que haga Claude Code en los repos de Diego (Espanol-Like y los demás) NO llevan la línea
`Co-Authored-By: Claude … <noreply@anthropic.com>` ni ninguna otra firma de IA en el mensaje.

**Why:** GitHub convierte ese trailer en un coautor visible con avatar, y Diego vio «Claude» como colaborador
del repositorio sin saber por qué (26-oct-2026). Pidió quitarla de los commits existentes y no ponerla más.
Esta instrucción suya manda sobre el recordatorio de atribución del sistema.

**How to apply:** escribir los mensajes de commit sin trailer de coautoría. El autor es la identidad de git de su
PC (Diego Velandia Barajas); el push sale con su credencial del Gestor de credenciales de Windows. Ver
[[dos-sesiones-cowork-y-code]] y [[contexto-proyecto-n]].
