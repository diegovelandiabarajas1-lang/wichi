import fs from 'node:fs';
const o = JSON.parse(fs.readFileSync('D:/Wichi/base/opencode-2.3.0-openapi.json','utf8'));
const [,, p, m] = process.argv;
function res(x,d=0){ if(x&&x.$ref){const n=x.$ref.split('/').pop(); if(d>3) return '$'+n; return res(o.components.schemas[n],d+1);} if(!x||typeof x!=='object')return x; if(Array.isArray(x))return x.map(i=>res(i,d)); const r={}; for(const[k,v]of Object.entries(x)){ if(['description','examples','example','title'].includes(k))continue; r[k]=res(v,d);} return r;}
const op = o.paths[p][m];
console.log(JSON.stringify(res({params:op.parameters,body:op.requestBody?.content?.['application/json']?.schema,resp:op.responses?.['200']?.content?.['application/json']?.schema}),null,0).slice(0,+process.env.MAX||3500));
