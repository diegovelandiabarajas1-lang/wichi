// ALU: aritmética decimal exacta con BigInt (sin coma flotante). Los números entran y salen como texto.
const MAX_CIFRAS = 100_000;
const MAX_DECIMALES = 128;

/** "-12.50" -> { n: -1250n, d: 2 } */
export function leer(valor) {
  const t = String(valor).trim();
  const m = /^([+-])?(\d*)(?:\.(\d*))?(?:[eE]([+-]?\d{1,4}))?$/.exec(t);
  if (!m || !(m[2] || m[3])) throw new Error(`«${t.slice(0, 40)}» no es un número (usa punto decimal, sin separadores de miles)`);
  const exp = Number(m[4] ?? 0);
  let n = BigInt((m[2] || '0') + (m[3] ?? ''));
  let d = (m[3] ?? '').length - exp;
  if (Math.abs(d) > MAX_CIFRAS || t.length > MAX_CIFRAS) throw new Error('número demasiado grande');
  if (d < 0) { n *= 10n ** BigInt(-d); d = 0; }
  return { n: m[1] === '-' ? -n : n, d };
}

export function escribir({ n, d }) {
  const signo = n < 0n ? '-' : '';
  let s = (n < 0n ? -n : n).toString().padStart(d + 1, '0');
  if (d > 0) s = s.slice(0, -d) + '.' + s.slice(-d).replace(/0+$/, '');
  return signo + s.replace(/\.$/, '');
}

const igualar = (a, b) => {
  const d = Math.max(a.d, b.d);
  return [a.n * 10n ** BigInt(d - a.d), b.n * 10n ** BigInt(d - b.d), d];
};

/** Cociente redondeado al más cercano (mitades hacia fuera). */
function redondeado(num, den) {
  const neg = (num < 0n) !== (den < 0n);
  const a = num < 0n ? -num : num;
  const b = den < 0n ? -den : den;
  const q = (a * 2n + b) / (b * 2n);
  return neg ? -q : q;
}

function raizEntera(x) {
  if (x < 2n) return x;
  let r = 1n << BigInt(Math.ceil(x.toString(2).length / 2));
  for (;;) {
    const s = (r + x / r) >> 1n;
    if (s >= r) return r;
    r = s;
  }
}

/** operacion: suma | resta | multiplicacion | division | potencia | raiz | modulo | comparar */
export function calcular(operacion, numeros, decimales = 15) {
  const op = String(operacion).toLowerCase().normalize('NFD').replace(/\p{M}/gu, '');
  if (!Array.isArray(numeros) || !numeros.length) throw new Error('faltan los números');
  if (numeros.length > 1000) throw new Error('demasiados números');
  const dec = Number(decimales);
  if (!Number.isInteger(dec) || dec < 0 || dec > MAX_DECIMALES) throw new Error(`«decimales» debe estar entre 0 y ${MAX_DECIMALES}`);
  const v = numeros.map(leer);
  const dos = () => { if (v.length !== 2) throw new Error(`«${op}» necesita exactamente dos números`); return v; };
  const acumular = (f) => { if (v.length < 2) throw new Error(`«${op}» necesita al menos dos números`); return v.reduce(f); };
  const acotar = (x) => { if (x.n.toString().length > MAX_CIFRAS || x.d > MAX_CIFRAS) throw new Error('el resultado es demasiado grande'); return x; };

  switch (op) {
    case 'suma': return escribir(acumular((a, b) => { const [x, y, d] = igualar(a, b); return acotar({ n: x + y, d }); }));
    case 'resta': return escribir(acumular((a, b) => { const [x, y, d] = igualar(a, b); return acotar({ n: x - y, d }); }));
    case 'multiplicacion': return escribir(acumular((a, b) => acotar({ n: a.n * b.n, d: a.d + b.d })));
    case 'division': return escribir(acumular((a, b) => {
      if (b.n === 0n) throw new Error('división por cero');
      const [x, y] = igualar(a, b);
      return acotar({ n: redondeado(x * 10n ** BigInt(dec), y), d: dec });
    }));
    case 'potencia': {
      const [base, e] = dos();
      if (e.d !== 0 || e.n > 10_000n || e.n < -10_000n) throw new Error('el exponente debe ser un entero entre -10000 y 10000');
      const k = e.n < 0n ? -e.n : e.n;
      if ((base.n.toString().length + base.d) * Number(k) > MAX_CIFRAS) throw new Error('el resultado es demasiado grande');
      const p = { n: base.n ** k, d: base.d * Number(k) };
      if (e.n >= 0n) return escribir(p);
      if (p.n === 0n) throw new Error('división por cero');
      return escribir({ n: redondeado(10n ** BigInt(p.d + dec), p.n), d: dec });
    }
    case 'raiz': {
      if (v.length !== 1) throw new Error('«raiz» necesita un solo número');
      const [{ n, d }] = v;
      if (n < 0n) throw new Error('no hay raíz real de un número negativo');
      const p = Math.max(dec, d);
      const x = n * 10n ** BigInt(2 * p - d);
      let r = raizEntera(x);
      if (x - r * r > r) r += 1n;
      return escribir({ n: redondeado(r, 10n ** BigInt(p - dec)), d: dec });
    }
    case 'modulo': {
      const [a, b] = dos();
      if (b.n === 0n) throw new Error('módulo por cero');
      const [x, y, d] = igualar(a, b);
      return escribir({ n: ((x % y) + y) % y, d });   // signo del divisor
    }
    case 'comparar': {
      const [a, b] = dos();
      const [x, y] = igualar(a, b);
      return `${escribir(a)} ${x < y ? '<' : x > y ? '>' : '='} ${escribir(b)}`;
    }
    default: throw new Error(`operación desconocida «${op}» (suma, resta, multiplicacion, division, potencia, raiz, modulo, comparar)`);
  }
}
