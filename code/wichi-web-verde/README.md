# Sitio web de Wichi

Este directorio contiene el sitio web oficial de Wichi, el ecosistema de IA personal autónomo.

## Estructura de archivos

```
web/
├── index.html              # Página de inicio
├── funcionalidades.html    # Detalle de funciones y capacidades
├── descarga.html           # Página de descargas por plataforma
├── arquitectura.html       # Diagrama de capas y puertos
├── contacto.html           # Contacto, FAQ y enlaces útiles
├── README.md               # Este archivo
├── css/
│   ├── variables.css       # Solo tokens: colores, tipografía fluida, espaciado, radios
│   ├── reset.css           # Reset, estilos base, foco visible, movimiento reducido
│   ├── layout.css          # Contenedores, grid, tarjetas, iconos, tablas con scroll, reveal
│   ├── components.css      # Navbar, botones, hero, tarjetas, arquitectura
│   ├── animations.css      # Keyframes, clases de animación al scroll
│   ├── home.css            # Estilos específicos de inicio
│   ├── features.css        # Estilos específicos de funcionalidades
│   ├── download.css        # Estilos específicos de descarga
│   ├── architecture.css    # Estilos específicos de arquitectura
│   └── contact.css         # Estilos específicos de contacto (FAQ y barra lateral)
├── js/
│   ├── main.js             # Navegación, menú móvil accesible, página activa, scroll
│   ├── animations.js       # Intersection Observer para animaciones
│   └── download.js         # Contadores animados y simulación de descarga (con aviso)
└── assets/                 # Logo de marca (PNG/SVG/JPG) y versión ligera logo-wichi-128.png
```

## Paleta de colores (verde bosque + esmeralda)

| Token | Valor | Uso | Contraste |
|-------|-------|-----|-----------|
| `--wichi-green` | `#3EE08F` | Acción principal, acentos, iconos | 11.1:1 sobre el fondo |
| `--wichi-green-dark` | `#22B873` | Extremo del degradado de botones | 7.4:1 con `--on-green` |
| `--wichi-mint` | `#A6F0CB` | Enlaces y detalles secundarios | 10.4:1 sobre tarjetas |
| `--on-green` | `#03140B` | Texto sobre botones verdes | 11.1:1 sobre `--wichi-green` |
| `--bg-dark` | `#06130D` | Fondo principal | — |
| `--bg-surface` | `#0F2619` | Tarjetas | — |
| `--text-primary` | `#EAF6EF` | Texto principal | 17.1:1 |
| `--text-secondary` | `#A8C3B3` | Texto de apoyo | 8.5:1 sobre tarjetas |
| `--text-muted` | `#86A394` | Notas y etiquetas | 5.9:1 sobre tarjetas |

## Cómo usar

1. Abre cualquiera de los archivos `.html` en un navegador moderno.
2. No requiere servidor web (es estático puro).
3. Los archivos CSS y JS se cargan mediante rutas relativas (`css/...`, `js/...`).

## Características del sitio

- **Diseño responsive**: móvil (≥320 px), tablet y escritorio; tipografía fluida con `clamp()`, rejillas que se adaptan sin saltos y tablas con scroll interno.
- **Accesibilidad**: foco visible, enlace «Saltar al contenido», menú móvil con `aria-expanded` y cierre con Esc, y respeto de `prefers-reduced-motion`.
- **Animación sobria**: entrada en cascada del título de inicio y aparición suave al hacer scroll (Intersection Observer).
- **Contadores animados** y **simulación de descarga** con barra de progreso y aviso no bloqueante.
- **Tema oscuro verde**, optimizado para uso prolongado.

## Tecnologías

- HTML5 semántico
- CSS3 (variables custom, grid, flexbox, animaciones keyframes)
- JavaScript vanilla (sin dependencias externas)
- Fuentes: Plus Jakarta Sans y JetBrains Mono (vía Google Fonts)

## Próximas mejoras sugeridas

- Añadir íconos SVG en lugar de emojis para mayor profesionalismo.
- Implementar modo claro/oscuro con toggle.
- Añadir blog o sección de novedades (changelog).
- Formulario de contacto funcional con backend ligero.
