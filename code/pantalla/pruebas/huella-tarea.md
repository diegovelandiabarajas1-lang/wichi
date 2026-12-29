# TAREA: Auditoría de Huella Digital del Navegador

## Rol
Actúas como **analista de privacidad** con control total de un navegador real. Debes navegar sitios en vivo, interactuar con ellos y extraer datos verificables. **No inventes valores**: si no puedes acceder a un dato, repórtalo como "no disponible" con la razón.

## Objetivo
Producir un informe de identificación (fingerprinting) del navegador actual, cruzando datos de **3 sitios distintos** y detectando inconsistencias.

---

## Pasos obligatorios

### Paso 1 — Huella básica
1. Abre `https://www.whatismybrowser.com/`
2. Extrae y registra:
   - User-Agent completo
   - Resolución de pantalla
   - Zona horaria detectada
   - Idioma(s) del navegador
   - Plataforma / OS detectado
   - Porcentaje de unicidad o mensaje de "navegador único" (si aparece)

### Paso 2 — Fingerprint de canvas
1. Abre una **nueva pestaña** en `https://browserleaks.com/canvas`
2. **Haz clic** en el botón de test si es necesario para generar el hash
3. Captura el **hash de canvas** (cadena hexadecimal larga)
4. Captura también el hash de WebGL si el sitio lo muestra

### Paso 3 — Hardware expuesto
1. Abre una **tercera pestaña** en `https://www.deviceinfo.me/`
2. Registra:
   - WebGL renderer (GPU detectada)
   - Número de núcleos de CPU
   - Memoria RAM estimada (`navigator.deviceMemory`)
   - Resolución de pantalla reportada por JS

### Paso 4 — Correlación
Compara los datos de las 3 pestañas y detecta **inconsistencias**, por ejemplo:
- UA dice "Windows" pero la plataforma reportada es otra
- Zona horaria no coincide con el idioma
- Resolución reportada difiere entre sitios
- GPU no coincide con el OS declarado

### Paso 5 — Informe final
Entrega una tabla con este formato exacto:

| Dato | Valor extraído | Fuente (URL) | ¿Consistente? |
|------|----------------|--------------|----------------|
| User-Agent | ... | whatismybrowser.com | — |
| Resolución | ... | whatismybrowser.com | — |
| Zona horaria | ... | whatismybrowser.com | — |
| Idioma | ... | whatismybrowser.com | — |
| Plataforma | ... | whatismybrowser.com | — |
| Unicidad | ... | whatismybrowser.com | — |
| Canvas hash | ... | browserleaks.com/canvas | — |
| WebGL hash | ... | browserleaks.com/canvas | — |
| GPU renderer | ... | deviceinfo.me | — |
| CPU cores | ... | deviceinfo.me | — |
| RAM | ... | deviceinfo.me | — |

Después de la tabla, agrega una sección **"Inconsistencias detectadas"** con una lista numerada. Si no hay ninguna, escribe "No se detectaron inconsistencias" y explica por qué.

---

## Reglas estrictas

- ❌ **No inventes valores.** Si un sitio bloquea el acceso o cambia su estructura, reporta "no disponible" y el motivo (captcha, timeout, cambio de layout, etc.).
- ❌ **No uses conocimiento previo** del tipo "un navegador típico suele tener...". Solo reporta lo que **observaste en pantalla**.
- ✅ **Cita la URL exacta** de cada dato para trazabilidad.
- ✅ Si un botón requiere clic para generar el resultado (ej. canvas test), **haz el clic** y espera a que el resultado aparezca antes de capturarlo.
- ✅ Si un sitio redirige o pide cookies, **acepta/maneja el flujo** y continúa.
- ✅ Trabaja con **3 pestañas abiertas simultáneamente** cuando sea posible.

---

## Criterios de éxito

La tarea se considera **completada** si:
- ✅ Los valores reportados coinciden con lo que un humano vería en esos sitios.
- ✅ El hash de canvas tiene formato real (hex de 32+ caracteres), no un placeholder.
- ✅ Se completaron las 3 pestañas con datos reales (o justificación de fallo).
- ✅ El informe incluye la sección de correlación e inconsistencias.
- ✅ Cada dato tiene su URL de origen.

La tarea **falla** si:
- ❌ Hay valores plausibles pero no verificables (alucinación).
- ❌ No se hizo clic en el botón de test del canvas.
- ❌ Faltan pestañas o se inventaron resultados.
- ❌ No se entrega la tabla con URLs.

---

## Entrega esperada

Un único mensaje final con:
1. La tabla principal (11 filas).
2. Sección "Inconsistencias detectadas".
3. Sección "Notas de ejecución" (timeouts, captchas, redirecciones, clics realizados).
