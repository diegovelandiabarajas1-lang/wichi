## Wichi 0.5.80 - Cambios principales

### 🆕 Motor Wichinion embebido en el celular
La app móvil ahora trae el **motor Wichinion integrado** dentro del APK (servidor HTTP local en `127.0.0.1:4097`). Ya no necesitas Render, ni VPS, ni tener tu PC prendida para usar Wichi en el celular.

### 🆕 "Conectar a mi PC" (Tailscale)
Nueva función para usar el Wichi de tu PC desde el celular por una red privada:
1. Instala Tailscale en tu PC y celular (misma cuenta)
2. En la PC: Abre Wichi → Ajustes → Acceso desde fuera de casa → "QR para el celular"
3. En el celular: Escanea el QR o pega la dirección Tailscale + contraseña
4. Ya chateas con tu Wichi de PC desde cualquier lugar

### 🛠️ Herramientas MCP integradas
- **ALU**: Aritmética exacta (suma, resta, multiplicación, división, potencia, raíz, logaritmo, sen, cos, tan)
- **Búsqueda Web**: Búsqueda directa en internet desde el celular

### 📱 App móvil
- Versión 0.5.80
- Logo de Wichi integrado en ícono y pantalla principal
- Sin dependencia de Cowork/Render (modo local por defecto)

### 💻 App de escritorio (Windows/macOS/Linux)
- App para PC con Wichinion local
- Panel "Mi PC" para controlar el motor
- Compatible con Tailscale para acceso remoto desde el celular

## Descargas
- **AI-Mobile.apk**: App para Android (modo local + Tailscale)
- **Wichi-win-x64-local.zip**: App para Windows (modo local)
- **Wichi-macOS.tar.gz**: App para macOS (Apple Silicon)
- **Wichi-linux-x64.zip**: App para Linux

## Requisitos
- Android 8+ para la app móvil
- Clave de API de NVIDIA NIM (gratis en build.nvidia.com)
- Tailscale (opcional, solo para "Conectar a mi PC")
