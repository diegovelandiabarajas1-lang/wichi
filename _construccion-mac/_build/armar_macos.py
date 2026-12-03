"""Arma D:\\Wichi\\Distribución\\Wichi-macOS.app (carpeta) y Wichi-macOS.tar.gz (con los permisos de ejecución de macOS).
Uso: python armar_macos.py [versión]
Entradas (en D:\\Wichi\\Distribución\\_build): app-osx-arm64\\ (dotnet publish), descargas\\ (Node y Python verificados), stack\\, workspace\\,
Wichi.icns; y desde D:\\Wichi\\motor (Wichinion) y D:\\ProyectNona\\OpenCode\\tools\\chrome-bridge (puente de Chrome).
"""
import hashlib
import io
import os
import shutil
import re
import sys
import tarfile
import zipfile

DIST = r'D:\Wichi\_construccion-mac'
B = os.path.join(DIST, '_build')
APP = os.path.join(DIST, 'Wichi-macOS.app')
def _version_del_csproj():
    """Sin argumento, la versión es la de la app (Wichi.App.csproj), para que el paquete Mac y el actualizador hablen de la misma versión."""
    try:
        t = open(r'D:\Wichi\escritorio\src\Wichi.App\Wichi.App.csproj', encoding='utf-8').read()
        return re.search(r'<Version>\s*([0-9.]+)\s*</Version>', t).group(1)
    except Exception:
        return '0.0.0'
VERSION = sys.argv[1] if len(sys.argv) > 1 else _version_del_csproj()
NODE_TGZ = os.path.join(B, 'descargas', 'node-v24.19.0-darwin-arm64.tar.gz')
RUEDAS = os.path.join(B, 'ruedas-mlx')
PY_TGZ = os.path.join(B, 'descargas', 'cpython-3.12.16+20261110-aarch64-apple-darwin-install_only.tar.gz')
PY_SUMS = os.path.join(B, 'descargas', 'SHA256SUMS-python.txt')

PLIST = f'''<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>Wichi</string>
  <key>CFBundleDisplayName</key><string>Wichi</string>
  <key>CFBundleIdentifier</key><string>com.diegovelandia.wichi.macos</string>
  <key>CFBundleExecutable</key><string>Wichi</string>
  <key>CFBundleIconFile</key><string>Wichi</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>{VERSION}</string>
  <key>CFBundleVersion</key><string>{VERSION}</string>
  <key>CFBundleInfoDictionaryVersion</key><string>6.0</string>
  <key>LSMinimumSystemVersion</key><string>14.0</string>
  <key>LSApplicationCategoryType</key><string>public.app-category.developer-tools</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSPrincipalClass</key><string>NSApplication</string>
  <key>NSHumanReadableCopyright</key><string>Wichi · Wichinion · MLX y mlx-lm (MIT) · Node.js (MIT)</string>
</dict>
</plist>
'''

LEEME = '''WICHI PARA macOS  (Wichi-macOS.app, versión {v})
==============================================

Wichi con TODO adentro, para un MacBook con Apple Silicon (pensado para un MacBook Pro M5). Pide macOS 14 o más nuevo.
  - Wichi para PC (la app).
  - Wichinion: el motor propio de Wichi (corre en 127.0.0.1:4097).
  - MLX: el motor de IA de Apple (mlx-lm), que usa la GPU del Mac con Metal. Sirve el modelo en 127.0.0.1:8000.
  - Node.js 24 y Python 3.12 incluidos (no hace falta instalar nada), la ALU (cálculo exacto), skills y el puente de Chrome (opcional).
  NO lleva Docker, ni la pasarela NIM, ni usa claves de NVIDIA: todo corre en tu Mac.

LOS 3 PASOS
  1) INSTALAR WICHI. Copia Wichi-macOS.tar.gz al Mac (AirDrop, USB o descarga), haz doble clic para descomprimirlo, arrastra Wichi-macOS a «Aplicaciones»
     y ábrelo. Como el paquete no está firmado por Apple, la primera vez macOS avisa: Ajustes del Sistema > Privacidad y seguridad > «Abrir de todos modos».
     (Si doble clic no lo abre, en Terminal:  xattr -dr com.apple.quarantine /Applications/Wichi-macOS.app )
     Wichi te pide un nombre y una contraseña (tu cuenta de Wichi) y eliges «Local».
  2) INSTALAR EL MODELO, DESDE LA APP. Te lleva a «Mi Mac» > «Modelo de IA»: pulsa «Descargar el recomendado». Wichi mira la memoria de tu Mac y escoge:
        48 GB o más  ->  Qwen3.6-35B-A3B (4 bits, unos 21 GB)            con visión
        32 GB        ->  Qwen3-VL-30B-A3B (4 bits, unos 19 GB)           con visión
        24 GB        ->  Qwen3-VL-30B-A3B (3 bits, unos 15 GB)           con visión; el de 4 bits y el Qwen3.6 no caben bien en 24 GB
        16 GB        ->  Qwen2.5-Coder-14B (4 bits, unos 8 GB)           solo texto (sin escritorio virtual)
        8 GB         ->  Qwen2.5-Coder-7B (4 bits, unos 4 GB)            solo texto (sin escritorio virtual)
     Necesita internet (varios GB; si se corta, reanuda) y espacio libre. Al terminar, Wichi lo enciende solo; en cuanto termina de cargar (un par de minutos la
     primera vez) ya contesta. «Elegir otro del catálogo» permite escribir el id de cualquier modelo de https://huggingface.co/mlx-community
  3) USARLO. Escribe en Wichi. Lo único opcional es la Personalización (nombre, personalidad, agentes) en Ajustes.

  Mientras tanto, y sin que hagas nada, Wichi prepara EL ESCRITORIO VIRTUAL (una pantalla de Linux con Firefox que el agente maneja mirando capturas):
    - instala OrbStack (el motor de contenedores ligero; NO Docker Desktop) bajando el instalador oficial de orbstack.dev;
    - construye y enciende la VM, y la deja registrada en Wichinion. Se ve en vivo a la derecha, con interruptores arriba a la derecha.
  OrbStack puede pedirte la primera vez un permiso o la contraseña del Mac: acéptalo. Si no hay internet o no responde, Wichi funciona igual sin la VM y lo reintenta
  la próxima vez que lo abras. Registro: ~/Library/Application Support/Wichi/logs/extras.log
  (A mano:  sh /Applications/Wichi-macOS.app/Contents/Resources/stack/vm-pantalla.sh iniciar | detener | estado )

QUÉ TRAE EL PAQUETE
  Wichi (la app), Wichinion (el motor propio de Wichi), MLX (el motor de IA de Apple; usa la GPU del Mac), Node.js 24 y Python 3.12, la ALU (cálculo exacto),
  skills y el puente de Chrome (opcional). El modelo y OrbStack se bajan aparte (son de terceros y pesan GB).
  No usa Docker Desktop: Wichinion, Python y MLX corren directo en el Mac; solo la VM usa OrbStack.

MÁS VELOCIDAD (ya viene ajustado; lo opcional abajo)
  Los modelos «A3B» son MoE: 30-35 mil millones de parámetros pero solo ~3 mil millones activos por palabra, por eso GENERAN rápido; lo que piden es memoria para
  guardar el modelo entero. Wichi enciende el servidor del modelo con ajustes según tu memoria (stack/lib.sh, función lanzar_mlx):
    - Lectura por trozos más grandes (prefill-step-size 2048 con 24-32 GB; 4096 con 48 GB o más) y, en los modelos de solo texto, caché de lo ya leído.
    - En los modelos de solo texto Qwen3.5/3.6, el «pensar» largo va apagado para que contesten ya (para activarlo:  touch "$HOME/Library/Application Support/Wichi/mlx-pensar").
  Opcional, solo si la memoria va justa: sube el tope de memoria que macOS deja usar a la GPU (pide la contraseña del Mac; se borra al reiniciar):
      sh /Applications/Wichi-macOS.app/Contents/Resources/stack/acelerar-mac.sh        y para quitarlo:   ... acelerar-mac.sh quitar
  Con 24 GB: cierra apps y pestañas pesadas mientras usas el modelo (el modelo de 15 GB + macOS + OrbStack dejan poco margen).

DÓNDE QUEDA TODO
  Datos y registros:  ~/Library/Application Support/Wichi   (logs/lanzador.log, wichinion.log, mlx.log, mlx-instalar.log, modelo.log)
  Carpeta de trabajo del agente:  ~/Wichi-trabajo   (subidas/, entregas/, AGENTS.md, skills)
  Modelos: ~/mlx-models   (los pesados; bórralos para recuperar espacio)
  Python incluido y MLX: se extraen/instalan la primera vez en ~/Library/Application Support/Wichi/python (sin internet)
  Contraseña de Wichinion: se genera sola y la app la guarda en el Llavero; no hay que escribirla.

PUENTE DE CHROME (opcional)
  Carga la carpeta  Wichi-macOS.app/Contents/Resources/puente-chrome/extension  en chrome://extensions (modo desarrollador)
  y en sus opciones pon 127.0.0.1:8765 y el contenido de  ~/Library/Application Support/Wichi/puente-chrome/token.txt .

NOTAS HONESTAS
  - Este paquete se armó desde Windows: NO se pudo probar en un Mac. Si algo falla, mira ~/Library/Application Support/Wichi/logs.
  - Los modelos de 4 bits son más pequeños y algo menos finos que los completos; con poca memoria, usa uno más chico.
  - Un modelo local va más lento que uno en la nube y puede equivocarse más con tareas largas.
'''


def modo(ruta_rel, es_dir, cabecera):
    if es_dir:
        return 0o755
    n = os.path.basename(ruta_rel)
    if (ruta_rel.endswith('Contents/MacOS/Wichi') or n.endswith(('.sh', '.dylib', '.command')) or n in ('Wichi', 'node', 'createdump')
            or cabecera[:4] in (b'\xcf\xfa\xed\xfe', b'\xca\xfe\xba\xbe', b'\xce\xfa\xed\xfe')):
        return 0o755
    return 0o644


def copiar(src, dst, excluir=()):
    for d, ds, fs in os.walk(src):
        ds[:] = [x for x in ds if x not in excluir]
        rel = os.path.relpath(d, src)
        os.makedirs(os.path.join(dst, rel) if rel != '.' else dst, exist_ok=True)
        for f in fs:
            if f in excluir:
                continue
            shutil.copy2(os.path.join(d, f), os.path.join(dst, rel, f) if rel != '.' else os.path.join(dst, f))


def main():
    for req in (os.path.join(B, 'app-osx-arm64', 'Wichi'), NODE_TGZ, RUEDAS, PY_TGZ, os.path.join(B, 'stack', 'Wichi')):
        if not os.path.exists(req):
            sys.exit(f'Falta: {req}')
    shutil.rmtree(APP, ignore_errors=True)
    C = os.path.join(APP, 'Contents')
    R = os.path.join(C, 'Resources')
    os.makedirs(os.path.join(C, 'MacOS'))
    os.makedirs(R)
    open(os.path.join(C, 'Info.plist'), 'w', encoding='utf-8', newline='\n').write(PLIST)
    shutil.copy2(os.path.join(B, 'stack', 'Wichi'), os.path.join(C, 'MacOS', 'Wichi'))
    shutil.copy2(os.path.join(B, 'Wichi.icns'), os.path.join(R, 'Wichi.icns'))
    open(os.path.join(R, 'VERSION'), 'w', newline='\n').write(VERSION)
    # app
    copiar(os.path.join(B, 'app-osx-arm64'), os.path.join(R, 'app'))
    # scripts
    os.makedirs(os.path.join(R, 'stack'))
    for f in os.listdir(os.path.join(B, 'stack')):
        if f != 'Wichi':
            shutil.copy2(os.path.join(B, 'stack', f), os.path.join(R, 'stack', f))
    # Escritorio virtual (VM) para OrbStack: Dockerfile para Mac + servidor MCP + entrada.sh (la imagen se construye en el Mac)
    PM = os.path.join(R, 'pantalla')
    copiar(os.path.join(B, 'pantalla-mac'), PM)
    os.makedirs(os.path.join(PM, 'servidor'))
    shutil.copy2(r'D:\Wichi\pantalla\servidor\mcp-pantalla.mjs', os.path.join(PM, 'servidor', 'mcp-pantalla.mjs'))
    # workspace
    copiar(os.path.join(B, 'workspace'), os.path.join(R, 'workspace'))
    # Node para macOS (solo el binario y su licencia)
    os.makedirs(os.path.join(R, 'node', 'bin'))
    with tarfile.open(NODE_TGZ) as t:
        for m in t.getmembers():
            if m.name.endswith('/bin/node') or m.name.endswith('/LICENSE'):
                dst = os.path.join(R, 'node', 'bin', 'node') if m.name.endswith('/bin/node') else os.path.join(R, 'node', 'LICENSE')
                open(dst, 'wb').write(t.extractfile(m).read())
    # Wichinion
    M = r'D:\Wichi\motor'
    W = os.path.join(R, 'wichinion')
    copiar(os.path.join(M, 'src'), os.path.join(W, 'src'))
    for f in ('package.json', 'README.md', 'ROADMAP.md', 'SEGURIDAD.md', 'BENCHMARKS.md'):
        if os.path.exists(os.path.join(M, f)):
            shutil.copy2(os.path.join(M, f), os.path.join(W, f))
    # MLX (mlx-lm de Apple y sus dependencias, ruedas para macOS arm64 / Python 3.12; se instalan en el Mac sin internet)
    os.makedirs(os.path.join(R, 'mlx', 'ruedas'))
    for f in sorted(os.listdir(RUEDAS)):
        if f.endswith('.whl'):
            shutil.copy2(os.path.join(RUEDAS, f), os.path.join(R, 'mlx', 'ruedas', f))
    with zipfile.ZipFile(os.path.join(RUEDAS, [x for x in os.listdir(RUEDAS) if x.startswith('mlx_lm')][0])) as z:
        for n in z.namelist():
            if n.endswith('/licenses/LICENSE') or n.endswith('/LICENSE'):
                open(os.path.join(R, 'mlx', 'LICENSE-mlx-lm.txt'), 'wb').write(z.read(n)); break
    # Python 3.12 para macOS arm64 (el tar oficial de python-build-standalone, intacto; se extrae en el Mac la primera vez)
    os.makedirs(os.path.join(R, 'python'))
    shutil.copy2(PY_TGZ, os.path.join(R, 'python'))
    shutil.copy2(PY_SUMS, os.path.join(R, 'python', 'SHA256SUMS.txt'))
    # Puente de Chrome (sin token ni .git)
    copiar(r'D:\ProyectNona\OpenCode\tools\chrome-bridge', os.path.join(R, 'puente-chrome'), excluir=('.git', 'token.txt', 'package-lock.json'))
    # Pasarela NIM (sin logs, test, .git)
    copiar(r'D:\ProyectNona\OpenCode\tools\nim-gateway', os.path.join(R, 'puente-chrome', 'nim-gateway'), excluir=('.git', 'logs', 'test', 'package-lock.json'))
    open(os.path.join(R, 'LEEME-macOS.txt'), 'w', encoding='utf-8', newline='\n').write(LEEME.format(v=VERSION))
    shutil.copy2(os.path.join(R, 'LEEME-macOS.txt'), os.path.join(DIST, 'LEEME-macOS.txt'))

    # ── OrbStack para macOS (equivalente a Docker Desktop en Windows) ──
    ORBSTACK_URL = 'https://cdn.orbstack.dev/install'
    ORBSTACK_DMG = os.path.join(B, 'descargas', 'OrbStack.dmg')
    if not os.path.exists(ORBSTACK_DMG):
        try:
            import urllib.request
            urllib.request.urlretrieve(ORBSTACK_URL, ORBSTACK_DMG)
        except Exception:
            pass  # Si falla la descarga, el usuario lo instalará manualmente

    # Copiar el instalador de OrbStack al paquete
    orb_stack_dir = os.path.join(R, 'extras', 'orbstack')
    os.makedirs(orb_stack_dir, exist_ok=True)
    if os.path.exists(ORBSTACK_DMG):
        shutil.copy2(ORBSTACK_DMG, os.path.join(orb_stack_dir, 'OrbStack.dmg'))
    # Script de auto-instalación de OrbStack
    with open(os.path.join(orb_stack_dir, 'instalar_orbstack.sh'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('''#!/bin/bash
# Instalador automático de OrbStack para Wichi macOS
set -e
DMG_DIR="$(dirname "$0")"
hdiutil attach "$DMG_DIR/OrbStack.dmg" -nobrowse -noautoopen
cp -R "/Volumes/OrbStack/OrbStack.app" /Applications/
hdiutil detach "/Volumes/OrbStack"
open -a OrbStack
echo "OrbStack instalado. Reinicia Wichi para usar el escritorio virtual."
''')
    os.chmod(os.path.join(orb_stack_dir, 'instalar_orbstack.sh'), 0o755)

    # tar.gz con los permisos de macOS
    tgz = os.path.join(DIST, 'Wichi-macOS.tar.gz')
    n_arch = 0
    with tarfile.open(tgz, 'w:gz', compresslevel=9) as t:
        for d, ds, fs in os.walk(APP):
            ds.sort()
            rel = os.path.relpath(d, DIST).replace('\\', '/')
            ti = tarfile.TarInfo(rel); ti.type = tarfile.DIRTYPE; ti.mode = 0o755; ti.mtime = 0
            t.addfile(ti)
            for f in sorted(fs):
                p = os.path.join(d, f)
                arc = (rel + '/' + f)
                with open(p, 'rb') as fh:
                    cab = fh.read(4)
                ti = tarfile.TarInfo(arc)
                ti.size = os.path.getsize(p); ti.mode = modo(arc, False, cab); ti.mtime = int(os.path.getmtime(p))
                with open(p, 'rb') as fh:
                    t.addfile(ti, fh)
                n_arch += 1
    h = hashlib.sha256(open(tgz, 'rb').read()).hexdigest()
    open(os.path.join(DIST, 'SHA256SUMS.txt'), 'w').write(f'{h}  Wichi-macOS.tar.gz\n')
    print(f'ok: {APP}\n    {tgz}  ({os.path.getsize(tgz) / 1e6:.0f} MB, {n_arch} archivos)\n    sha256 {h}')


main()
