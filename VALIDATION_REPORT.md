# Informe de validación del laboratorio

## Alcance y entorno

Validación del 29 de noviembre de 2026 sobre el SRS 1.0 y el esquema de escena 1. Se repitieron las pruebas del motor y del backend con la integración Blazor sobre el commit base `76ab714`. El entorno fue Windows 11 x64 10.0.26300, Intel Core i5-11400H, SDK .NET 10.0.401, runtime .NET 10.0.12 y xUnit 2.9.3 con adaptador VSTest 3.1.4. Para la verificación de navegador se publicaron las versiones locales 1.0.0 y 1.0.1, con archivos estáticos bajo `/lab/`.

```powershell
dotnet restore Electrostatics.sln
dotnet build Electrostatics.sln --configuration Release --no-restore --nologo
dotnet test Electrostatics.sln --configuration Release --no-build --nologo --logger 'trx;LogFileName=frontend-regression.trx' --results-directory TestResults
dotnet publish src/Electrostatics.App -c Release -o artifacts/lab
dotnet publish src/Electrostatics.App -c Release -p:Version=1.0.1 -o artifacts/lab-update
node tests/browser/workspace-storage-smoke.mjs 'C:\Program Files\Google\Chrome\Application\chrome.exe'
node tests/browser/workspace-storage-smoke.mjs 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
python tests/browser/laboratory.py artifacts/lab/wwwroot --update artifacts/lab-update/wwwroot --browser chrome --evidence TestResults/browser
```

| Verificación | Resultado observado |
| --- | --- |
| Restauración y compilación Release | 5 proyectos compilados desde una copia sin `bin` ni `obj`, 0 advertencias y 0 errores. |
| xUnit Release | 47 ejecutadas, 47 aprobadas, 0 fallidas y 0 omitidas. Incluye la prueba nueva de panorámica y zoom combinados en una sola revisión. |
| Módulo LocalStorage | 9 comprobaciones aprobadas en Chrome 158.0.8127.37 y 9 en Edge 158.0.4370.45, con Node.js 24.15.0. |
| Artefacto Blazor local | Generación Release de dos versiones estáticas. El SDK usó la publicación estándar dotnet WebAssembly del entorno, sin la carga opcional `wasm-tools`. |
| Documentación | 49 identificadores del SRS en la matriz. La documentación del frontend registra la correspondencia, arquitectura, tokens e interop. |
| GitHub Actions | Flujo de compilación y pruebas con WebAssembly, más flujo manual de GitHub Pages. La ejecución registrada corresponde a Windows local. |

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

## Pruebas del artefacto web

La suite `laboratory.py` usó Playwright Python 1.64.1. Chrome 158.0.8127.37 ejecutó el flujo completo sobre HTTPS de loopback con certificado temporal de prueba. Edge 158.0.4370.45, Firefox 157.0 y WebKit 27.2 ejecutaron arranque, cálculo del dipolo, worker C#, caché y recuperación bajo un origen de loopback seguro. WebKit corresponde al motor de Playwright en Windows.

| Caso | Entrada y resultado observado |
| --- | --- |
| VF-01, VF-02 y VF-03 en pantalla | Carga aislada de +1 μC con lecturas mostradas de 8987,552 N/C y 2246,888 N/C. Punto medio del dipolo con 17975,1 N/C y 0 V. Sonda sobre una fuente activa con aviso y CSV `Undefined` sin valor. Se consultaron la fuerza y la energía en las tablas. |
| VF-04 | Ratón y teclado para crear, editar, arrastrar, cancelar, duplicar, borrar, deshacer y rehacer. Una colisión exacta y una entrada subrepresentable se rechazaron, y el cambio a nC conservó `1e-6 C` al exportar. En Chrome con emulación táctil, un pellizco cambió la cámara conservando la cantidad de entidades y un toque posterior creó la carga. |
| VF-05 | Se comparó el raster de las siete capas al conmutarlas. El paso de 20 × 20 a 23 × 20 actualizó la leyenda y la lectura del dipolo permaneció igual. También se comprobó el cambio de escala de flechas. |
| VF-06 | Se abrieron copias didácticas, se descargó una guía, se reinició una actividad y se guardó, abrió, renombró y borró una escena de biblioteca. Se importó una copia JSON equivalente salvo el ID. Se rechazaron una versión incompatible y un archivo superior a 2 MiB. Se leyó el CSV y se inspeccionó un PNG de 816 × 939 px con área visible, nombre, leyenda y regla en metros. |
| RNF-04 y RNF-10 | Tras instalar la caché se cortó la red y se recargó. El laboratorio recuperó la escena y permitió editar, consultar ayuda, calcular y exportar. La publicación local 1.0.1 generó un aviso sobre 1.0.0. Guardar y actualizar recuperó la escena editada sin red. |
| RNF-05 y RNF-06 | Capturas claro y oscuro en 1440 × 900, 1024 × 768, 768 × 1024, 390 × 844 y 360 × 800 CSS px. Se verificaron ausencia de desbordamiento, reglas de acoplamiento, objetivos de 44 px en la barra superior y herramientas móviles, foco de edición, Escape en diálogos, tablas y 22 pares de contraste. |
| RNF-07 | El contexto de navegador registró solicitudes web a un único origen durante el flujo, incluida la actualización. Fuentes, iconos, runtime y worker se sirvieron con el artefacto. |
| RNF-02, medición de escritorio | ASUS TUF Gaming F17 FX706HF, i5-11400H, 32 GiB, Windows 11, Chrome 158 y viewport táctil emulado de 360 × 800 CSS px, DPR 2. Con 10 cargas, 400 flechas y las siete capas activadas, la ejecución final registró 91,1 FPS de Canvas durante 1,8 s de rueda programada y 744 ms desde soltar una carga hasta rasterizar todas las capas de la nueva generación. La ejecución anterior registró 81,7 FPS y 855 ms. |

El script admite `--tls-cert`, `--tls-key`, `--check-performance` y `--evidence`. La evidencia local de esta ejecución se generó en `TestResults/browser` con diez capturas de interfaz y el PNG exportado. [Suite de navegador](tests/browser/laboratory.py) · [Comandos de publicación](README.md).

## Aceptación pendiente del producto

Falta confirmar VF-07 con el sitio público en HTTPS, el enlace y QR finales, Safari real y dispositivos físicos Android e iOS. La cifra de rendimiento corresponde al equipo de escritorio y deja pendiente RNF-02 en el dispositivo móvil de referencia. Quedan también pendientes la instalación nativa en esos equipos y la comprobación integral con tecnología de asistencia. GitHub Pages dispone de un flujo de publicación manual y el repositorio no tenía Pages habilitado durante esta validación.

[Estado de cada RF, RNF y VF](TRACEABILITY.md).
