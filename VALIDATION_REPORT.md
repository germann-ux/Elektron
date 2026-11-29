# Informe de validación del backend

## Alcance y entorno

Validación del 29 de noviembre de 2026 sobre el SRS 1.0 y el esquema de escena 1. Se usó una copia aislada de las fuentes, sin `bin` ni `obj`, a partir del repositorio base `84b5fac` con los cambios de esta entrega. El entorno local fue Windows x64 10.0.26300, Intel Core i5-11400H, SDK .NET 10.0.401, runtime .NET 10.0.12 y xUnit 2.9.3 con adaptador VSTest 3.1.4.

```powershell
dotnet restore Electrostatics.sln
dotnet build Electrostatics.sln --configuration Release --no-restore --nologo
dotnet test Electrostatics.sln --configuration Release --no-build --nologo --logger 'trx;LogFileName=backend.trx' --results-directory TestResults
dotnet publish src/Electrostatics.App/Electrostatics.App.csproj --configuration Release --no-restore --nologo
node tests/browser/workspace-storage-smoke.mjs 'C:\Program Files\Google\Chrome\Application\chrome.exe'
node tests/browser/workspace-storage-smoke.mjs 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
```

| Verificación | Resultado observado |
| --- | --- |
| Restauración y compilación Release | 5 proyectos compilados, 0 advertencias y 0 errores. Incluye la salida Blazor WebAssembly. |
| xUnit Release | 46 ejecutadas, 46 aprobadas, 0 fallidas y 0 omitidas. El comando genera `TestResults/backend.trx` con salidas numéricas. |
| Módulo LocalStorage | 9 comprobaciones aprobadas en Chrome 158.0.8127.37 y 9 en Edge 158.0.4370.45, con Node.js 24.15.0. |
| Artefacto Blazor local | Generación Release de la salida estática. El módulo LocalStorage aparece en `wwwroot/js` y en el manifiesto del service worker. El SDK generó la salida sin las optimizaciones opcionales de `wasm-tools`. |
| Documentación | 49 identificadores del SRS presentes en la matriz. Se compilaron y ejecutaron los ejemplos C# de la guía y se abrió el ejemplo JSON con `SceneJson`. |
| GitHub Actions | Flujo de compilación y pruebas configurado para Windows y Ubuntu. La evidencia de esta entrega corresponde a la ejecución local en Windows. |

## Resultados físicos VF-01 a VF-03

El límite aplicable a resultados no nulos es error relativo ≤ 10⁻⁹. Para cancelaciones se admite error absoluto ≤ 10⁻⁸ en la unidad SI de la lectura. Los valores esperados de la tabla son los del SRS, incluida su aproximación a 2 m. [Pruebas físicas](tests/Electrostatics.Tests/Physics/ElectrostaticSystemTests.cs).

| Caso y magnitud | Esperado | Observado | Error |
| --- | ---: | ---: | ---: |
| VF-01 · Eₓ a 1 m, N/C | 8987.5517923 | 8987.551792299999 | 2.024 × 10⁻¹⁶ rel. |
| VF-01 · Eₓ a 2 m, N/C | 2246.8879481 | 2246.8879480749997 | 1.113 × 10⁻¹¹ rel. |
| VF-01 · Eᵧ a 1 m y a 2 m, N/C | 0 | 0 en ambos | 0 abs. |
| VF-02 · Eₓ y Eᵧ en el punto medio, mismo signo, N/C | 0 | 0 en ambos | 0 abs. |
| VF-02 · V en el punto medio, mismo signo, V | 17975.1035846 | 17975.103584599998 | 2.024 × 10⁻¹⁶ rel. |
| VF-02 · V en el punto medio, dipolo, V | 0 | 0 | 0 abs. |
| VF-02 · Magnitud del campo del dipolo, N/C | 17975.1035846 | 17975.103584599998 | 2.024 × 10⁻¹⁶ rel. |
| VF-03 · Fuerzas en X a 1 m, N | −0.0089875517923 y +0.0089875517923 | −0.0089875517923 y +0.0089875517923 | 0 rel. |
| VF-03 · Energía, J | 0.0089875517923 | 0.0089875517923 | 0 rel. |
| VF-03 · Sonda en una fuente activa | Indefinida | `Undefined` con valor ausente | Coincide |

También se verificaron contribuciones individuales, cargas nulas, fuerzas atractivas, identidad de pares, direcciones, recuperación de resultados en presencia de desbordamiento intermedio y estados de subdesbordamiento. El mayor error relativo de los valores de aceptación de la tabla fue 1.113 × 10⁻¹¹.

## Edición, capas e intercambio

| Caso | Procedimiento y observación |
| --- | --- |
| VF-04 | Creación de tres signos, selección, cambio de signo, duplicación y eliminación de ambos tipos de entidad. Un arrastre confirmó una sola revisión. Una edición inválida y un borrador cancelado conservaron el estado. Se verificó el ancla de zoom a 10⁻¹⁰ m y la invariancia de las medidas al cambiar cámara y unidades visibles. |
| VF-05 · Contornos | Carga aislada de +1 μC y nivel de radio analítico 1.13 m. El error radial medio pasó de 0.011652127899449725 m con 13 × 13 nodos a 0.0001261749766891305 m con 101 × 101. El segundo error fue inferior al límite de prueba de 3 × 10⁻⁴ m. El máximo producto escalar absoluto de tangente y campo unitarios fue 0.01854268627206107, por debajo de 0.025. Se verificaron el contorno cero del dipolo, la conexión en silla y la exclusión de fuentes entre nodos. |
| VF-05 · Líneas | Sentido de semillas de signos opuestos, detención en frontera, radio de fuente, campo nulo y presupuesto. Para la semilla (−1.2, 1.5) m en el dipolo, el error del extremo respecto a la referencia con paso máximo 0.005 m pasó de 0.000126369001376192 m a 0.00003212324230617014 m al reducir el paso máximo de 0.35 a 0.04 m y la tolerancia de 10⁻³ a 10⁻⁷ m. El límite del caso refinado fue 0.003 m. |
| VF-05 · Lotes | Se comprobaron activación independiente de capas, dimensiones, escalas, detección de resultados obsoletos y cancelación. Una medición local del lote de 400 vectores con 10 cargas en .NET de escritorio tomó 3.430 ms tras una ejecución de calentamiento. |
| VF-06 · Actividades | Se verificaron cinco plantillas con objetivos, predicciones, instrucciones y preguntas, sus relaciones físicas, exportación de escena y guía, copias editables y reinicio después de reabrir una escena desde disco. |
| VF-06 · JSON y CSV | Se verificó el ciclo JSON y su codificación idéntica después de recargar. Se rechazaron archivos incompatibles, malformados o fuera de límite con el editor y la biblioteca intactos. Una edición concurrente prevaleció sobre una importación pendiente. El CSV conservó unidades, coordenadas, precisión de exportación, etiquetas y estados independientes para cada componente. |
| VF-06 · Almacenamiento | La integración xUnit usó archivos reales en directorios temporales. Se comprobó guardar, abrir, renombrar, eliminar, recuperar, informar un fallo, reintentar y conservar las actualizaciones de escritores concurrentes. La prueba del módulo del navegador comprobó lectura inicial, escritura, recarga, comparación obsoleta, escritura concurrente, cuota y bloqueo de acceso en un origen opaco. |

[Edición y cámara](tests/Electrostatics.Tests/Application/SceneEditorTests.cs) · [Métodos numéricos](tests/Electrostatics.Tests/Physics/NumericsTests.cs) · [Lotes y actividades](tests/Electrostatics.Tests/Application/LayerAndExperimentTests.cs) · [Intercambio](tests/Electrostatics.Tests/Integration/ExchangeTests.cs) · [Almacenamiento local](tests/Electrostatics.Tests/Integration/WorkspaceTests.cs) · [Prueba del módulo web](tests/browser/workspace-storage-smoke.mjs).

## Aceptación pendiente del producto

VF-01 a VF-03 quedan verificados en el núcleo. VF-04, VF-05 y VF-06 quedan verificados para las operaciones del backend que figuran en la matriz. La prueba del módulo LocalStorage ejerce JavaScript y APIs reales del navegador. La activación mediante el adaptador C# y la recuperación desde controles Blazor se validarán al conectar la UI.

VF-07 requiere el producto publicado, un dispositivo móvil documentado, la matriz de navegadores y sistemas, pruebas de accesibilidad y teclado, primera carga HTTPS, funcionamiento tras desconexión y actualización de la PWA. Los objetivos de 30 FPS y ≤ 1 s corresponden a ese entorno completo. La generación del PNG requiere componer el área visible, el nombre, la escala y la leyenda en la futura interfaz.

[Estado de cada RF, RNF y VF](TRACEABILITY.md).
