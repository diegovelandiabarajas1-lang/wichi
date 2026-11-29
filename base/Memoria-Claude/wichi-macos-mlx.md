---
name: wichi-macos-mlx
description: Paquete macOS de Wichi (D:\Wichi\Distribución) ahora con MLX en vez de Colibri; cómo reconstruirlo y qué no se ha probado
metadata:
  node_type: memory
  type: project
  originSessionId: 53ff969e-a165-4991-af73-542d4783ee09
  modified: 2026-11-20T03:39:19.290Z
---

Wichi-macOS.app / .tar.gz (v0.5.19, 187 MB) usa **MLX** (mlx-lm de Apple, Metal) + Wichinion + Node 24 + Python 3.12 incluidos; ya no lleva Colibri. Pide macOS 14+.

- Reconstruir: `python -I D:\Wichi\Distribución\_build\armar_macos.py <versión>`; ruedas macOS en `_build\ruedas-mlx` (pip download --platform macosx_14_0_arm64, cp312; mlx y mlx-metal se bajan aparte porque su marcador es de Darwin); scripts en `_build\stack`; app Avalonia publicada con `dotnet publish src/Wichi.App -r osx-arm64 --self-contained true`.
- Servidor: `python3 -m mlx_lm.server --model <ruta absoluta resuelta> --port 8000`; Wichinion con `MOTOR_BACKEND=colibri` (nombre interno, es genérico OpenAI-compatible). HF_HOME aislado en Application Support/Wichi/hf para que /v1/models solo liste el modelo de Wichi.
- Modelos por RAM: ≥32 GB Qwen3-Coder-30B-A3B-4bit (17 GB); ≥16 GB Qwen2.5-Coder-14B-4bit; si no, 7B-4bit. Se bajan de Hugging Face con snapshot_download (reanuda) a ~/mlx-models.
- Contrato con la app: modelo-stack.sh estado/catalogo/descargar/usar/progreso/cancelar (marcas `modelo_listo=`, `--- coli status`, `MODELO_LISTO`), sin cambios.
- Para la 5060 Ti 16 GB de Windows MLX no aplica (solo Apple Silicon).

**Why:** el papá de Diego usa un MacBook Pro M5; MLX rinde mejor que Colibri en Apple Silicon.
**How to apply:** nunca probado en un Mac; si falla, pedir `~/Library/Application Support/Wichi/logs/` (lanzador.log, mlx-instalar.log, mlx.log, modelo.log) y corregir. Ver [[paquete-para-amigo]].

**Reconstruido el 22-nov-2026 con la app 0.5.22 + arreglos Win↔Mac** (`Wichi-macOS.tar.gz`, 187,1 MB, sha256 fd4871c7…b4beb, VERSION 0.5.22; la versión se toma ahora del csproj). Receta: `dotnet publish src/Wichi.App -c Release -r osx-arm64 --self-contained true -o D:\Wichi\Distribución\_build\app-osx-arm64-nuevo`, comprobar que tiene los 221 archivos, renombrar la carpeta vieja a `…antes-0.5.19` (no borrar), mover la nueva a `app-osx-arm64` y `python -I _build\armar_macos.py`. El paquete anterior quedó como `Wichi-macOS-0.5.19.tar.gz`. Sigue sin probarse en un Mac real (el papá de Diego lo recibirá): si falla, pedir `~/Library/Application Support/Wichi/logs/`. Auditoría Windows↔Mac en D:\Wichi\escritorio\docs\paridad-win-mac.md.
