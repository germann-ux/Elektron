# Modelo físico

El laboratorio evalúa una sección del campo electrostático tridimensional en el plano cartesiano \(z=0\). Las fuentes son cargas puntuales estáticas en vacío. Todas las posiciones están en metros y las cargas en coulombs. El modelo usa \(k = 8.9875517923\times10^9\;\mathrm{N\,m^2/C^2}\), según el SRS. [SRS, capítulo 2](docs/requirements/SRS_Laboratorio_Electrostatica.md).

| Magnitud | Ecuación | Unidad |
| --- | --- | --- |
| Campo de una fuente | \(\mathbf E_i(\mathbf r)=kq_i(\mathbf r-\mathbf r_i)/\|\mathbf r-\mathbf r_i\|^3\) | N/C, equivalente a V/m |
| Campo total | \(\mathbf E=\sum_i\mathbf E_i\) | N/C |
| Potencial total | \(V=\sum_i kq_i/\|\mathbf r-\mathbf r_i\|\) | V |
| Fuerza resultante | \(\mathbf F_i=\sum_{j\ne i}q_i\mathbf E_j(\mathbf r_i)\) | N |
| Energía de interacción | \(U=\sum_{i<j}kq_iq_j/\|\mathbf r_i-\mathbf r_j\|\) | J |

El potencial conserva su signo y toma cero en el infinito. La norma euclidiana determina la magnitud vectorial. La dirección se calcula con `atan2(y, x)` en radianes desde el eje +X, con sentido positivo antihorario. Un ángulo válido de cero apunta a +X. El campo y el potencial se calculan por superposición con sumas independientes. Una configuración simétrica puede anular el campo y conservar un potencial distinto de cero, o viceversa.

El motor informa las contribuciones de cada fuente a una sonda, de cada otra carga sobre una carga seleccionada y de cada par no ordenado a la energía. Excluye la contribución propia en fuerza y la energía propia. Los pares con una carga nula aportan cero a la energía. La fuerza sobre una carga nula es cero si el campo externo está definido.

## Singularidades y rango

| Situación | Resultado |
| --- | --- |
| Fuentes no nulas con coordenadas idénticas | La construcción o edición de escena genera `SceneValidationException`. La prueba de igualdad usa las coordenadas `double` almacenadas. |
| Sonda sobre una fuente no nula | Campo, dirección y potencial totales `Undefined`. Se conservan los estados de las otras contribuciones individuales. |
| Carga nula sobre una fuente no nula | La fuerza sobre la carga nula es `Undefined`. La carga neutra aporta cero al sistema. |
| Magnitud exactamente nula | `Zero` con valor numérico cero. La dirección de un vector nulo es `Undefined`. |
| Magnitud finita y representable | `Valid`. Cada componente y la norma se comprueban por separado. |
| Resultado no nulo que desborda o redondea a cero al convertirse a `double` | `OutOfRange` con valor ausente. La dirección puede seguir definida a partir de las componentes escaladas. |

Si la lectura está indefinida o fuera de rango, `Reading<T>.Value` es `null` para esa magnitud. Los puntos arbitrariamente próximos a una fuente se evalúan con la distancia correspondiente, sin radio de suavizado. Los radios de siembra y detención de líneas se usan exclusivamente en la generación de geometría.

Las mediciones ignoran el zoom y las retículas. El almacenamiento y los cálculos usan SI y `double`. Los factores a coulombs son 1, 10⁻³, 10⁻⁶ y 10⁻⁹ para C, mC, μC y nC. La unidad de presentación pertenece a la configuración. La discretización describe las capas visuales y el redondeo pertenece al consumidor.

El dominio físico excluye movimiento de partículas, radiación, relatividad, conductores extensos, permitividades distintas de la del vacío y simulaciones tridimensionales interactivas. [ElectrostaticSystem.cs](src/Electrostatics.Core/Physics/ElectrostaticSystem.cs) · [Readings.cs](src/Electrostatics.Core/Physics/Readings.cs) · [ChargeUnits.cs](src/Electrostatics.Core/Units/ChargeUnits.cs).
