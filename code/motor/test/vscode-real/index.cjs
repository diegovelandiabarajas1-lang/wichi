// Prueba DENTRO de VS Code real: arranca el Extension Host con la extensión Wichi (D:\Wichi\vscode, sin modificarla),
// le «escribe» las respuestas a sus cuadros de diálogo, agrega el Wichinion como servidor (solo cambiando la dirección),
// selecciona código y ejecuta el comando «Wichi: explicar» como lo haría un usuario. La verdad se comprueba en el servidor.
// Se lanza con test/vscode-real/lanzar.ps1 (no imprime la contraseña). Escribe el resultado en WICHI_TEST_OUT.
const vscode = require('vscode');
const fs = require('fs');

const URL_MOTOR = process.env.WICHI_TEST_URL || 'http://127.0.0.1:4097';
const PW = process.env.WICHI_TEST_PW || '';
const OUT = process.env.WICHI_TEST_OUT || 'resultado-vscode.txt';
const log = [];
const say = (s) => { log.push(s); fs.writeFileSync(OUT, log.join('\n') + '\n'); };
const auth = 'Basic ' + Buffer.from('opencode:' + PW).toString('base64');
const api = async (m, p, b) => {
  const r = await fetch(URL_MOTOR + p, { method: m, headers: { Authorization: auth, ...(b ? { 'Content-Type': 'application/json' } : {}) }, body: b ? JSON.stringify(b) : undefined });
  const t = await r.text();
  return { status: r.status, json: t ? JSON.parse(t) : null };
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

async function run() {
  say('inicio de la prueba dentro de VS Code ' + vscode.version);
  try { await run2(); } catch (e) { say('EXCEPCION: ' + (e && e.stack || e)); throw e; }
}
async function run2() {
  let ok = true;
  const check = (c, m) => { say((c ? 'OK   ' : 'FALLA') + ' ' + m); if (!c) ok = false; };
  const antes = new Set((await api('GET', '/api/session?limit=200')).json.data.map((s) => s.id));
  const info = (await api('GET', '/api/info')).json;
  check(info.version, `servidor ${URL_MOTOR}: ${info.engine ?? 'opencode'} ${info.version}`);
  const ext = vscode.extensions.getExtension('diegovelandia.wichi') ?? vscode.extensions.all.find((e) => e.id.toLowerCase().includes('wichi'));
  check(!!ext, 'extensión Wichi cargada en VS Code: ' + (ext?.id ?? '—') + ' v' + (ext?.packageJSON?.version ?? '?'));
  if (ext && !ext.isActive) await ext.activate();

  // Los ajustes del perfil de prueba traen la dirección (wichi.localUrl) y el archivo de contraseña: los cuadros reales de la
  // extensión (tipo de servidor, nombre, dirección) ya traen esos valores y se aceptan con Enter, como haría el usuario.
  const w = vscode.window;
  const avisos = [];

  // Código a explicar
  const doc = await vscode.workspace.openTextDocument({ language: 'javascript', content: 'function suma(a, b) {\n  return a - b;\n}\n' });
  say('documento abierto');
  const ed = await w.showTextDocument(doc);
  say('documento mostrado');
  ed.selection = new vscode.Selection(0, 0, 2, 1);
  // El usuario pulsa el icono de Wichi en la barra lateral (así se crea la vista del chat)
  vscode.commands.executeCommand('workbench.view.extension.wichi').then(() => say('barra lateral de Wichi abierta'), (e) => say('no se abrió la barra: ' + e));
  await sleep(5000);
  say('agregando servidor…');
  const t0 = Date.now();
  vscode.commands.executeCommand('wichi.addServer').then(() => say('addServer terminó en ' + (Date.now() - t0) + ' ms'), (e) => say('addServer falló: ' + e));
  for (let k = 0; k < 5; k++) { await sleep(2000); await vscode.commands.executeCommand('workbench.action.acceptSelectedQuickOpenItem').then(() => {}, () => {}); }
  await sleep(10000); // la extensión conecta y carga modelos en segundo plano
  say('avisos tras agregar: ' + JSON.stringify(avisos));
  say('servidor agregado desde la extensión (solo dirección y contraseña)');

  const lanzar = (n) => { say('ejecutando wichi.explain (intento ' + n + ')'); vscode.commands.executeCommand('wichi.explain').then(() => say('wichi.explain terminó'), (e) => say('wichi.explain falló: ' + e)); };
  lanzar(1);

  // Esperar a que el servidor tenga la conversación y la respuesta
  let sesion, texto = '', reasoning = false;
  let terminado = false;
  for (let i = 0; i < 90 && !terminado; i++) {
    await sleep(1000);
    if (!sesion && (i === 20 || i === 40)) lanzar(i / 20 + 1);
    const l = (await api('GET', '/api/session?limit=50&order=desc')).json.data.filter((s) => !antes.has(s.id));
    sesion = l[0];
    if (!sesion) continue;
    const m = (await api('GET', `/api/session/${sesion.id}/message?order=asc`)).json.data;
    const idle = m.find((x) => x.type === 'idle');
    const a = m.filter((x) => x.type === 'assistant').flatMap((x) => x.content);
    reasoning = a.some((p) => p.type === 'reasoning');
    texto = a.filter((p) => p.type === 'text').map((p) => p.text).join('');
    terminado = !!idle;
  }
  say('avisos: ' + JSON.stringify(avisos));
  check(!!sesion, 'la extensión creó la conversación en el Wichinion: ' + (sesion?.id ?? '—'));
  if (sesion) {
    const m = (await api('GET', `/api/session/${sesion.id}/message?order=asc`)).json.data;
    const u = m.find((x) => x.type === 'user');
    check(!!u && /Explica este c/.test(u.text) && /return a - b/.test(u.text), 'el mensaje enviado incluye la instrucción y el código seleccionado');
    check(texto.length > 20, 'respuesta del modelo recibida (' + texto.length + ' caracteres)' + (reasoning ? ' con razonamiento' : ''));
    check(/resta|restar|a - b|suma/i.test(texto), 'la respuesta habla del código: «' + texto.replace(/\s+/g, ' ').slice(0, 110) + '…»');
    const fin = m.find((x) => x.type === 'idle');
    check(fin?.outcome === 'succeeded', 'la ejecución terminó: ' + fin?.outcome);
    const s = (await api('GET', `/api/session/${sesion.id}`)).json.data;
    check(!!s.title, 'título generado: «' + s.title + '»');
    await api('DELETE', `/api/session/${sesion.id}`);
    say('conversación de prueba borrada por su ID');
  }
  if (avisos.length) say('avisos de la extensión: ' + avisos.join(' | '));
  // olvidar el servidor de prueba del perfil temporal
  say(ok ? 'TODO BIEN' : 'HUBO FALLAS');
  if (!ok) throw new Error('fallas');
}
module.exports = { run };
