# Integración con Google Maps

## Qué hace

Permite que Wichi consulte ubicaciones, trace rutas y obtenga información de lugares usando la API de Google Maps y Places.

## Requisitos

- Una cuenta de Google Cloud Console
- Una API Key con las APIs de **Maps** y **Places** activadas

## Cómo configurarlo

1. Ve a [console.cloud.google.com/apis/credentials](https://console.cloud.google.com/apis/credentials)
2. Crea un proyecto o selecciona uno existente
3. Pulsa **Create credentials** → **API key**
4. Copia la clave generada (empieza por `AIza…`)
5. Ve a [console.cloud.google.com/apis/library](https://console.cloud.google.com/apis/library)
6. Busca y activa **Maps JavaScript API** y **Places API**
7. Abre **Wichi para PC** o **Wichi Móvil**
8. Ve a **Ajustes → Integraciones**
9. Busca la tarjeta **Google Maps** y pulsa **Configurar**
10. Escribe tu API Key y pulsa **Guardar Google Maps**

## Qué puedes hacer

- Consultar ubicaciones y direcciones desde Wichi
- Trazar rutas entre puntos
- Obtener información de negocios y lugares cercanos
- Integrar datos geográficos en tus consultas de IA

## Seguridad

- La API Key se guarda cifrada en el servidor Wichi
- Se recomienda restringir la clave a tu dirección IP en Google Cloud Console
- Puedes regenerar la clave en cualquier momento
