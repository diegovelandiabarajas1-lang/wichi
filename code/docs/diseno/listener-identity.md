# Wichi Listener e Identity

## Qué hace
- **Listener:** con unos 4 s de habla dice si la voz es de un perfil conocido o de alguien nuevo.
- **Identity:** nombre, cómo tratarlo, intereses y voz. El modelo adapta el trato a quien habla.
- **La voz solo personaliza.** No concede permisos ni demuestra identidad: una grabación puede engañarla.

## Modos (Ajustes)
| Modo | Escucha quién habla | Pregunta por voces nuevas |
|---|---|---|
| Apagado (de fábrica) | No | No |
| Solo perfiles | No | No |
| Reconocer guardadas | Sí | No, y no guarda nada de ellas |
| Reconocer y ofrecer perfil | Sí | Sí, antes de responder, una sola vez |

Al pasar de «ofrecer» a un modo sin preguntas se muestra: «Si lo desactivas tendrás que preguntarle a las nuevas personas si lo aceptan. Si no lo haces recae sobre ti los datos y sus "propiedades".»

Crear un perfil con voz: primero el «sí» de esa persona, después 20 s de habla. Se puede borrar la voz o el perfil.

## Arquitectura
```
micrófono ─► captura (cada plataforma) ─► huella de voz (en el propio aparato, mismo modelo en todas)
                     │                              │
                     └─► texto (transcripción)      └─► Wichinion /api/voz  (perfiles cifrados)
                                  └───────── mensaje + hablante ─────────► instrucciones del modelo
```
- La huella se calcula en cada aparato, así Android funciona sin el PC.
- El audio no se guarda. Las huellas se guardan cifradas y no salen por la API salvo en `exportar`, para unir tus propios aparatos.
- Al vincular celular y PC: `GET /api/voz/exportar` en uno y `POST /api/voz/unir` en el otro, en ambos sentidos. Gana el cambio más reciente y los borrados se respetan.

## Estado por capas (2026-12-28, solo en local, sin publicar)
| Capa | Estado |
|---|---|
| Perfiles, reglas, consentimiento, unión y API (`motor/src/hablantes.js`) | Hecho y probado (6 pruebas) |
| Perfil en las instrucciones del modelo (`run.js`) | Hecho y probado |
| Motor de voz (`escritorio/src/Wichi.Voz`: sherpa-onnx, CAM++, VAD, Whisper base) | Hecho. 13/13 en audios de muestra limpios |
| App de PC: micrófono del chat, consentimiento, Ajustes → Voz y perfiles | Compila. **Pantallas y diálogos sin ver en marcha; micrófono real sin probar** |
| Prueba de punta a punta (voz real grabada → motor de voz → API) | 11/11 |
| Windows | Publicación `win-x64` incluye las librerías nativas |
| macOS | Publicación `osx-arm64`/`osx-x64` incluye las librerías; permiso de micrófono añadido en `armar_macos.py`. **Sin probar en un Mac; paquete sin rearmar** |
| Linux | Las librerías están disponibles; sin probar |
| Android (`Identidad.kt`), conectado al PC | Hecho. En emulador: huella igual a la del PC (parecido 1,0000), ajustes y grabación probados. **Sin probar con voz real en un teléfono** |
| Android sin PC (motor interno) | Sin voz: ese motor no tiene `/api/voz` |
| Perfiles compartidos PC-celular | Conectado, el celular usa los del PC; no hace falta unirlos. La unión solo haría falta si el celular tuviera voz sin PC |

## Límites de la primera versión
- Identifica **una persona por intervención**. No separa a dos que hablan a la vez.
- Una intervención con menos de 4 s de habla se envía sin reconocer a quién habla.
- La transcripción está fijada en español.
- Los umbrales de parecido (0,6 y margen 0,05) son provisionales: hay que calibrarlos con voces reales, ruido y televisión.
- Un Wichi en Docker con motor antiguo se reconstruye al encenderlo (no probado con Docker).

## Siguiente
1. Probar con micrófono real en el PC y en un teléfono.
2. Rearmar y probar en un Mac.
3. Decidir si el celular sin PC también tendrá voz (requiere perfiles propios y unión).

## Publicado en 0.5.83 (2026-12-28)
- Gestión de perfiles en tarjetas (PC y Android), nota por perfil en la base de conocimiento (carpeta `Identidades`), perfil elegible a mano y portada diseñada por IA.
- Paquetes de Windows, Linux, macOS y Android con la voz incluida. En Linux el motor de voz acierta 13/13 con grabaciones; sigue sin probarse micrófono real, Mac y la ventana en Linux.
- El CLI no tiene perfiles.
