# Arquitectura del frontend

`Electrostatics.App` es la aplicación estática Blazor WebAssembly Standalone de la solución. Al iniciar presenta una copia del dipolo del catálogo y selecciona la sonda del punto medio. Si existe una recuperación, pide confirmación antes de abrirla. La página `Home` compone la interfaz y coordina los comandos de archivo, los diálogos, la ayuda y el ciclo PWA.

| Componente | Responsabilidad y dependencias |
|---|---|
| `LabShell`, `SceneToolbar`, `ToolRail`, `StatusBar` | Distribución adaptativa, acciones de escena, comandos de herramienta e historial, escala, coordenadas y estados de conexión y guardado. |
| `EntityExplorer` y `LayerPanel` | Lista, búsqueda y localización mediante `SceneEditor`. Los cambios de capas pasan por `DisplaySettings` y se incluyen en el historial y el JSON. |
| `PropertyInspector`, `EntityProperties`, `MeasurementTable` | Edición transaccional, formateo SI y lecturas directas de `ElectrostaticSystem`. Se conservan los estados por componente, las contribuciones, la fuerza total y la energía por pares. |
| `CanvasViewport`, `ScientificLegend`, `CanvasSampling` | Envían revisiones y ajustes al lienzo, transforman eventos en comandos C# y presentan la escala de los lotes científicos. Las integraciones numéricas ejecutan `LayerSampler` en un Web Worker con el mismo runtime y ensamblados. |
| `LabDialog`, `SavedScenesModal`, `ExperimentLibraryModal`, `ActivityInstructions`, `HelpGuideModal` | Confirmación, recuperación, biblioteca local, copias didácticas y guías. Los diálogos nativos gestionan la modalidad y retienen el foco. |
| `LabWorkspace` | Coordina el editor, el borrador de arrastre, la biblioteca y el autoguardado. Conserva la última escena válida ante errores y muestra estados recuperables. |

## Estado y datos

- `SceneEditor.Snapshot` posee la única escena activa. Se guarda un objeto inmutable con identificador, cámara, ajustes, cargas y sondas. La selección, la herramienta, el signo de creación, el filtro y los paneles abiertos son estado transitorio de la interfaz.
- El inspector captura un `EntityDraft` al editar un campo. Aplicar valida las coordenadas y el valor SI con el dominio. Cancelar restaura los campos. Cambiar la unidad del campo conserva el valor en coulombs. El arrastre usa un borrador validado con previsualización de marcadores y confirma una acción al soltar.
- El navegador dibuja copias derivadas del editor. El worker recibe una instantánea JSON para cálculo de solo lectura. La cámara válida, el redondeo, la fuerza, el potencial, la malla y las invariantes físicas se resuelven en C#. Cada resultado gráfico lleva una generación que se compara antes de rasterizar.
- La biblioteca guarda escenas con `SceneLibrary` y recuperación con `SceneAutosave`. Se mantiene la clave y el contrato existentes de `BrowserWorkspaceStore`. El tema, los anchos de panel y los ajustes personales de dibujo usan preferencias locales. Escalas físicas de referencia, activación de capas, resolución y niveles se guardan en la escena. El autoguardado de 150 ms conserva el último estado que completó la escritura. Guardar de forma explícita añade o actualiza la escena en la biblioteca.
- Importar valida hasta 2 MiB con `SceneJson.ReadAsync`, pide confirmación sobre el contenido validado, asigna una nueva identidad y usa `TryReplace` con la revisión original. JSON, CSV y las guías se generan en C#. El PNG se compone con el lienzo y un pie de escena, escala y leyenda.

## Distribución

El service worker de Release precarga el inventario del SDK con integridad por recurso y ruta relativa a su ámbito. Los recursos de desarrollo se sirven desde la red. La interfaz anuncia caché lista tras el mensaje del worker. Una actualización pendiente espera hasta que el usuario la acepte y termine el guardado de recuperación. La ayuda identifica la versión del ensamblado y describe la instalación opcional.

El flujo de GitHub Pages empaqueta `wwwroot` y publica bajo la ruta del repositorio por ejecución manual. Para validar localmente, sirve la salida de `dotnet publish` en una ruta terminada en `/` y comprueba el estado del worker. [Interoperabilidad](JS_INTEROP.md) · [Instrucciones de ejecución](../README.md) · [Flujos de GitHub Pages](https://docs.github.com/en/pages/getting-started-with-github-pages/using-custom-workflows-with-github-pages).
