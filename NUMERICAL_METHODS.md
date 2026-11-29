# Métodos numéricos

## Evaluación electrostática

`ScaledNumber` representa valores intermedios mediante una mantisa `double` normalizada y un exponente binario entero. La resta de coordenadas, la norma, los cocientes y los productos trasladan cambios de escala al exponente. Esto permite calcular resultados representables en casos en que una operación intermedia ordinaria desbordaría. `ScaledSum` aplica suma compensada de Neumaier a cada componente y a cada magnitud escalar. La mantisa conserva la precisión de `double`. Las configuraciones extremas con cancelación mal condicionada conservan el error de redondeo de las contribuciones. [ScaledNumber.cs](src/Electrostatics.Core/Physics/ScaledNumber.cs).

```text
para cada fuente activa en un punto regular:
    desplazamiento = punto − fuente
    distancia = hypot(desplazamiento.x, desplazamiento.y)
    V_i = (k · q_i) / distancia
    E_i = (V_i / distancia) · (desplazamiento / distancia)
    acumular V_i, E_ix y E_iy con compensación
convertir cada resultado a una lectura SI con estado
```

El cálculo en un punto, la medición con contribuciones y el análisis de una fuerza son O(N). La energía por pares es O(N²) en tiempo y salida. Un lote de P sondas cuesta O(PN). Aquí N es el número de cargas y P el de sondas.

## Retículas y mapa de potencial

`GridGeometry` divide el rectángulo visible en ejes uniformes, incluye ambos extremos y ordena Y de abajo hacia arriba. Calcula cada nodo a partir del extremo más cercano y rechaza intervalos con nodos indistinguibles en `double`. Los índices de muestras son `fila * columnas + columna`. Los rangos aceptados son 2–257 nodos por eje. Las dimensiones predeterminadas son 20 × 20 para campo vectorial y 65 × 65 para potencial.

```text
para cada fila y columna:
    calcular en las coordenadas físicas del nodo
para cada celda de potencial:
    excluir si algún vértice carece de valor o una fuente activa toca la celda
normalizar potencial válido por separado en los lados de cero
recortar el resultado de presentación a [−1, 1]
```

La salida conserva los valores en voltios y una máscara por celda. Una fuente entre nodos también queda excluida. Para G nodos y N fuentes, el muestreo y la máscara cuestan O(GN) y usan O(G) memoria. Los límites normalizados se calculan con el mínimo negativo y el máximo positivo de configuración. El cero se asigna a 0 y el consumidor elige la paleta. [FieldGrids.cs](src/Electrostatics.Core/Numerics/FieldGrids.cs).

## Equipotenciales

`Equipotentials.Extract` usa *marching squares*. Clasifica las cuatro esquinas según \(V\ge L\), donde \(L\) es el nivel en voltios, e interpola linealmente las intersecciones del contorno con los lados. Para esquinas alternadas resuelve la conexión con el signo de \((a-L)(c-L)-(b-L)(d-L)\), con esquinas a, b, c y d en sentido antihorario desde la inferior izquierda. Un determinante nulo une lados opuestos en las dos ramas de la silla. Una celda completamente igual al nivel se trata como meseta y no genera segmentos internos. Se eliminan segmentos de longitud cero y duplicados exactos. El cálculo omite celdas marcadas por la máscara.

```text
para cada nivel:
    para cada celda utilizable:
        codificar las esquinas que alcanzan o exceden el nivel
        interpolar cruces de lados según la tabla de casos
        usar el determinante bilineal para los casos 5 y 10
        emitir segmentos únicos con el nivel en voltios
```

Con L niveles y G nodos, el recorrido cuesta O(LG) y la memoria adicional depende de los segmentos emitidos. Se admiten hasta 64 niveles. Los segmentos definen una aproximación lineal. Cerca de gradientes fuertes y de la máscara singular, el contorno puede desviarse o quedar interrumpido. [Equipotentials.cs](src/Electrostatics.Core/Numerics/Equipotentials.cs).

## Líneas de campo

`FieldLines` integra \(d\mathbf r/ds=\pm\mathbf E/\|\mathbf E\|\) por longitud de arco. Distribuye uniformemente semillas angulares alrededor de cada carga activa. Integra a favor del campo para cargas positivas y en contra para negativas. La polilínea conserva orden de integración. Para indicar el campo eléctrico sobre una línea integrada en contra, las flechas apuntan hacia el índice anterior.

```text
iniciar en la semilla, con paso máximo
mientras queden intentos:
    detener si se alcanzó una fuente o el campo está por debajo del umbral
    limitar el paso cerca de la fuente más próxima
    comparar RK4(h) con RK4(h/2) seguido de RK4(h/2)
    estimar error local como norma(diferencia) / 15
    reducir el paso y reintentar si se supera la tolerancia
    comprobar los dos semisegmentos para recortar al primer cruce de disco o frontera
    aceptar la posición refinada y aumentar el paso si el error es menor que tolerancia / 32
```

| Opción de `FieldLineOptions.ForBounds` | Predeterminado |
| --- | --- |
| Menor extensión visible | \(s=\min(\text{ancho},\text{alto})\) |
| Radio de semilla y de captura | \(s/100\) y \(s/500\) |
| Pasos mínimo y máximo | \(s/100000\) y \(s/45\) |
| Tolerancia local de posición | \(s/100000\) m |
| Umbral de campo | \(10^{-12}\) N/C |
| Intentos máximos y semillas por carga | 1024 intentos, 8 semillas |

Las opciones admiten 1–8192 intentos y 1–32 semillas por fuente. El límite de intentos incluye pasos rechazados. Se distinguen salida de dominio, captura de fuente, campo débil, presupuesto agotado y límite de precisión. Los pasos cortos reducen el error de la polilínea y del recorte. El integrador puede perder estructuras menores que sus radios o que la resolución de la vista. Las semillas de fuentes opuestas pueden aproximar la misma curva y su densidad no cuantifica la intensidad. Con S semillas e I intentos por semilla, cuesta O(SIN) y usa O(SI) memoria de salida. [FieldLines.cs](src/Electrostatics.Core/Numerics/FieldLines.cs).

El refinamiento y la comparación con casos analíticos se registran en el [informe de validación](VALIDATION_REPORT.md).
