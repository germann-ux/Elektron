# Interoperabilidad JavaScript

Blazor carga módulos ES mediante rutas relativas. Los objetos devueltos por `attach` implementan métodos de instancia. La proyección Canvas usa píxeles CSS, con un búfer de hasta tres veces la densidad de píxel. Las coordenadas de dominio son metros con +Y hacia arriba.

## Interfaz de Canvas

| Dirección | Método y datos | Efecto |
|---|---|---|
| JS → C# | `Resize(width, height)` | Cambia el tamaño visible en píxeles CSS y solicita lotes nuevos. |
| JS → C# | `Pointer(x?, y?)` | Actualiza coordenadas físicas y la marca de ajuste si procede. Un par nulo indica que el puntero salió. |
| JS → C# | `Tap(id?, x, y)` | Resuelve selección, creación o eliminación según la herramienta activa. |
| JS → C# | `Drag(id, x, y, phase)` | `preview` valida un borrador, `commit` confirma una revisión y `cancel` lo descarta. |
| JS → C# | `Navigate(dx, dy, factor, x, y)` | Aplica desplazamiento y zoom anclado en un comando, sin una entrada de historial. |
| C# → JS | `setFrame(frame, invalidate, forceChanged)` | Envía revisión, selección, cámara y marcadores. Invalida capas afectadas por las fuentes o ajustes y retira fuerzas de otra selección. |
| C# → JS | `setSampling(epoch)`, `sample(epoch, revision, width, height, target, groups, sceneJson)` | Marca la generación vigente y solicita grupos sobre el mismo encuadre. Devuelve avisos de muestreo. |
| C# → JS | `preview(markers?)`, `setSnap(point?)` | Envía superposiciones transitorias. |
| C# → JS | `setPresentation(settings)` | Aplica escala lineal/logarítmica, opacidad y visibilidad de aportes y de componentes de fuerza. El cambio redibuja los datos disponibles. |
| C# → JS | `exportPng(name, sceneName, legend, scaleLabel, scalePixels, showGradient)` | Compone el área visible y un pie científico y descarga un PNG local. |

`CanvasFrame` contiene `revision`, `selectedId`, `camera.center`, `camera.scale` y marcadores con `id`, `label`, `position`, signo y estado singular. El signo es nulo para una sonda. Los grupos de `CanvasLayers` incluyen marcas de cuadrícula y ejes, flechas con dirección en radianes y magnitud, polilíneas con sentido, segmentos equipotenciales etiquetados en V, potencial normalizado entre −1 y +1 y la máscara de celdas excluidas. Un valor nulo omite la magnitud no representable. La marca de campo nulo carece de flecha.

## Programación y ciclo de vida

- `canvas-viewport.js` agrupa movimiento, rueda y gesto por `requestAnimationFrame` y serializa callbacks C#. Captura el puntero activo, conserva el desplazamiento inicial del marcador y cancela el arrastre cuando aparece un segundo puntero. La pulsación de creación se confirma al soltar, con exclusión de gestos multitáctiles.
- `sampling-worker.js` inicia el mismo runtime de .NET 10 desde la URL con huella que genera el SDK. `CanvasSampling.Sample` expone un adaptador `JSExport` a `LayerSampler`. El worker programa grupos de retícula/campo/fuerza, potencial/contornos y líneas. La interfaz demora 55 ms el trabajo durante navegación y descarta resultados de generaciones obsoletas. El worker puede abandonar una solicitud entre grupos. En caso de fallo de inicio, C# usa el mismo adaptador por grupos en el hilo principal. [Interop de .NET WebAssembly](https://learn.microsoft.com/en-us/aspnet/core/client-side/dotnet-interop/?view=aspnetcore-10.0).
- La vista usa la proyección de la última representación durante la navegación hasta recibir los nuevos lotes. El arrastre muestra marcadores provisionales y difiere la actualización científica a la confirmación. Las capas afectadas por una edición se invalidan al confirmar el cambio. Las lecturas del inspector y el CSV se calculan directamente en C#.
- `ResizeObserver` notifica el tamaño. `MutationObserver` actualiza la paleta al cambiar de tema. `dispose` cancela el marco y las suscripciones, desconecta los observadores, termina el worker y libera las referencias de interop.

## Almacenamiento y PWA

`workspace-storage.js` conserva las operaciones `read()` y `tryWrite(expected, value)`. El adaptador C# interpreta los resultados `ok`, `conflict`, `quota`, `unavailable` y `error`. El módulo usa el ámbito de la aplicación como parte de su clave y ejecuta la comparación y escritura bajo Web Locks.

`browser-ui.js` envía `BrowserStatus` y `Shortcut` a Blazor y administra tema, tamaños de panel, preferencias de rasterización, diálogos, Blob y eventos del service worker. El worker publicado confirma `offline-status` mediante `MessageChannel` y recibe `activate` después de que C# haya confirmado el guardado. Solo la página que solicitó la actualización recarga al cambiar el controlador. [Distribución PWA de Blazor](https://learn.microsoft.com/en-us/aspnet/core/blazor/progressive-web-app/?view=aspnetcore-10.0).
