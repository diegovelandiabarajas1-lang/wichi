---
name: wichi-pwa-ios
description: PWA de Wichi para iPhone en D:\Wichi\pwa (v0.6.0, HTML/JS sin compilar), con el diseño y las funciones del APK 0.5.30; publicada en GitHub Pages con git (clonar rama gh-pages, copiar, commit, push); falta abrir CORS en los servidores y probarla en un iPhone real
metadata:
  node_type: memory
  type: project
  originSessionId: 37a0be20-4cc1-4c5b-8a32-18402a1756f2
  modified: 2026-11-22T14:43:22.713Z
---

`D:\Wichi\pwa` es el cliente web instalable (Safari → Añadir a pantalla de inicio). **Desde el 22-nov-2026 (v0.6.0)** copia el diseño y las funciones del APK 0.5.30: tema negro grisáceo (`tema.css`), íconos del APK (todos, incluido el de la app), cuenta de Wichi + Render + guía VPS de 6 pasos (`guias.js`), inicio con compositor, panel lateral, historial completo, chat con herramientas agrupadas y «Cargar anteriores», ajustes en tarjetas, QR de cuenta y escáner con cámara (`qr.js`, libs en `lib/`), Spotify por API oficial (`spotify.js`), voz y acciones del teléfono (`voz.js`, `acciones.js`), navegación en `shell.js`. LEEME.md dice qué no permite iOS (Hey Wichi, alarmas, volumen, teclas multimedia, avisos push, «sí» hablado sin toque). Probada solo en navegador de escritorio con tamaño de iPhone, servidor simulado y voz simulada; **no en un iPhone real**.

**Why:** el APK no corre en iOS; una PWA evita Mac, Xcode y la cuenta de desarrollador de Apple. Diego pidió (22-nov) que se vea y funcione como el APK, «todos los íconos y funciones».

**How to apply:** publicada en https://diegovelandiabarajas1-lang.github.io/wichi/ (rama `gh-pages` del repo wichi). Para republicar: `git clone --branch gh-pages --single-branch` a una carpeta temporal, `git rm` de todo menos `.nojekyll`, copiar `D:\Wichi\pwa\.`, commit **sin línea Co-Authored-By** ([[sin-coautor-claude]]) y `git push` (el credential manager ya tiene la sesión; funcionó el 22-nov). Subir la versión en `sw.js` (VERSION) y `VERSION_PWA` en funciones.js. Si git falla, usar Claude in Chrome (la web de GitHub). Origen para CORS: `https://diegovelandiabarajas1-lang.github.io`. Falta que los servidores acepten su origen: Wichinion con `MOTOR_CORS=<origen>`; OpenCode/Render solo acepta localhost y opencode.ai, hay que añadir `--cors` y redesplegar. Servidores `http` no funcionan desde una página https. Spotify: la dirección de redirección es la de la propia PWA y hay que registrarla en el dashboard de Spotify. Trampas al probar: el navegador de pruebas cachea los .js (refrescar con `fetch(f,{cache:'reload'})`); con scripts `defer` `document.readyState` ya es «interactive», arrancar en DOMContentLoaded. Ver [[wichi-macos-mlx]] para el otro cliente nuevo.
