# Modelo de datos

## Escena y entidades

| Tipo | Datos y restricciones |
| --- | --- |
| `Scene` | ID de escena no vacío, nombre de 1–120 caracteres, hasta 100 cargas y 100 sondas, cámara, configuración y clave opcional de experiencia. El ID se conserva al editar y cambia al crear una copia. |
| `Charge` | ID no vacío y único en la escena, etiqueta de 1–80 caracteres, carga finita en C y posición finita en m. Cero representa una carga nula. Solo las fuentes no nulas deben tener coordenadas distintas entre sí. |
| `Probe` | ID único entre cargas y sondas, etiqueta y posición con las mismas restricciones. Puede compartir coordenadas con cualquier entidad y carece de carga. |
| `Camera` | Centro físico finito y escala entre 10⁻⁹ y 10¹² px/m. Las operaciones de vista validan las extensiones que pueden representar. `Viewport` exige ancho y alto entre 1 y 1 000 000 píxeles. |
| `DisplaySettings` | Máscara de capas, unidad de presentación, dimensiones de retículas, semillas por fuente, escalas, límites de potencial, niveles de contorno y preferencias de cuadrícula. |
| `Reading<T>` | Estado y valor opcional. `Valid` y `Zero` llevan valor. `Undefined` y `OutOfRange` llevan `null`. Las lecturas y las capas se derivan de la escena. |

Los nombres y etiquetas requieren al menos un carácter no blanco y excluyen caracteres de control y pares sustitutos de Unicode incompletos. `experimentKey` admite `null` o 1–64 letras minúsculas ASCII, dígitos y guiones. Las instantáneas de edición, selección, herramienta e historial viven en memoria. [Scene.cs](src/Electrostatics.Core/Domain/Scenes/Scene.cs) · [DisplaySettings.cs](src/Electrostatics.Core/Domain/Scenes/DisplaySettings.cs).

## JSON de escena, versión 1

El formato usa un objeto UTF-8 de hasta 2 MiB, con nombres de propiedades exactos y todos los campos presentes. `experimentKey` puede ser `null`. Se admite BOM UTF-8. Se rechazan claves repetidas o desconocidas, campos ausentes, tipos incorrectos, anidamiento mayor que 24 y números no finitos o que se redondean de un valor no nulo a cero. Una versión entera incompatible genera `UnsupportedVersion`. Los textos se conservan como datos.

| Campo | Regla |
| --- | --- |
| `schemaVersion` | Entero 1. |
| `id`, `name`, `experimentKey` | Identidad y metadatos de escena. |
| `units` | Objeto literal con `position: "m"`, `charge: "C"`, `cameraScale: "px/m"`, `field: "N/C"`, `potential: "V"` y `force: "N"`. |
| `charges[]` | Objetos con `id`, `label`, `coulombs` y `position` con `x` e `y`. |
| `probes[]` | Objetos con `id`, `label` y `position` con `x` e `y`. |
| `camera` | `center` con `x` e `y`, y `pixelsPerMeter`. |
| `display.enabledLayers` | Máscara de bits. Cuadrícula 1, ejes 2, campo 4, líneas 8, equipotenciales 16, mapa 32 y fuerzas 64. El valor 0 desactiva todas las capas. |
| `display.chargeUnit` | `C`, `mC`, `μC` o `nC`. La carga guardada conserva el valor en C. |
| `display.vectorColumns`, `vectorRows`, `potentialColumns`, `potentialRows` | Enteros de 2 a 257. |
| `display.seedsPerCharge` | Entero de 1 a 32. |
| `display.fieldScale`, `forceScale` | Referencias positivas y finitas, en N/C y N respectivamente. |
| `display.potentialMin`, `potentialMax`, `contourLevels` | Límites cromáticos finitos, el primero negativo y el segundo positivo, y hasta 64 niveles finitos únicos en V. |
| `display.snapToGrid`, `gridTargetPixels` | Booleano y objetivo de separación de 20–250 píxeles. |

El siguiente JSON contiene una fuente y una sonda.

```json
{
  "schemaVersion": 1,
  "id": "5fa8465b-564c-46d7-9b49-cf1a0bb475c1",
  "name": "Carga y sonda",
  "units": {
    "position": "m", "charge": "C", "cameraScale": "px/m",
    "field": "N/C", "potential": "V", "force": "N"
  },
  "charges": [
    {
      "id": "7821fea6-6ef8-4320-af27-6958876c1cc7", "label": "Fuente +",
      "coulombs": 0.000001, "position": { "x": 0, "y": 0 }
    }
  ],
  "probes": [
    {
      "id": "96b4cfa5-54e5-49f8-9c70-44491b591721", "label": "A 1 m",
      "position": { "x": 1, "y": 0 }
    }
  ],
  "camera": { "center": { "x": 0, "y": 0 }, "pixelsPerMeter": 100 },
  "display": {
    "enabledLayers": 7,
    "chargeUnit": "μC",
    "vectorColumns": 20,
    "vectorRows": 20,
    "potentialColumns": 65,
    "potentialRows": 65,
    "seedsPerCharge": 8,
    "fieldScale": 10000,
    "forceScale": 0.01,
    "potentialMin": -20000,
    "potentialMax": 20000,
    "contourLevels": [-10000, -5000, 0, 5000, 10000],
    "snapToGrid": false,
    "gridTargetPixels": 70
  },
  "experimentKey": null
}
```

`Decode` recupera la identidad del archivo. `ImportCopyAsync` copia esa escena con una identidad nueva y confirma solo si la revisión activa coincide con la del inicio de la lectura. El esquema se define en [SceneData.cs](src/Electrostatics.Application/Exchange/SceneData.cs) y [SceneJson.cs](src/Electrostatics.Application/Exchange/SceneJson.cs).

## Biblioteca y CSV

La biblioteca guarda un documento independiente del JSON de intercambio, con `schemaVersion: 1`, `saved` como arreglo de escenas de identidad única y `recovery` como escena o `null`. El límite del documento completo es 32 MiB. La cuota efectiva de LocalStorage puede ser menor. Se conservan bytes y datos previos si la lectura detecta una biblioteca corrupta o incompatible. [SceneLibrary.cs](src/Electrostatics.Application/Persistence/SceneLibrary.cs).

El CSV usa UTF-8, coma, terminación CRLF y cultura invariante. Sus encabezados incluyen `x_m`, `y_m`, `ex_N_per_C`, `ey_N_per_C`, `e_N_per_C`, `direction_rad` y `potential_V`. Cada componente tiene su propia columna de estado, al igual que magnitud, dirección y potencial. Una lectura sin valor deja su celda numérica vacía. Las etiquetas se entrecomillan y los prefijos interpretables como fórmulas en hojas de cálculo reciben un apóstrofo. [ProbeCsv.cs](src/Electrostatics.Application/Exchange/ProbeCsv.cs).
