# Prompt de implementación — Interfaz del Laboratorio Virtual de Electrostática

**Referencia normativa:** SRS v1.0, 28 de noviembre de 2026.  
**Alcance:** interfaz completa del producto; no MVP ni prototipo.  
**Tecnología:** Blazor WebAssembly Standalone (.NET 10), Razor, CSS, Canvas 2D y módulos JavaScript ES.

## 1. Encargo

Implementa la interfaz completa siguiendo el SRS adjunto. Construye una aplicación científica que combine la precisión de un instrumento de ingeniería con la facilidad de uso de un laboratorio educativo. El lienzo es el protagonista; la interfaz debe facilitar la experimentación, no competir con ella.

Adopta un lenguaje visual **afilado, sobrio, de alto contraste y alta densidad controlada**: superficies planas, líneas de separación precisas, iconografía geométrica, alineaciones estrictas y tipografía diferenciada por función. Evita la estética de dashboard administrativo, las tarjetas flotantes innecesarias, el glassmorphism, los degradados decorativos, las esquinas redondeadas y las sombras ornamentales.

## 2. Identidad tipográfica

Utiliza estas familias, alojadas localmente en WOFF2, con sus licencias y caracteres del español. No dependas de Google Fonts ni de otros CDN en ejecución.

| Función | Familia | Peso | Tamaño / interlineado | Aplicación |
|---|---|---:|---|---|
| Títulos | Space Grotesk | 600–700 | 24/30 px | Identidad, títulos de vistas y experimentos |
| Subtítulos | IBM Plex Sans | 600 | 14/20 px | Secciones, paneles y grupos de controles |
| Texto | Inter | 400–500 | 13/20 px | Etiquetas, controles, explicaciones |
| Resaltado técnico | IBM Plex Mono | 500–600 | 13/20 px | Mediciones, coordenadas, magnitudes, unidades y atajos |
| Texto auxiliar | Inter | 400–500 | 12/16 px | Ayuda contextual, estado y leyendas |

- Usa cifras tabulares en valores que cambian dinámicamente; alinea magnitudes a la derecha cuando formen columnas.
- Reserva los pesos 600–700 para jerarquía y énfasis; evita usar color como único recurso de resaltado.
- Los encabezados de grupos pueden usar mayúsculas y espaciado de letras de 0.06em, sin extenderlo a párrafos.
- Mantén símbolos físicos legibles (μ, ε, Δ, −, ×, subíndices); utiliza una fuente de respaldo con cobertura matemática cuando sea necesario. En fórmulas, conserva estructura y semántica matemática, no las reduzcas a texto decorativo.

## 3. Sistema de tokens

Implementa variables CSS semánticas centralizadas. Los componentes consumen estos tokens, no colores arbitrarios. Tema claro por defecto según preferencia del sistema; permite seleccionar claro, oscuro o automático y persistir la elección.

```css
:root {
  color-scheme: light;

  /* Tipografía */
  --font-title: 'Space Grotesk', system-ui, sans-serif;
  --font-heading: 'IBM Plex Sans', system-ui, sans-serif;
  --font-body: 'Inter', system-ui, sans-serif;
  --font-mono: 'IBM Plex Mono', ui-monospace, monospace;
  --text-xs: 12px;
  --text-sm: 13px;
  --text-md: 14px;
  --text-lg: 18px;
  --text-xl: 24px;
  --text-xxl: 32px;

  /* Geometría y ritmo */
  --space-1: 4px;
  --space-2: 8px;
  --space-3: 12px;
  --space-4: 16px;
  --space-5: 20px;
  --space-6: 24px;
  --space-8: 32px;
  --radius: 0px;
  --radius-control: 2px;
  --border-width: 1px;
  --icon-size: 18px;
  --icon-stroke: 1.75px;
  --control-height: 36px;
  --touch-target: 44px;
  --topbar-height: 52px;
  --toolbar-width: 48px;
  --left-panel-width: 248px;
  --right-panel-width: 320px;
  --statusbar-height: 32px;
  --motion-fast: 100ms;
  --motion-normal: 160ms;

  /* Superficies y contraste */
  --bg: #F4F6F8;
  --surface: #FFFFFF;
  --surface-raised: #E9EDF2;
  --canvas: #FAFBFC;
  --text: #101820;
  --text-secondary: #475569;
  --text-muted: #526174;
  --border: #A3AFBE;
  --border-strong: #64748B;
  --hover: #E2E8F0;
  --selected: #DBEAFE;
  --accent: #1746BA;
  --accent-hover: #10358E;
  --on-accent: #FFFFFF;
  --focus: #1746BA;
  --success: #166534;
  --warning: #92400E;
  --danger: #B91C1C;
  --disabled-bg: #E5E7EB;
  --disabled-text: #526174;

  /* Semántica científica */
  --charge-positive: #B91C1C;
  --charge-negative: #1D4ED8;
  --charge-neutral: #475569;
  --charge-on: #FFFFFF;
  --probe: #6D28D9;
  --field-vector: #0F766E;
  --field-line: #0F766E;
  --equipotential: #6D28D9;
  --force-resultant: #92400E;
  --force-component: #64748B;
  --potential-negative: #1D4ED8;
  --potential-zero: #F8FAFC;
  --potential-positive: #B91C1C;
  --grid-minor: #E2E8F0;
  --grid-major: #B6C2D0;
  --axis: #475569;
  --selection-ring: #101820;
}

[data-theme='dark'] {
  color-scheme: dark;
  --bg: #0B1017;
  --surface: #111923;
  --surface-raised: #192432;
  --canvas: #0D141D;
  --text: #F1F5F9;
  --text-secondary: #C2CDD9;
  --text-muted: #A4B2C2;
  --border: #46566A;
  --border-strong: #8494A8;
  --hover: #233247;
  --selected: #203B61;
  --accent: #8BB8FF;
  --accent-hover: #B1D0FF;
  --on-accent: #0B1017;
  --focus: #8BB8FF;
  --success: #86EFAC;
  --warning: #FCD34D;
  --danger: #FCA5A5;
  --disabled-bg: #202B38;
  --disabled-text: #A4B2C2;

  --charge-positive: #F87171;
  --charge-negative: #60A5FA;
  --charge-neutral: #A4B2C2;
  --charge-on: #0B1017;
  --probe: #C4B5FD;
  --field-vector: #5EEAD4;
  --field-line: #5EEAD4;
  --equipotential: #C4B5FD;
  --force-resultant: #FCD34D;
  --force-component: #A4B2C2;
  --potential-negative: #60A5FA;
  --potential-zero: #0D141D;
  --potential-positive: #F87171;
  --grid-minor: #1C2938;
  --grid-major: #34465B;
  --axis: #A4B2C2;
  --selection-ring: #F1F5F9;
}

@media (pointer: coarse) {
  :root { --control-height: 44px; }
}
@media (prefers-reduced-motion: reduce) {
  :root { --motion-fast: 0ms; --motion-normal: 0ms; }
}
```

El modo automático debe resolver el atributo `data-theme` con `prefers-color-scheme` y reaccionar a sus cambios. Utiliza los tokens científicos también en Canvas, resolviendo sus valores CSS al cambiar de tema. Mantén separación entre colores de interacción y colores físicos mediante forma, etiquetas y contexto.

## 4. Composición del espacio de trabajo

```text
┌──────────────────────────────────────────────────────────────────────┐
│ Laboratorio / Escena       Archivo · Experimentos · Exportar · Ayuda │
├────┬────────────────┬───────────────────────────────┬────────────────┤
│ T  │ ENTIDADES      │                               │ INSPECTOR      │
│ O  │ Cargas         │                               │ Propiedades    │
│ O  │ Sondas         │         LIENZO CARTESIANO      │ Mediciones     │
│ L  │                │                               │ Contribuciones │
│ S  │ CAPAS          │                               │ Fuerza / Energía│
│    │ Escala / malla │        Leyenda y navegación    │                │
├────┴────────────────┴───────────────────────────────┴────────────────┤
│ Coordenadas · Escala · Entidades · Avisos · Guardado · Conexión       │
└──────────────────────────────────────────────────────────────────────┘
```

- **Barra superior (52 px):** nombre editable de escena, nueva/abrir/guardar, biblioteca de experimentos, importación/exportación JSON/PNG/CSV, ayuda, preferencias y estado de actualización PWA.
- **Herramientas (48 px de ancho):** selección, cargas +/−/0, sonda, navegación, eliminar, deshacer y rehacer. Iconos lineales de 18 px con nombre accesible, tooltip y estado activo persistente. Usa una sola familia de iconos, preferentemente Lucide, empaquetada localmente.
- **Explorador (248 px):** lista de cargas y sondas, selección sincronizada, búsqueda/localización, duplicación y eliminación. Capas con interruptores, densidad y escalas cuando correspondan. Panel plegable y redimensionable entre 200 y 360 px.
- **Lienzo:** ocupa el espacio restante. Cuadrícula adaptativa, origen, ejes, zoom anclado, pan, ajuste a cuadrícula, encuadre y escala física. Navegación y leyenda compactas, sin ocultar entidades ni lecturas. Marcadores de carga de 28 px de diámetro nominal, independientes del zoom; sondas con forma de rombo o retícula. Amplía el área de interacción táctil sin alterar su representación.
- **Inspector (320 px):** panel contextual con edición de etiqueta, signo, carga y unidad, X/Y; resultados de sonda (Ex, Ey, |E|, dirección, V), contribuciones, fuerzas y energía por pares/total según contexto. Redimensionable entre 280 y 440 px. Sin selección, presenta resumen del sistema e instrucciones breves.
- **Estado (32 px):** coordenadas del puntero, escala, recuentos, estado de guardado/conexión y avisos. Mantén los avisos críticos visibles, no únicamente en notificaciones transitorias.

Usa CSS Grid para la estructura y Flexbox para controles internos. No implementes un dashboard de tarjetas. En escritorio, la página no debe desplazarse: solo los paneles que lo necesiten tendrán scroll independiente.

## 5. Adaptación y componentes

| Ancho del viewport | Composición |
|---|---|
| ≥ 1280 px | Ambos paneles laterales, herramientas verticales y lienzo central. |
| 900–1279 px | Inspector lateral; explorador izquierdo plegado por defecto. |
| 600–899 px | Explorador e inspector como paneles bajo demanda; maximizar el lienzo. |
| 360–599 px | Barra superior compacta, herramientas inferiores e inspector/explorador como hojas inferiores desplegables. |

En móvil, conserva las acciones completas mediante menús agrupados, no ocultes capacidades. Respeta las áreas seguras del dispositivo, los objetivos táctiles de 44 × 44 px y la ausencia de desbordamiento horizontal desde 360 CSS px. Las hojas inferiores no deben interceptar los gestos del lienzo cuando estén cerradas.

Construye componentes reutilizables: `AppShell`, `SceneToolbar`, `ToolRail`, `EntityExplorer`, `LayerPanel`, `CanvasViewport`, `PropertyInspector`, `MeasurementTable`, `ScientificLegend`, `StatusBar`, `ExperimentLibrary`, `NumericUnitInput` y diálogos de archivo/confirmación.

Estados obligatorios: normal, hover, activo, seleccionado, foco visible (contorno de 2 px con separación de 2 px), deshabilitado, error, procesamiento, vacío y recuperación. Utiliza campos numéricos con unidad explícita y validación próxima al control. No borres el último estado válido por una entrada incorrecta. Incluye atajos con alternativas táctiles y de teclado; no interceptes los atajos cuando el usuario edite un campo de texto.

## 6. Gramática de visualización científica

| Elemento | Convención visual |
|---|---|
| Carga positiva / negativa / nula | Círculo con signo +, − o 0, etiqueta e identificación inequívoca. |
| Sonda | Marcador violeta con retícula o rombo, distinto de una fuente. |
| Campo vectorial | Flechas verde azulado; escala y densidad declaradas, sin dirección para campo nulo. |
| Líneas de campo | Curvas continuas con flechas de sentido; no trayectorias de partículas. |
| Equipotenciales | Contornos violetas discontinuos, etiquetas en V. |
| Potencial | Mapa divergente azul–neutro–rojo, cero identificable, límites y unidades en leyenda. |
| Fuerzas | Resultante ámbar; contribuciones individuales discontinuas, etiquetadas y diferenciadas. |
| Selección | Anillo de alto contraste, separado del signo y color físico de la carga. |
| Singularidad | Marcador de advertencia y lectura «Indefinido»; no sustituir por cero o infinito ordinario. |

No dependas exclusivamente del color. Si se superponen capas, utiliza patrones, contornos contrastantes, opacidad configurable y leyendas; permite consultar cada representación de manera independiente. La cuadrícula menor puede ser tenue, pero ejes, marcas principales, etiquetas y controles deben conservar legibilidad. La escala cromática del potencial nunca debe modificar los resultados del motor.

## 7. Implementación y aceptación

- Revisa la estructura existente y conserva su arquitectura. C# mantiene autoridad sobre escena y física; JavaScript gestiona cámara, Pointer Events y rasterización Canvas 2D. No dupliques ecuaciones físicas en JS ni introduzcas resultados ficticios.
- Implementa todos los flujos de interfaz del SRS (RF-05–32), respetando también el modelo físico RF-01–04 y los requisitos no funcionales. No dejes botones inertes, pantallas vacías permanentes ni acciones simuladas.
- Aloja fuentes, iconos y recursos imprescindibles localmente y en la caché PWA; verifica persistencia y funcionamiento sin conexión tras la primera carga completa.
- Cumple WCAG 2.2 AA como objetivo de diseño: contraste mínimo de 4.5:1 en texto normal, 3:1 en texto grande y límites de controles/indicadores esenciales cuando corresponda. Verifica las combinaciones reales, incluyendo selección, superposiciones y ambos temas; los colores propuestos no sustituyen las pruebas.
- Valida escritorio y móvil mediante pruebas de navegador y capturas a 1440 × 900, 1024 × 768, 768 × 1024, 390 × 844 y 360 × 800 CSS px. Comprueba teclado, gestos, edición, capas, guardado, importación/exportación y estados de error. Respeta los objetivos de rendimiento del SRS (30 FPS en el escenario de referencia y actualización de capas en ≤ 1 s).
- Entrega código funcional, tokens centralizados, componentes documentados y evidencia de verificación. Reporta las limitaciones reales y no declares un requisito cumplido sin comprobarlo.

**Criterio visual final:** el producto debe parecer una estación de trabajo científica compacta y deliberadamente diseñada, con una identidad reconocible incluso sin logotipo.

---

**Decisiones de diseño propuestas:** las familias tipográficas, paletas, medidas, breakpoints, componentes, temas y organización de dos paneles son especificaciones nuevas de este prompt, no requisitos textuales del SRS. El nombre comercial y la licencia del producto siguen pendientes según el SRS. No se han ejecutado pruebas de interfaz ni de contraste sobre una implementación real.
