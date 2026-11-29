# Laboratorio virtual de electrostática

Laboratorio en español para construir, observar y medir sistemas de cargas puntuales. La PWA usa Blazor WebAssembly Standalone sobre .NET 10 LTS, Canvas 2D y el motor científico C# de la solución. Incluye edición con historial, sondas, siete capas configurables, cinco experiencias, biblioteca local, recuperación e intercambio JSON, CSV y PNG.

## Entorno

- SDK estable de .NET 10. `global.json` selecciona la última banda de características instalada dentro de 10.0.
- Acceso a NuGet durante la restauración inicial de Blazor y xUnit.
- Python y Playwright para probar el artefacto publicado. Node.js y un ejecutable Chromium para la prueba aislada de LocalStorage.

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

Para ejecutar el laboratorio durante el desarrollo, abre la URL impresa por el siguiente comando.

```powershell
dotnet run --project src/Electrostatics.App
```

## Publicación estática y pruebas de navegador

La caché offline se habilita en el artefacto Release. El laboratorio anuncia cuándo queda listo para usarse sin conexión. Puedes instalarlo desde la interfaz si el navegador ofrece la opción o desde Compartir en Safari para iOS. En modo de desarrollo, el service worker utiliza la red.

```powershell
dotnet publish src/Electrostatics.App -c Release -o artifacts/lab
dotnet publish src/Electrostatics.App -c Release -p:Version=1.0.1 -o artifacts/lab-update
python -m pip install playwright==1.64.1
python -m playwright install chromium firefox webkit
python tests/browser/laboratory.py artifacts/lab/wwwroot --update artifacts/lab-update/wwwroot
python tests/browser/laboratory.py artifacts/lab/wwwroot --browser firefox --basic
python tests/browser/laboratory.py artifacts/lab/wwwroot --browser webkit --basic
```

El script sirve los archivos en `/lab/` y admite `--browser chrome`, `--browser msedge` y un certificado temporal con `--tls-cert` y `--tls-key`. Para una prueba manual desde la raíz, usa `python -m http.server 8080 --bind 127.0.0.1 --directory artifacts/lab/wwwroot` y abre `http://127.0.0.1:8080/`.

En GitHub Pages, selecciona GitHub Actions como origen y ejecuta el flujo manual **Publicar laboratorio en GitHub Pages**. Usa la URL devuelta por el flujo para la comprobación de aceptación y el QR de acceso. El manifiesto, la base y el alcance de caché son relativos al sitio. [Flujo de publicación](.github/workflows/pages.yml) · [Configuración de GitHub Pages](https://docs.github.com/en/pages/getting-started-with-github-pages/configuring-a-publishing-source-for-your-github-pages-site).

El panel **Archivo** guarda escenas en el navegador. **Exportar** permite llevar una copia JSON a otro dispositivo. El navegador puede eliminar su biblioteca y recuperación al borrar datos del sitio.

## Estructura

| Ruta | Responsabilidad |
| --- | --- |
| [Electrostatics.Core](src/Electrostatics.Core) | Dominio SI, validación, cámara, física y algoritmos numéricos. |
| [Electrostatics.Application](src/Electrostatics.Application) | Editor, contratos para capas, catálogo didáctico, JSON, CSV, biblioteca y recuperación. |
| [Electrostatics.Infrastructure](src/Electrostatics.Infrastructure) | Adaptador de archivo local para anfitriones .NET y pruebas de integración. |
| [Electrostatics.App](src/Electrostatics.App) | UI Razor, rasterizador Canvas, worker de muestreo C# y adaptadores web y PWA. |
| [Electrostatics.Tests](tests/Electrostatics.Tests) | Pruebas xUnit de dominio, física, aplicación e integración con archivo local. |
| [tests/browser](tests/browser) | Prueba del módulo de almacenamiento y pruebas del laboratorio publicado. |

## Documentación

- [SRS 1.0 y criterios del producto](docs/requirements/SRS_Laboratorio_Electrostatica.md).
- [Arquitectura](ARCHITECTURE.md) y [decisiones](docs/adr).
- [Modelo físico](PHYSICAL_MODEL.md), [métodos numéricos](NUMERICAL_METHODS.md) y [modelo de datos](DATA_MODEL.md).
- [Guía de integración](INTEGRATION_GUIDE.md), [trazabilidad](TRACEABILITY.md) e [informe de validación](VALIDATION_REPORT.md).
- [Arquitectura del frontend](docs/FRONTEND_ARCHITECTURE.md), [correspondencia y migración](docs/FRONTEND_MIGRATION.md), [sistema de diseño](docs/UI_DESIGN_SYSTEM.md) e [interoperabilidad JS](docs/JS_INTEROP.md).

## Versión 1.0.0

Integra la interfaz de referencia en Razor, añade el muestreo C# en un Web Worker, conecta edición y persistencia desde el navegador y completa la composición PNG y el ciclo offline local. La versión 1.0.1 se genera como artefacto de prueba del mecanismo de actualización. [Cambios de integración](docs/FRONTEND_MIGRATION.md) · [Validación](VALIDATION_REPORT.md).
