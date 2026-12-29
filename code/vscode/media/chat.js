(function () {
    const vscode = acquireVsCodeApi();
    const $ = (id) => document.getElementById(id);
    const list = $('list'), input = $('input'), sendBtn = $('send'), modelSel = $('model');
    let S = { items: [], busy: false, models: [], commands: [], permissions: [], estado: 'sin-servidor', session: null, needsKey: undefined, note: '', attachFile: true };
    let editor = { file: '', selection: 0 };
    let items = [];
    const nodes = new Map();
    const openState = new Map(); // key -> abierto (razonamiento / herramientas)
    const codes = new Map();
    let codeSeq = 0;
    let stick = true;

    // ───── Markdown ─────
    const esc = (s) => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
    function inline(raw) {
        return esc(raw)
            .split(/(`[^`]+`)/)
            .map((p, i) => {
                if (i % 2 === 1) return '<code>' + p.slice(1, -1) + '</code>';
                return p
                    .replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>')
                    .replace(/(^|[^*\w])\*([^*\s][^*]*)\*/g, '$1<em>$2</em>')
                    .replace(/~~([^~]+)~~/g, '<del>$1</del>')
                    .replace(/\[([^\]]+)\]\((https?:[^)\s]+)\)/g, '<a href="$2">$1</a>');
            })
            .join('');
    }
    function block(text) {
        const lines = text.split('\n');
        let out = '', i = 0, para = [];
        const flush = () => { if (para.length) { out += '<p>' + para.map(inline).join('<br>') + '</p>'; para = []; } };
        while (i < lines.length) {
            const l = lines[i];
            let m;
            if (!l.trim()) { flush(); i++; continue; }
            if ((m = /^(#{1,6})\s+(.*)$/.exec(l))) { flush(); out += `<h${Math.min(m[1].length + 1, 5)}>${inline(m[2])}</h${Math.min(m[1].length + 1, 5)}>`; i++; continue; }
            if (/^\s*([-*_])\s*\1\s*\1[\s\-*_]*$/.test(l)) { flush(); out += '<hr>'; i++; continue; }
            if (l.includes('|') && i + 1 < lines.length && /^\s*\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)*\|?\s*$/.test(lines[i + 1])) {
                flush();
                const cells = (r) => r.trim().replace(/^\|/, '').replace(/\|$/, '').split('|').map((c) => c.trim());
                let t = '<table><thead><tr>' + cells(l).map((c) => '<th>' + inline(c) + '</th>').join('') + '</tr></thead><tbody>';
                i += 2;
                while (i < lines.length && lines[i].includes('|') && lines[i].trim()) { t += '<tr>' + cells(lines[i]).map((c) => '<td>' + inline(c) + '</td>').join('') + '</tr>'; i++; }
                out += t + '</tbody></table>';
                continue;
            }
            if (/^\s*[-*+]\s+/.test(l)) {
                flush(); out += '<ul>';
                while (i < lines.length && /^\s*[-*+]\s+/.test(lines[i])) { out += '<li>' + inline(lines[i].replace(/^\s*[-*+]\s+/, '')) + '</li>'; i++; }
                out += '</ul>'; continue;
            }
            if (/^\s*\d+[.)]\s+/.test(l)) {
                flush(); out += '<ol>';
                while (i < lines.length && /^\s*\d+[.)]\s+/.test(lines[i])) { out += '<li>' + inline(lines[i].replace(/^\s*\d+[.)]\s+/, '')) + '</li>'; i++; }
                out += '</ol>'; continue;
            }
            if (/^>\s?/.test(l)) {
                flush(); let q = [];
                while (i < lines.length && /^>\s?/.test(lines[i])) { q.push(lines[i].replace(/^>\s?/, '')); i++; }
                out += '<blockquote>' + q.map(inline).join('<br>') + '</blockquote>'; continue;
            }
            para.push(l); i++;
        }
        flush();
        return out;
    }
    function md(text) {
        const parts = text.split('```');
        let html = '';
        parts.forEach((p, i) => {
            if (i % 2 === 1) {
                const nl = p.indexOf('\n');
                const head = nl >= 0 ? p.slice(0, nl).trim() : '';
                const lang = /^[\w#+.-]{1,20}$/.test(head) ? head : '';
                const code = (lang || nl < 0 ? p.slice(nl + 1) : p).replace(/\n$/, '');
                const id = 'c' + ++codeSeq;
                codes.set(id, { code, lang });
                html += `<div class="code"><div class="codeHead"><span>${esc(lang || 'código')}</span><span class="codeBtns">` +
                    `<button data-act="copy" data-id="${id}"><span class="ico" data-i="copiar"></span>Copiar</button><button data-act="insert" data-id="${id}">Insertar</button><button data-act="newfile" data-id="${id}">Archivo nuevo</button></span></div>` +
                    `<pre><code>${esc(code)}</code></pre></div>`;
            } else if (p.trim()) html += block(p);
        });
        return html;
    }

    // ───── Elementos del chat ─────
    function render(it) {
        const d = document.createElement('div');
        d.dataset.key = it.key;
        fill(d, it);
        return d;
    }
    function fill(d, it) {
        d.className = 'it ' + it.kind;
        if (it.kind === 'user') {
            const cut = it.text.split('\n\n[Contexto del editor')[0];
            let h = '<div class="bubble">' + esc(cut).replace(/\n/g, '<br>') + '</div>';
            if (it.files && it.files.length) h += '<div class="chips">' + it.files.map((f) => '<span class="chip">' + esc(f) + '</span>').join('') + '</div>';
            d.innerHTML = h;
        } else if (it.kind === 'text') {
            d.innerHTML = '<div class="md">' + md(it.text) + '</div>' +
                (it.key.startsWith('live:') && S.busy ? '' : '<div class="tools"><button data-act="copytext" data-key="' + esc(it.key) + '"><span class="ico" data-i="copiar"></span>Copiar</button></div>');
        } else if (it.kind === 'reasoning') {
            const open = openState.get(it.key);
            d.innerHTML = `<div class="twist" data-act="toggle" data-key="${esc(it.key)}">${open ? '▾ Ocultar razonamiento' : '▸ Mostrar razonamiento'}</div>` + (open ? '<div class="think">' + esc(it.text).replace(/\n/g, '<br>') + '</div>' : '');
        } else if (it.kind === 'tool') {
            const open = openState.get(it.key);
            const st = it.status === 'listo' || it.status === 'completed' || it.status === 'success' ? 'ok' : it.status === 'falló' || it.status === 'error' || it.status === 'failed' ? 'bad' : 'run';
            d.innerHTML = `<div class="toolHead" data-act="toggle" data-key="${esc(it.key)}"><span class="dotS ${st}"></span><b>${esc(it.name)}</b><span class="sum">${esc(it.summary)}</span><span class="stat">${esc(it.status)}</span></div>` +
                (open ? '<pre class="detail">' + esc(it.detail) + '</pre>' : '');
        } else {
            d.innerHTML = '<div class="noteBox">' + esc(it.text) + '</div>';
        }
        d._item = it;
    }
    function upsert(it) {
        const i = items.findIndex((x) => x.key === it.key);
        if (i >= 0) items[i] = it; else items.push(it);
        let n = nodes.get(it.key);
        if (n) fill(n, it);
        else { n = render(it); nodes.set(it.key, n); list.appendChild(n); }
        scroll();
    }
    function setItems(arr) {
        items = arr.slice();
        nodes.clear(); list.innerHTML = ''; codes.clear();
        if (!items.length) { list.innerHTML = '<div class="empty"><div class="logo"><img src="' + (document.body.dataset.logo || '') + '" alt="Wichi"></div><div>¿En qué trabajamos hoy?</div></div>'; return; }
        items.forEach((it) => { const n = render(it); nodes.set(it.key, n); list.appendChild(n); });
        stick = true; scroll();
    }
    function scroll() { if (stick) requestAnimationFrame(() => window.scrollTo(0, document.body.scrollHeight)); }
    window.addEventListener('scroll', () => { stick = window.innerHeight + window.scrollY >= document.body.scrollHeight - 40; });

    const short = (n) => (n >= 1e6 ? (n / 1e6).toFixed(2) + ' M' : n >= 1e3 ? (n / 1e3).toFixed(1) + ' k' : String(n));
    // ───── Estado ─────
    function paintState() {
        const dot = $('dot');
        dot.className = S.estado;
        $('srvName').textContent = S.server || 'sin servidor';
        // El selector se reconstruye solo si cambió la lista o la selección (si no, se cerraba al abrirlo).
        const cur = S.session ? S.session.model : '';
        const marcado = S.session ? cur : (S.chosen || '');
        const firma = JSON.stringify([S.models.map((m) => m.providerID + '|' + m.id), marcado, !!S.session]);
        if (firma !== modelSel._firma) {
            modelSel._firma = firma;
            modelSel.disabled = false;
            modelSel.innerHTML = '';
            const add = (v, t, sel) => { const o = document.createElement('option'); o.value = v; o.textContent = t; if (sel) o.selected = true; modelSel.appendChild(o); };
            if (!S.models.length) add('', cur ? cur.split('/').slice(1).join('/') : 'modelo', true);
            else if (!marcado || !S.models.some((m) => (S.session ? m.providerID + '/' + m.id : m.providerID + '|' + m.id) === marcado)) add('', 'Modelo automático', true);
            S.models.forEach((m) => add(m.providerID + '|' + m.id, (m.providerID === 'nvidia' ? '' : '· ') + m.name, (S.session ? m.providerID + '/' + m.id : m.providerID + '|' + m.id) === marcado));
        }
        // aviso
        const b = $('banner');
        let msg = '', btn = '', act = '';
        if (S.estado === 'apagado') { msg = S.note || 'El servidor está apagado o no responde.'; btn = S.kind === 'cowork' ? 'Encender' : 'Reintentar'; act = 'wake'; }
        else if (S.estado === 'encendiendo' || S.estado === 'conectando') { msg = S.estado === 'encendiendo' ? 'Encendiendo el servidor… puede tardar cerca de 1 minuto.' : 'Conectando…'; }
        else if (S.estado === 'sin-servidor') { msg = 'No hay ningún servidor. Agrega tu Docker local o tu Cowork.'; btn = 'Agregar servidor'; act = 'addServer'; }
        else if (S.needsKey === true) { msg = 'El servidor no tiene tu clave de NVIDIA, así que solo verías modelos gratuitos.'; btn = 'Guardar clave'; act = 'setKey'; }
        b.hidden = !msg;
        b.innerHTML = esc(msg) + (btn ? ` <button data-act="${act}">${esc(btn)}</button>` : '');
        // permisos
        const p = $('perms');
        p.innerHTML = S.permissions.map((r) => `<div class="perm"><b>El agente pide permiso</b><div>${esc(r.action)}</div>${r.message ? '<div>' + esc(r.message) + '</div>' : ''}${r.resources.slice(0, 5).map((x) => '<code>' + esc(x) + '</code>').join('<br>')}<div class="permBtns"><button data-act="perm" data-id="${esc(r.id)}" data-d="reject">Rechazar</button><button data-act="perm" data-id="${esc(r.id)}" data-d="always">Siempre</button><button class="primary" data-act="perm" data-id="${esc(r.id)}" data-d="once">Una vez</button></div></div>`).join('');
        const tk = S.session && S.session.tokens;
        const tokEl = $('tok');
        if (tk && (tk.i || tk.o)) { tokEl.hidden = false; tokEl.textContent = 'Esta conversación: ' + short(tk.i) + ' de entrada · ' + short(tk.o) + ' de salida' + (tk.r ? ' · ' + short(tk.r) + ' de razonamiento' : '') + ' (tokens)'; } else tokEl.hidden = true;
        // modo de la conversación
        const mb = $('modeBtn');
        mb.hidden = !S.session;
        const md = S.session && (S.session.modo === 'plan' || S.session.modo === 'auto') ? S.session.modo : 'build';
        mb.innerHTML = '<span class="ico" data-i="' + md + '"></span>' + (md === 'plan' ? 'Plan' : md === 'auto' ? 'Auto' : 'Build');
        mb.classList.toggle('mplan', md === 'plan'); mb.classList.toggle('mauto', md === 'auto');
        const tb = $('teamBtn');
        tb.hidden = !S.session || md === 'plan';
        tb.classList.toggle('mteam', !!(S.session && S.session.equipo));
        sendBtn.innerHTML = S.busy ? '<span class="ico" data-i="detener"></span>Detener' : '<span class="ico" data-i="enviar"></span>Enviar';
        sendBtn.classList.toggle('stop', !!S.busy);
        $('useFile').checked = S.attachFile && !!editor.file;
        paintEditor();
    }
    let lastFile = null;
    function paintEditor() {
        // al cambiar de archivo, se marca por defecto «incluir el archivo abierto» (si el ajuste lo permite)
        if (editor.file !== lastFile) { lastFile = editor.file; $('useFile').checked = S.attachFile && !!editor.file; }
        $('fileName').textContent = editor.file ? editor.file.split(/[\\/]/).pop() : 'sin archivo';
        $('useFile').disabled = !editor.file;
        $('selWrap').hidden = !(editor.selection > 0);
    }

    // ───── Enviar ─────
    function send() {
        if (S.busy) { vscode.postMessage({ t: 'stop' }); return; }
        const text = input.value.trim();
        if (!text) return;
        vscode.postMessage({ t: 'send', text, useFile: $('useFile').checked && !text.startsWith('/'), useSelection: $('useSel').checked && editor.selection > 0 && !text.startsWith('/') });
        input.value = '';
        autosize();
        hideSlash();
        stick = true;
    }
    function autosize() { input.style.height = 'auto'; input.style.height = Math.min(input.scrollHeight, 220) + 'px'; }

    // ───── Menú de «/» ─────
    // primera frase de la descripción (el menú es de una línea por comando)
    function corta(d) { d = String(d || '').replace(/\s+/g, ' ').trim(); const i = d.search(/[.:]/); if (i > 8) d = d.slice(0, i); return d.length > 64 ? d.slice(0, 63).trimEnd() + '…' : d; }
    let slashIdx = 0, slashList = [];
    function hideSlash() { $('slash').hidden = true; slashList = []; }
    function showSlash() {
        const v = input.value;
        if (!v.startsWith('/') || /\s/.test(v)) return hideSlash();
        const q = v.slice(1).toLowerCase();
        slashList = S.commands.filter((c) => c.name.toLowerCase().startsWith(q)).concat(S.commands.filter((c) => !c.name.toLowerCase().startsWith(q) && c.name.toLowerCase().includes(q))).slice(0, 12);
        if (!slashList.length) return hideSlash();
        slashIdx = Math.min(slashIdx, slashList.length - 1);
        const s = $('slash');
        s.hidden = false;
        s.innerHTML = slashList.map((c, i) => `<div class="sl ${i === slashIdx ? 'on' : ''}" data-n="${esc(c.name)}"><b>/${esc(c.name)}</b><span>${esc(corta(c.description))}</span></div>`).join('');
    }
    function pickSlash(n) { input.value = '/' + n + ' '; hideSlash(); input.focus(); autosize(); }

    input.addEventListener('input', () => { autosize(); slashIdx = 0; showSlash(); });
    input.addEventListener('keydown', (e) => {
        if (!$('slash').hidden && slashList.length) {
            if (e.key === 'ArrowDown') { e.preventDefault(); slashIdx = (slashIdx + 1) % slashList.length; showSlash(); return; }
            if (e.key === 'ArrowUp') { e.preventDefault(); slashIdx = (slashIdx + slashList.length - 1) % slashList.length; showSlash(); return; }
            if (e.key === 'Tab' || (e.key === 'Enter' && !e.shiftKey)) { e.preventDefault(); pickSlash(slashList[slashIdx].name); return; }
            if (e.key === 'Escape') { hideSlash(); return; }
        }
        if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); send(); }
    });
    sendBtn.addEventListener('click', send);
    $('slash').addEventListener('mousedown', (e) => { const t = e.target.closest('.sl'); if (t) { e.preventDefault(); pickSlash(t.dataset.n); } });
    $('usageBtn').addEventListener('click', () => vscode.postMessage({ t: 'usage' }));
    $('srv').addEventListener('click', () => vscode.postMessage({ t: 'selectServer' }));
    $('attach').addEventListener('click', () => vscode.postMessage({ t: 'upload' }));
    $('files').addEventListener('click', () => vscode.postMessage({ t: 'agentFiles' }));
    $('modeBtn').addEventListener('click', () => vscode.postMessage({ t: 'modo' }));
    $('teamBtn').addEventListener('click', () => vscode.postMessage({ t: 'equipo' }));
    modelSel.addEventListener('change', () => { const [p, ...r] = modelSel.value.split('|'); if (p && r.length) vscode.postMessage({ t: 'pickModel', providerID: p, id: r.join('|') }); });

    // ───── Clics en el chat (delegación) ─────
    document.addEventListener('click', (e) => {
        const b = e.target.closest('[data-act]');
        if (!b) return;
        const act = b.dataset.act;
        if (act === 'copy' || act === 'insert' || act === 'newfile') {
            const c = codes.get(b.dataset.id);
            if (!c) return;
            if (act === 'copy') vscode.postMessage({ t: 'copy', text: c.code });
            else if (act === 'insert') vscode.postMessage({ t: 'insertCode', code: c.code, mode: 'replace' });
            else vscode.postMessage({ t: 'newFile', code: c.code, lang: c.lang });
        } else if (act === 'copytext') {
            const it = items.find((x) => x.key === b.dataset.key);
            if (it) vscode.postMessage({ t: 'copy', text: it.text });
        } else if (act === 'toggle') {
            const k = b.dataset.key;
            openState.set(k, !openState.get(k));
            const n = nodes.get(k); const it = items.find((x) => x.key === k);
            if (n && it) fill(n, it);
        } else if (act === 'perm') {
            vscode.postMessage({ t: 'permission', id: b.dataset.id, decision: b.dataset.d });
        } else if (act === 'wake' || act === 'addServer' || act === 'setKey') {
            vscode.postMessage({ t: act });
        }
    });

    // ───── Mensajes de la extensión ─────
    window.addEventListener('message', (e) => {
        const m = e.data;
        if (m.t === 'state') { S = { ...S, ...m }; paintState(); }
        else if (m.t === 'items') setItems(m.items || []);
        else if (m.t === 'item') { if (items.length === 0) list.innerHTML = ''; upsert(m.item); if (m.item.kind === 'text') {} }
        else if (m.t === 'editor') { editor = { file: m.file, selection: m.selection }; paintEditor(); }
        else if (m.t === 'insertText') { input.value = (input.value ? input.value + ' ' : '') + m.text; autosize(); input.focus(); }
    });
    vscode.postMessage({ t: 'ready' });
})();
