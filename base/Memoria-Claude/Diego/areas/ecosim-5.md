---
name: "ecosim-5"
description: "ECOSIM-5 — idea propia de Diego de simulación Monte Carlo de un mercado cerrado con conservación estricta de dinero, acciones y bienes; leer antes de retomarla o de hablar de simulaciones económicas en GPU"
---

- propuso ECOSIM-5 (oct-2026): mercado cerrado con 5 empresas por nicho, consumidores con barras (hambre/sed, aburrimiento, curiosidad), bots accionistas en bolsa por subasta, y conservación estricta de dinero, acciones y bienes verificada cada tick
- eligió cerrar el circuito del dinero con **salarios y dividendos a la vez** («las dos»)
- quiere inflarlo a 50K compradores, 5K accionistas, 10M de monedas, cuentas bancarias y reseñas preestablecidas y nuevas, corriendo ~1.000 economías a la vez en Kaggle T4 ×2
- relacionado con [[espanol-like]]: se planteó escribir la referencia pequeña en Ñ
- fijó como presupuesto de velocidad que un tick dure 1,55 ms reales (lo que midió el prototipo en su i3)
