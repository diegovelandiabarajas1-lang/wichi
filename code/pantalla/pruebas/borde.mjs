import fs from 'node:fs';
const token = fs.readFileSync(process.env.APPDATA + '\\Wichi\\pantalla.token', 'utf8').trim();
let sid = null;
async function rpc(method, params, notif = false) {
  const body = { jsonrpc: '2.0', method, params, ...(notif ? {} : { id: Math.floor(Math.random() * 1e9) }) };
  const r = await fetch('http://127.0.0.1:8931/mcp', { method: 'POST', headers: { 'Content-Type': 'application/json', Accept: 'application/json', Authorization: 'Bearer ' + token, ...(sid ? { 'Mcp-Session-Id': sid } : {}) }, body: JSON.stringify(body) });
  sid = r.headers.get('mcp-session-id') || sid;
  const t = await r.text(); return t ? JSON.parse(t) : null;
}
await rpc('initialize', { protocolVersion: '2025-03-26', capabilities: {}, clientInfo: { name: 'borde', version: '0' } });
await rpc('notifications/initialized', {}, true);
for (const [x, y] of [[868, 799], [868, 798], [868, 790], [868, 700]]) {
  const r = (await rpc('tools/call', { name: 'clic', arguments: { x, y } })).result;
  console.log(`(${x},${y}) ->`, r.isError ? 'ERROR' : 'ok', '|', r.content.filter((c) => c.type === 'text').map((c) => c.text).join(' ').slice(0, 400));
}
