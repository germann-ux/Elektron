# Laboratorio virtual de electrostática

Backend en C# y .NET 10 LTS para construir escenas de cargas puntuales y verificar resultados de campo, potencial, fuerza y energía. Incluye edición con historial, sondas, generación numérica de capas, cinco experiencias didácticas, biblioteca local y transferencia JSON y CSV. El punto de integración web es el proyecto Blazor WebAssembly Standalone de la solución. La verificación del producto publicado continúa con la integración visual.

## Entorno

- SDK estable de .NET 10. `global.json` selecciona la última banda de características instalada dentro de 10.0.
- Acceso a NuGet durante la restauración inicial de Blazor y xUnit.
- Node.js y un ejecutable Chromium para la prueba opcional del módulo de almacenamiento en navegador.

## Compilación y pruebas

Ejecuta estos comandos desde la raíz del repositorio.

```powershell
dotnet restore Electrostatics.sln
dotnet build Electrostatics.sln --configuration Release --no-restore
dotnet test Electrostatics.sln --configuration Release --no-build
```

La prueba del módulo LocalStorage usa un perfil Chromium temporal.

```powershell
node tests/browser/workspace-storage-smoke.mjs 'C:\Program Files\Google\Chrome\Application\chrome.exe'
```

La forma de ejecutar el backend en esta etapa es consumir sus bibliotecas desde C# o ejecutar las pruebas. [Ejemplos de consumo](INTEGRATION_GUIDE.md).

## Estructura

| Ruta | Responsabilidad |
| --- | --- |
| [Electrostatics.Core](src/Electrostatics.Core) | Dominio SI, validación, cámara, física y algoritmos numéricos. |
| [Electrostatics.Application](src/Electrostatics.Application) | Editor, contratos para capas, catálogo didáctico, JSON, CSV, biblioteca y recuperación. |
| [Electrostatics.Infrastructure](src/Electrostatics.Infrastructure) | Adaptador de archivo local para anfitriones .NET y pruebas de integración. |
| [Electrostatics.App](src/Electrostatics.App) | Anfitrión Blazor preexistente y adaptador de almacenamiento del navegador. |
| [Electrostatics.Tests](tests/Electrostatics.Tests) | Pruebas xUnit de dominio, física, aplicación e integración con archivo local. |
| [tests/browser](tests/browser) | Prueba del módulo de almacenamiento en Chromium real. |

## Documentación

- [SRS 1.0 y criterios del producto](docs/requirements/SRS_Laboratorio_Electrostatica.md).
- [Arquitectura](ARCHITECTURE.md) y [decisiones](docs/adr).
- [Modelo físico](PHYSICAL_MODEL.md), [métodos numéricos](NUMERICAL_METHODS.md) y [modelo de datos](DATA_MODEL.md).
- [Guía de integración](INTEGRATION_GUIDE.md), [trazabilidad](TRACEABILITY.md) e [informe de validación](VALIDATION_REPORT.md).
