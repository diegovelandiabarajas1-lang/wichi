#!/bin/bash
# ============================================================================
# Empaqueta Wichi para Linux x64 SIN instalar nada: app + .NET 8 portátil + Wichi.sh
# Uso: bash empaquetar.sh
# Por qué no un .exe: Linux no necesita .exe; Wichi.sh abre la app con el dotnet.exe
# de Microsoft que viene dentro de la carpeta (no hace falta instalar .NET ni el SDK).
# ============================================================================

set -e

RAIZ="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
NOMBRE_PAQUETE="Wichi-linux-x64"
SALIDA="$RAIZ/dist/$NOMBRE_PAQUETE"

echo "================================================"
echo "  Empaquetando Wichi para Linux x64"
echo "================================================"

# Limpiar salida previa
rm -rf "$SALIDA"
mkdir -p "$SALIDA/dotnet/host/fxr"
mkdir -p "$SALIDA/dotnet/shared/Microsoft.NETCore.App"

# Encontrar runtime .NET 8 instalado
# (DOTNET_ROOT si está definido; si no, la carpeta del comando dotnet que haya en el PATH)
if [ -z "${DOTNET_ROOT:-}" ]; then
    DOTNET_ROOT="$(dirname "$(readlink -f "$(command -v dotnet)")")"
fi

RT_DIR=$(ls -d "$DOTNET_ROOT/shared/Microsoft.NETCore.App/8.0."* 2>/dev/null | tail -1)
if [ -z "$RT_DIR" ]; then
    echo "ERROR: No se encontró runtime de .NET 8. Instala el SDK 8 y repite."
    exit 1
fi
RT_NAME=$(basename "$RT_DIR")
FXR_DIR="$DOTNET_ROOT/host/fxr/$RT_NAME"

echo "  Runtime .NET 8 encontrado: $RT_NAME"

cp -r "$FXR_DIR" "$SALIDA/dotnet/host/fxr/"
cp -r "$RT_DIR" "$SALIDA/dotnet/shared/Microsoft.NETCore.App/"
cp "$DOTNET_ROOT/dotnet" "$SALIDA/dotnet/"
cp "$DOTNET_ROOT/LICENSE.txt" "$SALIDA/dotnet/" 2>/dev/null || true

# Publicar la aplicación
echo "  Publicando aplicación .NET..."
dotnet publish "$RAIZ/src/Wichi.App" -c Release -r linux-x64 --self-contained false -p:UseAppHost=false -o "$SALIDA/app" -nologo -v q

# Copiar ícono
cp "$RAIZ/src/Wichi.App/Assets/wichi.ico" "$SALIDA/Wichi.ico" 2>/dev/null || true

# Copiar herramientas de soporte: Puente de Chrome y Pasarela NIM
HERR="$RAIZ/../../ProyectNona/OpenCode/tools"
if [ -d "$HERR/chrome-bridge" ]; then
    echo "  Copiando Puente de Chrome..."
    mkdir -p "$SALIDA/stack/tools"
    cp -r "$HERR/chrome-bridge" "$SALIDA/stack/tools/"
    rm -f "$SALIDA/stack/tools/chrome-bridge/token.txt" 2>/dev/null || true
fi
if [ -d "$HERR/nim-gateway" ]; then
    echo "  Copiando Pasarela NIM..."
    mkdir -p "$SALIDA/stack/tools"
    cp -r "$HERR/nim-gateway" "$SALIDA/stack/tools/"
    rm -rf "$SALIDA/stack/tools/nim-gateway/logs" "$SALIDA/stack/tools/nim-gateway/test" 2>/dev/null || true
fi

# Wichinion (carpeta motor/): lo necesario para construir su imagen de Docker. Si falta algo, no se empaqueta.
MOTOR="$RAIZ/../motor"
for f in src/server.js Dockerfile .dockerignore package.json; do
    [ -f "$MOTOR/$f" ] || { echo "ERROR: falta $f en $MOTOR"; exit 1; }
done
echo "  Copiando Wichinion..."
mkdir -p "$SALIDA/motor"
cp -r "$MOTOR/src" "$SALIDA/motor/"
find "$SALIDA/motor" -name '*.tmp' -delete
cp "$MOTOR/Dockerfile" "$MOTOR/.dockerignore" "$MOTOR/package.json" "$SALIDA/motor/"
for f in README.md SEGURIDAD.md; do
    if [ -f "$MOTOR/$f" ]; then cp "$MOTOR/$f" "$SALIDA/motor/"; fi
done

# Crear script de lanzamiento Wichi.sh
cat > "$SALIDA/Wichi.sh" << 'ENDOFSCRIPT'
#!/bin/bash
DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
export DOTNET_ROOT="$DIR/dotnet"
export DOTNET_MULTILEVEL_LOOKUP=0
export DOTNET_CLI_TELEMETRY_OPTOUT=1
exec "$DIR/dotnet/dotnet" "$DIR/app/Wichi.dll" "$@"
ENDOFSCRIPT
chmod +x "$SALIDA/Wichi.sh"

# Crear ZIP
rm -f "$SALIDA.zip"
cd "$SALIDA/.."
zip -r "$NOMBRE_PAQUETE.zip" "$NOMBRE_PAQUETE/"
cd "$RAIZ"

echo "================================================"
echo "  Listo: $SALIDA.zip"
echo "================================================"