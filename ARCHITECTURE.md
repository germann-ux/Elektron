# Arquitectura del laboratorio

La escena validada y sus lecturas son propiedad de C#. Las bibliotecas apuntan a `net10.0`. El anfitrión WebAssembly compone los componentes Razor, el lienzo, el worker de muestreo y el adaptador de navegador. [Program.cs](src/Electrostatics.App/Program.cs).

```mermaid
graph TD
    App["Electrostatics.App"] --> Application["Electrostatics.Application"]
    App --> Core["Electrostatics.Core"]
    Infrastructure["Electrostatics.Infrastructure"] --> Application
    Application --> Core
    Tests["Electrostatics.Tests"] --> Core
    Tests --> Application
    Tests --> Infrastructure
    App --> Storage["LocalStorage por módulo ES"]
    App --> Canvas["Canvas 2D y Pointer Events"]
    App --> Worker["Web Worker con runtime .NET"]
    Worker --> Application
    Infrastructure --> File["Archivo local"]
```

| Capa | Componentes y contratos |
| --- | --- |
| Dominio y ciencia | `Scene` reúne entidades inmutables con SI, cámara y configuración. `ElectrostaticSystem` evalúa una escena en cualquier punto. `FieldGrids`, `FieldLines` y `Equipotentials` producen datos físicos y geometría. |
| Aplicación | `SceneEditor` valida comandos y publica `SceneSnapshot`; `EntityDraft` agrupa ediciones. `LayerSampler` produce lotes. `ExperimentCatalog` conserva plantillas y guías. `SceneJson` y `ProbeCsv` convierten escenas y lecturas en formatos de intercambio. |
| Persistencia | `SceneLibrary` serializa la biblioteca y la recuperación. `SceneAutosave` observa el editor. `IWorkspaceStore` exige lectura y sustitución condicional atómica. Los adaptadores `BrowserWorkspaceStore` y `FileWorkspaceStore` implementan el mismo contrato. |

## Flujos

1. **Edición.** Un comando construye una escena validada dentro del editor. Si cambia, se publica una revisión monotónica. Un borrador conserva su propia escena provisional y su revisión inicial. El editor rechaza confirmaciones de borradores que partan de otra revisión.
2. **Medición y capas.** Las sondas usan sus coordenadas directamente. Las capas generan mallas y curvas en metros para los límites de la cámara. La UI intercambia generaciones de muestreo con el worker y descarta las anteriores antes de dibujar. Los consumidores C# que comparten la misma referencia de instantánea pueden usar `LayerBatch.Matches`.
3. **Persistencia.** Guardar almacena una copia en el catálogo. El autoguardado combina revisiones pendientes en intervalos de 150 ms y escribe una recuperación independiente. La biblioteca vuelve a leer y combina cambios si otra escritura gana, con hasta ocho intentos. La recuperación inicial se lee antes de decidir qué escena abrir. Dos sesiones que escriben recuperación comparten un único borrador por biblioteca y prevalece la última escritura completada.
4. **Intercambio.** La importación analiza y valida el documento antes de editar. Una importación exitosa crea otro ID de escena y se incorpora como un cambio reversible. La exportación de CSV vuelve a calcular las sondas de la revisión elegida.
5. **Experiencias.** El catálogo provee plantillas inmutables identificadas por clave. Abrir crea una escena con nueva identidad. Reiniciar restaura la plantilla en el editor y conserva las copias guardadas.

## Integración web

`BrowserWorkspaceStore` carga [workspace-storage.js](src/Electrostatics.App/wwwroot/js/workspace-storage.js) mediante la interoperabilidad de Blazor. El módulo usa una clave de LocalStorage por ruta base. La comparación y escritura se ejecutan bajo un bloqueo exclusivo de Web Locks entre contextos cooperantes del mismo origen. Las escrituras requieren almacenamiento habilitado y Web Locks disponible en un contexto seguro. [Especificación Web Locks](https://www.w3.org/TR/web-locks/).

`LayerSampler.Generate` es síncrono y consulta periódicamente el token. Blazor solicita subconjuntos de capas desde un Web Worker con el runtime y los ensamblados de la aplicación. El worker recibe una instantánea temporal de solo lectura. Canvas compone los resultados y la cadencia gráfica mediante `requestAnimationFrame`. El editor permanece en el hilo de Blazor y aplica sus propios comandos de navegación y edición.

[Arquitectura de componentes](docs/FRONTEND_ARCHITECTURE.md) · [Interoperabilidad](docs/JS_INTEROP.md) · [Contratos de integración](INTEGRATION_GUIDE.md) · [Evidencia](VALIDATION_REPORT.md) · [Decisiones](docs/adr).
