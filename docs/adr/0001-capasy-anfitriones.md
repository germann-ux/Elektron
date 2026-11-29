# ADR 0001 · Capas y anfitriones

## Contexto

El SRS asigna el núcleo científico a `Core` y los servicios al ámbito de `App`. El backend debe ejecutarse y probarse en .NET sin arrancar Blazor.

## Alternativas

Los servicios podían compilar dentro del proyecto WASM, incorporarse a `Core` o extraerse a una biblioteca de aplicación consumida por el anfitrión.

## Decisión y justificación

`Application` contiene los servicios del ámbito de `App` y referencia `Core`. `App` mantiene su estructura Blazor y contiene el adaptador del navegador. `Infrastructure` implementa el puerto de almacenamiento para archivo local. Esto permite usar la misma lógica, el mismo esquema y pruebas de integración reales en ambos entornos.

## Consecuencias

La solución tiene cinco proyectos, incluido xUnit. La aplicación web enlaza el adaptador del navegador y el código de pruebas usa un directorio temporal. `Core` usa solo las bibliotecas estándar de .NET.

[Estructura de dependencias](../../ARCHITECTURE.md).
