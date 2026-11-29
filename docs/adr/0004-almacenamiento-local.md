# ADR 0004 · Biblioteca local con sustitución condicional

## Contexto

Una escena guardada y una recuperación tienen propósitos distintos. La concurrencia o un error de cuota deben conservar los datos previos.

## Alternativas

Se consideró guardar cada escena con una clave independiente, usar IndexedDB o almacenar toda la biblioteca como un documento versionado en LocalStorage.

## Decisión y justificación

Se usa una sola actualización condicional para catálogo y recuperación. LocalStorage aplica la operación bajo Web Locks. El adaptador de archivo usa un bloqueo de escritura y sustituye el destino mediante un archivo temporal en el mismo directorio. Ambos permiten comparar el contenido leído con el contenido actual antes de confirmar.

## Consecuencias

Renombrar o borrar una escena y su recuperación coincidente se confirma conjuntamente. Cada escritura reserializa el documento, con límite de 32 MiB y sujeto a la cuota del adaptador. Un navegador sin Web Locks o permisos de almacenamiento comunica el problema. Dos sesiones comparten el último borrador de recuperación escrito.

[Puerto](../../src/Electrostatics.Application/Persistence/IWorkspaceStore.cs) · [Biblioteca](../../src/Electrostatics.Application/Persistence/SceneLibrary.cs) · [Especificación Web Locks](https://www.w3.org/TR/web-locks/).
