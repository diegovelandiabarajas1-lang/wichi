import * as fs from 'fs';
import * as vscode from 'vscode';

export interface ServerDef {
    name: string;
    url: string;
    kind: 'local' | 'cowork';
}

/** Servidores guardados (nombre, dirección, tipo) y sus contraseñas (en el almacén seguro de VS Code). */
export class Servers {
    constructor(private ctx: vscode.ExtensionContext) {}

    list(): ServerDef[] {
        return this.ctx.globalState.get<ServerDef[]>('wichi.servers', []);
    }

    private async save(l: ServerDef[]) {
        await this.ctx.globalState.update('wichi.servers', l);
    }

    async add(s: ServerDef, password?: string) {
        const url = s.url.trim().replace(/\/+$/, '');
        const l = this.list().filter((x) => x.url !== url);
        l.push({ ...s, url });
        await this.save(l);
        if (password !== undefined) await this.setPassword(url, password);
    }

    async remove(url: string) {
        await this.save(this.list().filter((x) => x.url !== url));
        await this.ctx.secrets.delete('wichi.pw:' + url);
    }

    active(): ServerDef | undefined {
        const url = this.ctx.globalState.get<string>('wichi.active');
        return this.list().find((x) => x.url === url) ?? this.list()[0];
    }

    async setActive(url: string) {
        await this.ctx.globalState.update('wichi.active', url);
    }

    async password(s: ServerDef): Promise<string | undefined> {
        // El Docker local lee su contraseña del archivo del PC (no se copia a ningún lado).
        if (s.kind === 'local') {
            const f = vscode.workspace.getConfiguration('wichi').get<string>('localPasswordFile', '');
            if (f) {
                try {
                    const t = fs.readFileSync(f, 'utf8').trim();
                    if (t) return t;
                } catch {
                    /* sin archivo: se usa la guardada */
                }
            }
        }
        return this.ctx.secrets.get('wichi.pw:' + s.url);
    }

    setPassword(url: string, pw: string) {
        return this.ctx.secrets.store('wichi.pw:' + url, pw);
    }

    /** Copia de la clave de NVIDIA de un servidor en la nube, para devolverla si Render reinicia. */
    nvidiaKey(url: string) {
        return this.ctx.secrets.get('wichi.nvkey:' + url);
    }
    setNvidiaKey(url: string, k: string) {
        return this.ctx.secrets.store('wichi.nvkey:' + url, k);
    }

    /** Primera vez: deja listo el Docker local con la dirección de los ajustes. */
    async ensureDefaults() {
        if (this.list().length > 0) return;
        const url = vscode.workspace.getConfiguration('wichi').get<string>('localUrl', 'http://localhost:4097');
        await this.add({ name: 'Docker local', url, kind: 'local' });
    }

    // ─────────── Tokens de integraciones de mensajería (Slack, Discord) ───────────
    /** Guarda el token de una plataforma de mensajería (cifrado en SecretStorage). */
    async setMessagingToken(platform: 'slack' | 'discord', token: string) {
        await this.ctx.secrets.store('wichi.msg:' + platform, token);
    }

    /** Lee el token de una plataforma de mensajería. Devuelve undefined si no hay. */
    async getMessagingToken(platform: 'slack' | 'discord'): Promise<string | undefined> {
        return this.ctx.secrets.get('wichi.msg:' + platform);
    }

    /** Elimina el token de una plataforma de mensajería. */
    async removeMessagingToken(platform: 'slack' | 'discord') {
        await this.ctx.secrets.delete('wichi.msg:' + platform);
    }
}
