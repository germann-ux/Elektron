# Migración del frontend

El SRS de `docs/requirements` fija los contratos y criterios de aceptación. El ZIP aporta la referencia visual y de interacción. El SRS y el prompt incluidos en el ZIP coinciden por SHA-256 con las copias del repositorio. El README, el entorno Gemini y la configuración de Vite del ZIP describen su prototipo.

## Matriz de correspondencia previa a la implementación

| Origen | Destino en Blazor | Contrato real | SRS | Tratamiento |
|---|---|---|---|---|
| `App.tsx`, `AppShell` | `Home`, `LabShell`, `LabWorkspace` | `SceneEditor`, `EntityDraft`, `SceneSnapshot` | RF-05–16, RF-29, §7 | Migrar composición y comandos. Sustituir estado, historial y recuperación React. |
| `SceneToolbar`, `StatusBar` | Barras superior e inferior | Editor, biblioteca, autoguardado y estado PWA | RF-12, RF-26–32, RNF-04, RNF-10 | Migrar menús, avisos y acciones. |
| `ToolRail` | `ToolRail` | `SceneTool`, historial y cámara | RF-05–16 | Migrar herramientas, accesos por teclado y disposición táctil. |
| `EntityExplorer` | `EntityExplorer` | `ListEntities`, `Select`, `Locate` | RF-07–08, RF-22 | Migrar grupos, búsqueda y acciones. |
| `LayerPanel` | `LayerPanel` | `DisplaySettings`, `LayerSampler` | RF-11, RF-14, RF-17–24 | Migrar capa por capa. Sustituir opciones internas del prototipo por resolución, escalas, semillas y niveles del dominio. |
| `CanvasViewport`, `coordinates.ts` | `CanvasViewport` y módulo de eventos | `Camera`, `Viewport`, `SceneEditor.ResolvePointer` | RF-04–06, RF-11–15, §7.2 | Reutilizar proyección gráfica, captura, umbral de arrastre y geometría de gesto. Resolver edición y cámara persistida en C#. |
| `renderer.ts`, `ScientificLegend` | Rasterizador Canvas y `ScientificLegend` | `LayerBatch`, `GridLayout`, escalas de `DisplaySettings` | RF-11, RF-14, RF-17–25, RF-31 | Reutilizar paleta CSS, flechas, marcadores, trazos y composición. Sustituir todo acceso a funciones físicas. |
| `PropertyInspector`, `NumericUnitInput`, `MeasurementTable` | Inspector, entrada SI y tablas Razor | `EntityDraft`, `ChargeUnits`, `ElectrostaticSystem`, `ReadingState` | RF-01–10, RF-16, RF-21–25 | Migrar edición transaccional, tablas y secciones. Representar estados del motor y ángulos en radianes. |
| `ExperimentLibraryModal`, `HelpGuideModal`, `core/experiments.ts` | Biblioteca didáctica, actividad y ayuda | `ExperimentCatalog`, `ActivityGuide`, `ActivityPackage` | RF-26–28 | Migrar interacción. Sustituir contenido y plantillas por el catálogo del repositorio. |
| `SavedScenesModal`, `ConfirmDialog`, `services/storage.ts` | Biblioteca local y diálogo accesible | `SceneLibrary`, `SceneAutosave`, `BrowserWorkspaceStore` | RF-13, RF-29, RF-32 | Migrar flujos. Sustituir claves y escrituras del prototipo por el contrato transaccional existente. |
| `services/export.ts`, `core/validation.ts` | Intercambio y captura del área visible | `SceneJson`, `ProbeCsv`, rasterizador | RF-09, RF-30–32, RNF-08 | Migrar descarga Blob y composición PNG. Usar versión, validación y límites del repositorio. |
| `core/physics.ts`, `constants.ts`, `types.ts`, `units.ts` | Core y Application existentes | Dominio inmutable y lectura tipada | RF-01–04, RF-17–25, RNF-01 | Descartar física TS, suavizados por tolerancia, umbrales arbitrarios y modelos duplicados. |
| `useTheme`, `usePWA`, `src/index.css`, iconos, `main.tsx`, configuración Vite | CSS local, recursos y módulo de ciclo PWA | Navegador y manifiesto de publicación del SDK | RNF-03–07, RNF-10 | Reutilizar tokens, tipografía, iconografía y marca. Sustituir Vite, Workbox, React y configuración Gemini. |

El JSON de intercambio es el contrato versionado del repositorio. El esquema del prototipo usa una estructura diferente aunque su contador también sea 1. La validación del repositorio decide qué documentos se aceptan.

## Decisiones aplicadas

- Se conserva el dipolo inicial usando una copia del catálogo C# y las cinco experiencias verificadas. La indicación de sonda singular y la tabla de lecturas distinguen cero, indefinición y rango numérico.
- Se adaptan la geometría, los estilos, los símbolos, los signos y la paleta del rasterizador de referencia. El componente usa resolución y escalas declaradas por `DisplaySettings`, con recorte solamente gráfico. Las referencias a epsilon, umbrales de cancelación, escala de cámara propia y muestreadores TS se omiten.
- El campo vectorial mantiene escalas lineal y logarítmica. Se conservan la opacidad del potencial y los controles de contribuciones y componentes de fuerza como preferencias de rasterización del navegador. La distribución de niveles de potencial escribe niveles numéricos explícitos en `DisplaySettings`, que conserva el esquema 1.
- Se reutilizan los recursos de marca del ZIP, las familias Fontsource y la iconografía Lucide empaquetada de manera local. CSS mantiene los cuatro rangos de la referencia. La fila de historial en 360 CSS px se mueve a una segunda línea para cumplir el objetivo táctil de 44 px.
- El muestreo usa un Web Worker con los ensamblados C# ya publicados. El cambio evita que los algoritmos pesados de rejilla y líneas se ejecuten en el bucle principal de Blazor en la ruta ordinaria. La interfaz descarta lotes obsoletos y ofrece un ajuste refinable mediante los controles del dominio.
- El manifiesto y el service worker usan el ámbito relativo del anfitrión. JSON, CSV, PNG y actividades se descargan localmente. La autorización para publicación pública y las pruebas sobre dispositivos físicos se registran como pendientes de aceptación. [Informe de validación](../VALIDATION_REPORT.md).
