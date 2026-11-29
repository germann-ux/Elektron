# ADR 0003 · Edición transaccional y revisiones

## Contexto

La aplicación debe conservar el último estado válido, contar un arrastre como una operación y descartar representaciones obsoletas.

## Alternativas

Se consideró mutar objetos compartidos, registrar comandos inversos en cada edición o guardar instantáneas inmutables.

## Decisión y justificación

El editor publica instantáneas validadas. El historial conserva hasta 100 estados editables y la revisión identifica cada publicación. Un borrador se confirma si su instantánea inicial sigue vigente. Un lote lleva identidad de solicitud e instantánea.

## Consecuencias

El historial comparte datos inmutables y usa memoria proporcional al historial y a las colecciones creadas. Las operaciones de cámara comunes se conservan al deshacer una edición. Las sustituciones que cambian la cámara, como reiniciar una experiencia, incluyen la cámara en el historial. Los gestos y la cadencia de representación se integrarán con la futura UI.

[Editor](../../src/Electrostatics.Application/Scenes/SceneEditor.cs) · [Lotes](../../src/Electrostatics.Application/Layers/LayerSampler.cs).
