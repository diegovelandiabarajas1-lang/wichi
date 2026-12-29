import * as vscode from 'vscode';
import { Wichi } from './wichi';
import type { Json } from './api';
import { compararVersiones, obtenerReleases } from './releases';
import { mostrarNovedades } from './novedades';

const CLAVE_ULTIMA_VERSION_VISTA = 'wichi.novedades.ultimaVersionVista';
const MAX_NOVEDADES_EN_AVISO = 10;
const GITHUB_REPO = 'diegovelandiabarajas1-lang/wichi';

/**
 * Al abrir una versión más nueva de la extensión, avisa qué cambió desde la última vez
 * que la persona la usó (hasta 10 releases; el resto se ve con el comando de historial completo).
 * Nunca bloquea ni muestra error: si falla la consulta a GitHub, simplemente no avisa esta vez
 * y no actualiza "la última vista", para reintentarlo en el próximo arranque.
 */
async function revisarNovedades(ctx: vscode.ExtensionContext): Promise<void> {
    try {
        const instalada = String(ctx.extension.packageJSON.version ?? '');
        if (!instalada) return;
        const vista = ctx.globalState.get<string>(CLAVE_ULTIMA_VERSION_VISTA);
        if (vista === undefined) {
            // Primera vez que existe esta persistencia: no inundar con el historial completo,
            // solo recordar la versión actual como "ya vista".
            await ctx.globalState.update(CLAVE_ULTIMA_VERSION_VISTA, instalada);
            return;
        }
        if (compararVersiones(instalada, vista) <= 0) return;
        const releases = await obtenerReleases();
        if (releases === null) return; // sin internet u otro fallo: se reintenta la próxima vez
        const nuevas = releases.filter((r) => compararVersiones(r.version, vista) > 0 && compararVersiones(r.version, instalada) <= 0);
        await ctx.globalState.update(CLAVE_ULTIMA_VERSION_VISTA, instalada);
        if (!nuevas.length) return;
        mostrarNovedades(ctx, nuevas, MAX_NOVEDADES_EN_AVISO);
    } catch {
        /* nunca bloquear la activación de la extensión por esto */
    }
}

/**
 * Consulta la última release en GitHub y devuelve { version, assets, url }.
 * Retorna null si falla la consulta o no hay release.
 */
async function obtenerUltimaRelease(): Promise<{ version: string; assets: Array<{ name: string; browser_download_url: string }>; url: string } | null> {
    try {
        const resp = await fetch(`https://api.github.com/repos/${GITHUB_REPO}/releases/latest`);
        if (!resp.ok) return null;
        const data = await resp.json();
        const version = String(data.tag_name ?? '').replace(/^v/, '');
        const assets: Array<{ name: string; browser_download_url: string }> = (data.assets ?? [])
            .filter((a: any) => a.name.endsWith('.vsix'))
            .map((a: any) => ({ name: String(a.name), browser_download_url: String(a.browser_download_url) }));
        return { version, assets, url: String(data.html_url ?? '') };
    } catch {
        return null;
    }
}

/**
 * Comprueba si hay una versión más nueva de la extensión en GitHub y, de ser así,
 * descarga el .vsix y ofrece instalarlo. `forzar` se usa cuando el usuario ejecuta
 * el comando manualmente; `silencioso` se usa al arrancar (no molesta si no hay nada nuevo).
 */
async function actualizarExtension(ctx: vscode.ExtensionContext, forzar: boolean = false): Promise<void> {
    try {
        const instalada = String(ctx.extension.packageJSON.version ?? '');
        if (!instalada) return;

        const release = await obtenerUltimaRelease();
        if (release === null) {
            if (forzar) vscode.window.showWarningMessage('Wichi: no se pudo consultar la última versión en GitHub.');
            return;
        }

        if (compararVersiones(release.version, instalada) <= 0) {
            if (forzar) vscode.window.showInformationMessage(`Wichi ya está actualizado (v${instalada}).`);
            return;
        }

        const vsix = release.assets.find((a) => a.name.startsWith('wichi-') && a.name.endsWith('.vsix'));
        if (!vsix) {
            if (forzar) {
                vscode.window.showWarningMessage(
                    `Hay una versión nueva de Wichi (v${release.version}) pero no hay archivo .vsix disponible para actualizar automáticamente.`,
                    'Ver en GitHub'
                ).then((sel) => { if (sel === 'Ver en GitHub' && release.url) void vscode.env.openExternal(vscode.Uri.parse(release.url)); });
            }
            return;
        }

        const instalar = await vscode.window.showWarningMessage(
            `Hay una versión nueva de Wichi (v${release.version}). ¿Instalarla ahora?`,
            { modal: true, detail: `Versión actual: v${instalada}` },
            'Instalar y recargar'
        );
        if (instalar !== 'Instalar y recargar') return;

        // Descargar el .vsix a una carpeta temporal
        const descargaResp = await fetch(vsix.browser_download_url);
        if (!descargaResp.ok) throw new Error('No se pudo descargar el archivo de actualización.');
        const bytes = await descargaResp.arrayBuffer();

        const rutaVsix = vscode.Uri.joinPath(ctx.extension.extensionUri, '..', `wichi-${release.version}.vsix`);
        await vscode.workspace.fs.writeFile(rutaVsix, new Uint8Array(bytes));

        await vscode.commands.executeCommand('workbench.extensions.installFromVsix', rutaVsix);
        vscode.window.showInformationMessage('Wichi se ha actualizado. Recarga la ventana de VS Code para aplicar los cambios.', 'Recargar ahora').then((sel) => {
            if (sel === 'Recargar ahora') void vscode.commands.executeCommand('workbench.action.reloadWindow');
        });
    } catch (e) {
        const msg = e instanceof Error ? e.message : 'Error desconocido';
        if (forzar) vscode.window.showErrorMessage('Wichi: no se pudo actualizar: ' + msg);
    }
}

class ChatView implements vscode.WebviewViewProvider {
    constructor(private ctx: vscode.ExtensionContext, private w: Wichi) {}

    resolveWebviewView(view: vscode.WebviewView) {
        const media = vscode.Uri.joinPath(this.ctx.extensionUri, 'media');
        view.webview.options = { enableScripts: true, localResourceRoots: [media] };
        view.webview.html = this.html(view.webview, media);
        this.w.attach(view.webview);
        view.webview.onDidReceiveMessage((m) => void this.onMessage(m));
        view.onDidChangeVisibility(() => {
            if (view.visible) {
                this.w.pushState();
                this.w.pushItems();
            }
        });
    }

    private async onMessage(m: any) {
        const w = this.w;
        switch (m.t) {
            case 'ready':
                w.pushState();
                w.pushItems();
                break;
            case 'send':
                await w.send(String(m.text ?? ''), { useFile: !!m.useFile, useSelection: !!m.useSelection });
                break;
            case 'stop':
                await w.stop();
                break;
            case 'newChat':
                w.newChat();
                break;
            case 'history':
                await vscode.commands.executeCommand('wichi.history');
                break;
            case 'openSession':
                await w.openSessionById(String(m.id));
                break;
            case 'pickModel':
                await w.pickModel(String(m.id), String(m.providerID));
                break;
            case 'permission':
                await w.replyPermission(String(m.id), String(m.decision));
                break;
            case 'insertCode':
                await w.insertCode(String(m.code), m.mode === 'cursor' ? 'cursor' : 'replace');
                break;
            case 'newFile':
                await w.newFileWithCode(String(m.code), String(m.lang ?? ''));
                break;
            case 'copy':
                await vscode.env.clipboard.writeText(String(m.text ?? ''));
                vscode.window.setStatusBarMessage('Copiado', 1500);
                break;
            case 'selectServer':
                await vscode.commands.executeCommand('wichi.selectServer');
                break;
            case 'wake':
                await w.wake();
                break;
            case 'setKey':
                await w.setKey();
                break;
            case 'upload': {
                const t = await w.uploadFile();
                if (t) w.post({ t: 'insertText', text: t });
                break;
            }
            case 'usage':
                await vscode.commands.executeCommand('wichi.usage');
                break;
            case 'agentFiles':
                await w.agentFiles();
                break;
            case 'modo':
                await vscode.commands.executeCommand('wichi.mode');
                break;
            case 'equipo':
                await vscode.commands.executeCommand('wichi.team');
                break;
            case 'addServer':
                await vscode.commands.executeCommand('wichi.addServer');
                break;
        }
    }

    private html(web: vscode.Webview, media: vscode.Uri): string {
        const nonce = Array.from({ length: 24 }, () => Math.floor(Math.random() * 36).toString(36)).join('');
        const js = web.asWebviewUri(vscode.Uri.joinPath(media, 'chat.js'));
        const css = web.asWebviewUri(vscode.Uri.joinPath(media, 'chat.css'));
        const logo = web.asWebviewUri(vscode.Uri.joinPath(media, 'logo.png'));
        const consumo = web.asWebviewUri(vscode.Uri.joinPath(media, 'consumo.png'));
        return `<!DOCTYPE html>
<html lang="es"><head><meta charset="UTF-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src ${web.cspSource}; script-src 'nonce-${nonce}'; img-src ${web.cspSource} data:;">
<meta name="viewport" content="width=device-width, initial-scale=1.0">
<link rel="stylesheet" href="${css}"><title>Wichi</title></head>
<body data-logo="${logo}">
<div id="bar">
  <button id="srv" title="Cambiar de servidor"><span id="dot"></span><span id="srvName">Wichi</span></button>
  <select id="model" title="Modelo"></select>
  <button id="usageBtn" title="Consumo de tokens (semana, mes y año)"><img src="${consumo}" alt="Consumo" width="18" height="18"></button>
</div>
<div id="tok" hidden></div>
<div id="banner" hidden></div>
<div id="perms"></div>
<div id="list"></div>
<div id="composer">
  <div id="ctxRow">
    <label class="chk" title="Incluir el archivo abierto"><input type="checkbox" id="useFile"> <span id="fileName">archivo</span></label>
    <label class="chk" id="selWrap" title="Incluir el texto seleccionado" hidden><input type="checkbox" id="useSel" checked> selección</label>
  </div>
  <div id="slash" hidden></div>
  <textarea id="input" rows="2" placeholder="Pregúntale a Wichi… ( / para comandos )"></textarea>
  <div id="actions">
    <button id="attach" title="Subir un archivo al servidor">＋</button>
    <button id="files" title="Archivos que dejó el agente"><span class="ico" data-i="carpeta"></span>Archivos</button>
    <button id="teamBtn" title="Equipo: un orquestador reparte un proyecto complejo entre hasta 5 agentes (gasta más tokens)" hidden><span class="ico" data-i="equipo"></span>Equipo</button>
    <button id="modeBtn" title="Modo: Plan (solo lectura), Build (pregunta lo que no hayas permitido) o Auto (ejecuta todo sin preguntar)" hidden>Build</button>
    <span class="sp"></span>
    <button id="send" class="primary"><span class="ico" data-i="enviar"></span>Enviar</button>
  </div>
</div>
<script nonce="${nonce}" src="${js}"></script>
</body></html>`;
    }
}

export function activate(ctx: vscode.ExtensionContext) {
    const w = new Wichi(ctx);
    ctx.subscriptions.push({ dispose: () => w.dispose() });
    ctx.subscriptions.push(vscode.window.registerWebviewViewProvider('wichi.chat', new ChatView(ctx, w), { webviewOptions: { retainContextWhenHidden: true } }));

    // Barra de estado: servidor y si está encendido
    const bar = vscode.window.createStatusBarItem(vscode.StatusBarAlignment.Left, 50);
    bar.command = 'wichi.selectServer';
    const pintar = () => {
        const n = w.server?.name ?? 'sin servidor';
        const ico = w.estado === 'encendido' ? '$(circle-filled)' : w.estado === 'apagado' ? '$(circle-outline)' : '$(sync~spin)';
        bar.text = `$(sparkle) Wichi ${ico} ${n}`;
        bar.tooltip = w.estado === 'encendido' ? `Conectado a ${n}` : w.estado === 'apagado' ? `Apagado o sin respuesta: ${n}. Toca para cambiar o encender.` : 'Conectando…';
        bar.show();
    };
    pintar();
    ctx.subscriptions.push(bar, w.cuandoCambiaEstado(pintar));

    const reg = (id: string, fn: (...a: any[]) => any) => ctx.subscriptions.push(vscode.commands.registerCommand(id, fn));
    const abrir = () => vscode.commands.executeCommand('wichi.chat.focus');

    reg('wichi.focus', abrir);
    reg('wichi.newChat', async () => {
        await abrir();
        w.newChat();
    });
    reg('wichi.history', async () => {
        const todas = await vscode.window.withProgress({ location: vscode.ProgressLocation.Notification, title: 'Wichi: buscando conversaciones en todos los servidores…' }, () => w.allSessions());
        if (!todas.length) return vscode.window.showWarningMessage('No hay servidores guardados.');
        type It = vscode.QuickPickItem & { server: import('./servers').ServerDef; id: string };
        const items: It[] = [];
        for (const x of todas) {
            const ico = x.server.kind === 'cowork' ? '$(cloud)' : '$(server)';
            if (x.dormido) {
                items.push({ label: `${ico} ${x.server.name}`, description: 'apagado o sin respuesta', kind: vscode.QuickPickItemKind.Separator } as any);
                continue;
            }
            items.push({ label: x.session.title, description: `${ico} ${x.server.name} · ${new Date(x.session.updated).toLocaleString('es-CO', { hour12: true })}`, detail: x.session.directory, server: x.server, id: x.session.id });
        }
        const pick = await vscode.window.showQuickPick(items.filter((x) => (x as any).id), { title: 'Conversaciones (Docker local y Cowork)', placeHolder: 'Busca y elige una', matchOnDescription: true, matchOnDetail: true });
        if (pick) {
            await abrir();
            await w.openFrom(pick.server, pick.id);
        }
    });
    reg('wichi.copyChat', async () => {
        const servers = w.servers.list();
        if (servers.length < 2) return vscode.window.showWarningMessage('Necesitas al menos dos servidores guardados (por ejemplo Docker local y Cowork).');
        const todas = (await vscode.window.withProgress({ location: vscode.ProgressLocation.Notification, title: 'Wichi: buscando conversaciones…' }, () => w.allSessions())).filter((x) => !x.dormido);
        const actual = w.current && w.server ? todas.find((x) => x.server.url === w.server!.url && x.session.id === w.current!.id) : undefined;
        const orden = actual ? [actual, ...todas.filter((x) => x !== actual)] : todas;
        const origen = await vscode.window.showQuickPick(
            orden.map((x) => ({ label: x.session.title, description: `${x.server.kind === 'cowork' ? '$(cloud)' : '$(server)'} ${x.server.name}${x === actual ? ' · la actual' : ''}`, x })),
            { title: 'Conversación que quieres copiar', matchOnDescription: true },
        );
        if (!origen) return;
        const destinos = servers.filter((s) => s.url !== origen.x.server.url);
        const dest = await vscode.window.showQuickPick(
            destinos.map((s) => ({ label: (s.kind === 'cowork' ? '$(cloud) ' : '$(server) ') + s.name, description: s.url, s })),
            { title: `Copiar «${origen.x.session.title}» a…` },
        );
        if (!dest) return;
        const ok = await vscode.window.withProgress({ location: vscode.ProgressLocation.Notification, title: 'Copiando la conversación…' }, () => w.copyChat(origen.x.server, origen.x.session.id, dest.s));
        if (ok) {
            const abrirla = await vscode.window.showInformationMessage(`Conversación copiada a «${dest.s.name}».`, 'Abrirla allá');
            if (abrirla) {
                await abrir();
                await w.openFrom(dest.s, origen.x.session.id);
            }
        }
    });
    reg('wichi.usage', () => w.showUsage());
    reg('wichi.selectServer', async () => {
        const l = w.servers.list();
        const items: (vscode.QuickPickItem & { id: string })[] = [
            ...l.map((s) => ({ label: (s.kind === 'cowork' ? '$(cloud) ' : '$(server) ') + s.name, description: s.url + (s.url === w.server?.url ? '  · activo' : ''), id: s.url })),
            { label: '$(add) Agregar servidor…', id: '+' },
            ...(w.server?.kind === 'cowork' ? [{ label: '$(debug-start) Encender el servidor Cowork', id: 'wake' }] : []),
            { label: '$(key) Guardar mi clave de NVIDIA en este servidor', id: 'key' },
            { label: '$(plug) Conectores (MCP)', id: 'mcp' },
        ];
        const pick = await vscode.window.showQuickPick(items, { title: 'Wichi: servidor' });
        if (!pick) return;
        if (pick.id === '+') return vscode.commands.executeCommand('wichi.addServer');
        if (pick.id === 'wake') return w.wake();
        if (pick.id === 'key') return w.setKey();
        if (pick.id === 'mcp') return w.connectors();
        const s = l.find((x) => x.url === pick.id);
        if (s) await w.connect(s);
    });
    reg('wichi.addServer', async () => {
        type Tipo = vscode.QuickPickItem & { tipo: 'local' | 'cowork' };
        const opciones: Tipo[] = [
            { label: '$(server) Docker local', description: 'Wichinion en este PC (Docker local, puerto 4097 por defecto)', tipo: 'local' },
            { label: '$(cloud) Cowork (Render)', description: 'Tu servidor gratuito en la nube', tipo: 'cowork' },
        ];
        const elegido = await vscode.window.showQuickPick(opciones, { title: 'Tipo de servidor' });
        const tipo = elegido ? { ...elegido, kind: elegido.tipo } : undefined;
        if (!tipo) return;
        const nombre = (await vscode.window.showInputBox({ prompt: 'Nombre', value: tipo.kind === 'local' ? 'Docker local' : 'Cowork' }))?.trim();
        if (!nombre) return;
        const cfg = vscode.workspace.getConfiguration('wichi');
        const url = (await vscode.window.showInputBox({
            prompt: 'Dirección del servidor',
            value: tipo.kind === 'local' ? cfg.get<string>('localUrl', 'http://localhost:4097') : 'https://',
            ignoreFocusOut: true,
        }))?.trim();
        if (!url) return;
        let pw: string | undefined;
        if (tipo.kind === 'local') {
            // El Docker local lee su contraseña del archivo configurado; solo se pide si no existe.
            const probe = await w.servers.password({ name: nombre, url, kind: 'local' });
            pw = probe ?? (await vscode.window.showInputBox({ prompt: 'Contraseña del servidor', password: true, ignoreFocusOut: true }));
        } else {
            pw = await vscode.window.showInputBox({ prompt: 'Contraseña del servidor (la de Render)', password: true, ignoreFocusOut: true });
        }
        if (pw === undefined) return;
        const def = { name: nombre, url, kind: tipo.kind };
        await w.servers.add(def, tipo.kind === 'local' ? undefined : pw);
        if (tipo.kind === 'local' && !(await w.servers.password(def))) await w.servers.setPassword(url.replace(/\/+$/, ''), pw);
        await abrir();
        await w.connect({ ...def, url: url.replace(/\/+$/, '') });
    });
    reg('wichi.removeServer', async () => {
        const l = w.servers.list();
        const pick = await vscode.window.showQuickPick(l.map((s) => ({ label: s.name, description: s.url, id: s.url })), { title: 'Olvidar servidor' });
        if (pick) {
            await w.servers.remove(pick.id);
            if (w.server?.url === pick.id) await w.start();
        }
    });
    reg('wichi.wake', () => w.wake());
    reg('wichi.setKey', () => w.setKey());
    reg('wichi.uploadFile', async () => {
        const t = await w.uploadFile();
        if (t) {
            await abrir();
            w.post({ t: 'insertText', text: t });
        }
    });
    reg('wichi.agentFiles', () => w.agentFiles());
    reg('wichi.connectors', () => w.connectors());
    reg('wichi.mode', async () => {
        if (!w.current) return vscode.window.showWarningMessage('Abre primero una conversación.');
        const actual = w.current.modo === 'plan' || w.current.modo === 'auto' ? w.current.modo : 'build';
        type It = vscode.QuickPickItem & { id: 'plan' | 'build' | 'auto' };
        const items: It[] = [
            { label: (actual === 'plan' ? '$(check) ' : '$(book) ') + 'Plan', description: 'Solo lectura: explora y propone un plan. No escribe, no ejecuta comandos ni usa la VM o el navegador.', id: 'plan' },
            { label: (actual === 'build' ? '$(check) ' : '$(tools) ') + 'Build', description: 'El normal: ejecuta lo que ya le dijiste «Sí» o «Siempre»; lo demás te lo pregunta.', id: 'build' },
            { label: (actual === 'auto' ? '$(check) ' : '$(zap) ') + 'Auto', description: 'Ejecuta todo sin preguntarte (comandos, archivos, VM, navegador).', id: 'auto' },
        ];
        const pick = await vscode.window.showQuickPick(items, { title: 'Modo de esta conversación', placeHolder: 'Vale desde el siguiente paso de Wichi, aunque esté trabajando' });
        if (!pick || pick.id === actual) return;
        if (pick.id === 'auto') {
            const ok = await vscode.window.showWarningMessage('¿Pasar a modo Auto?',
                { modal: true, detail: 'En modo Auto, Wichi podrá ejecutar comandos, crear y borrar archivos, usar la VM y tu navegador SIN preguntarte, incluso después de leer páginas de internet (que podrían intentar engañarlo). Solo seguirá preguntando al escribir archivos de configuración del agente. Úsalo en carpetas que no te importe perder. Puedes volver a Build o Plan cuando quieras.' },
                'Sí, modo Auto');
            if (ok !== 'Sí, modo Auto') return;
        }
        await w.cambiarModo(pick.id);
    });
    reg('wichi.team', async () => {
        if (!w.current) return vscode.window.showWarningMessage('Abre primero una conversación.');
        if (!w.current.equipo) {
            const ok = await vscode.window.showWarningMessage('¿Activar el modo Equipo?',
                { modal: true, detail: 'Wichi pasa a ser el orquestador: puede lanzar hasta 5 agentes (cada uno con su tarea y su zona de archivos; hasta 3 con su propia pantalla de la VM) y TODO pasa por él: los agentes no se hablan entre sí, le piden las cosas a él y él decide. Úsalo solo en proyectos complejos: un equipo gasta bastantes más tokens que un solo agente (hay un tope de tokens y de rondas). Los miembros heredan tu modo y nunca pueden más que tú.' },
                'Sí, activar equipo');
            if (ok === 'Sí, activar equipo') await w.cambiarEquipo(true);
            return;
        }
        const t = await w.estadoEquipo();
        const estado: Record<string, string> = { trabajando: '$(sync~spin) trabajando', 'en-cola': '$(clock) en cola', esperando: '$(debug-pause) esperando respuesta', listo: '$(check) listo', fallo: '$(error) falló', detenido: '$(debug-stop) detenido' };
        type It = vscode.QuickPickItem & { apagar?: boolean };
        const miembros = ((t?.miembros as Json[] | undefined) ?? []);
        const items: It[] = miembros.map((m) => ({
            label: `${m.nombre}${m.rol ? ' · ' + m.rol : ''}`,
            description: `${estado[String(m.estado)] ?? m.estado}${m.vm ? ' · VM' : ''}${(m.zona as string[] | undefined)?.length ? ' · zona ' + (m.zona as string[]).join(', ') : ' · solo lectura'} · ${Math.round(Number(m.tokens ?? 0) / 1000)} k tokens`,
        }));
        if (!items.length) items.push({ label: 'Todavía no hay miembros', description: 'Pídele a Wichi un proyecto grande y repartirá el trabajo' });
        items.push({ label: '$(circle-slash) Apagar el modo Equipo', apagar: true });
        const pick = await vscode.window.showQuickPick(items, { title: 'Equipo de esta conversación', placeHolder: t ? `Rondas ${t.rondas}/${t.maxRondas} · tokens ${Math.round(Number(t.tokens) / 1000)} k de ${Math.round(Number(t.maxTokens) / 1000)} k${t.limite ? ' · tope alcanzado' : ''}` : undefined });
        if (pick?.apagar) await w.cambiarEquipo(false);
    });
    reg('wichi.agent', async () => {
        const p = await w.perfilCompleto();
        if (!p) return vscode.window.showWarningMessage('Este servidor no admite agentes (necesita Wichinion 0.4 o posterior).');
        const actual = await w.agenteActual();
        type It = vscode.QuickPickItem & { id: string };
        const items: It[] = p.agentes.map((a) => ({ label: (a.id === actual ? '$(check) ' : '$(hubot) ') + a.nombre, description: a.descripcion, id: a.id }));
        if (actual === 'planificar') items.unshift({ label: '$(rocket) Aprobar el plan y ejecutarlo', description: 'pasa al agente normal y le pide que lo ejecute', id: '__aprobar__' });
        const pick = await vscode.window.showQuickPick(items, { title: 'Agente de esta conversación', placeHolder: 'Los agentes propios se crean en Wichi para PC (Mi Wichi)' });
        if (!pick) return;
        const id = pick.id === '__aprobar__' ? 'wichi' : pick.id;
        if (!(await w.cambiarAgente(id))) return;
        if (pick.id === '__aprobar__') { await abrir(); await w.send('El plan está aprobado. Ejecútalo paso a paso y ve marcando cada paso en la lista (todo).', { useFile: false, useSelection: false }); }
        else vscode.window.showInformationMessage('Agente cambiado: vale desde tu próximo mensaje.');
    });
    reg('wichi.profile', async () => {
        const p = await w.perfilCompleto();
        if (!p) return vscode.window.showWarningMessage('Este servidor no admite perfiles (necesita Wichinion 0.4 o posterior).');
        const perfil = p.perfil;
        for (;;) {
            const pers = perfil.personalidad ?? { activa: false, texto: '' };
            type It = vscode.QuickPickItem & { id: string };
            const pick = await vscode.window.showQuickPick<It>([
                { label: '$(megaphone) Nombre de voz', description: perfil.vozNombre || 'wichi', detail: 'Cómo lo llamas por voz («Hey …» en el celular). Aquí se escribe; en el celular también puedes decirlo.', id: 'nombre' },
                { label: pers.activa ? '$(check) Personalidad propia: ACTIVA' : '$(circle-slash) Personalidad propia: apagada', description: 'activar / desactivar', id: 'pers-on' },
                { label: '$(edit) Escribir mi personalidad', description: (pers.texto || '').slice(0, 60), detail: 'El «system prompt»: lo que Wichi cree que es.', id: 'pers-txt' },
                { label: '$(hubot) Agente activo', description: p.agentes.find((a) => a.id === (perfil.agenteActivo || 'wichi'))?.nombre, detail: 'El que usan las conversaciones nuevas.', id: 'agente' },
                { label: '$(save) Guardar y salir', id: 'guardar' },
            ], { title: 'Mi Wichi (perfil de la cuenta)', placeHolder: 'Los agentes propios, ganchos y memoria se editan en Wichi para PC' });
            if (!pick) return;
            if (pick.id === 'nombre') { const n = (await vscode.window.showInputBox({ prompt: 'Nombre de voz', value: perfil.vozNombre || 'wichi', ignoreFocusOut: true }))?.trim(); if (n) perfil.vozNombre = n; }
            else if (pick.id === 'pers-on') perfil.personalidad = { ...pers, activa: !pers.activa };
            else if (pick.id === 'pers-txt') { const t = await vscode.window.showInputBox({ prompt: 'Tu personalidad (system prompt)', value: pers.texto || '', placeHolder: 'Eres Jarvis, un mayordomo ingenioso y breve…', ignoreFocusOut: true }); if (t !== undefined) perfil.personalidad = { ...pers, texto: t }; }
            else if (pick.id === 'agente') { const a = await vscode.window.showQuickPick(p.agentes.map((x) => ({ label: x.nombre, description: x.descripcion, id: x.id })), { title: 'Agente activo' }); if (a) perfil.agenteActivo = a.id; }
            else if (pick.id === 'guardar') { if (await w.guardarPerfil(perfil)) vscode.window.showInformationMessage('Perfil guardado en el servidor.'); return; }
        }
    });

    const sobreSeleccion = (prompt: string | null) => async () => {
        const e = vscode.window.activeTextEditor;
        if (!e || e.selection.isEmpty) return vscode.window.showWarningMessage('Selecciona primero el código.');
        let texto = prompt;
        if (texto === null) {
            texto = (await vscode.window.showInputBox({ prompt: '¿Qué quieres preguntar sobre la selección?', ignoreFocusOut: true }))?.trim() ?? '';
            if (!texto) return;
        }
        await abrir();
        await w.send(texto, { useFile: false, useSelection: true });
    };
    reg('wichi.askSelection', sobreSeleccion(null));
    reg('wichi.explain', sobreSeleccion('Explica este código de forma clara y breve: qué hace, entradas y salidas, y cualquier trampa que veas.'));
    reg('wichi.fix', sobreSeleccion('Encuentra errores en este código y propón la versión corregida (solo el código corregido, en un bloque, y una línea explicando el cambio).'));
    reg('wichi.tests', sobreSeleccion('Escribe pruebas para este código con el framework que ya use el proyecto (si no se ve, elige el más común del lenguaje). Cubre los casos normales, los bordes y los errores.'));
    reg('wichi.document', sobreSeleccion('Documenta este código: devuélvelo con comentarios de documentación en el estilo del lenguaje, sin cambiar su comportamiento.'));
    reg('wichi.novedades', async () => {
        const releases = await obtenerReleases();
        mostrarNovedades(ctx, releases);
    });
    reg('wichi.slack', () => w.slack());
    reg('wichi.discord', () => w.discord());

    reg('wichi.actualizar', async () => await actualizarExtension(ctx, true));

    void w.start();
    void revisarNovedades(ctx); // async y sin bloquear: no debe retrasar la activación
    void actualizarExtension(ctx, false); // busca actualización al arrancar, sin bloquear
}

export function deactivate() {}
