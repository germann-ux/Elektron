ESPECIFICACIÓN DE REQUISITOS DE SOFTWARE · SRS

Laboratorio virtual  
de electrostática

Simulador interactivo de campos eléctricos para educación media superior

Germán Uriel Evangelista Martínez

Leonardo Contreras Mendoza

Abasolo, Guanajuato, México  
28 de noviembre de 2026  
Versión 1.0 · Especificación de diseño para revisión

# 1. Objeto y alcance

El laboratorio virtual de electrostática es una aplicación interactiva que permite construir, observar y medir sistemas de cargas eléctricas puntuales en un plano cartesiano. Su finalidad es facilitar la enseñanza de la ley de Coulomb, el campo eléctrico, el potencial y el principio de superposición en el bachillerato tecnológico, particularmente en el contexto del CBTis.

El producto se concibe como un instrumento de experimentación y no como una animación predeterminada. El estudiante define la configuración física, formula hipótesis, obtiene medidas y contrasta sus resultados con procedimientos analíticos. El docente puede preparar, reproducir y distribuir experiencias sin exigir instalación obligatoria ni conocimientos de programación.

## 1.1. Alcance del producto

La aplicación comprende la edición de escenas, la navegación espacial, el cálculo electrostático, la visualización vectorial y escalar, la medición mediante sondas, el análisis de fuerzas y energía, las actividades didácticas, la persistencia y el intercambio de experimentos. Todas estas capacidades pertenecen a la especificación de la aplicación completa.

Quedan fuera del modelo las trayectorias dinámicas, la radiación electromagnética, los materiales dieléctricos, conductores extensos, efectos relativistas y la resolución tridimensional interactiva. Se estudian cargas estáticas en vacío, dentro de una sección plana de un campo tridimensional; no se trata de electrostática intrínsecamente bidimensional.

## 1.2. Actores y objetivos

Tabla 1. Usuarios y responsabilidades.

| Actor      | Objetivo                                                                                   |
|------------|--------------------------------------------------------------------------------------------|
| Estudiante | Construir escenarios, predecir resultados, medir y verificar cálculos.                     |
| Docente    | Preparar demostraciones, distribuir escenas, orientar actividades y reproducir resultados. |
| Mantenedor | Validar el motor, conservar la compatibilidad y publicar versiones verificables.           |

## 1.3. Convenciones de requisitos

RF identifica requisitos funcionales; RNF, requisitos no funcionales; VF, casos de verificación. «Deberá» indica una obligación del producto. Los umbrales operativos son criterios de diseño propuestos, no resultados de pruebas ya ejecutadas.

# 2. Modelo físico y matemático

La fuente de autoridad de las magnitudes será el motor físico. Cada carga i se define mediante un escalar qᵢ en coulombs y una posición rᵢ = (xᵢ, yᵢ) en metros. Se empleará la constante de Coulomb k = 8,987 551 7923 × 10⁹ N·m²/C² como aproximación documentada, con aritmética de doble precisión. En las ecuaciones, E, F y r representan vectores; q, V, U y las normas son escalares.

## 2.1. Campo y potencial

Para un punto de observación r distinto de toda fuente no nula, la contribución de cada carga y el campo resultante se expresan mediante:

Eᵢ(r) = k qᵢ (r − rᵢ) / \|r − rᵢ\|³

E(r) = Σᵢ Eᵢ(r) ; \|E\| = √(Eₓ² + Eᵧ²)

El potencial escalar usa la referencia V = 0 en el infinito. Su signo se conserva y su unidad es el volt. El campo se expresa en N/C, equivalente a V/m.

V(r) = k Σᵢ qᵢ / \|r − rᵢ\|

## 2.2. Fuerza y energía

La fuerza de j sobre i se calcula excluyendo la contribución propia. La energía de interacción total cuenta cada par una sola vez, sin energía propia de las cargas puntuales.

Fⱼ→ᵢ = qᵢ Eⱼ(rᵢ) ; Fᵢ = Σⱼ≠ᵢ Fⱼ→ᵢ

Uᵢⱼ = k qᵢ qⱼ / \|rᵢ − rⱼ\| ; U = Σᵢ\<ⱼ Uᵢⱼ

## 2.3. Dominio y singularidades

**RF-01** El sistema deberá representar cargas positivas, negativas y nulas. Una carga nula no aporta campo ni potencial; su fuerza es cero cuando el campo externo está definido.

**RF-02** Las coincidencias exactas de fuentes activas o de una sonda con una fuente activa se tratarán como configuraciones no válidas para las magnitudes singulares. No se sustituirá la distancia por una constante de suavizado.

**RF-03** La aplicación deberá distinguir magnitudes válidas, nulas, indefinidas y fuera del rango numérico; no mostrará NaN, infinito o cero como si fueran una lectura física ordinaria.

**RF-04** Los cálculos deberán ser independientes del zoom, resolución, escala visual y densidad de muestreo. La dirección será atan2(Eᵧ,Eₓ), indefinida cuando el campo sea nulo.

# 3. Entidades y edición de escenas

La escena es la unidad de trabajo del laboratorio. Contiene fuentes, sondas, preferencias de visualización y cámara; no depende de una cuenta de usuario ni de una sesión remota.

Tabla 2. Modelo lógico de datos.

| Entidad       | Atributos y restricciones                                                                        |
|---------------|--------------------------------------------------------------------------------------------------|
| Escena        | Identificador, nombre, versión de esquema, cargas, sondas, cámara y configuración visual.        |
| Carga         | Identificador único, etiqueta, q en C, x e y en m; posición y magnitud finitas.                  |
| Sonda         | Identificador, etiqueta y coordenadas en m; no es una fuente ni modifica el sistema.             |
| Cámara        | Centro físico, escala positiva en píxeles/m; transformación reversible.                          |
| Configuración | Capas activas, unidades de presentación, densidad de muestreo, escalas y opciones de cuadrícula. |

## 3.1. Manipulación directa

**RF-05** El estudiante deberá poder crear cargas positivas, negativas o nulas en cualquier posición válida del lienzo, mediante clic o toque; el identificador se asignará automáticamente.

**RF-06** Deberá poder seleccionar una carga, arrastrarla y editar su magnitud, signo, etiqueta y coordenadas X/Y desde el panel de propiedades. La posición gráfica y numérica se mantendrán sincronizadas.

**RF-07** Deberá poder duplicar y eliminar cargas y sondas, cancelar una edición y deshacer o rehacer las acciones de edición. Un arrastre completo contará como una acción de historial.

**RF-08** La aplicación deberá ofrecer una lista de entidades que permita seleccionarlas y localizarlas incluso cuando estén fuera de la vista actual.

**RF-09** Los datos inválidos no deberán modificar el último estado válido. Los mensajes indicarán el parámetro que requiere corrección; se impedirán coordenadas idénticas entre fuentes no nulas.

**RF-10** Se admitirán C, mC, μC y nC en la entrada y presentación de carga, manteniendo SI internamente. El cambio de unidad no alterará el valor físico almacenado.

# 4. Lienzo e interacción

El lienzo será un plano cartesiano de extensión virtualmente ilimitada, sin bordes físicos artificiales. El rango efectivo estará condicionado por la precisión numérica y por límites documentados de la cámara. Solo se dibujará la región visible.

## 4.1. Navegación y herramientas

**RF-11** La cuadrícula, los ejes, el origen y las marcas de escala deberán adaptarse al zoom mediante intervalos legibles. El eje Y físico crecerá hacia arriba; la transformación de pantalla compensará la orientación de Canvas.

**RF-12** Se deberá permitir desplazamiento panorámico, zoom centrado en el cursor o gesto, restauración del origen y encuadre de las entidades. El zoom no desplazará el punto anclado salvo por límites de cámara.

**RF-13** Se deberán distinguir las herramientas de selección, creación de carga, creación de sonda, desplazamiento y eliminación. Las operaciones destructivas sobre la escena completa requerirán confirmación.

**RF-14** La interfaz deberá ofrecer ajuste opcional a cuadrícula, coordenadas del puntero y escala física. Las cargas usarán un tamaño de marcador gráfico independiente de su radio físico inexistente.

## 4.2. Organización de interfaz

Tabla 3. Regiones y comportamiento adaptativo.

| Región                | Contenido y adaptación                                                                                           |
|-----------------------|------------------------------------------------------------------------------------------------------------------|
| Barra superior        | Escena, abrir/guardar, experimentos, ayuda y configuración.                                                      |
| Barra de herramientas | Creación, selección, navegación, historial y medición; accesible por icono y texto.                              |
| Lienzo central        | Cargas, sondas, ejes, capas y leyenda; ocupa el espacio disponible.                                              |
| Inspector             | Propiedades y resultados de la entidad seleccionada; lateral en escritorio, panel inferior desplegable en móvil. |
| Estado                | Escala, coordenadas, cantidad de objetos, avisos y estado de conexión/guardado.                                  |

**RF-15** En equipos táctiles deberán funcionar arrastre con un dedo según herramienta activa, desplazamiento y zoom con dos dedos. El gesto multitáctil no creará ni moverá cargas accidentalmente.

**RF-16** Los campos numéricos y controles deberán ser operables mediante teclado; se ofrecerá una vía no gestual para editar coordenadas y magnitudes.

# 5. Visualización y medición

Cada representación será una capa independiente. Todas se derivarán de la misma escena y del mismo modelo físico; al modificar una fuente se invalidarán las representaciones dependientes, sin confundir interpolación visual con medición física.

**RF-17** Campo vectorial: se deberá muestrear el campo resultante en una retícula adaptable a la vista; cada flecha indicará dirección y una magnitud representada mediante escala declarada. El campo nulo no tendrá dirección asignada.

**RF-18** Líneas de campo: se deberán integrar curvas tangentes al campo mediante un método numérico documentado, con semillas, sentido indicado, pasos y criterios de detención en fuentes, zonas de campo nulo o límites de cálculo. No representan trayectorias de partículas.

**RF-19** Equipotenciales: se deberán representar contornos de V constante mediante interpolación de una retícula de potencial; las etiquetas indicarán valores en voltios y se excluirán las zonas singulares.

**RF-20** Mapa de potencial: se deberá utilizar una escala cromática con leyenda, cero distinguible, unidades y límites de visualización. La saturación cromática no limitará ni alterará el valor medido.

**RF-21** Fuerzas: al seleccionar una carga se deberán mostrar las contribuciones vectoriales de las demás fuentes, la fuerza resultante, sus componentes y su magnitud en newtons. La escala gráfica será explícita.

**RF-22** Medición: el usuario deberá poder colocar y mover varias sondas. Cada una mostrará Eₓ, Eᵧ, \|E\|, dirección y V; se podrán consultar contribuciones individuales para comprender la superposición.

**RF-23** Energía: el inspector deberá ofrecer la energía de interacción por pares y la energía total del sistema en joules. No se incluirá energía propia ni se sumará un par dos veces.

**RF-24** Cada capa deberá poder activarse y desactivarse, ajustar su densidad o escala cuando corresponda y ofrecer leyenda. Los signos + y −, etiquetas y patrones deberán evitar depender únicamente del color.

**RF-25** El resultado de una sonda deberá calcularse directamente en sus coordenadas, sin interpolación desde la malla gráfica. En puntos singulares deberá aparecer un aviso y omitirse la representación inválida.

## 5.1. Reglas de interpretación

Las líneas y los mapas son aproximaciones numéricas de una función continua. Se identificará la resolución de muestreo y el recorte gráfico. Al mover la cámara, una medida física fija permanecerá invariable. Los valores se redondearán únicamente para presentación.

# 6. Aprendizaje y persistencia

## 6.1. Experiencias didácticas

**RF-26** La aplicación deberá incluir una guía breve de herramientas, significado de unidades, lectura de flechas, convenciones de signo y límites del modelo, accesible sin conexión.

**RF-27** Se deberán proporcionar escenas predefinidas editables con objetivos, predicciones, instrucciones y preguntas de análisis. La escena original deberá conservarse al abrir una copia.

Tabla 4. Experiencias incluidas.

| Experiencia                  | Actividad sugerida                                                                   |
|------------------------------|--------------------------------------------------------------------------------------|
| Carga aislada                | Medir E a dos distancias; comprobar la dependencia inversa al cuadrado.              |
| Cargas del mismo signo       | Medir el campo en el punto medio y observar la repulsión.                            |
| Dipolo eléctrico             | Comparar direcciones del campo, potencial nulo en la mediatriz y fuerzas atractivas. |
| Superposición de tres cargas | Obtener Eₓ y Eᵧ individualmente, sumar a mano y contrastar la sonda.                 |
| Equipotenciales              | Relacionar contornos de V constante con la dirección del campo en puntos regulares.  |

**RF-28** El docente deberá poder distribuir una escena editable y una guía de actividades; el estudiante podrá reiniciar el experimento a su estado original sin perder otros trabajos guardados.

## 6.2. Guardado e intercambio

**RF-29** La aplicación deberá guardar escenas localmente, permitir renombrarlas, abrirlas y eliminarlas. El guardado automático de la escena activa deberá informar su estado y ofrecer recuperación al volver a abrir.

**RF-30** Deberá exportar e importar escenas mediante JSON versionado, incluyendo fuentes, sondas y configuración. Se validarán esquema, unidades, rangos y datos antes de sustituir la escena activa.

**RF-31** Se deberá poder exportar una imagen PNG del área visible con escala, leyenda y nombre de escena, y un CSV de mediciones de sondas con unidades y coordenadas.

**RF-32** Los archivos incompatibles o corruptos no deberán dañar escenas existentes. Se informará si el almacenamiento local está deshabilitado, lleno o puede perderse al borrar datos del navegador.

# 7. Arquitectura y tecnologías

La solución se distribuirá como aplicación web progresiva estática basada en Blazor WebAssembly Standalone sobre .NET 10 LTS. Se prioriza el acceso mediante enlace o QR sin instalación obligatoria y la reutilización del motor C# en otros entornos. No se requiere servidor de aplicación, base de datos ni autenticación.

Tabla 5. Tecnologías adoptadas.

| Componente       | Tecnología y responsabilidad                                                       |
|------------------|------------------------------------------------------------------------------------|
| Motor científico | C# puro, double y estructura vectorial propia de doble precisión.                  |
| Aplicación       | Blazor WebAssembly Standalone, Razor y CSS adaptable.                              |
| Gráficos         | Canvas 2D, módulos JavaScript ES, Pointer Events y requestAnimationFrame.          |
| Datos            | System.Text.Json; LocalStorage para escenas y preferencias; archivos JSON/CSV/PNG. |
| Distribución     | Manifiesto PWA, service worker, HTTPS y GitHub Pages.                              |
| Calidad          | xUnit, pruebas de integración web y GitHub Actions.                                |

## 7.1. Organización y responsabilidades

**Core** Electrostatics.Core contendrá entidades, vectores, unidades, validaciones y operaciones de campo, potencial, fuerza y energía. No dependerá de Blazor, Canvas, navegador ni almacenamiento.

**App** Electrostatics.App contendrá componentes Razor, servicios de escenas, persistencia, actividades y adaptadores de interoperabilidad. El módulo gráfico JavaScript residirá en wwwroot/js.

**Tests** Electrostatics.Tests verificará las operaciones del núcleo mediante xUnit. Las pruebas de navegador comprobarán gestos, importación, modo offline y consistencia entre interfaz y motor.

## 7.2. Flujo de cálculo y representación

C# será propietario de la escena y del cálculo físico; JavaScript administrará la cámara, eventos y rasterización. Las solicitudes de muestreo se agruparán en lotes, con revisiones de escena y cancelación o descarte de resultados obsoletos. El arrastre podrá mostrar una representación provisional y deberá converger al último estado válido. No se duplicarán las leyes físicas en JavaScript.

Los nombres de proyectos son técnicos y provisionales. La configuración de GitHub Pages deberá respetar la ruta base del repositorio y los recursos relativos del service worker.

# 8. Requisitos de calidad

**RNF-01 · Exactitud** El núcleo deberá usar double y unidades SI; los resultados regulares deberán satisfacer las tolerancias numéricas indicadas en el capítulo 9. Las aproximaciones gráficas deberán declarar resolución y límites.

**RNF-02 · Rendimiento** La aplicación deberá responder a la edición y navegación sin bloquear la interfaz. Como objetivo verificable, se propone al menos 30 FPS durante navegación con 10 cargas y 400 flechas, y actualización completa de capas en ≤ 1 s tras una edición, en un dispositivo móvil de referencia definido y registrado antes de probar.

**RNF-03 · Compatibilidad** Deberá funcionar en versiones vigentes de Chrome/Edge, Firefox y Safari con soporte de WebAssembly, Canvas 2D y almacenamiento local. Se comprobará en Android, iOS y escritorio; la instalación dependerá del navegador.

**RNF-04 · Acceso sin conexión** Tras una primera carga completa bajo HTTPS y confirmación de caché, las funciones científicas, edición, actividades y persistencia local deberán operar sin red. La aplicación no prometerá disponibilidad offline antes de completar ese proceso.

**RNF-05 · Usabilidad** La interfaz será en español, con unidades visibles, textos de ayuda y mensajes recuperables. El diseño deberá funcionar desde 360 CSS px de ancho, sin desplazamiento horizontal de la interfaz, y con controles táctiles de al menos 44 × 44 CSS px cuando sean interactivos.

**RNF-06 · Accesibilidad** Se deberá ofrecer navegación por teclado, foco visible, nombres accesibles para controles, contraste adecuado, reducción de movimiento y representación textual de mediciones. Los signos no dependerán exclusivamente del color.

**RNF-07 · Privacidad** No deberá solicitar datos personales ni enviar escenas, telemetría o mediciones a terceros. No se cargarán recursos externos imprescindibles en tiempo de ejecución. La publicación estática puede generar registros técnicos del alojamiento.

**RNF-08 · Integridad** Las importaciones deberán tratarse como datos no confiables; se limitará el tamaño y número de entidades, se rechazarán valores no finitos y no se ejecutará contenido de archivos. Los límites iniciales propuestos son 100 cargas, 100 sondas y 2 MiB por archivo JSON.

**RNF-09 · Mantenibilidad** El motor deberá probarse de forma independiente, conservar interfaces documentadas y versionar el formato de escena. La compilación y las pruebas deberán reproducirse desde un repositorio limpio.

**RNF-10 · Distribución** Cada publicación deberá identificar versión, documentación y cambios; el usuario deberá ser informado cuando una actualización PWA esté lista, sin perder ediciones locales al actualizar.

# 9. Verificación y aceptación

La aceptación se realizará sobre la aplicación publicada, no únicamente sobre una compilación local. Se registrarán versión, entorno, datos de entrada, resultados esperados y observados, tolerancia y evidencia. Para valores no nulos se propone error relativo ≤ 10⁻⁹ en el núcleo; para cancelaciones, tolerancia absoluta de 10⁻⁸ en la unidad SI correspondiente, en los casos de prueba definidos.

Tabla 6. Matriz mínima de verificación del producto completo.

| Caso / requisitos        | Procedimiento y resultado esperado                                                                                                                                                     |
|--------------------------|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| VF-01 · RF-01–04         | Carga +1 μC en origen: Eₓ a (1,0) m = 8 987,5517923 N/C; a (2,0) = 2 246,8879481 N/C. Eᵧ = 0.                                                                                          |
| VF-02 · RF-01–04, 22     | Dos +1 μC en (−1,0) y (1,0) m: E = 0 en origen; V = 17 975,1035846 V. Con signos opuestos, V = 0 y \|E\| = 17 975,1035846 N/C.                                                         |
| VF-03 · RF-02–04, 21, 23 | Dos +1 μC separadas 1 m: fuerzas opuestas de magnitud 0,0089875517923 N; U = 0,0089875517923 J. La sonda sobre una fuente activa indica indefinido.                                    |
| VF-04 · RF-05–16         | Crear, mover, editar, duplicar, deshacer y eliminar; encuadrar y hacer zoom. Las coordenadas y medidas conservan coherencia; gestos no generan ediciones accidentales.                 |
| VF-05 · RF-17–25         | En carga aislada y dipolo, comprobar dirección de flechas, sentido de líneas, simetrías, contornos y coherencia de leyendas; refinar malla y pasos para verificar convergencia visual. |
| VF-06 · RF-26–32         | Abrir y reiniciar actividades, guardar, exportar/importar JSON y comparar escena; inspeccionar PNG/CSV; rechazar archivo inválido sin pérdida de datos.                                |
| VF-07 · RNF-01–10        | Ejecutar pruebas de núcleo, navegador, teclado, móvil, carga inicial, desconexión, rendimiento y actualización. Registrar dispositivo, navegador, versión y evidencia.                 |

Criterio de liberación: todos los requisitos deberán estar implementados y verificados. Los defectos que comprometan exactitud, pérdida de datos, uso offline tras caché o interacción básica impedirán la aceptación.

# 10. Entrega y control documental

## 10.1. Entregables

La entrega comprenderá la aplicación web publicada mediante HTTPS, un enlace y código QR de acceso, el repositorio fuente, la documentación del modelo físico, las guías de uso y actividades, las instrucciones breves de instalación opcional, los archivos de experimentos y el informe de validación. El docente no necesitará instalar un entorno de desarrollo.

La aplicación deberá informar claramente cuándo está disponible sin conexión. En iOS y otros navegadores donde la instalación no sea automática, la ayuda indicará el procedimiento disponible; el uso desde navegador seguirá siendo suficiente.

## 10.2. Límites y decisiones

La simulación adopta un modelo ideal de cargas puntuales en vacío. Los marcadores, densidad de líneas y colores no constituyen tamaño físico, cantidad de partículas ni intensidad absoluta por sí mismos. El uso pedagógico no sustituye un laboratorio experimental ni una medición real. La revisión del docente deberá evaluar la adecuación curricular antes de incorporar las actividades a clase.

La versión 1.0 fija el alcance completo. Las propuestas operativas incorporadas en esta especificación (historial de edición, exportación PNG/CSV, límites de archivos y entidades, umbrales de rendimiento y tolerancias) deberán validarse con los autores durante la implementación. El nombre público definitivo y la licencia de distribución quedan pendientes de decisión; no condicionan la definición funcional.

## 10.3. Referencias de implementación y estudio

OpenStax. Física universitaria, volumen 2. Capítulos sobre carga, campo y potencial eléctricos. [<u>https://openstax.org/details/books/university-physics-volume-2</u>](https://openstax.org/details/books/university-physics-volume-2)

Microsoft Learn. ASP.NET Core Blazor Progressive Web Application (PWA). [<u>https://learn.microsoft.com/aspnet/core/blazor/progressive-web-app</u>](https://learn.microsoft.com/aspnet/core/blazor/progressive-web-app)

MDN Web Docs. Canvas API. [<u>https://developer.mozilla.org/docs/Web/API/Canvas_API</u>](https://developer.mozilla.org/docs/Web/API/Canvas_API)

MDN Web Docs. Pointer events. [<u>https://developer.mozilla.org/docs/Web/API/Pointer_events</u>](https://developer.mozilla.org/docs/Web/API/Pointer_events)

GitHub Docs. GitHub Pages. [<u>https://docs.github.com/pages</u>](https://docs.github.com/pages)

Las referencias se indican como recursos de consulta para implementación y docencia; no se declara conformidad con una norma SRS externa.

## 10.4. Registro de revisión

Tabla 7. Control de versión.

| Versión / fecha  | Descripción                                                                                                                                 |
|------------------|---------------------------------------------------------------------------------------------------------------------------------------------|
| 1.0 · 28/11/2026 | Definición integral del sistema, requisitos, arquitectura y criterios de verificación. Estado: especificación para revisión de los autores. |
