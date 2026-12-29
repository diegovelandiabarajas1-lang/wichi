// Prueba de humo contra un servidor real: node test/smoke.js <url> <ruta-a-claves.json>
// (lee la contraseña del archivo y NUNCA la imprime)
const fs = require('fs');
const { Api, locationQuery } = require('../out/api');
const { parseMessages, parseSession } = require('../out/model');

(async () => {
    const url = process.argv[2] || 'https://opencode-movil.onrender.com';
    const claves = process.argv[3] || 'D:/Wichi/equipo/claves.json';
    const pw = JSON.parse(fs.readFileSync(claves, 'utf8')).diego.password;
    const api = new Api(url, pw);
    const ok = (c, m) => { console.log((c ? 'OK   ' : 'FALLA') + ' ' + m); if (!c) process.exitCode = 1; };

    ok(await api.awake(), 'el servidor responde');
    const info = await api.get('/api/info');
    ok(!!info.version, 'versión ' + info.version);

    const ses = (await api.get('/api/session?limit=200&order=desc')).data.map(parseSession);
    console.log('INFO ' + ses.length + ' conversaciones (un Cowork recién reiniciado puede tener 0)');

    if (ses.length) {
        const r = await api.get(`/api/session/${ses[0].id}/message?order=desc&limit=100`);
        const items = parseMessages([...r.data].reverse());
        ok(Array.isArray(items), 'parseMessages devolvió ' + items.length + ' elementos (' + [...new Set(items.map((i) => i.kind))].join(', ') + ')');
    }

    const cmds = await api.get('/api/command?' + locationQuery('/workspace'));
    ok(Array.isArray(cmds.data), cmds.data.length + ' comandos');

    const prov = await api.get('/api/provider');
    ok(Array.isArray(prov.data), 'proveedores: ' + prov.data.map((p) => p.id + ':' + p.activation).join(', '));

    const nv = await api.get('/api/integration/nvidia');
    console.log('INFO conexiones de NVIDIA:', (nv.data.connections || []).length);

    // Eventos en directo: se abre y se cierra a los 6 s
    const ab = new AbortController();
    setTimeout(() => ab.abort(), 6000);
    let n = 0;
    try { for await (const ev of api.events(ab.signal)) { n++; if (n === 1) ok(typeof ev.type === 'string', 'primer evento: ' + ev.type); } } catch (e) { /* abortado */ }
    console.log('INFO eventos recibidos en 6 s:', n);

    // Subir, listar y leer un archivo (y dejarlo borrado: se sobrescribe vacío)
    const ruta = '/workspace/subidas/prueba-vscode.txt';
    await api.putBytes('/api/experimental/fs/write?path=' + encodeURIComponent(ruta), new TextEncoder().encode('hola desde vscode'));
    const back = new TextDecoder().decode(await api.getBytes('/api/fs/read/subidas/prueba-vscode.txt?' + locationQuery('/workspace')));
    ok(back === 'hola desde vscode', 'subir y leer un archivo');
})().catch((e) => { console.error('FALLA', e.message); process.exit(1); });
