# Laboratorio virtual de electrostática

Base de la aplicación definida en el SRS y el prompt de interfaz. La solución usa
Blazor WebAssembly Standalone sobre .NET 10 y genera una PWA estática. Esta
estructura inicial no implementa todavía el motor físico ni los flujos completos
de la interfaz.

## Estructura

```text
docs/
  design/                  Prompt y decisiones de interfaz
  requirements/            Especificación de requisitos (SRS)
src/
  Electrostatics.Core/     Dominio, unidades, validación y física en C#
    Domain/Entities/       Cargas, sondas y otras entidades
    Domain/Scenes/         Escena, cámara y configuración
    Physics/               Campo, potencial, fuerza y energía
    Units/                 Magnitudes y conversiones SI
    Validation/            Reglas e invariantes del dominio
  Electrostatics.App/      Aplicación Blazor WebAssembly y PWA
    Components/            Componentes de interfaz por responsabilidad
    Layout/, Pages/        Estructura inicial de Blazor
    Services/              Escenas, persistencia, importación y preferencias
    Interop/               Límites de interoperabilidad con JavaScript
    wwwroot/               CSS, módulos JS, fuentes e iconos locales
tests/
  Electrostatics.Tests/    Pruebas xUnit del núcleo
    Domain/
    Physics/
    Validation/
Electrostatics.sln         Solución .NET
```

La escena y los cálculos físicos pertenecen a `Electrostatics.Core`. La
aplicación consume ese núcleo; Canvas 2D y Pointer Events se integrarán mediante
módulos JavaScript locales sin duplicar las ecuaciones físicas.

## Comandos

```powershell
dotnet restore Electrostatics.sln
dotnet build Electrostatics.sln
dotnet test Electrostatics.sln
dotnet run --project src/Electrostatics.App/Electrostatics.App.csproj
```

## Documentación de entrada

- [SRS del laboratorio](docs/requirements/SRS_Laboratorio_Electrostatica.md)
- [Prompt de implementación de interfaz](docs/design/Prompt_Implementacion_UI_Electrostatica.md)
