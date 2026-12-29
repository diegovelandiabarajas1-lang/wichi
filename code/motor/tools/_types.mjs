import fs from 'node:fs';
const pw = fs.readFileSync('D:/ProyectNona/OpenCode/docker/opencode-password.txt','utf8').trim();
const H={Authorization:'Basic '+Buffer.from('opencode:'+pw).toString('base64')};
const g=async p=>(await fetch('http://localhost:4096'+p,{headers:H})).json();
const ss=(await g('/api/session?limit=200&order=desc')).data; const types={};
for(const s of ss){ const ex=await g(`/api/experimental/session/${s.id}/export`); for(const m of ex.data.messages){ types[m.type]=(types[m.type]||0)+1; if(!/^msg_[A-Za-z0-9]+$/.test(m.id)) types['BADID '+m.id]=1; if(!['user','assistant','idle'].includes(m.type)&&!types['ej '+m.type]) types['ej '+m.type]=JSON.stringify(m).slice(0,300);} }
console.log(types);
