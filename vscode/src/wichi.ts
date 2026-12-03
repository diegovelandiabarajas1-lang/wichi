import * as path from 'path';
import * as vscode from 'vscode';
import { Api, ApiError, enc, Json, locationQuery } from './api';
import { Item, ModelInfo, parseMessages, parseSession, PermissionReq, SessionInfo, summarize, toolKey, toolName } from './model';
import { ServerDef, Servers } from './servers';
import { Usage, usageHtml } from './usage';

export type Estado = 'sin-servidor' | 'conectando' | 'encendiendo' | 'encendido' | 'apagado';

export interface EditorContext {
    useFile: boolean;
    useSelection: boolean;
}

/** Todo el estado y la lógica de Wichi en VS Code: conexión, sesiones, chat en directo, permisos y archivos. */
export class Wichi {
    readonly servers: Servers;
    readonly usage: Usage;
    private usagePanel?: vscode.WebviewPanel;
    api?: Api;
    server?: ServerDef;
    estado: Estado = 'sin-servidor';
    sessions: SessionInfo[] = [];
    current?: SessionInfo;
    items: Item[] = [];
    busy = false;
    models: ModelInfo[] = [];
    preferred?: ModelInfo;
    /** Modelo que la persona eligió a mano (se usa en las conversaciones nuevas y no se le quita solo). */
    chosen?: ModelInfo;
    needsKey?: boolean;
    commands: { name: string; description: string }[] = [];
    permissions: PermissionReq[] = [];
    note = '';

    private view?: vscode.Webview;
    private eventsAbort?: AbortController;
    private lastEditor?: vscode.TextEditor;
    private readonly onEstado = new vscode.EventEmitter<Estado>();
    readonly cuandoCambiaEstado = this.onEstado.event;
    private connectSeq = 0;

    constructor(private ctx: vscode.ExtensionContext) {
        this.servers = new Servers(ctx);
        this.usage = new Usage(ctx);
        ctx.subscriptions.push(this.usage.cuandoCambia.event(() => this.renderUsage()));
        this.lastEditor = vscode.window.activeTextEditor;
        ctx.subscriptions.push(
            vscode.window.onDidChangeActiveTextEditor((e) => {
                if (e && e.document.uri.scheme !== 'output') this.lastEditor = e;
                this.pushEditor();
            }),
            vscode.window.onDidChangeTextEditorSelection(() => this.pushEditor()),
        );
    }

    // ─────────── Vista (webview) ───────────
    attach(view: vscode.Webview) {
        this.view = view;
    }

    post(msg: Json) {
        void this.view?.postMessage(msg);
    }

    private editor(): vscode.TextEditor | undefined {
        const a = vscode.window.activeTextEditor;
        if (a && a.document.uri.scheme !== 'output') return a;
        return this.lastEditor;
    }

    pushEditor() {
        const e = this.editor();
        const sel = e && !e.selection.isEmpty ? e.document.getText(e.selection).length : 0;
        this.post({
            t: 'editor',
            file: e ? vscode.workspace.asRelativePath(e.document.uri, false) : '',
            selection: sel,
        });
    }

    pushState() {
        this.post({
            t: 'state',
            server: this.server?.name ?? '',
            kind: this.server?.kind ?? '',
            servers: this.servers.list().map((s) => ({ name: s.name, url: s.url, kind: s.kind })),
            estado: this.estado,
            chosen: this.chosen ? this.chosen.providerID + '|' + this.chosen.id : '',
            session: this.current ? { id: this.current.id, title: this.current.title, model: this.current.model, tokens: this.current.tokens, modo: this.current.modo ?? '', equipo: !!this.current.equipo } : null,
            busy: this.busy,
            models: this.models,
            commands: this.commands,
            permissions: this.permissions,
            needsKey: this.needsKey,
            note: this.note,
            attachFile: vscode.workspace.getConfiguration('wichi').get<boolean>('attachActiveFile', true),
        });
        this.pushEditor();
    }

    pushItems() {
        this.post({ t: 'items', items: this.items });
    }

    private setEstado(e: Estado) {
        this.estado = e;
        this.onEstado.fire(e);
        this.pushState();
    }

    // ─────────── Conexión ───────────
    async start() {
        await this.servers.ensureDefaults();
        const s = this.servers.active();
        if (s) await this.connect(s);
        else this.setEstado('sin-servidor');
    }

    async connect(s: ServerDef) {
        const seq = ++this.connectSeq;
        this.eventsAbort?.abort();
        this.server = s;
        this.api = undefined;
        this.items = [];
        this.current = undefined;
        this.sessions = [];
        this.permissions = [];
        this.busy = false;
        this.note = '';
        await this.servers.setActive(s.url);
        const pw = await this.servers.password(s);
        if (pw === undefined) {
            this.note = `Falta la contraseña de «${s.name}». Usa «Wichi: Agregar servidor» para ponerla.`;
            this.setEstado('apagado');
            this.pushItems();
            return;
        }
        const api = new Api(s.url, pw);
        this.setEstado(api.isCloud ? 'encendiendo' : 'conectando');
        // Un servidor gratuito en la nube se duerme: la primera petición lo despierta (~1 min).
        let vivo = false;
        for (let i = 0; i < (api.isCloud ? 4 : 1) && !vivo; i++) vivo = await api.awake(api.isCloud ? 70000 : 5000);
        if (seq !== this.connectSeq) return;
        if (!vivo) {
            this.note = api.isCloud
                ? 'El servidor Cowork no despertó. Pulsa «Encender» para reintentar.'
                : 'No se pudo conectar al Docker local. ¿Está encendido el servidor Wichinion local (contenedor, puerto 4097 por defecto)?';
            this.setEstado('apagado');
            this.pushItems();
            return;
        }
        try {
            await api.get('/api/info');
        } catch (e) {
            this.note = e instanceof ApiError ? e.message : 'No se pudo conectar.';
            this.setEstado('apagado');
            return;
        }
        this.api = api;
        this.setEstado('encendido');
        this.startEvents();
        await this.checkKey();
        await this.loadSessions();
        await this.loadCommands();
        this.pushItems();
        this.pushState();
        void this.usage.scan(api, this.server!.name, this.sessions);
    }

    async wake() {
        if (this.server) await this.connect(this.server);
    }

    private startEvents() {
        this.eventsAbort?.abort();
        const api = this.api;
        if (!api) return;
        const ab = new AbortController();
        this.eventsAbort = ab;
        void (async () => {
            while (this.api === api && !ab.signal.aborted) {
                try {
                    for await (const ev of api.events(ab.signal)) {
                        if (this.estado !== 'encendido') this.setEstado('encendido');
                        this.handleEvent(ev);
                    }
                } catch {
                    /* corte: se reintenta */
                }
                if (ab.signal.aborted || this.api !== api) break;
                this.setEstado('apagado');
                await new Promise((r) => setTimeout(r, api.isCloud ? 20000 : 3000));
                if (ab.signal.aborted || this.api !== api) break;
                // tras un corte se recupera el estado por si se perdieron eventos
                if (this.current) await this.refreshChat();
                await this.checkKey();
            }
        })();
    }

    dispose() {
        this.eventsAbort?.abort();
    }

    // ─────────── Clave de NVIDIA y modelos ───────────
    async checkKey() {
        const api = this.api;
        if (!api) return;
        for (let i = 0; i < 4; i++) {
            try {
                const r = await api.get('/api/integration/nvidia');
                const con = r?.data?.connections ?? [];
                this.needsKey = con.length === 0;
                if (this.needsKey && api.isCloud) {
                    // El servidor se reinició y perdió la clave: se vuelve a poner la que ya habías dado.
                    const guardada = await this.servers.nvidiaKey(api.base);
                    if (guardada) {
                        await this.applyKey(guardada, true);
                        return;
                    }
                }
                await this.fetchModels().catch(() => undefined); // también con solo modelos gratuitos, para poder elegir
                this.pushState();
                return;
            } catch {
                await new Promise((r) => setTimeout(r, 2500));
            }
        }
    }

    private async applyKey(key: string, silencioso: boolean) {
        const api = this.api;
        if (!api) return;
        await api.post('/api/integration/nvidia/connect/key', { key, label: 'Wichi VS Code' });
        if (api.isCloud) await this.servers.setNvidiaKey(api.base, key);
        // Los scripts del agente (crear imágenes) leen la clave de este archivo del servidor.
        try {
            await api.putBytes('/api/experimental/fs/write?path=' + enc('/root/.wichi/nvidia.key'), new TextEncoder().encode(key));
        } catch {
            /* opcional */
        }
        this.needsKey = false;
        this.models = [];
        await this.fetchModels();
        if (!silencioso) vscode.window.showInformationMessage(`Clave guardada en el servidor «${this.server?.name}».`);
        this.pushState();
    }

    // ───────── Agentes y perfil de la cuenta (Wichinion 0.4 o posterior) ─────────
    /** Agentes disponibles + agente activo + perfil completo; undefined si el servidor no admite perfiles. */
    async perfilCompleto(): Promise<{ perfil: Json; agentes: { id: string; nombre: string; descripcion: string }[] } | undefined> {
        if (!this.api) return undefined;
        try {
            const d = (await this.api.get('/api/wichi/perfil'))?.data;
            if (!d?.perfil) return undefined;
            const agentes = [...(d.agentesBase ?? []), ...(d.perfil.agentes ?? [])].filter((a: Json) => !a.oculto).map((a: Json) => ({ id: String(a.id), nombre: String(a.nombre || a.id), descripcion: String(a.descripcion || '') }));
            return { perfil: d.perfil, agentes };
        } catch { return undefined; }
    }

    async guardarPerfil(perfil: Json): Promise<boolean> {
        if (!this.api) return false;
        try { await this.api.call('PUT', '/api/wichi/perfil', perfil); return true; }
        catch (e) { vscode.window.showErrorMessage('No se pudo guardar el perfil: ' + (e as Error).message); return false; }
    }

    /** Agente de la conversación actual (o el activo del perfil si no tiene uno propio). */
    async agenteActual(): Promise<string | undefined> {
        const p = await this.perfilCompleto();
        if (!p) return undefined;
        if (!this.api || !this.current) return p.perfil.agenteActivo || 'wichi';
        try { return (await this.api.get(`/api/session/${this.current.id}`))?.data?.agent || p.perfil.agenteActivo || 'wichi'; } catch { return p.perfil.agenteActivo || 'wichi'; }
    }

    /** Modo de la conversación: plan (solo lectura), build (el normal) o auto (ejecuta todo sin preguntar). Vale desde la siguiente llamada del agente. */
    async cambiarModo(modo: 'plan' | 'build' | 'auto'): Promise<boolean> {
        if (!this.api || !this.current) { vscode.window.showWarningMessage('Abre primero una conversación.'); return false; }
        try {
            await this.api.call('PATCH', `/api/session/${this.current.id}`, { modo });
            this.current = { ...this.current, modo: modo === 'build' ? '' : modo };
            this.pushState();
            return true;
        } catch (e) { vscode.window.showErrorMessage('No se pudo cambiar el modo: ' + (e as Error).message + ' (el servidor necesita Wichinion 0.4.2 o posterior)'); return false; }
    }

    /** Modo Equipo: un orquestador reparte un proyecto complejo entre hasta 5 agentes (apagado por defecto: gasta bastantes más tokens). */
    async cambiarEquipo(on: boolean): Promise<boolean> {
        if (!this.api || !this.current) { vscode.window.showWarningMessage('Abre primero una conversación.'); return false; }
        try {
            await this.api.call('PATCH', `/api/session/${this.current.id}`, { equipo: on });
            this.current = { ...this.current, equipo: on };
            this.pushState();
            return true;
        } catch (e) { vscode.window.showErrorMessage('No se pudo cambiar el modo Equipo: ' + (e as Error).message + ' (el servidor necesita Wichinion 0.5.0 o posterior)'); return false; }
    }

    /** Estado del equipo de la conversación abierta (miembros, rondas, tokens). */
    async estadoEquipo(): Promise<Json | undefined> {
        if (!this.api || !this.current) return undefined;
        try { return (await this.api.get(`/api/session/${this.current.id}/equipo`))?.data; } catch { return undefined; }
    }

    async cambiarAgente(id: string): Promise<boolean> {
        if (!this.api || !this.current) { vscode.window.showWarningMessage('Abre primero una conversación.'); return false; }
        try { await this.api.call('PATCH', `/api/session/${this.current.id}`, { agent: id }); return true; }
        catch (e) { vscode.window.showErrorMessage('No se pudo cambiar el agente: ' + (e as Error).message); return false; }
    }

    async setKey() {
        if (!this.api) {
            vscode.window.showWarningMessage('Conéctate primero a un servidor.');
            return;
        }
        const k = await vscode.window.showInputBox({
            title: `Clave de NVIDIA para «${this.server?.name}»`,
            prompt: 'Se guarda en el servidor al que estás conectado (no en el chat). Empieza por nvapi-',
            password: true,
            ignoreFocusOut: true,
            validateInput: (v) => (v.trim().length > 10 ? undefined : 'Pega la clave completa'),
        });
        if (!k) return;
        try {
            await this.applyKey(k.trim(), false);
        } catch (e) {
            vscode.window.showErrorMessage('No se pudo guardar la clave: ' + (e as Error).message);
        }
    }

    async fetchModels() {
        const api = this.api;
        if (!api) return;
        const provs = new Set<string>();
        const pr = await api.get('/api/provider');
        for (const p of pr?.data ?? []) {
            // NVIDIA cuenta como activo si el servidor ya tiene su clave, aunque figure como «auto».
            if (p.activation === 'enabled' || (p.id === 'nvidia' && this.needsKey === false)) provs.add(String(p.id));
        }
        const r = await api.get('/api/model?types=chat');
        const lista: ModelInfo[] = [];
        for (const m of r?.data ?? []) {
            if (m.enabled === false) continue;
            if (provs.size && !provs.has(String(m.providerID))) continue;
            lista.push({ id: String(m.id), providerID: String(m.providerID), name: String(m.name ?? m.id) });
        }
        lista.sort((a, b) => (a.providerID === 'nvidia' ? 0 : 1) - (b.providerID === 'nvidia' ? 0 : 1));
        this.models = lista;
        const nv = lista.filter((m) => m.providerID === 'nvidia');
        this.preferred = nv.find((m) => m.id.includes('lightning')) ?? nv.find((m) => m.id.includes('nemotron')) ?? nv[0];
    }

    async pickModel(id: string, providerID: string) {
        const m = this.models.find((x) => x.id === id && x.providerID === providerID);
        this.chosen = m ?? { id, providerID, name: id };
        const api = this.api;
        if (!api || !this.current) {
            // sin conversación abierta: se recuerda y se usa al crear la próxima
            this.pushState();
            return;
        }
        try {
            await api.post(`/api/session/${this.current.id}/model`, { model: { id, providerID } });
            this.current = { ...this.current, model: `${providerID}/${id}` };
            this.pushState();
        } catch (e) {
            this.addNote('No se pudo cambiar el modelo: ' + (e as Error).message);
        }
    }

    /** Si la conversación quedó con el modelo gratuito de un servidor anterior (sin cupo), la pasa a NVIDIA antes de enviar. */
    private async ensureNvidia() {
        const api = this.api;
        const s = this.current;
        if (!api || !s || this.chosen) return; // si elegiste un modelo a mano, no se te cambia
        try {
            if (this.needsKey === undefined) await this.checkKey();
            if (this.needsKey !== false) return;
            const real = (await api.get(`/api/session/${s.id}`))?.data?.model?.providerID ?? '';
            if (real === 'nvidia') return;
            if (!this.preferred) await this.fetchModels();
            const m = this.preferred;
            if (!m) return;
            await api.post(`/api/session/${s.id}/model`, { model: { id: m.id, providerID: m.providerID } });
            this.current = { ...s, model: `${m.providerID}/${m.id}` };
            this.pushState();
        } catch {
            /* se intenta igual */
        }
    }

    // ─────────── Sesiones ───────────
    /** Carpeta del servidor que corresponde al proyecto abierto (solo con Docker local y su mapeo de carpetas). */
    projectDirectory(): string {
        if (this.server?.kind !== 'local') return '/workspace';
        const folder = vscode.workspace.workspaceFolders?.[0]?.uri.fsPath;
        if (!folder) return '/workspace';
        const norm = (p: string) => p.replace(/\\/g, '/').replace(/\/+$/, '');
        const f = norm(folder);
        const maps = vscode.workspace.getConfiguration('wichi').get<{ local: string; remote: string }[]>('pathMappings', []);
        for (const m of maps) {
            const l = norm(m.local);
            if (f.toLowerCase() === l.toLowerCase()) return m.remote;
            if (f.toLowerCase().startsWith(l.toLowerCase() + '/')) return norm(m.remote) + f.slice(l.length);
        }
        return '/workspace';
    }

    async loadSessions() {
        const api = this.api;
        if (!api) return;
        try {
            const r = await api.get('/api/session?limit=200&order=desc');
            this.sessions = (r?.data ?? []).map(parseSession).filter((s: SessionInfo) => !s.archived);
            await this.loadPending();
        } catch (e) {
            this.addNote('No se pudo leer las conversaciones: ' + (e as Error).message);
        }
    }

    async loadCommands() {
        const api = this.api;
        if (!api) return;
        try {
            const dir = this.current?.directory || this.projectDirectory();
            const r = await api.get('/api/command?' + locationQuery(dir));
            this.commands = (r?.data ?? []).map((c: Json) => ({ name: String(c.name), description: String(c.description ?? '') }));
            this.pushState();
        } catch {
            /* opcional */
        }
    }

    private async loadPending() {
        const api = this.api;
        if (!api) return;
        const dirs = new Set<string>([this.projectDirectory(), '/workspace']);
        this.sessions.forEach((s) => s.directory && dirs.add(s.directory));
        for (const d of [...dirs].slice(0, 6)) {
            try {
                const r = await api.get('/api/permission/request?' + locationQuery(d));
                for (const p of r?.data ?? []) this.addPermission(p);
            } catch {
                /* nada */
            }
        }
    }

    async newSession(): Promise<SessionInfo | undefined> {
        const api = this.api;
        if (!api) return undefined;
        try {
            const body: Json = { location: { directory: this.projectDirectory() } };
            const m = this.chosen ?? (this.needsKey === false ? this.preferred : undefined);
            if (m) body.model = { id: m.id, providerID: m.providerID };
            const r = await api.post('/api/session', body);
            const s = parseSession(r.data);
            await this.openSession(s);
            await this.loadSessions();
            return s;
        } catch (e) {
            this.addNote('No se pudo crear la conversación: ' + (e as Error).message);
            return undefined;
        }
    }

    newChat() {
        this.current = undefined;
        this.items = [];
        this.busy = false;
        this.pushState();
        this.pushItems();
    }

    async openSession(s: SessionInfo) {
        this.chosen = undefined;
        this.current = s;
        this.items = [];
        this.busy = false;
        this.pushState();
        await this.refreshChat();
        void this.loadCommands();
        try {
            const act = await this.api?.get('/api/session/active');
            this.busy = !!act?.data?.[s.id];
            this.pushState();
        } catch {
            /* nada */
        }
    }

    async openSessionById(id: string) {
        const s = this.sessions.find((x) => x.id === id);
        if (s) await this.openSession(s);
    }

    async refreshChat() {
        const api = this.api;
        const s = this.current;
        if (!api || !s) return;
        try {
            // Los más NUEVOS primero (si no, en sesiones largas se verían los más antiguos).
            const r = await api.get(`/api/session/${s.id}/message?order=desc&limit=100`);
            const lista = [...(r?.data ?? [])].reverse();
            if (this.current?.id === s.id) {
                this.items = parseMessages(lista);
                this.pushItems();
            }
            const sess = (await api.get(`/api/session/${s.id}`))?.data;
            if (sess && this.current?.id === s.id) {
                this.current = parseSession(sess);
                this.pushState();
            }
        } catch (e) {
            this.addNote('No se pudo leer la conversación: ' + (e as Error).message);
        }
    }

    // ─────────── Enviar ───────────
    private buildContext(c: EditorContext): { extra: string; chips: string[] } {
        const e = this.editor();
        if (!e) return { extra: '', chips: [] };
        const doc = e.document;
        const rel = vscode.workspace.asRelativePath(doc.uri, false);
        const lang = doc.languageId;
        let extra = '';
        const chips: string[] = [];
        if (c.useSelection && !e.selection.isEmpty) {
            const txt = doc.getText(e.selection).slice(0, 60000);
            extra += `\n\n[Contexto del editor: selección de ${rel}, líneas ${e.selection.start.line + 1}-${e.selection.end.line + 1}]\n\`\`\`${lang}\n${txt}\n\`\`\``;
            chips.push(`selección de ${path.basename(rel)}`);
        } else if (c.useFile) {
            const txt = doc.getText().slice(0, 60000);
            extra += `\n\n[Contexto del editor: archivo abierto ${rel}]\n\`\`\`${lang}\n${txt}\n\`\`\``;
            chips.push(path.basename(rel));
        }
        return { extra, chips };
    }

    async send(text: string, c: EditorContext) {
        const api = this.api;
        if (!api) {
            this.addNote('No hay conexión con un servidor.');
            return;
        }
        text = text.trim();
        if (!text) return;
        if (this.needsKey === true && !text.startsWith('/')) {
            this.addNote('El servidor no tiene tu clave de NVIDIA. Usa «Wichi: Guardar mi clave de NVIDIA en el servidor».');
            return;
        }
        if (!this.current) {
            const s = await this.newSession();
            if (!s) return;
        }
        const s = this.current!;
        this.busy = true;
        this.pushState();
        try {
            if (text.startsWith('/')) {
                const name = text.slice(1).split(/\s+/)[0];
                const rest = text.slice(1 + name.length).trim();
                this.items.push({ kind: 'user', key: 'local:' + Date.now(), text, files: [] });
                this.pushItems();
                await api.post(`/api/session/${s.id}/command`, { name, text: rest });
            } else {
                const { extra, chips } = this.buildContext(c);
                this.items.push({ kind: 'user', key: 'local:' + Date.now(), text, files: chips });
                this.pushItems();
                await this.ensureNvidia();
                await api.post(`/api/session/${s.id}/prompt`, { text: text + extra });
            }
        } catch (e) {
            this.busy = false;
            this.addNote('No se pudo enviar: ' + (e as Error).message);
            this.pushState();
        }
    }

    async stop() {
        if (!this.api || !this.current) return;
        try {
            await this.api.post(`/api/session/${this.current.id}/interrupt`);
        } catch (e) {
            this.addNote('No se pudo detener: ' + (e as Error).message);
        }
    }

    // ─────────── Permisos ───────────
    private addPermission(o: Json) {
        const id = String(o.id ?? '');
        if (!id || this.permissions.some((p) => p.id === id)) return;
        this.permissions.push({
            id,
            sessionID: String(o.sessionID ?? ''),
            action: String(o.action ?? ''),
            resources: (o.resources ?? []).map(String),
            message: String(o.message ?? ''),
        });
        this.pushState();
    }

    async replyPermission(id: string, decision: string) {
        const p = this.permissions.find((x) => x.id === id);
        this.permissions = this.permissions.filter((x) => x.id !== id);
        this.pushState();
        if (!p || !this.api) return;
        try {
            await this.api.post(`/api/session/${p.sessionID}/permission/${p.id}/reply`, { decision });
        } catch (e) {
            this.addNote('No se pudo responder el permiso: ' + (e as Error).message);
        }
    }

    // ─────────── Eventos en directo ───────────
    private upsert(key: string, make: (old?: Item) => Item) {
        const i = this.items.findIndex((x) => x.key === key);
        const nuevo = make(i >= 0 ? this.items[i] : undefined);
        if (i >= 0) this.items[i] = nuevo;
        else this.items.push(nuevo);
        this.post({ t: 'item', item: nuevo });
    }

    private addNote(text: string) {
        const it: Item = { kind: 'note', key: 'note:' + Date.now() + Math.random(), text };
        this.items.push(it);
        this.post({ t: 'item', item: it });
    }

    private handleEvent(ev: Json) {
        const type = String(ev.type ?? '');
        const data: Json = ev.data ?? {};
        const sid = String(data.sessionID ?? '');

        if (type.startsWith('permission.')) {
            const req = data.request ?? data;
            if (type === 'permission.asked') this.addPermission(req);
            else if (type === 'permission.replied') {
                const id = String(data.requestID ?? data.id ?? '');
                this.permissions = this.permissions.filter((p) => p.id !== id);
                this.pushState();
            }
            return;
        }
        if (type.startsWith('session.execution.') && sid !== this.current?.id) {
            void this.loadSessions();
            return;
        }
        if (!sid || sid !== this.current?.id) return;

        const mid = String(data.assistantMessageID ?? '');
        const ord = Number(data.ordinal ?? 0);
        switch (type) {
            case 'session.team.changed':
                this.current = { ...this.current, equipo: !!data.activo };
                this.pushState();
                break;
            case 'session.mode.changed':
                this.current = { ...this.current, modo: data.modo === 'plan' || data.modo === 'auto' ? String(data.modo) : '' };
                this.pushState();
                break;
            case 'session.execution.started':
                this.busy = true;
                this.pushState();
                break;
            case 'session.execution.succeeded':
            case 'session.execution.failed':
            case 'session.execution.interrupted':
                this.busy = false;
                this.pushState();
                setTimeout(() => void this.refreshChat(), 300);
                void this.loadSessions().then(() => this.api && this.server && void this.usage.scan(this.api, this.server.name, this.sessions, sid));
                break;
            case 'session.text.started':
                this.upsert(`live:text:${mid}:${ord}`, () => ({ kind: 'text', key: `live:text:${mid}:${ord}`, text: '' }));
                break;
            case 'session.text.delta':
                this.upsert(`live:text:${mid}:${ord}`, (o) => ({ kind: 'text', key: `live:text:${mid}:${ord}`, text: ((o as any)?.text ?? '') + String(data.delta ?? '') }));
                break;
            case 'session.reasoning.started':
                this.upsert(`live:think:${mid}:${ord}`, () => ({ kind: 'reasoning', key: `live:think:${mid}:${ord}`, text: '' }));
                break;
            case 'session.reasoning.delta':
                this.upsert(`live:think:${mid}:${ord}`, (o) => ({ kind: 'reasoning', key: `live:think:${mid}:${ord}`, text: ((o as any)?.text ?? '') + String(data.delta ?? '') }));
                break;
            case 'session.tool.input.started': {
                const k = 'live:tool:' + toolKey(data);
                this.upsert(k, () => ({ kind: 'tool', key: k, name: String(data.name || 'herramienta'), status: 'preparando', summary: '', detail: '' }));
                break;
            }
            case 'session.tool.called': {
                const k = 'live:tool:' + toolKey(data);
                const inp = data.input ?? data.state?.input;
                this.upsert(k, (o) => {
                    const old = o as any;
                    return {
                        kind: 'tool',
                        key: k,
                        name: old?.name && old.name !== 'herramienta' ? old.name : toolName(data, 'herramienta'),
                        status: 'ejecutando',
                        summary: summarize(inp),
                        detail: inp ? JSON.stringify(inp, null, 2).slice(0, 1500) : old?.detail ?? '',
                    };
                });
                break;
            }
            case 'session.tool.success':
            case 'session.tool.failed': {
                const k = 'live:tool:' + toolKey(data);
                this.upsert(k, (o) => {
                    const old = o as any;
                    let out = old?.detail ?? '';
                    for (const c of data.content ?? []) if (c?.type === 'text') out += '\n\n' + String(c.text).slice(0, 2500);
                    return {
                        kind: 'tool',
                        key: k,
                        name: old?.name ?? toolName(data, 'herramienta'),
                        status: type.endsWith('success') ? 'listo' : 'falló',
                        summary: old?.summary ?? '',
                        detail: out.trim() || JSON.stringify(data).slice(0, 1500),
                    };
                });
                break;
            }
        }
    }

    // ─────────── Acciones en el editor ───────────
    async insertCode(code: string, mode: 'replace' | 'cursor') {
        const e = this.editor();
        if (!e) {
            vscode.window.showWarningMessage('Abre un archivo en el editor para insertar el código.');
            return;
        }
        await vscode.window.showTextDocument(e.document, e.viewColumn);
        await e.edit((b) => {
            if (mode === 'replace' && !e.selection.isEmpty) b.replace(e.selection, code);
            else b.insert(e.selection.active, code);
        });
    }

    async newFileWithCode(code: string, lang: string) {
        const map: Record<string, string> = { typescript: 'ts', ts: 'ts', javascript: 'js', js: 'js', python: 'py', py: 'py', csharp: 'cs', cs: 'cs', json: 'json', html: 'html', css: 'css', bash: 'sh', sh: 'sh', md: 'md', markdown: 'md' };
        const doc = await vscode.workspace.openTextDocument({ content: code, language: lang && !map[lang] ? lang : undefined });
        await vscode.window.showTextDocument(doc, { preview: false });
    }

    // ─────────── Consumo de tokens ───────────
    async showUsage() {
        if (this.usagePanel) {
            this.usagePanel.reveal();
        } else {
            const p = vscode.window.createWebviewPanel('wichi.usage', 'Wichi: consumo de tokens', vscode.ViewColumn.Active, { enableScripts: true });
            this.usagePanel = p;
            p.onDidDispose(() => (this.usagePanel = undefined));
            p.webview.onDidReceiveMessage(async (m) => {
                if (m.t === 'refresh') await this.rescanAll(true);
                else if (m.t === 'clear') {
                    const ok = await vscode.window.showWarningMessage('¿Borrar el historial de consumo guardado en este PC? Se vuelve a calcular con lo que aún tengan los servidores.', { modal: true }, 'Borrar');
                    if (ok === 'Borrar') await this.usage.clear();
                }
            });
        }
        this.renderUsage();
        void this.rescanAll(false);
    }

    private scanning = false;

    /** Lee de nuevo todas las conversaciones del servidor activo (y de los demás que contesten). */
    async rescanAll(force: boolean) {
        if (this.scanning) return;
        this.scanning = true;
        this.renderUsage();
        try {
            for (const s of this.servers.list()) {
                const api = s.url === this.server?.url ? this.api : await this.apiFor(s, 6000);
                if (!api) continue;
                try {
                    const r = await api.get('/api/session?limit=500&order=desc');
                    const ses: SessionInfo[] = (r?.data ?? []).map(parseSession);
                    if (force) ses.forEach((x) => (x.updated = x.updated + Math.random()));
                    await this.usage.scan(api, s.name, ses);
                } catch {
                    /* ese servidor no contestó */
                }
            }
        } finally {
            this.scanning = false;
            this.renderUsage();
        }
    }

    private renderUsage() {
        const p = this.usagePanel;
        if (!p) return;
        const nonce = Array.from({ length: 24 }, () => Math.floor(Math.random() * 36).toString(36)).join('');
        p.webview.html = usageHtml(this.usage, nonce, p.webview.cspSource, this.scanning);
    }

    // ─────────── Chats de todos los servidores ───────────
    /** Cliente para un servidor guardado (si no es el activo). No despierta servidores dormidos: espera poco. */
    async apiFor(s: ServerDef, esperaMs = 6000): Promise<Api | undefined> {
        if (s.url === this.server?.url && this.api) return this.api;
        const pw = await this.servers.password(s);
        if (pw === undefined) return undefined;
        const api = new Api(s.url, pw);
        return (await api.awake(esperaMs)) ? api : undefined;
    }

    /** Conversaciones de TODOS los servidores guardados (Docker local y Cowork) en una sola lista. */
    async allSessions(): Promise<{ server: ServerDef; session: SessionInfo; dormido?: boolean }[]> {
        const res = await Promise.all(
            this.servers.list().map(async (s) => {
                const api = await this.apiFor(s, s.kind === 'cowork' ? 8000 : 3000);
                if (!api) return [{ server: s, session: { id: '', title: '', updated: 0, directory: '', model: '', archived: false }, dormido: true }];
                try {
                    const r = await api.get('/api/session?limit=200&order=desc');
                    return (r?.data ?? []).map(parseSession).filter((x: SessionInfo) => !x.archived).map((session: SessionInfo) => ({ server: s, session }));
                } catch {
                    return [{ server: s, session: { id: '', title: '', updated: 0, directory: '', model: '', archived: false }, dormido: true }];
                }
            }),
        );
        return res.flat();
    }

    async openFrom(server: ServerDef, id: string) {
        if (server.url !== this.server?.url) await this.connect(server);
        await this.loadSessions();
        await this.openSessionById(id);
    }

    /** Copia una conversación completa de un servidor a otro (local → Cowork o Cowork → local). */
    async copyChat(origen: ServerDef, id: string, destino: ServerDef): Promise<boolean> {
        const a = await this.apiFor(origen, 8000);
        const b = await this.apiFor(destino, destino.kind === 'cowork' ? 70000 : 5000);
        if (!a || !b) {
            vscode.window.showErrorMessage('Alguno de los dos servidores no contesta. Enciéndelo e inténtalo de nuevo.');
            return false;
        }
        try {
            const ex = await a.get(`/api/experimental/session/${id}/export`, 120000);
            await b.post('/api/experimental/session/import', ex.data, 120000);
            return true;
        } catch (e) {
            const m = (e as Error).message;
            vscode.window.showErrorMessage(/409|already exists/i.test(m) ? 'Esa conversación ya existe en el servidor de destino.' : 'No se pudo copiar la conversación: ' + m);
            return false;
        }
    }

    // ─────────── Archivos: subir y recibir ───────────
    sessionDir(): string {
        return (this.current?.directory || this.projectDirectory() || '/workspace').replace(/\/+$/, '');
    }

    async uploadFile(): Promise<string | undefined> {
        const api = this.api;
        if (!api) {
            vscode.window.showWarningMessage('Conéctate primero a un servidor.');
            return undefined;
        }
        const picks = await vscode.window.showOpenDialog({ canSelectMany: true, title: 'Archivos para el agente (hasta 40 MB cada uno)' });
        if (!picks?.length) return undefined;
        const rutas: string[] = [];
        for (const u of picks) {
            const bytes = await vscode.workspace.fs.readFile(u);
            if (bytes.length > 40_000_000) {
                vscode.window.showWarningMessage(`${path.basename(u.fsPath)} pesa más de 40 MB.`);
                continue;
            }
            const nombre = path.basename(u.fsPath).replace(/[\\/:*?"<>|]/g, '_');
            const ruta = `${this.sessionDir()}/subidas/${nombre}`;
            try {
                await api.putBytes('/api/experimental/fs/write?path=' + enc(ruta), bytes);
                rutas.push(ruta);
            } catch (e) {
                vscode.window.showErrorMessage(`No se pudo subir ${nombre}: ${(e as Error).message}`);
            }
        }
        if (!rutas.length) return undefined;
        vscode.window.showInformationMessage(`Subido${rutas.length > 1 ? 's' : ''}: ${rutas.length} archivo(s).`);
        return rutas.map((r) => `[Archivo subido al servidor: ${r}]`).join(' ');
    }

    async agentFiles() {
        const api = this.api;
        if (!api) {
            vscode.window.showWarningMessage('Conéctate primero a un servidor.');
            return;
        }
        const dir = this.sessionDir();
        let nombres: string[] = [];
        try {
            const r = await api.get('/api/fs/list?path=' + enc(`${dir}/entregas`));
            nombres = (r?.data ?? []).filter((x: Json) => x.type === 'file').map((x: Json) => String(x.path).split('/').pop() ?? '').sort();
        } catch {
            /* sin carpeta */
        }
        if (!nombres.length) {
            vscode.window.showInformationMessage('El agente todavía no dejó archivos en «entregas».');
            return;
        }
        const elegido = await vscode.window.showQuickPick(nombres, { title: 'Archivos que dejó el agente', placeHolder: 'Elige uno para abrirlo' });
        if (!elegido) return;
        try {
            // La ruta es relativa a la carpeta de la sesión (location), no absoluta.
            const bytes = await api.getBytes(`/api/fs/read/entregas/${encodeURIComponent(elegido)}?` + locationQuery(dir));
            const base = vscode.workspace.workspaceFolders?.[0]?.uri ?? this.ctx.globalStorageUri;
            const carpeta = vscode.Uri.joinPath(base, 'wichi-entregas');
            await vscode.workspace.fs.createDirectory(carpeta);
            const destino = vscode.Uri.joinPath(carpeta, elegido);
            await vscode.workspace.fs.writeFile(destino, bytes);
            await vscode.commands.executeCommand('vscode.open', destino);
        } catch (e) {
            vscode.window.showErrorMessage('No se pudo descargar el archivo: ' + (e as Error).message);
        }
    }

    // ─────────── Conectores (servidores MCP) ───────────
    async connectors() {
        const api = this.api;
        if (!api) {
            vscode.window.showWarningMessage('Conéctate primero a un servidor.');
            return;
        }
        const lista: Json[] = (await api.get('/api/mcp').catch(() => null))?.data ?? [];
        const estado = (st: Json) => (typeof st === 'object' && st ? st.status : String(st));
        const items: (vscode.QuickPickItem & { id?: string })[] = [
            { label: '$(add) Agregar un conector', id: '+' },
            ...lista.map((c) => ({ label: `$(plug) ${c.name}`, description: estado(c.status) === 'connected' ? 'conectado' : estado(c.status), detail: 'Toca para quitarlo', id: String(c.name) })),
        ];
        const pick = await vscode.window.showQuickPick(items, { title: `Conectores de «${this.server?.name}»` });
        if (!pick) return;
        if (pick.id === '+') {
            const nombre = (await vscode.window.showInputBox({ prompt: 'Nombre corto del conector (ej. calendario)' }))?.trim().replace(/[^A-Za-z0-9_-]/g, '-');
            if (!nombre) return;
            const url = (await vscode.window.showInputBox({ prompt: 'Dirección del servidor MCP (https://…)', ignoreFocusOut: true }))?.trim();
            if (!url || !/^https?:\/\//.test(url)) return;
            const llave = (await vscode.window.showInputBox({ prompt: 'Llave o token (opcional; déjalo vacío si no usa)', password: true, ignoreFocusOut: true }))?.trim();
            const config: Json = { type: 'remote', url };
            if (llave) config.headers = { Authorization: /^bearer /i.test(llave) ? llave : `Bearer ${llave}` };
            try {
                await api.put('/api/experimental/mcp/' + encodeURIComponent(nombre), { config });
                await api.post(`/api/experimental/mcp/${encodeURIComponent(nombre)}/connect`).catch(() => null);
                vscode.window.showInformationMessage(`Conector «${nombre}» agregado.`);
            } catch (e) {
                vscode.window.showErrorMessage('No se pudo agregar: ' + (e as Error).message);
            }
        } else if (pick.id) {
            const ok = await vscode.window.showWarningMessage(`¿Quitar el conector «${pick.id}»?`, { modal: true }, 'Quitar');
            if (ok === 'Quitar') {
                try {
                    await api.del('/api/experimental/mcp/' + encodeURIComponent(pick.id));
                } catch (e) {
                    vscode.window.showErrorMessage('No se pudo quitar: ' + (e as Error).message);
                }
            }
        }
    }

    // ─────────── Integraciones de mensajería: Slack y Discord ───────────
    /** Autorización explícita antes de enviar o leer en una plataforma de mensajería.
     * Devuelve true si el usuario autorizó, false si denegó.
     * En Modo Auto no existe la opción «Siempre»: solo «Sí (esta sesión)» o «No». */
    private async askMessagingAuth(platform: 'slack' | 'discord'): Promise<boolean> {
        const token = await this.servers.getMessagingToken(platform);
        if (!token) {
            vscode.window.showWarningMessage(`No hay token configurado para ${platform}. Usa «Wichi: Configurar ${platform}» primero.`);
            return false;
        }
        const modoAuto = this.current?.modo === 'auto';
        const opciones: string[] = modoAuto
            ? ['Sí (esta sesión)', 'No']
            : ['Sí (una vez)', 'Siempre (esta sesión)', 'No'];
        const resp = await vscode.window.showWarningMessage(
            `¿Permitir que Wichi envíe o lea en ${platform}?`,
            { modal: true, detail: 'El token está guardado cifrado en el servidor. Esta autorización expira al terminar la conversación o a los 25 minutos.' },
            ...opciones
        );
        if (resp === undefined) return false; // el usuario cerró el diálogo
        if (resp === 'No') return false;
        return true;
    }

    private async slackApi(method: string, path: string, body?: any): Promise<any> {
        const token = await this.servers.getMessagingToken('slack');
        if (!token) throw new Error('No hay token de Slack configurado.');
        const url = 'https://slack.com/api/' + path;
        const headers: Record<string, string> = { Authorization: 'Bearer ' + token };
        if (body && method !== 'GET') {
            headers['Content-Type'] = 'application/json; charset=utf-8';
        }
        const resp = await fetch(url, { method, headers, body: body ? JSON.stringify(body) : undefined });
        const data = await resp.json();
        if (!data.ok) throw new Error(data.error || 'Error de Slack API');
        return data;
    }

    private async discordApi(method: string, path: string, body?: any): Promise<any> {
        const token = await this.servers.getMessagingToken('discord');
        if (!token) throw new Error('No hay token de Discord configurado.');
        const url = 'https://discord.com/api/v10' + path;
        const headers: Record<string, string> = { Authorization: 'Bot ' + token };
        if (body && method !== 'GET') {
            headers['Content-Type'] = 'application/json; charset=utf-8';
        }
        const resp = await fetch(url, { method, headers, body: body ? JSON.stringify(body) : undefined });
        if (!resp.ok) {
            const txt = await resp.text().catch(() => '');
            throw new Error('Discord API ' + resp.status + (txt ? ': ' + txt : ''));
        }
        return resp.json();
    }

    /** Gestión de Slack: configurar token, enviar, leer o quitar. */
    async slack() {
        const api = this.api;
        if (!api) {
            vscode.window.showWarningMessage('Conéctate primero a un servidor Wichi.');
            return;
        }
        const tipo = await vscode.window.showQuickPick(
            [
                { label: '$(plug) Configurar token de Slack', id: 'config' },
                { label: '$(send) Enviar mensaje', id: 'enviar' },
                { label: '$(search) Leer mensajes recientes', id: 'leer' },
                { label: '$(circle-slash) Quitar token de Slack', id: 'quitar' },
            ],
            { title: 'Wichi: Integración con Slack' }
        );
        if (!tipo) return;

        if (tipo.id === 'config') {
            const token = await vscode.window.showInputBox({
                prompt: 'Token de bot de Slack (xoxb-…)',
                password: true,
                ignoreFocusOut: true,
                validateInput: (v) => (v.startsWith('xoxb-') ? undefined : 'El token debe empezar por xoxb-'),
            });
            if (!token) return;
            await this.servers.setMessagingToken('slack', token);
            vscode.window.showInformationMessage('Token de Slack guardado cifrado en el servidor.');
            return;
        }

        if (tipo.id === 'quitar') {
            const ok = await vscode.window.showWarningMessage('¿Quitar el token de Slack?', { modal: true }, 'Quitar');
            if (ok === 'Quitar') {
                await this.servers.removeMessagingToken('slack');
                vscode.window.showInformationMessage('Token de Slack eliminado.');
            }
            return;
        }

        // enviar o leer requieren autorización explícita
        if (!(await this.askMessagingAuth('slack'))) return;

        const canal = await vscode.window.showInputBox({
            prompt: 'Canal o usuario destino (ej. #general o @usuario)',
            ignoreFocusOut: true,
        });
        if (!canal) return;

        if (tipo.id === 'enviar') {
            const texto = await vscode.window.showInputBox({
                prompt: 'Mensaje a enviar',
                ignoreFocusOut: true,
            });
            if (!texto) return;
            try {
                await this.slackApi('POST', 'chat.postMessage', { channel: canal, text: texto });
                vscode.window.showInformationMessage('Mensaje enviado a Slack.');
            } catch (e) {
                vscode.window.showErrorMessage('No se pudo enviar a Slack: ' + (e as Error).message);
            }
        } else if (tipo.id === 'leer') {
            const limiteStr = await vscode.window.showInputBox({
                prompt: 'Cantidad de mensajes recientes (default 10)',
                value: '10',
                ignoreFocusOut: true,
            });
            const limite = parseInt(limiteStr || '10', 10) || 10;
            try {
                const data = await this.slackApi('GET', 'conversations.history', { channel: canal, limit: limite });
                const mensajes = (data.messages || []).map((m: any) => `${m.user || m.bot_id || 'desconocido'}: ${m.text || ''}`).join('\n');
                vscode.window.showInformationMessage(`Últimos ${limite} mensajes de Slack:\n\n${mensajes.slice(0, 3000)}`);
            } catch (e) {
                vscode.window.showErrorMessage('No se pudo leer de Slack: ' + (e as Error).message);
            }
        }
    }

    /** Gestión de Discord: configurar token, enviar, leer o quitar. */
    async discord() {
        const api = this.api;
        if (!api) {
            vscode.window.showWarningMessage('Conéctate primero a un servidor Wichi.');
            return;
        }
        const tipo = await vscode.window.showQuickPick(
            [
                { label: '$(plug) Configurar token de Discord', id: 'config' },
                { label: '$(send) Enviar mensaje', id: 'enviar' },
                { label: '$(search) Leer mensajes recientes', id: 'leer' },
                { label: '$(circle-slash) Quitar token de Discord', id: 'quitar' },
            ],
            { title: 'Wichi: Integración con Discord' }
        );
        if (!tipo) return;

        if (tipo.id === 'config') {
            const token = await vscode.window.showInputBox({
                prompt: 'Token de bot de Discord',
                password: true,
                ignoreFocusOut: true,
            });
            if (!token) return;
            await this.servers.setMessagingToken('discord', token);
            vscode.window.showInformationMessage('Token de Discord guardado cifrado en el servidor.');
            return;
        }

        if (tipo.id === 'quitar') {
            const ok = await vscode.window.showWarningMessage('¿Quitar el token de Discord?', { modal: true }, 'Quitar');
            if (ok === 'Quitar') {
                await this.servers.removeMessagingToken('discord');
                vscode.window.showInformationMessage('Token de Discord eliminado.');
            }
            return;
        }

        // enviar o leer requieren autorización explícita
        if (!(await this.askMessagingAuth('discord'))) return;

        const canal = await vscode.window.showInputBox({
            prompt: 'ID o nombre del canal destino',
            ignoreFocusOut: true,
        });
        if (!canal) return;

        if (tipo.id === 'enviar') {
            const texto = await vscode.window.showInputBox({
                prompt: 'Mensaje a enviar',
                ignoreFocusOut: true,
            });
            if (!texto) return;
            try {
                // Primero resolver el ID del canal si se dio un nombre
                let canalId = canal;
                if (!/^\d+$/.test(canal)) {
                    const guilds = await this.discordApi('GET', '/users/@me/guilds');
                    const guild = guilds[0];
                    const channels = await this.discordApi('GET', `/guilds/${guild.id}/channels`);
                    const ch = channels.find((c: any) => c.name === canal);
                    if (!ch) throw new Error('Canal no encontrado');
                    canalId = ch.id;
                }
                await this.discordApi('POST', `/channels/${canalId}/messages`, { content: texto });
                vscode.window.showInformationMessage('Mensaje enviado a Discord.');
            } catch (e) {
                vscode.window.showErrorMessage('No se pudo enviar a Discord: ' + (e as Error).message);
            }
        } else if (tipo.id === 'leer') {
            const limiteStr = await vscode.window.showInputBox({
                prompt: 'Cantidad de mensajes recientes (default 10)',
                value: '10',
                ignoreFocusOut: true,
            });
            const limite = parseInt(limiteStr || '10', 10) || 10;
            try {
                let canalId = canal;
                if (!/^\d+$/.test(canal)) {
                    const guilds = await this.discordApi('GET', '/users/@me/guilds');
                    const guild = guilds[0];
                    const channels = await this.discordApi('GET', `/guilds/${guild.id}/channels`);
                    const ch = channels.find((c: any) => c.name === canal);
                    if (!ch) throw new Error('Canal no encontrado');
                    canalId = ch.id;
                }
                const mensajes = await this.discordApi('GET', `/channels/${canalId}/messages?limit=${limite}`);
                const lista = (mensajes as any[]).reverse().map((m: any) => `${m.author?.username || 'desconocido'}: ${m.content || ''}`).join('\n');
                vscode.window.showInformationMessage(`Últimos ${limite} mensajes de Discord:\n\n${lista.slice(0, 3000)}`);
            } catch (e) {
                vscode.window.showErrorMessage('No se pudo leer de Discord: ' + (e as Error).message);
            }
        }
    }
}
