// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
// Gestión de múltiples proveedores de modelos (Gateway multi-proveedor).
//
// Cada proveedor tiene:
//   - id: identificador único (nvidia, openai, anthropic, colibri, ollama…)
//   - nombre: nombre amigable para mostrar en la GUI
//   - baseURL: la "ruta" hacia el servidor de modelos (endpoint /chat/completions)
//   - key: clave de API (se guarda cifrada si hay bóveda)
//   - descripcion: por qué usar esta ruta (ej. "NVIDIA NIM - modelos abiertos")
//   - modelos: lista de modelos disponibles (círculos en el diagrama visual)
//   - activado: si el proveedor está encendido o apagado
//   - confianza: 'alta' | 'media' | 'baja' (para el orden del catálogo)
// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━

import fs from 'node:fs';
import path from 'node:path';

const DEFAULT_PROVEEDORES = [
  {
    id: 'nvidia',
    nombre: 'NVIDIA NIM',
    baseURL: 'http://host.docker.internal:8780/v1',
    key: '',
    descripcion: 'Pasarela NIM local: modelos abiertos de NVIDIA en tu propio equipo. Ideal para privacidad y cero costo por token.',
    modelos: [
      { id: 'nvidia/nemotron-3.5-lightning-30b-a3b', nombre: 'Nemotron 3.5 Lightning 30B', descripcion: 'Modelo generalista rápido y eficiente' },
      { id: 'nvidia/nemotron-3.5-super-vl-120b-a12b', nombre: 'Nemotron 3.5 Super VL 120B', descripcion: 'Modelo con visión y razonamiento avanzado' },
    ],
    activado: true,
    confianza: 'alta',
    modeloPorDefecto: null,
  },
  {
    id: 'colibri',
    nombre: 'Colibri / MLX (local)',
    baseURL: 'http://127.0.0.1:8000/v1',
    key: 'colibri',
    descripcion: 'Modelo local ejecutado en MLX (Apple Silicon) o Colibri. Sin dependencia de servicios externos.',
    modelos: [],
    activado: false,
    confianza: 'media',
    modeloPorDefecto: null,
  },
  {
    id: 'openai',
    nombre: 'OpenAI',
    baseURL: 'https://api.openai.com/v1',
    key: '',
    descripcion: 'Modelos GPT de OpenAI a través de su API oficial. Requiere clave de API de OpenAI.',
    modelos: [
      { id: 'gpt-4o', nombre: 'GPT-4o', descripcion: 'Modelo insignia de OpenAI con visión y razonamiento' },
      { id: 'gpt-4o-mini', nombre: 'GPT-4o Mini', descripcion: 'Versión rápida y económica de GPT-4o' },
    ],
    activado: false,
    confianza: 'alta',
    modeloPorDefecto: null,
  },
  {
    id: 'anthropic',
    nombre: 'Anthropic Claude',
    baseURL: 'https://api.anthropic.com/v1',
    key: '',
    descripcion: 'Modelos Claude de Anthropic. Buen razonamiento y escritura creativa.',
    modelos: [
      { id: 'claude-3-5-sonnet-20241022', nombre: 'Claude 3.5 Sonnet', descripcion: 'Modelo equilibrado de Anthropic' },
      { id: 'claude-3-haiku-20240307', nombre: 'Claude 3 Haiku', descripcion: 'Modelo rápido y económico de Anthropic' },
    ],
    activado: false,
    confianza: 'alta',
    modeloPorDefecto: null,
  },
  {
    id: 'ollama',
    nombre: 'Ollama (local)',
    baseURL: 'http://127.0.0.1:11434/v1',
    key: '',
    descripcion: 'Ollama corriendo localmente en tu equipo. Modelos que tú descargas y controlas.',
    modelos: [],
    activado: false,
    confianza: 'media',
    modeloPorDefecto: null,
  },
];

const PROVEEDORES_FILE = 'proveedores.json';

export class ProveedoresManager {
  constructor(dataDir, vault, creds) {
    this.dataDir = dataDir;
    this.vault = vault;
    this.creds = creds;
    this.file = path.join(dataDir, PROVEEDORES_FILE);
    this.proveedores = new Map();
    this.cargados = false;
    this._cargar();
  }

  _cargar() {
    try {
      if (fs.existsSync(this.file)) {
        const datos = JSON.parse(fs.readFileSync(this.file, 'utf8'));
        for (const p of datos) {
          this.proveedores.set(p.id, { ...DEFAULT_PROVEEDORES.find((d) => d.id === p.id) ?? {}, ...p });
        }
      } else {
        // Primera vez: usar valores por defecto
        for (const p of DEFAULT_PROVEEDORES) {
          this.proveedores.set(p.id, { ...p });
        }
        this._guardar();
      }
      this.cargados = true;
    } catch (e) {
      console.error('[motor] Error cargando proveedores:', e.message);
      for (const p of DEFAULT_PROVEEDORES) {
        this.proveedores.set(p.id, { ...p });
      }
      this.cargados = true;
    }
  }

  _guardar() {
    const datos = [...this.proveedores.values()].map((p) => ({
      id: p.id,
      nombre: p.nombre,
      baseURL: p.baseURL,
      descripcion: p.descripcion,
      modelos: p.modelos,
      activado: p.activado,
      confianza: p.confianza,
      modeloPorDefecto: p.modeloPorDefecto,
      // No guardar la clave en texto plano si hay bóveda; se maneja por creds
    }));
    fs.mkdirSync(this.dataDir, { recursive: true });
    fs.writeFileSync(this.file, JSON.stringify(datos, null, 2));
  }

  listar() {
    return [...this.proveedores.values()].map((p) => ({
      id: p.id,
      nombre: p.nombre,
      baseURL: p.baseURL,
      descripcion: p.descripcion,
      modelos: p.modelos,
      activado: p.activado,
      confianza: p.confianza,
      modeloPorDefecto: p.modeloPorDefecto,
      tieneKey: this.creds.has(`proveedor_${p.id}`) || !!p.key,
    }));
  }

  /** Establece el modelo por defecto de un proveedor (qué modelo responde de esa API) */
  async establecerModeloPorDefecto(id, modeloId) {
    const p = this.proveedores.get(id);
    if (!p) throw new Error(`Proveedor "${id}" no existe`);
    // Validar que el modelo exista en la lista del proveedor
    if (modeloId && !p.modelos.find((m) => m.id === modeloId)) {
      throw new Error(`El modelo "${modeloId}" no existe en el proveedor "${id}"`);
    }
    p.modeloPorDefecto = modeloId || null;
    this._guardar();
    return { id, modeloPorDefecto: p.modeloPorDefecto };
  }

  /** Obtiene el modelo por defecto de un proveedor */
  obtenerModeloPorDefecto(id) {
    const p = this.proveedores.get(id);
    if (!p) return null;
    return p.modeloPorDefecto;
  }

  /** Resuelve el modelo a usar: si se pide un modelo específico, lo usa; si no, usa el modeloPorDefecto del proveedor */
  resolverModelo(proveedorId, modeloIdSolicitado) {
    const p = this.proveedores.get(proveedorId);
    if (!p) return null;
    if (modeloIdSolicitado) {
      const m = p.modelos.find((mm) => mm.id === modeloIdSolicitado);
      if (m) return { proveedor: p, modelo: m };
    }
    if (p.modeloPorDefecto) {
      const m = p.modelos.find((mm) => mm.id === p.modeloPorDefecto);
      if (m) return { proveedor: p, modelo: m };
    }
    // Fallback: primer modelo disponible
    if (p.modelos.length > 0) return { proveedor: p, modelo: p.modelos[0] };
    return { proveedor: p, modelo: null };
  }

  obtener(id) {
    return this.proveedores.get(id) || null;
  }

  async agregarOActualizar(proveedor) {
    const id = proveedor.id || proveedor.nombre.toLowerCase().replace(/[^a-z0-9]/g, '-');
    const existente = this.proveedores.get(id);

    // Guardar clave en credenciales si se proporciona
    if (proveedor.key) {
      this.creds.addKey(`proveedor_${id}`, proveedor.key, proveedor.nombre);
    }

    const nuevo = {
      id,
      nombre: proveedor.nombre,
      baseURL: proveedor.baseURL.replace(/\/+$/, ''),
      descripcion: proveedor.descripcion || '',
      modelos: proveedor.modelos || [],
      activado: proveedor.activado !== undefined ? proveedor.activado : true,
      confianza: proveedor.confianza || 'media',
    };

    this.proveedores.set(id, nuevo);
    this._guardar();
    return nuevo;
  }

  async eliminar(id) {
    if (!this.proveedores.has(id)) throw new Error(`Proveedor "${id}" no existe`);
    // No eliminar la clave de credenciales (pertenece al usuario)
    this.proveedores.delete(id);
    this._guardar();
    return { id, eliminado: true };
  }

  async activar(id, activado) {
    const p = this.proveedores.get(id);
    if (!p) throw new Error(`Proveedor "${id}" no existe`);
    p.activado = activado === true;
    this._guardar();
    return { id, activado: p.activado };
  }

  /** Devuelve los proveedores activos para el catálogo de modelos */
  activos() {
    return [...this.proveedores.values()].filter((p) => p.activado);
  }

  /** Resuelve la clave de un proveedor desde credenciales */
  key(id) {
    return this.creds.key(`proveedor_${id}`) || '';
  }

  /** Busca un modelo en todos los proveedores activos */
  buscarModelo(modelId) {
    for (const p of this.activos()) {
      const m = p.modelos.find((mm) => mm.id === modelId);
      if (m) return { proveedor: p, modelo: m };
    }
    // También buscar por ID completo tipo "proveedor/modelo"
    const partes = modelId.split('/');
    if (partes.length === 2) {
      const p = this.proveedores.get(partes[0]);
      if (p) {
        const m = p.modelos.find((mm) => mm.id === partes[1] || mm.id === modelId);
        if (m) return { proveedor: p, modelo: m };
      }
    }
    return null;
  }
}

// Instancia singleton (se inicializa desde server.js)
export let proveedoresManager = null;

export function initProveedoresManager(dataDir, vault, creds) {
  proveedoresManager = new ProveedoresManager(dataDir, vault, creds);
  return proveedoresManager;
}

export function setProveedoresManager(m) {
  proveedoresManager = m;
}
