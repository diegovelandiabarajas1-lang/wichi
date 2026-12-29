import fs from 'node:fs';
const pw = fs.readFileSync('D:/ProyectNona/OpenCode/docker/opencode-password.txt','utf8').trim();
const auth = 'Basic ' + Buffer.from('opencode:'+pw).toString('base64');
const [,, path, depth] = process.argv;
const r = await fetch('http://localhost:4096'+path,{headers:{Authorization:auth}});
const j = await r.json();
const cut=(v,d=0)=>typeof v==='string'?(v.length>70?v.slice(0,70)+'…':v):Array.isArray(v)?(d>(+depth||9)?'[..]':v.slice(0,3).map(x=>cut(x,d+1))):v&&typeof v==='object'?Object.fromEntries(Object.entries(v).map(([k,x])=>[k,cut(x,d+1)])):v;
console.log(r.status, JSON.stringify(cut(j)));
