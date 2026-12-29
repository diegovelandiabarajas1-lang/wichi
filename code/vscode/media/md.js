// Markdown mínimo compartido entre los webviews de Wichi (chat y novedades).
// Siempre escapa con esc() antes de cualquier transformación: nunca inyecta HTML crudo.
// Los enlaces solo aceptan "http:"/"https:". Expuesto como window.WichiMd = { esc, md }.
(function () {
    const esc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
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
        const parts = String(text ?? '').split('```');
        let html = '';
        parts.forEach((p, i) => {
            if (i % 2 === 1) {
                const nl = p.indexOf('\n');
                const head = nl >= 0 ? p.slice(0, nl).trim() : '';
                const lang = /^[\w#+.-]{1,20}$/.test(head) ? head : '';
                const code = (lang || nl < 0 ? p.slice(nl + 1) : p).replace(/\n$/, '');
                html += `<div class="code"><div class="codeHead"><span>${esc(lang || 'código')}</span></div><pre><code>${esc(code)}</code></pre></div>`;
            } else if (p.trim()) html += block(p);
        });
        return html;
    }
    window.WichiMd = { esc, md };
})();
