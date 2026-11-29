# Rendimiento: Motor de Wichi vs OpenCode 2.3.0 (2026-11-19 21:02 UTC)

PC de Diego (11th Gen Intel(R) Core(TM) i3-1115G4 @ 3.00GHz, 4 hilos, Node v24.19.0); OpenCode en Docker local; el Motor como proceso de Node. n=200 por latencia. «×» = veces mejor.

| Sección | Métrica | OpenCode | Motor | Unidad | Mejor |
|---|---|---:|---:|---|---|
| arranque | Motor: de «node» a primera respuesta 200 | — | 168.25 | ms | — |
| memoria | RAM en reposo | 191.90 | 58.34 | MB | Motor ×3.3 |
| latencia | GET /api/info p50 | 14.51 | 14.07 | ms | empate |
| latencia | GET /api/info p99 | 27.52 | 21.38 | ms | Motor ×1.3 |
| latencia | GET /api/session/active p50 | 14.22 | 11.66 | ms | Motor ×1.2 |
| latencia | GET /api/session/active p99 | 25.63 | 18.74 | ms | Motor ×1.4 |
| latencia | GET /api/session/{id} p50 | 15.71 | 13.82 | ms | empate |
| latencia | GET /api/session/{id} p99 | 21.41 | 18.97 | ms | empate |
| latencia | GET /api/session?limit=50 p50 | 16.51 | 13.45 | ms | Motor ×1.2 |
| latencia | GET /api/session?limit=50 p99 | 30.16 | 18.90 | ms | Motor ×1.6 |
| latencia | GET /api/model?types=chat p50 | 29.53 | 15.73 | ms | Motor ×1.9 |
| latencia | GET /api/model?types=chat p99 | 44.86 | 20.22 | ms | Motor ×2.2 |
| latencia | GET /api/command p50 | 15.70 | 15.10 | ms | empate |
| latencia | GET /api/command p99 | 26.04 | 22.48 | ms | Motor ×1.2 |
| latencia | GET …/message?limit=100 p50 | 15.49 | 15.49 | ms | empate |
| latencia | GET …/message?limit=100 p99 | 23.30 | 20.29 | ms | empate |
| rendimiento | GET /api/info (16 en paralelo) | 1590.36 | 4543.93 | req/s | Motor ×2.9 |
| rendimiento | GET /api/session/active (16 en paralelo) | 2496.88 | 4845.43 | req/s | Motor ×1.9 |
| sesiones | crear sesiones | 65.16 | 68.84 | ops/s | empate |
| sesiones | borrar sesiones | 65.31 | 70.84 | ops/s | empate |
| SSE | 50 clientes conectados: tiempo hasta el último | 87.63 | 48.15 | ms | Motor ×1.8 |
| SSE | difusión de un evento a 50 clientes (el último) | 14.14 | 12.11 | ms | Motor ×1.2 |
| conv. larga | importar 2000 mensajes | 94.35 | 36.88 | ms | Motor ×2.6 |
| conv. larga | página de 100 mensajes (p50) | 16.14 | 15.55 | ms | empate |
| conv. larga | recorrer todo con cursores (2000 msgs) | 297.61 | 282.76 | ms | empate |
| conv. larga | exportar | 82.28 | 39.54 | ms | Motor ×2.1 |
| memoria | RAM tras la carga (SSE, 2000 msgs, sesiones) | 209.50 | 69.56 | MB | Motor ×3.0 |
| modelo real | primer token (mediana) — mismo modelo y pasarela | 615.25 | 299.03 | ms | Motor ×2.1 |
| modelo real | respuesta completa (mediana) | 939.77 | 604.99 | ms | Motor ×1.6 |
| modelo real | tokens de entrada por pregunta simple | 19801.00 | 1435.00 | tokens | Motor ×13.8 |
