---
name: enviar-apk-por-whatsapp
description: "«Envíamelo al celular» = mandar el APK por WhatsApp al chat de Diego consigo mismo (@velandia57391, con la @); receta que funciona en WhatsApp de escritorio."
metadata:
  node_type: memory
  type: feedback
  originSessionId: cacfa91b-c2ef-4001-a0c5-2c744fcfca80
  modified: 2026-11-18T02:56:04.348Z
---

Cuando Diego pida enviarle el APK (la app se llama **Wichi** desde la 0.5.7) a su celular, mandarlo por **WhatsApp** al chat «@velandia57391 (Tú)» (su propio número; el @ va incluido). Autorizó este envío de forma permanente para ese destino; mostrar archivo y destinatario en el resumen.

**Why:** Enlace Móvil no sirvió (su ventana «Send to» queda fuera de computer-use) y el selector de archivos de WhatsApp tampoco se ve (17-nov-2026).

**How to apply:**
1. `request_access` de «WhatsApp» y de `msedgewebview2.exe` (si no, la ventana sale en blanco); hacer clic en la ventana.
2. PowerShell: `Set-Clipboard -Path '<ruta del apk>'`; clic en el cuadro de mensaje del chat y Ctrl+V; sale la vista previa del archivo; pulsar el botón verde de enviar.
3. `file_upload` de Chrome no sirve: tope de 10 MB y el APK pesa ~13 MB.

APK general: `D:\Wichi\apks-para-repartir\AI-Mobile.apk`; el de Diego (su servidor puesto): `D:\Wichi\equipo\apks\AI-Mobile-diego.apk`.
