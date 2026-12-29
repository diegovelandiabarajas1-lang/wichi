import fs from 'node:fs';
const pw = fs.readFileSync('D:/ProyectNona/OpenCode/docker/opencode-password.txt','utf8').trim();
const auth = 'Basic ' + Buffer.from('opencode:'+pw).toString('base64');
const base = 'http://localhost:4096';
const [,, method, path, body] = process.argv;
const r = await fetch(base+path,{method:method||'GET',headers:{Authorization:auth,'Content-Type':'application/json'},body:body||undefined});
const t = await r.text();
console.log(r.status, r.headers.get('content-type'));
console.log(t.slice(0, Number(process.env.MAX||3000)));
