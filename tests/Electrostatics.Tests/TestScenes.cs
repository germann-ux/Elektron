using System.Collections.Immutable;
using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;

namespace Electrostatics.Tests;

internal static class TestScenes
{
    internal static Charge Source(double coulombs, double x, double y = 0) =>
        new(Guid.NewGuid(), "Fuente", coulombs, new(x, y));

    internal static Probe Sensor(double x, double y = 0, string label = "Sonda") =>
        new(Guid.NewGuid(), label, new(x, y));

    internal static Scene WithCharges(params Charge[] charges) => Scene.Create("Verificación").With(charges: charges.ToImmutableArray());
}
