# Guía de integración

## Ciclo de vida

`Electrostatics.App` registra `IWorkspaceStore`, `SceneLibrary` y `LabWorkspace` en el contenedor de Blazor. `LabWorkspace` crea un `SceneEditor` y consulta `ReadRecoveryAsync` antes de suscribirse al autoguardado. La pantalla deja elegir la recuperación o comenzar una escena vacía. En otro anfitrión, conserva `SceneAutosave` durante la sesión y libéralo con `await DisposeAsync()`. Borrar los datos del sitio puede eliminar la biblioteca y la recuperación.

```csharp
using Electrostatics.Application.Persistence;
using Electrostatics.Application.Scenes;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Physics;
using Electrostatics.Core.Units;

static async Task EditExample(SceneLibrary library, CancellationToken token)
{
    var recovery = await library.ReadRecoveryAsync(token);
    // Este ejemplo elige recuperar el borrador cuando existe.
    var editor = new SceneEditor(recovery ?? Scene.Create("Práctica"));
    await using var autosave = new SceneAutosave(editor, library);
    var charge = editor.AddCharge("Fuente +", 1, ChargeUnit.Microcoulomb, new(-1, 0));
    var probe = editor.AddProbe("Sonda A", new(1, 0));

    var draft = editor.BeginEdit(charge);
    draft.Move(new(-0.5, 0));
    if (!draft.Commit())
        throw new InvalidOperationException("La escena cambió durante la edición.");

    var snapshot = editor.Snapshot;
    var reading = new ElectrostaticSystem(snapshot.Scene).MeasureProbe(probe);
    if (reading.Measurement.Total.Potential.Value is double volts)
        Console.WriteLine($"{volts:G6} V");

    await library.SaveAsync(snapshot.Scene, token);
    var status = await autosave.WaitForIdleAsync(token);
    if (status.Error is not null)
        Console.WriteLine(status.Error.Message);
}
```

## Estado, edición y cámara

| Contrato | Entrada y salida |
| --- | --- |
| `new SceneEditor(Scene initial)`, `SceneSnapshot Snapshot`, `event Action<SceneSnapshot>? Changed` | Instantánea inmutable y revisión. El evento se invoca sincrónicamente tras publicar la revisión. Los suscriptores deben retornar con rapidez. |
| `Guid AddCharge(string label, double magnitude, ChargeUnit unit, Vector2D position)`, `Guid AddProbe(string label, Vector2D position)` | Generan ID. Las posiciones entran en metros. |
| `void EditCharge(Guid id, string label, double magnitude, ChargeUnit unit, Vector2D position)`, `void EditProbe(Guid id, string label, Vector2D position)`, `void Move(Guid id, Vector2D position)` | Ediciones inmediatas. Para cambiar solo la unidad visible, llama a `SetDisplay`. |
| `EntityDraft BeginEdit(Guid id)` | `Preview`, `Move(Vector2D)`, `EditCharge(string, double, ChargeUnit, Vector2D)` y `EditProbe(string, Vector2D)` permiten mostrar candidatos. `Commit()` confirma una acción si su revisión sigue vigente. `Cancel()` descarta el borrador. |
| `Guid Duplicate(Guid id, Vector2D position)`, `void Delete(Guid id)`, `bool ClearEntities(bool confirmed)` | El duplicado requiere una posición explícita. Vaciar la escena requiere confirmación del usuario. |
| `ImmutableArray<SceneEntity> ListEntities()`, `void Select(Guid? id)`, `void Locate(Guid id)`, `void Frame(Viewport viewport, double padding = 32)` | La lista devuelve tipo, etiqueta, ID, coordenadas y carga opcional. Localizar centra y selecciona. |
| `void Pan(Vector2D pixelDelta, Viewport viewport)`, `void ZoomAt(double factor, Vector2D anchor, Viewport viewport)`, `void RestoreOrigin()` | Los argumentos de entrada representan píxeles. La navegación actualiza la escena y conserva el historial de edición. `Camera.ToWorld` devuelve metros. `ResolvePointer` aplica ajuste a cuadrícula cuando está activo. |
| `void Navigate(Camera camera)` | Confirma una cámara calculada con `Camera.Pan` y `Camera.ZoomAt` como una sola revisión sin historial de edición. El anfitrión puede validar el encuadre con `VisibleBounds`. |
| `bool Undo()`, `bool Redo()`, `void Open(Scene scene)`, `void Replace(Scene scene)`, `bool TryReplace(SceneSnapshot expected, Scene scene)` | `Open` inicia otro historial. Las sustituciones son acciones reversibles. `TryReplace` devuelve `false` si la instantánea vigente cambió. |
| `void Rename(string name)`, `void SetDisplay(DisplaySettings display)`, `void SetTool(SceneTool tool)` | Herramientas de selección, carga, sonda, panorámica y eliminación. La herramienta y la selección son transitorias. |

Un `SceneValidationException` expone el parámetro en `ParamName` y el mensaje en español. Las entidades inexistentes causan `KeyNotFoundException`. Operar un borrador ya cerrado causa `InvalidOperationException`. Una edición inválida conserva el estado y el historial. [SceneEditor.cs](src/Electrostatics.Application/Scenes/SceneEditor.cs) · [EntityDraft.cs](src/Electrostatics.Application/Scenes/EntityDraft.cs) · [Camera.cs](src/Electrostatics.Core/Domain/Scenes/Camera.cs).

## Lecturas y representación

| Método de `ElectrostaticSystem` | Resultado |
| --- | --- |
| `FieldSample SampleAt(Vector2D position)` | Campo resultante y potencial directo en el punto SI. |
| `PointMeasurement Measure(Vector2D position)`, `ProbeMeasurement MeasureProbe(Guid id)` | Lectura total más una contribución por carga. La segunda forma incluye la sonda. |
| `ImmutableArray<ProbeMeasurement> MeasureProbes(CancellationToken cancellationToken = default)` | Lote de sondas en orden de escena. |
| `ForceAnalysis AnalyzeForce(Guid id)` | Vector resultante, norma, dirección y contribuciones de las otras cargas en N. |
| `EnergyAnalysis AnalyzeEnergy(CancellationToken cancellationToken = default)` | Total y pares en J. |

Usa `Reading<T>.State` antes de formatear `Value`. Lee `VectorReading.X` e `Y` por separado en el inspector. `Components` ofrece el vector completo cuando ambas componentes tienen valor. En caso singular, presenta el aviso y omite el gráfico de la magnitud afectada. Un campo nulo conserva cero en las componentes y la magnitud, con ángulo ausente.

```csharp
using Electrostatics.Application.Layers;
using Electrostatics.Application.Scenes;
using Electrostatics.Core.Domain.Scenes;

static LayerBatch? SampleLatest(SceneEditor editor, Viewport view, Guid? chargeId, CancellationToken token)
{
    var id = Guid.NewGuid();
    var request = new LayerRequest(id, editor.Snapshot, view, chargeId);
    var batch = LayerSampler.Generate(request, token);
    return batch.Matches(editor.Snapshot, id) ? batch : null;
}
```

Si la UI mantiene solicitudes solapadas, compara con el ID de su última solicitud y cancela la anterior. Envía `ForceTargetId` cuando hay una carga seleccionada. Un ID de sonda o inexistente genera `KeyNotFoundException` si se solicita la capa de fuerzas. `RequestedLayers` limita el trabajo a la intersección con las capas activadas. Blazor ejecuta el lote en un worker y usa una generación de transporte porque cruza el límite de referencia de `LayerBatch.Matches`. [Contrato y ciclo de vida del lienzo](docs/JS_INTEROP.md).

La salida incluye metadatos para leyendas y para el pie PNG. Las referencias de flecha indican la magnitud que corresponde a una longitud visual. Usa `Grid.SpacingMeters` para las marcas de la retícula, `Potential.Scale.Normalize` para mapear valores a la paleta y `Potential.Grid.IsCellExcluded` para omitir celdas. Para líneas `AgainstField`, invierte el sentido de los indicadores sin cambiar el orden de los puntos. Conserva la orientación Y física al proyectar. [LayerSampler.cs](src/Electrostatics.Application/Layers/LayerSampler.cs) · [Readings.cs](src/Electrostatics.Core/Physics/Readings.cs).

## Archivos, recuperación y actividades

| Contrato | Resultado o error |
| --- | --- |
| `byte[] SceneJson.Encode(Scene scene)`, `Scene SceneJson.Decode(ReadOnlyMemory<byte> utf8)` | JSON UTF-8 versionado. `SceneFormatException.Error` distingue archivo grande, JSON/esquema inválido, versión incompatible y datos inválidos. `Parameter` identifica el campo cuando se puede localizar. |
| `Task<Scene> SceneJson.ReadAsync(Stream source, CancellationToken cancellationToken = default)`, `Task<bool> SceneJson.ImportCopyAsync(SceneEditor editor, Stream source, CancellationToken cancellationToken = default)` | Lee hasta el límite, acepta flujos sin búsqueda y deja el flujo abierto. La importación devuelve `false` ante una edición concurrente. Puede propagar errores de E/S o cancelación. |
| `byte[] ProbeCsv.Encode(Scene scene, CancellationToken cancellationToken = default)` | CSV de sondas, con datos SI, unidades y estados por magnitud. |
| `SceneLibrary.ListAsync`, `OpenAsync(Guid id, …)`, `SaveAsync(Scene scene, …)`, `RenameAsync(Guid id, string name, …)`, `DeleteAsync(Guid id, bool confirmed, …)` | Operaciones asíncronas de biblioteca. `DeleteAsync` devuelve `false` sin confirmación. Si se borra una escena activa, cambia de escena para evitar que una edición posterior vuelva a generar su recuperación. |
| `SceneLibrary.ReadRecoveryAsync`, `SaveRecoveryAsync(Scene scene, …)`, `DiscardRecoveryAsync` | Gestionan el borrador global de recuperación. La biblioteca devuelve `WorkspaceStorageException` con una causa tipada que puede indicar almacenamiento inaccesible, cuota agotada, corrupción, contención o error de E/S. |
| `SceneAutosave.Status`, `WaitForIdleAsync`, `SaveNowAsync` | Lee el estado o espera el próximo estado terminal. `SaveNowAsync` encola también la revisión inicial o una revisión fallida. Se conserva la última revisión válida en memoria aunque falle el guardado. |
| `ExperimentCatalog.All`, `Get(string key)`, `OpenCopy(string key)`, `Reset(SceneEditor editor)`, `CreatePackage(string key, Scene? scene = null)`, `ToolGuide` | Catálogo, copias, recuperación de la plantilla y paquete de dos archivos. `Reset` conserva el ID activo y requiere una clave reconocida. Se registran los resultados guardados solo con una operación explícita de la biblioteca. |

Si el usuario renombra la escena activa, aplica el nombre al editor y guarda su nueva instantánea para que el siguiente autoguardado use el mismo nombre. Al borrar una recuperación a petición del usuario, espera el trabajo pendiente de autoguardado antes de descartarla. [SceneLibrary.cs](src/Electrostatics.Application/Persistence/SceneLibrary.cs) · [SceneAutosave.cs](src/Electrostatics.Application/Persistence/SceneAutosave.cs) · [ExperimentCatalog.cs](src/Electrostatics.Application/Experiments/ExperimentCatalog.cs).
