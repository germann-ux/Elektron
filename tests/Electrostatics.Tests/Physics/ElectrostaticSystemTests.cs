using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Physics;
using Xunit.Abstractions;
using static Electrostatics.Tests.TestScenes;

namespace Electrostatics.Tests.Physics;

public sealed class ElectrostaticSystemTests(ITestOutputHelper output)
{
    private const double RelativeTolerance = 1e-9;
    private const double AbsoluteCancellationTolerance = 1e-8;
    private const double K = 8.9875517923e9;

    [Fact]
    public void Vf01_IsolatedChargeAtOneAndTwoMeters()
    {
        var system = new ElectrostaticSystem(WithCharges(Source(1e-6, 0)));
        var first = system.SampleAt(new(1, 0));
        var second = system.SampleAt(new(2, 0));

        CheckRelative("Eₓ (1 m)", 8_987.5517923, first.Field.Components.Value!.Value.X);
        CheckRelative("Eₓ (2 m)", 2_246.8879481, second.Field.Components.Value!.Value.X);
        CheckZero("Eᵧ (1 m)", first.Field.Components.Value!.Value.Y);
        CheckZero("Eᵧ (2 m)", second.Field.Components.Value!.Value.Y);
        CheckRelative("|E| (1 m)", 8_987.5517923, first.Field.Magnitude.Value!.Value);
        CheckRelative("V (2 m)", 4_493.77589615, second.Potential.Value!.Value);
        Assert.Equal(0, first.Field.DirectionRadians.Value);
        Assert.Equal(ReadingState.Valid, first.Field.DirectionRadians.State);
    }

    [Fact]
    public void Vf02_MidpointForEqualSignsAndDipole()
    {
        var probe = Sensor(0);
        var left = Source(1e-6, -1);
        var right = Source(1e-6, 1);
        var scene = WithCharges(left, right).With(probes: [probe]);
        var equal = new ElectrostaticSystem(scene).MeasureProbe(probe.Id).Measurement;

        CheckZero("Eₓ iguales", equal.Total.Field.Components.Value!.Value.X);
        CheckZero("Eᵧ iguales", equal.Total.Field.Components.Value!.Value.Y);
        CheckRelative("V iguales", 17_975.1035846, equal.Total.Potential.Value!.Value);
        Assert.Equal(ReadingState.Zero, equal.Total.Field.Magnitude.State);
        Assert.Equal(ReadingState.Undefined, equal.Total.Field.DirectionRadians.State);
        Assert.Equal(2, equal.Contributions.Length);
        Assert.Equal(equal.Contributions[0].Sample.Field.Components.Value, -equal.Contributions[1].Sample.Field.Components.Value!.Value);

        var dipole = scene.With(charges: [left, right with { Coulombs = -1e-6 }]);
        var opposite = new ElectrostaticSystem(dipole).MeasureProbe(probe.Id).Measurement.Total;
        CheckZero("V dipolo", opposite.Potential.Value!.Value);
        CheckRelative("|E| dipolo", 17_975.1035846, opposite.Field.Magnitude.Value!.Value);
        Assert.Equal(ReadingState.Zero, opposite.Potential.State);
        Assert.True(opposite.Field.Components.Value!.Value.X > 0);
    }

    [Fact]
    public void Vf03_PairForcesEnergyAndSingularProbe()
    {
        var a = Source(1e-6, 0);
        var b = Source(1e-6, 1);
        var probe = Sensor(0);
        var system = new ElectrostaticSystem(WithCharges(a, b).With(probes: [probe]));
        var forceA = system.AnalyzeForce(a.Id);
        var forceB = system.AnalyzeForce(b.Id);
        var energy = system.AnalyzeEnergy();
        var singular = system.MeasureProbe(probe.Id).Measurement;

        CheckRelative("Fₐ (N)", -0.0089875517923, forceA.Total.Components.Value!.Value.X);
        CheckRelative("Fᵦ (N)", 0.0089875517923, forceB.Total.Components.Value!.Value.X);
        CheckRelative("|F| (N)", 0.0089875517923, forceA.Total.Magnitude.Value!.Value);
        CheckRelative("U (J)", 0.0089875517923, energy.Total.Value!.Value);
        CheckZero("Fₐᵧ (N)", forceA.Total.Components.Value!.Value.Y);
        Assert.Equal(b.Id, Assert.Single(forceA.Contributions).SourceId);
        Assert.Equal(new PairEnergy(a.Id, b.Id, energy.Total), Assert.Single(energy.Pairs));
        Assert.Equal(ReadingState.Undefined, singular.Total.Potential.State);
        Assert.Equal(ReadingState.Undefined, singular.Total.Field.Components.State);
        Assert.Null(singular.Total.Field.Components.Value);
        Assert.Equal(ReadingState.Undefined, singular.Contributions[0].Sample.Potential.State);
        Assert.Equal(ReadingState.Valid, singular.Contributions[1].Sample.Potential.State);
    }

    [Fact]
    public void NeutralSourcesContributeZeroAndNeutralTargetNeedsDefinedExternalField()
    {
        var active = Source(-1e-6, 0);
        var neutral = Source(0, 0);
        var another = Source(0, 1);
        var system = new ElectrostaticSystem(WithCharges(active, neutral, another));

        Assert.Equal(ReadingState.Zero, system.AnalyzeForce(active.Id).Total.Magnitude.State);
        Assert.Equal(ReadingState.Undefined, system.AnalyzeForce(neutral.Id).Total.Magnitude.State);
        Assert.Equal(ReadingState.Zero, system.AnalyzeForce(another.Id).Total.Magnitude.State);
        Assert.Equal(ReadingState.Zero, system.AnalyzeEnergy().Total.State);
        Assert.Equal(3, system.AnalyzeEnergy().Pairs.Length);
        Assert.All(system.AnalyzeEnergy().Pairs, pair => Assert.Equal(ReadingState.Zero, pair.Energy.State));
        var measured = system.Measure(new(1, 1));
        Assert.Equal(AngleOf(new(-1, -1)), measured.Total.Field.DirectionRadians.Value);
        Assert.True(measured.Total.Potential.Value < 0);
        Assert.Equal(ReadingState.Zero, measured.Contributions[1].Sample.Potential.State);
        var neutralOnly = new ElectrostaticSystem(WithCharges(neutral)).SampleAt(neutral.Position);
        Assert.Equal(ReadingState.Zero, neutralOnly.Field.Components.State);
        Assert.Equal(ReadingState.Zero, neutralOnly.Potential.State);
    }

    [Fact]
    public void AttractionAndPairCountingForThreeSources()
    {
        var a = Source(1e-6, 0);
        var b = Source(-1e-6, 1);
        var c = Source(2e-6, 2);
        var system = new ElectrostaticSystem(WithCharges(a, b, c));
        var force = system.AnalyzeForce(a.Id);
        var energy = system.AnalyzeEnergy();

        CheckRelative("Atracción A-B", K * 1e-12, force.Contributions[0].Force.Components.Value!.Value.X);
        CheckRelative("Repulsión A-C", -K * 0.5e-12, force.Contributions[1].Force.Components.Value!.Value.X);
        CheckRelative("Fₐ total", K * 0.5e-12, force.Total.Components.Value!.Value.X);
        Assert.Equal(new[] { (a.Id, b.Id), (a.Id, c.Id), (b.Id, c.Id) }, energy.Pairs.Select(p => (p.FirstId, p.SecondId)));
        CheckRelative("U total", -2 * K * 1e-12, energy.Total.Value!.Value);
    }

    [Fact]
    public void OverflowUnderflowAndFiniteIntermediateRecoveryHaveExplicitStates()
    {
        var huge = new ElectrostaticSystem(WithCharges(Source(double.MaxValue, -double.MaxValue)));
        var far = huge.SampleAt(new(double.MaxValue, 0));
        var near = new ElectrostaticSystem(WithCharges(Source(double.Epsilon, 0))).SampleAt(new(double.Epsilon, 0));
        var tiny = new ElectrostaticSystem(WithCharges(Source(double.Epsilon, 0))).SampleAt(new(1e150, 0));
        var diagonal = new ElectrostaticSystem(WithCharges(Source(2.4 * (double.MaxValue / K), 0))).SampleAt(new(1, 1));

        CheckRelative("V pese a que Δx excede double", K / 2, far.Potential.Value!.Value);
        CheckRelative("E pese a que Δx excede double", K / 2 / double.MaxValue / 2, far.Field.Magnitude.Value!.Value);
        CheckRelative("V subnormal en distancia y carga", K, near.Potential.Value!.Value);
        Assert.Equal(ReadingState.OutOfRange, near.Field.Components.State);
        Assert.Equal(ReadingState.OutOfRange, near.Field.X.State);
        Assert.Equal(ReadingState.Zero, near.Field.Y.State);
        Assert.Equal(0, near.Field.Y.Value);
        Assert.Equal(ReadingState.OutOfRange, near.Field.Magnitude.State);
        Assert.Null(near.Field.Magnitude.Value);
        Assert.Equal(ReadingState.OutOfRange, tiny.Potential.State);
        Assert.Equal(ReadingState.OutOfRange, tiny.Field.Magnitude.State);
        Assert.Equal(ReadingState.Valid, diagonal.Field.Components.State);
        Assert.Equal(ReadingState.OutOfRange, diagonal.Field.Magnitude.State);
        Assert.Equal(Math.PI / 4, diagonal.Field.DirectionRadians.Value!.Value, 14);
    }

    [Fact]
    public void CompensatedSuperpositionRecoversAResidualWhenLargeTermsCancel()
    {
        var a = Source(double.MaxValue, -1);
        var b = Source(double.MaxValue, 1);
        var regular = Source(1e-6, -2);
        var sample = new ElectrostaticSystem(WithCharges(a, regular, b)).Measure(Vector2D.Zero);
        Assert.Equal(ReadingState.OutOfRange, sample.Contributions[0].Sample.Field.Magnitude.State);
        Assert.Equal(ReadingState.OutOfRange, sample.Total.Potential.State);
        CheckRelative("Residuo de campo", K * 1e-6 / 4, sample.Total.Field.Components.Value!.Value.X);

        var first = Source(1e150, -0.5);
        var second = Source(1e150, 0.5);
        var analysis = new ElectrostaticSystem(WithCharges(first, second)).AnalyzeEnergy();
        Assert.Equal(ReadingState.OutOfRange, analysis.Total.State);
        Assert.Null(analysis.Total.Value);
    }

    [Fact]
    public void ProbeMeasurementsIgnoreCameraAndLayerParameters()
    {
        var sensor = Sensor(0.341, -0.28);
        var original = WithCharges(Source(-2e-6, 1, -2), Source(1e-6, -1)).With(probes: [sensor]);
        var adjusted = original.With(camera: new(new(1e5, -1e5), Camera.MaxScale),
            display: original.Display with { VectorColumns = 2, PotentialRows = 257, PotentialMax = 1, EnabledLayers = Layer.None });

        var first = new ElectrostaticSystem(original).MeasureProbe(sensor.Id).Measurement;
        var second = new ElectrostaticSystem(adjusted).MeasureProbe(sensor.Id).Measurement;
        Assert.Equal(first.Total, second.Total);
        Assert.Equal(first.Contributions.AsEnumerable(), second.Contributions.AsEnumerable());
        Assert.Equal(new ElectrostaticSystem(original).SampleAt(sensor.Position), first.Total);
    }

    private static double AngleOf(Vector2D vector) => Math.Atan2(vector.Y, vector.X);

    private void CheckRelative(string name, double expected, double actual)
    {
        var relative = Math.Abs((actual - expected) / expected);
        output.WriteLine(FormattableString.Invariant($"{name} | esperado {expected:R} | observado {actual:R} | err rel {relative:R}"));
        Assert.True(double.IsFinite(actual) && relative <= RelativeTolerance, name);
    }

    private void CheckZero(string name, double actual)
    {
        output.WriteLine(FormattableString.Invariant($"{name} | esperado 0 | observado {actual:R} | err abs {Math.Abs(actual):R}"));
        Assert.InRange(Math.Abs(actual), 0, AbsoluteCancellationTolerance);
    }
}
