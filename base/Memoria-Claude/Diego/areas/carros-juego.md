---
name: "carros-juego"
description: "Juego/programa de carros de Diego (modelos STL en D:\\Carros\\Modelos) — leer antes de crear o editar modelos de carros o hablar de las ruedas"
---

# Qué es
- hará un programa/juego que renderiza las ruedas de los carros por aparte (son lo que más se mueve), así que los modelos STL van sin ruedas
- los modelos viven en `D:\Carros\Modelos`; el suyo de referencia es `dominus completo - Dominus casero-1.STL`
- pidió un carro nuevo inspirado en el Octane de Rocket League; se le hizo un diseño original ("Vórtice") por no poder copiar el Octane, y lo aceptó como referencia su Dominus casero

# Convención técnica (medida del Dominus casero, sep-2026)
- Ejes: X = largo (frente a +X), Y = arriba (suelo y=511), Z = ancho (centro z=1635, ancho 1930)
- Ruedas: altura de eje y=890, agujeros de eje pasantes r=68; Dominus wheelbase 3300, Vórtice 3050
- `Vortice casero-1.STL` entregado en la misma carpeta: 4405 de largo, arcos de rueda r=500, malla watertight, generado con script paramétrico (carro.py en la sesión)
# Decisiones (sep-2026)
- eligió C# + Godot 4 para hacer el juego de escritorio multiplataforma (Windows, Linux, macOS)
- tiene Godot 4.7.2 .NET en `D:\Godot\` y .NET SDK 10; el proyecto Godot vive en `D:\Carros\nuevo-proyecto-de-juego` (assembly Vortice)
- Godot 4.7 corre sobre .NET 8; como tiene .NET 10, instaló el SDK .NET 8 y puso un `global.json` fijando el SDK a 8.0.x (rollForward latestFeature) para que compile el C#
- el juego tendrá dos modos: pista de carreras (checkpoints/vueltas) y una arena de derby cerrada pero muy grande con obstáculos; decidió centrarse primero en la arena y dejar la pista para después

# Multijugador online (sep-2026)
- quiere el juego jugable online por internet, usando hosting gratis sin tarjeta
- el proyecto se subió a GitHub en `https://github.com/diegovelandiabarajas1-lang/Carros` (rama main) y se desplegó un servidor dedicado en Render (servicio derby-carros); los clientes se conectan a `wss://derby-carros.onrender.com`
