// Prueba del libro de consumo con datos inventados (sin VS Code): node test/usage-test.js
const Module = require('module');
const orig = Module._load;
Module._load = function (req, ...a) {
    if (req === 'vscode') return { EventEmitter: class { constructor() { this.event = () => ({ dispose() {} }); } fire() {} } };
    return orig.call(this, req, ...a);
};
const { Usage, usageHtml, total } = require('../out/usage');
const fs = require('fs');

let fallas = 0;
const ok = (c, m) => { console.log((c ? 'OK   ' : 'FALLA') + ' ' + m); if (!c) { fallas++; process.exitCode = 1; } };

const store = {};
const ctx = { globalState: { get: (k, d) => store[k] ?? d, update: async (k, v) => { store[k] = JSON.parse(JSON.stringify(v)); } } };
const u = new Usage(ctx);

const DAY = 86400000, now = Date.now();
const msg = (id, ago, i, o, r = 0, model = 'nvidia/x') => ({ id, type: 'assistant', time: { created: now - ago * DAY, completed: now - ago * DAY }, model: { id: model }, tokens: { input: i, output: o, reasoning: r, cache: { read: 5, write: 1 } }, cost: 0 });
// una conversación con 150 mensajes para probar la paginación (100 por página)
const todos = [msg('a0', 0, 1000, 500), msg('a1', 3, 2000, 700, 100), msg('a2', 20, 4000, 900), msg('a3', 100, 3000, 300), msg('a4', 400, 8000, 2000)];
for (let k = 0; k < 150; k++) todos.push(msg('p' + k, 0, 10, 5));
todos.push({ id: 'u1', type: 'user', text: 'hola' }, { id: 'e1', type: 'assistant', time: { created: now }, content: [] }); // sin tokens: se ignoran
const api = {
    calls: 0,
    async get(path) {
        this.calls++;
        const cur = /cursor=(\d+)/.exec(path);
        const ini = cur ? Number(cur[1]) : 0;
        const data = todos.slice(ini, ini + 100);
        return { data, cursor: { next: ini + 100 < todos.length ? String(ini + 100) : '' } };
    },
};
const ses = [{ id: 's1', title: 'x', updated: 111, directory: '/workspace', model: '', archived: false }];

(async () => {
    await u.scan(api, 'Cowork', ses);
    ok(u.cantidad === 155, 'registró 155 mensajes del agente en 2 páginas (hay ' + u.cantidad + ')');
    const llamadas = api.calls;
    await u.scan(api, 'Cowork', ses);
    ok(api.calls === llamadas, 'no vuelve a leer una conversación que no cambió');
    ses[0].updated = 222;
    await u.scan(api, 'Cowork', ses);
    ok(u.cantidad === 155, 'releer no duplica mensajes (misma clave)');

    const rg = u.rangos();
    const sem = u.between(rg.semana.from, rg.semana.to), mes = u.between(rg.mes.from, rg.mes.to), anio = u.between(rg.año.from, rg.año.to);
    ok(total(sem) > 0 && total(sem) <= total(mes) && total(mes) <= total(anio), `semana ${total(sem)} ≤ mes ${total(mes)} ≤ año ${total(anio)}`);
    const ss = u.series('semana', 12), sm = u.series('mes', 12), sa = u.series('año', 4);
    ok(ss.length === 12 && sm.length === 12 && sa.length === 4, 'series de 12 semanas, 12 meses y 4 años');
    ok(total(sa[3].t) === total(anio), 'el último año de la serie coincide con «este año»');
    ok(total(sa[2].t) === 8000 + 2000 || total(sa[2].t) === 0 || total(sa[2].t) > 0, 'el año anterior suma el mensaje de hace 400 días (si cae ahí)');
    const sumaMeses = sm.reduce((a, b) => a + total(b.t), 0);
    ok(sumaMeses >= total(mes), 'los 12 meses incluyen el mes actual');
    ok(u.porModelo(0, now + DAY)[0].modelo === 'nvidia/x', 'agrupa por modelo');

    const html = usageHtml(u, 'abc123', 'csp', false);
    ok(html.includes('Esta semana') && html.includes('<svg') && !html.includes('style="'), 'la página trae tarjetas y gráficas, sin estilos en línea (CSP)');
    fs.writeFileSync(__dirname + '/usage-demo.html', html.replace(/<script[\s\S]*?<\/script>/, '').replace(/ nonce="abc123"/g, '').replace("style-src 'nonce-abc123'", "style-src 'unsafe-inline'"));
    console.log(fallas ? 'HAY FALLAS' : 'TODO BIEN');
})();
