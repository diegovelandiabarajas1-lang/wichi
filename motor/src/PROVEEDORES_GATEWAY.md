# Gateway Multi-Proveedor de Modelos — Wichi v0.5.75+

## Diagrama Visual de Arquitectura

Inspirado en tu diagrama de referencia, el Gateway de Wichi se visualiza así:

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                         SERVIDOR WICHI                                      │
│                    (línea vertical verde = origen)                          │
└─────────────────────────────────────────────────────────────────────────────┘
                              │
                              │  Ruta azul (baseURL del proveedor)
                              ▼
                    ┌─────────────────┐
                    │   ● NVIDIA NIM  │  ← Círculo verde = Modelo
                    │   Nemotron 3.5  │     "Modelos abiertos de NVIDIA
                    │   Lightning 30B │      en tu equipo, cero costo"
                    └─────────────────┘
                              │
                              ▼
                    ┌─────────────────┐
                    │   ● OpenAI      │  ← Círculo verde = Modelo
                    │   GPT-4o        │     "Modelos GPT vía API oficial
                    │                 │      de OpenAI"
                    └─────────────────┘
                              │
                              ▼
                    ┌─────────────────┐
                    │   ● Anthropic   │  ← Círculo verde = Modelo
                    │   Claude 3.5    │     "Modelos Claude: buen razonamiento
                    │   Sonnet        │      y escritura creativa"
                    └─────────────────┘
                              │
                              ▼
                    ┌─────────────────┐
                    │   ● Colibri     │  ← Círculo verde = Modelo
                    │   MLX local     │     "Modelo local en Apple Silicon
                    │                 │      o Colibri, sin dependencia externa"
                    └─────────────────┘
                              │
                              ▼
                    ┌─────────────────┐
                    │   ● Ollama      │  ← Círculo verde = Modelo
                    │   (local)       │     "Modelos que tú descargas y
                    │                 │      controlas en tu equipo"
                    └─────────────────┘
```

### Leyenda visual

| Elemento | Significado |
|----------|-------------|
| 🟦 Línea azul vertical | Servidor Wichi (origen de todas las peticiones) |
| 🔵 Línea azul horizontal | **Ruta**: la `baseURL` de un proveedor (endpoint `/chat/completions`) |
| 🟢 Círculo verde | **Modelo**: un modelo disponible en esa ruta |
| Texto debajo del círculo | **Por qué es esa ruta**: descripción del proveedor y su propósito |

---

## Configuración por GUI (Ajustes)

Desde la app móvil, Wichi para PC o VS Code, en **Ajustes → Proveedores de Modelos**:

### Agregar un proveedor nuevo

```
PUT /api/wichi/proveedor/{id}
Body:
{
  "nombre": "OpenAI",
  "baseURL": "https://api.openai.com/v1",
  "descripcion": "Modelos GPT de OpenAI a través de su API oficial",
  "key": "sk-...",
  "modelos": [
    { "id": "gpt-4o", "nombre": "GPT-4o", "descripcion": "Modelo insignia con visión" },
    { "id": "gpt-4o-mini", "nombre": "GPT-4o Mini", "descripcion": "Versión rápida y económica" }
  ],
  "activado": true,
  "confianza": "alta"
}
```

### Listar proveedores

```
GET /api/wichi/proveedores
Respuesta:
{
  "proveedores": [
    {
      "id": "nvidia",
      "nombre": "NVIDIA NIM",
      "baseURL": "http://127.0.0.1:8780/v1",
      "descripcion": "Pasarela NIM local: modelos abiertos de NVIDIA en tu propio equipo",
      "modelos": [...],
      "activado": true,
      "confianza": "alta",
      "tieneKey": true
    },
    ...
  ]
}
```

### Activar/desactivar un proveedor

```
PUT /api/wichi/proveedor/{id}/activar
Body: { "activado": false }
```

### Eliminar un proveedor

```
DELETE /api/wichi/proveedor/{id}
```

---

## Configuración por CLI (línea de comandos)

Desde el servidor Wichi, puedes configurar proveedores con `curl`:

```bash
# Agregar proveedor OpenAI
curl -X PUT http://127.0.0.1:4097/api/wichi/proveedor/openai \
  -H "Authorization: Basic opencode:TU_CONTRASEÑA" \
  -H "Content-Type: application/json" \
  -d '{
    "nombre": "OpenAI",
    "baseURL": "https://api.openai.com/v1",
    "descripcion": "Modelos GPT de OpenAI vía API oficial",
    "key": "sk-TU_CLAVE_DE_OPENAI",
    "activado": true,
    "confianza": "alta"
  }'

# Listar todos los proveedores
curl http://127.0.0.1:4097/api/wichi/proveedores \
  -H "Authorization: Basic opencode:TU_CONTRASEÑA"

# Activar Colibri local
curl -X PUT http://127.0.0.1:4097/api/wichi/proveedor/colibri/activar \
  -H "Authorization: Basic opencode:TU_CONTRASEÑA" \
  -d '{"activado": true}'

# Obtener detalle de un proveedor
curl http://127.0.0.1:4097/api/wichi/proveedor/nvidia \
  -H "Authorization: Basic opencode:TU_CONTRASEÑA"
```

---

## Endpoints de la API Gateway

| Endpoint | Método | Descripción |
|----------|--------|-------------|
| `/api/wichi/proveedores` | GET | Listar todos los proveedores configurados |
| `/api/wichi/proveedor/{id}` | GET | Obtener detalle de un proveedor |
| `/api/wichi/proveedor/{id}` | PUT | Crear o actualizar un proveedor |
| `/api/wichi/proveedor/{id}` | DELETE | Eliminar un proveedor |
| `/api/wichi/proveedor/{id}/activar` | PUT | Activar/desactivar un proveedor |
| `/api/model` | GET | Catálogo unificado de modelos de todos los proveedores activos |
| `/api/provider` | GET | Lista de proveedores (formato OpenCode compatible) |
| `/api/provider/{id}` | GET | Detalle de un proveedor |

---

## Cómo funciona internamente

1. **El cliente pide un modelo** (ej. `gpt-4o`)
2. **Wichi busca el modelo** en todos los proveedores activos
3. **Resuelve el proveedor**: obtiene su `baseURL` y `key`
4. **Ejecuta la petición** contra esa `baseURL` con la `key` correspondiente
5. **El modelo responde** y Wichi devuelve el resultado al cliente

### Seguridad

- Las claves de API se guardan en la bóveda de credenciales (cifradas si hay bóveda activa)
- Nunca se envían claves en las respuestas de API (solo `tieneKey: true/false`)
- Cada proveedor tiene su propia clave aislada
- El `baseURL` se valida como URL válida

---

## Proveedores incluidos por defecto

| Proveedor | baseURL | Modelos por defecto | Estado |
|-----------|---------|---------------------|--------|
| NVIDIA NIM | `http://127.0.0.1:8780/v1` | Nemotron 3.5 Lightning 30B, Nemotron 3.5 Super VL 120B | Activo |
| Colibri/MLX | `http://127.0.0.1:8000/v1` | (descubiertos dinámicamente) | Inactivo |
| OpenAI | `https://api.openai.com/v1` | GPT-4o, GPT-4o-mini | Inactivo |
| Anthropic | `https://api.anthropic.com/v1` | Claude 3.5 Sonnet, Claude 3 Haiku | Inactivo |
| Ollama | `http://127.0.0.1:11434/v1` | (descubiertos dinámicamente) | Inactivo |

---

## Archivo de configuración

Los proveedores se guardan en `data/proveedores.json`:

```json
[
  {
    "id": "nvidia",
    "nombre": "NVIDIA NIM",
    "baseURL": "http://127.0.0.1:8780/v1",
    "descripcion": "Pasarela NIM local: modelos abiertos de NVIDIA en tu propio equipo. Ideal para privacidad y cero costo por token.",
    "modelos": [
      { "id": "nvidia/nemotron-3.5-lightning-30b-a3b", "nombre": "Nemotron 3.5 Lightning 30B", "descripcion": "Modelo generalista rápido y eficiente" },
      { "id": "nvidia/nemotron-3.5-super-vl-120b-a12b", "nombre": "Nemotron 3.5 Super VL 120B", "descripcion": "Modelo con visión y razonamiento avanzado" }
    ],
    "activado": true,
    "confianza": "alta"
  }
]
```

Las claves de API **no se guardan** en este archivo; se almacenan por separado en `data/credentials.json` (cifradas con la bóveda).