// Referencia independiente de la tarea «simulador de rondas» (sin modelo). Dos interpretaciones de «daño infligido»:
//  A) daño aplicado = min(vida del objetivo, daño del golpe)   (no cuenta el exceso)
//  B) daño bruto = daño del golpe aunque sobre vida            (cuenta el exceso)
// Aritmética con enteros escalados (÷4 exactos: el multiplicador 1.25 y la defensa/2 dan múltiplos de 0.125) para evitar errores binarios.
const base = [
  { n: 'Kael', v: 120, a: 28, d: 10 }, { n: 'Nyx', v: 95, a: 34, d: 6 }, { n: 'Bram', v: 150, a: 22, d: 14 }, { n: 'Lyra', v: 105, a: 30, d: 8 },
];
function sim() {
  const u = base.map((x) => ({ ...x }));
  let aplicado = 0, bruto = 0; const porRonda = [];
  for (let r = 1; r <= 8; r++) {
    let ra = 0, rb = 0;
    for (const at of u) {
      if (at.v <= 0) continue;
      const enemigos = u.filter((e) => e !== at && e.v > 0);
      if (!enemigos.length) continue;
      let t = enemigos[0];
      for (const e of enemigos) if (e.v > t.v) t = e;
      let dmg = Math.max(5, at.a - t.d / 2);
      if (r === 3 || r === 6) dmg *= 1.25;
      const ap = Math.min(t.v, dmg);
      t.v -= ap;
      aplicado += ap; bruto += dmg; ra += ap; rb += dmg;
    }
    porRonda.push([ra, rb]);
  }
  return { u, aplicado, bruto, restante: u.reduce((s, x) => s + x.v, 0), porRonda };
}
const s = sim();
const f = (x, d = 4) => (Math.round(x * 10 ** d) / 10 ** d).toFixed(d);
console.log(JSON.stringify({
  final: s.u.map((x) => `${x.n}:${x.v}`),
  A_aplicado: { total: s.aplicado, restante: s.restante, promedio: f(s.aplicado / 8), diferencia: s.aplicado - 470 },
  B_bruto: { total: s.bruto, restante: s.restante, promedio: f(s.bruto / 8), diferencia: s.bruto - 470 },
}, null, 1));
