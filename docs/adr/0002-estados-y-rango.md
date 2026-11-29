# ADR 0002 · Estados físicos y rango numérico

## Contexto

Los cocientes de Coulomb pueden desbordar valores intermedios incluso cuando el resultado final es representable. Una coincidencia física y un resultado fuera de rango requieren avisos distintos.

## Alternativas

Se consideró operar solo con productos directos de `double`, usar un radio de suavizado y conservar un exponente separado durante la evaluación. El suavizado alteraría el modelo especificado.

## Decisión y justificación

Se conserva una mantisa `double` con exponente binario entero y se aplica suma compensada. `Reading<T>` comunica nulidad, validez, singularidad y rango mediante estados con valor opcional.

## Consecuencias

El motor agrega costo por término y amplía el rango práctico de los intermedios. La aproximación retiene el error de redondeo de `double` y sigue condicionada por cancelaciones extremas. La UI debe consumir el estado de cada magnitud.

[Modelo físico](../../PHYSICAL_MODEL.md) · [Pruebas físicas](../../tests/Electrostatics.Tests/Physics/ElectrostaticSystemTests.cs).
