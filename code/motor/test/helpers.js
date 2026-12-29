// Utilidades de prueba: Motor en un puerto libre, servidor de modelo falso y cliente HTTP/SSE.
import http from 'node:http';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createMotor } from '../src/server.js';

export const PASSWORD = 'prueba-no-secreta';

/** Servidor falso compatible con /chat/completions (streaming). `script(req)` decide la respuesta. */
export async function fakeModel(script, extra = {}) {
  const seen = [];
  const srv = http.createServer(async (req, res) => {
    const chunks = [];
    for await (const c of req) chunks.push(c);
    const body = JSON.parse(Buffer.concat(chunks).toString() || '{}');
    seen.push({ url: req.url, auth: req.headers.authorization, body });
    if (!body.stream) {
      res.writeHead(200, { 'Content-Type': 'application/json' });
      return res.end(JSON.stringify({ choices: [{ message: { content: typeof extra.directo === 'function' ? extra.directo(body) : 'Título de prueba' } }], usage: { prompt_tokens: 10, completion_tokens: 3 } }));
    }
    res.writeHead(200, { 'Content-Type': 'text/event-stream', ...(extra.headers ?? {}) });
    const send = (o) => res.write('data: ' + JSON.stringify(o) + '\n\n');
    await script({ body, send, res, req });
    res.write('data: [DONE]\n\n');
    res.end();
  });
  await new Promise((r) => srv.listen(0, '127.0.0.1', r));
  return { url: `http://127.0.0.1:${srv.address().port}/v1`, seen, close: () => new Promise((r) => { srv.closeAllConnections?.(); srv.close(r); }) };
}

export const delta = (d, finish = null) => ({ choices: [{ index: 0, delta: d, finish_reason: finish }] });
export const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

export async function startMotor({ nimBase, env = {}, over = {}, setup } = {}) {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'motor-test-'));
  const work = path.join(dir, 'trabajo');
  fs.mkdirSync(work);
  const cfg = {
    port: 0, host: '127.0.0.1', user: 'opencode', password: PASSWORD,
    dataDir: path.join(dir, 'data'), workdir: work, nimBase,
    defaultModel: { id: 'nvidia/nemotron-3.5-lightning-30b-a3b', providerID: 'nvidia' },
    projectID: 'p'.repeat(40), env,
  };
  Object.assign(cfg, over);
  setup?.(work, dir);
  const motor = createMotor(cfg);
  const port = await motor.listen();
  const base = `http://127.0.0.1:${port}`;
  const auth = 'Basic ' + Buffer.from('opencode:' + PASSWORD).toString('base64');
  const api = async (method, p, body, raw) => {
    const r = await fetch(base + p, {
      method,
      headers: { Authorization: auth, ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}) },
      body: body !== undefined ? JSON.stringify(body) : raw,
    });
    const t = await r.text();
    let j;
    try { j = t ? JSON.parse(t) : null; } catch { j = t; }
    return { status: r.status, json: j, text: t };
  };
  /** Escucha los eventos SSE. `events` se va llenando; `waitFor(pred)` espera uno. */
  const listen = async () => {
    const ab = new AbortController();
    const events = [];
    const waiters = [];
    const r = await fetch(base + '/api/event', { headers: { Authorization: auth }, signal: ab.signal });
    (async () => {
      const rd = r.body.getReader();
      const dec = new TextDecoder();
      let b = '';
      try {
        for (;;) {
          const { done, value } = await rd.read();
          if (done) break;
          b += dec.decode(value, { stream: true });
          let i;
          while ((i = b.indexOf('\n\n')) >= 0) {
            const blk = b.slice(0, i); b = b.slice(i + 2);
            if (!blk.startsWith('data:')) continue;
            const ev = JSON.parse(blk.slice(5));
            events.push(ev);
            for (const w of [...waiters]) if (w.pred(ev)) { waiters.splice(waiters.indexOf(w), 1); w.res(ev); }
          }
        }
      } catch { /* abortado */ }
    })();
    return {
      events, status: r.status, ctype: r.headers.get('content-type'),
      waitFor: (pred, ms = 20000) => new Promise((res, rej) => {
        const old = events.find(pred);
        if (old) return res(old);
        const w = { pred, res };
        waiters.push(w);
        setTimeout(() => rej(new Error('Tiempo agotado esperando un evento')), ms).unref();
      }),
      close: () => ab.abort(),
    };
  };
  return { motor, base, auth, api, listen, work, dir, close: async () => { await motor.close(); fs.rmSync(dir, { recursive: true, force: true }); } };
}
