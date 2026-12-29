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
│   ├── variables.css       # Colores, tipografía, espaciado, breakpoints
│   ├── reset.css           # Reset y estilos base
│   ├── layout.css          # Contenedores, grid, tarjetas, utilidades
│   ├── components.css      # Navbar, botones, hero, tarjetas, arquitectura
│   ├── animations.css      # Keyframes, clases de animación al scroll
│   ├── home.css            # Estilos específicos de inicio
│   ├── features.css        # Estilos específicos de funcionalidades
│   ├── download.css        # Estilos específicos de descarga
│   └── architecture.css    # Estilos específicos de arquitectura
├── js/
│   ├── main.js             # Navegación, menú móvil, cursor, scroll
│   ├── animations.js       # Intersection Observer para animaciones
│   └── download.js         # Contadores animados y simulación de descarga
└── assets/                 # Imágenes, iconos y recursos estáticos (vacío, usar SVGs inline)
```

## Paleta de colores (marca Wichi)

| Token | Valor | Uso |
|-------|-------|-----|
| `--wichi-green` | `#00FF88` | Color principal, botones primarios, acentos |
| `--wichi-cyan` | `#00D4FF` | Color secundario, degradados |
| `--bg-dark` | `#0B0C0F` | Fondo principal |
| `--bg-surface` | `#171A1F` | Superficies de tarjetas |
| `--text-primary` | `#E6E8EB` | Texto principal |

## Cómo usar

1. Abre cualquiera de los archivos `.html` en un navegador moderno.
2. No requiere servidor web (es estático puro).
3. Los archivos CSS y JS se cargan mediante rutas relativas (`css/...`, `js/...`).

## Características del sitio

- **Diseño responsivo**: se adapta a móvil, tablet y escritorio.
- **Animaciones CSS**: elementos que aparecen al hacer scroll (Intersection Observer), efectos hover, botones con brillo, blobs de colores animados.
- **Cursor personalizado**: punto y anillo que siguen al ratón en escritorio.
- **Contadores animados**: números que se cuentan al hacer scroll.
- **Simulación de descarga**: botones con progreso animado en la página de descargas.
- **Tema oscuro**: optimizado para entornos de desarrollo y uso nocturno.

## Tecnologías

- HTML5 semántico
- CSS3 (variables custom, grid, flexbox, animaciones keyframes)
- JavaScript vanilla (sin dependencias externas)
- Fuentes: Inter y JetBrains Mono (vía Google Fonts)

## Próximas mejoras sugeridas

- Añadir íconos SVG en lugar de emojis para mayor profesionalismo.
- Implementar modo claro/oscuro con toggle.
- Añadir blog o sección de novedades (changelog).
- Formulario de contacto funcional con backend ligero.
