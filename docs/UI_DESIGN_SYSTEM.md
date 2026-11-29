# Sistema de diseño

El CSS reutiliza los tokens claro y oscuro del frontend de referencia. La interfaz se compone de superficies planas, bordes de 1 px, controles con radio de 2 px y espaciado basado en múltiplos de 4 px. El tema automático sigue la preferencia del sistema. Claro y oscuro se pueden elegir desde la barra superior.

| Uso | Familia local | Tamaño y pesos |
|---|---|---|
| Marca y títulos de diálogo | Space Grotesk | 15–16 px, 600–700 |
| Secciones y títulos de panel | IBM Plex Sans | 11–15 px, 500–600 |
| Controles y texto | Inter | 12–14 px, 400–600 |
| Valores, escalas y etiquetas científicas | IBM Plex Mono | 10–13 px, 400–600 |

Las fuentes WOFF2 latinas y sus licencias OFL, y los SVG Lucide 0.546.0 con licencia incluida, se sirven desde `wwwroot`. El símbolo oficial se sirve como PNG de 32 y 48 px para el favicon y la barra superior, de 180 px para Apple y de 192 y 512 px para la PWA. La variante maskable de 512 px usa fondo opaco y mantiene el símbolo dentro del círculo seguro del 40 %. [Especificación de Web App Manifest](https://www.w3.org/TR/appmanifest/#icon-masks-and-safe-zone).

| Token o familia | Claro | Oscuro |
|---|---|---|
| Fondo del laboratorio | `#F4F6F8` | `#0B1017` |
| Superficie y encabezado de panel | `#FFFFFF` / `#E9EDF2` | `#111923` / `#192432` |
| Lienzo y texto principal | `#FAFBFC` / `#101820` | `#0D141D` / `#F1F5F9` |
| Acento, foco y selección | `#1746BA` / `#DBEAFE` | `#8BB8FF` / `#203B61` |
| Carga positiva / negativa / nula | `#B91C1C` / `#1D4ED8` / `#475569` | `#F87171` / `#60A5FA` / `#A4B2C2` |
| Sondas y equipotenciales | `#6D28D9` | `#C4B5FD` |
| Campo, fuerza resultante, contribuciones | `#0F766E` / `#92400E` / `#64748B` | `#5EEAD4` / `#FCD34D` / `#A4B2C2` |
| Potencial negativo / cero / positivo | `#1D4ED8` / `#F8FAFC` / `#B91C1C` | `#60A5FA` / `#0D141D` / `#F87171` |

La carga tiene 28 px de diámetro y muestra `+`, `−` o `0`. La sonda es un rombo con retícula y mensaje visible si coincide con una fuente activa. El contorno equipotencial y la contribución de fuerza usan trazos discontinuos. La selección muestra contorno y estado pulsado accesible. Los campos tienen etiqueta y unidad, los errores indican el dato que requiere corrección y los diálogos usan foco modal nativo. El foco visible tiene contorno de 2 px con separación de 2 px. La preferencia de movimiento reducido elimina las transiciones declaradas por los tokens.

## Disposición adaptativa

| Ancho CSS | Distribución |
|---|---|
| ≥ 1280 px | Barra de 52 px, herramientas de 48 px, explorador de 248 px e inspector de 320 px acoplados y plegables. Separadores permiten ajuste por teclado y puntero. |
| 900–1279 px | Inspector acoplado y explorador plegado inicialmente. |
| 600–899 px | Paneles laterales bajo demanda, herramientas verticales. |
| 360–599 px | Paneles inferiores desplegables, herramientas horizontales, botones de 44 px y estado en líneas flexibles. Por debajo de 402 px, historial en una segunda línea para mantener el tamaño objetivo. |

Los menús usan texto visible al abrirse y nombres accesibles en todas las escalas. Las mediciones se leen en tablas con encabezados y unidades. Los paneles y las tablas tienen desplazamiento interno según su contenido. [CSS del laboratorio](../src/Electrostatics.App/wwwroot/css/app.css).
