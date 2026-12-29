import fs from 'node:fs';
const pw = fs.readFileSync('D:/ProyectNona/OpenCode/docker/opencode-password.txt','utf8').trim();
const H={Authorization:'Basic '+Buffer.from('opencode:'+pw).toString('base64')};
const g=async p=>(await fetch('http://localhost:4096'+p,{headers:H})).json();
const ss=(await g('/api/session?limit=40&order=desc')).data;
const seen={};
for(const s of ss){ const m=(await g(`/api/session/${s.id}/message?limit=100&order=desc`)).data||[];
 for(const a of m) for(const p of a.content||[]) if(p.type==='tool'){ const k=p.name; seen[k]??={inputs:new Set(),n:0,meta:new Set(),ex:null}; seen[k].n++; Object.keys(p.state?.input||{}).forEach(x=>seen[k].inputs.add(x)); Object.keys(p.state?.metadata||{}).forEach(x=>seen[k].meta.add(x)); if(!seen[k].ex&&p.state?.status==='completed') seen[k].ex={input:p.state.input,content:(p.state.content||[]).map(c=>(c.text||'').slice(0,160))}; } }
for(const [k,v] of Object.entries(seen)) console.log(k,v.n,'inputs:',[...v.inputs].join(','),'meta:',[...v.meta].join(','),'\n   ex:',JSON.stringify(v.ex).slice(0,400));
