using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Numerics;
using Electrostatics.Core.Physics;
using Electrostatics.Core.Validation;
using Xunit.Abstractions;
using static Electrostatics.Tests.TestScenes;

namespace Electrostatics.Tests.Physics;

public sealed class NumericsTests(ITestOutputHelper output)
{
    private static readonly WorldBounds Bounds = new(-3, -2, 3, 2);

    [Fact]
    public void VectorGridIncludesBoundariesAndRetainsPhysicalDirectionAndSingularity()
    {
        var system = new ElectrostaticSystem(WithCharges(Source(1e-6, 0)));
        var geometry = new GridGeometry(Bounds, 7, 5);
        var vectors = FieldGrids.SampleVectors(system, geometry);

        Assert.Equal(new Vector2D(-3, -2), geometry.Position(0, 0));
        Assert.Equal(new Vector2D(3, 2), geometry.Position(6, 4));
        Assert.Equal(35, vectors.Values.Length);
        Assert.Equal(ReadingState.Undefined, vectors[3, 2].Magnitude.State);
        Assert.Equal(Math.PI / 2, vectors[3, 3].DirectionRadians.Value);
        Assert.Equal(Math.PI, vectors[2, 2].DirectionRadians.Value);
        Assert.Equal(-vectors[4, 2].Components.Value!.Value, vectors[2, 2].Components.Value);
        Assert.Throws<ArgumentOutOfRangeException>(() => vectors[7, 0]);
        Assert.Throws<SceneValidationException>(() => new GridGeometry(new(1, 0, Math.BitIncrement(1.0), 1), 3, 2));
    }

    [Fact]
    public void PotentialMaskExcludesInteriorUnsampledSourceAndScaleClipsOnlyDisplay()
    {
        var bounds = new WorldBounds(-2, -2, 2, 2);
        var source = Source(1e-6, 0.25, 0.25);
        var negativeSource = Source(-1e-6, -0.5, 1.5);
        var system = new ElectrostaticSystem(WithCharges(source, negativeSource));
        var grid = FieldGrids.SamplePotential(system, new(bounds, 5, 5));
        var scale = new PotentialScale(-100, 200);

        Assert.All(grid.Samples.Values, sample => Assert.Equal(ReadingState.Valid, sample.State));
        Assert.True(grid.IsCellExcluded(2, 2));
        Assert.True(grid.IsCellExcluded(1, 3));
        Assert.False(grid.IsCellExcluded(1, 1));
        Assert.Equal(1, scale.Normalize(grid.Samples[2, 2]));
        Assert.True(grid.Samples[2, 2].Value > 200);
        Assert.Equal(-1, scale.Normalize(grid.Samples[2, 4]));
        Assert.Null(scale.Normalize(system.SampleAt(source.Position).Potential));
        var zero = new ElectrostaticSystem(Scene.Create()).SampleAt(Vector2D.Zero).Potential;
        Assert.Equal(0, scale.Normalize(zero));
    }

    [Fact]
    public void DipoleZeroContourFollowsPerpendicularBisectorAndSaddleBranchesCross()
    {
        var dipole = new ElectrostaticSystem(WithCharges(Source(1e-6, -1), Source(-1e-6, 1)));
        var geometry = new GridGeometry(Bounds, 13, 9);
        var contour = Assert.Single(Equipotentials.Extract(FieldGrids.SamplePotential(dipole, geometry), [0]));
        Assert.Equal(8, contour.Segments.Length);
        Assert.All(contour.Segments, segment =>
        {
            Assert.Equal(0, segment.Start.X);
            Assert.Equal(0, segment.End.X);
        });

        var quadrupole = new ElectrostaticSystem(WithCharges(
            Source(1e-6, -2, -2), Source(-1e-6, 2, -2), Source(1e-6, 2, 2), Source(-1e-6, -2, 2)));
        var cell = FieldGrids.SamplePotential(quadrupole, new(new(-1, -1, 1, 1), 2, 2));
        var saddle = Assert.Single(Equipotentials.Extract(cell, [0]));
        Assert.Equal(2, saddle.Segments.Length);
        Assert.Contains(saddle.Segments, s => Math.Abs(s.Start.X) < 1e-12 && Math.Abs(s.End.X) < 1e-12);
        Assert.Contains(saddle.Segments, s => Math.Abs(s.Start.Y) < 1e-12 && Math.Abs(s.End.Y) < 1e-12);
        var biased = new ElectrostaticSystem(WithCharges(
            Source(1.1e-6, -2, -2), Source(-1e-6, 2, -2), Source(1e-6, 2, 2), Source(-1e-6, -2, 2)));
        var offCenter = Assert.Single(Equipotentials.Extract(
            FieldGrids.SamplePotential(biased, new(new(-1, -1, 1, 1), 2, 2)), [0]));
        Assert.Equal(2, offCenter.Segments.Length);
        Assert.Contains(offCenter.Segments, s => s.Start.Y == -1 && s.End.X == 1);
    }

    [Fact]
    public void EquipotentialRefinementConvergesToCircleAndFieldIsOrthogonal()
    {
        var system = new ElectrostaticSystem(WithCharges(Source(1e-6, 0)));
        var level = ElectrostaticSystem.CoulombConstant * 1e-6 / 1.13;
        var bounds = new WorldBounds(-2, -2, 2, 2);
        var coarse = Contour(13);
        var fine = Contour(101);
        var coarseError = RadialError(coarse);
        var fineError = RadialError(fine);
        output.WriteLine(FormattableString.Invariant($"Error radial medio (m) | 13x13 {coarseError:R} | 101x101 {fineError:R}"));
        Assert.True(fineError < coarseError / 20);
        Assert.InRange(fineError, 0, 3e-4);

        var maxAlignment = fine.Segments.Max(segment =>
        {
            var tangent = segment.End - segment.Start;
            var midpoint = (segment.End + segment.Start) / 2;
            var field = system.SampleAt(midpoint).Field.Components.Value!.Value;
            return Math.Abs((field / field.Length).Dot(tangent / tangent.Length));
        });
        output.WriteLine(FormattableString.Invariant($"Máximo |E unitario · tangente unitaria| {maxAlignment:R}"));
        Assert.InRange(maxAlignment, 0, 0.025);

        PotentialContour Contour(int size) => Assert.Single(Equipotentials.Extract(
            FieldGrids.SamplePotential(system, new(bounds, size, size)), [level]));
        static double RadialError(PotentialContour contour) =>
            contour.Segments.Average(segment => Math.Abs(segment.Start.Length - 1.13));
    }

    [Fact]
    public void LinesInterpretSignAndStopAtBoundarySourceNullOrBudget()
    {
        var positive = Source(1e-6, 0);
        var negative = Source(-1e-6, 0);
        var options = FieldLineOptions.ForBounds(Bounds, 4);
        var outward = FieldLines.Generate(new(WithCharges(positive)), Bounds, options);
        var reverse = FieldLines.Generate(new(WithCharges(negative)), Bounds, options);

        Assert.Equal(4, outward.Length);
        Assert.Equal(4, reverse.Length);
        Assert.All(outward, line =>
        {
            Assert.Equal(FieldLineSense.AlongField, line.Sense);
            Assert.Equal(positive.Id, line.SeedChargeId);
            Assert.Equal(LineStop.Boundary, line.Stop);
            Assert.True(line.Points[^1].Length > line.Points[0].Length);
            Assert.All(line.Points, p => Assert.True(Bounds.Contains(p)));
        });
        Assert.All(reverse, line =>
        {
            Assert.Equal(FieldLineSense.AgainstField, line.Sense);
            Assert.Equal(LineStop.Boundary, line.Stop);
        });

        var right = Source(-1e-6, 1);
        var left = Source(1e-6, -1);
        var dipole = new ElectrostaticSystem(WithCharges(left, right));
        var crossing = FieldLines.Trace(dipole, Bounds, new(-0.9, 0), FieldLineSense.AlongField, options);
        Assert.Equal(LineStop.Source, crossing.Stop);
        Assert.Equal(right.Id, crossing.ReachedChargeId);
        Assert.InRange(Math.Abs((crossing.Points[^1] - right.Position).Length - options.CaptureRadius), 0, 1e-12);
        Assert.All(crossing.Points, p => Assert.Equal(0, p.Y));

        var equals = new ElectrostaticSystem(WithCharges(left, right with { Coulombs = 1e-6 }));
        Assert.Equal(LineStop.WeakField, FieldLines.Trace(equals, Bounds, Vector2D.Zero,
            FieldLineSense.AlongField, options).Stop);
        Assert.Equal(LineStop.StepLimit, FieldLines.Trace(dipole, Bounds, new(0, 0.25),
            FieldLineSense.AlongField, options with { MaxAttempts = 1 }).Stop);
    }

    [Fact]
    public void CurvedDipoleLineRefinesAndFollowsLocalDirection()
    {
        var system = new ElectrostaticSystem(WithCharges(Source(1e-6, -1), Source(-1e-6, 1)));
        var seed = new Vector2D(-1.2, 1.5);
        var options = FieldLineOptions.ForBounds(Bounds) with { PositionTolerance = 1e-3 };
        var coarse = Trace(options with { MaximumStep = 0.35 });
        var fine = Trace(options with { MaximumStep = 0.04, PositionTolerance = 1e-7 });
        var reference = Trace(options with { MaximumStep = 0.005, PositionTolerance = 1e-10, MaxAttempts = 8192 });
        Assert.Equal(LineStop.Boundary, reference.Stop);
        Assert.Equal(reference.Stop, coarse.Stop);
        Assert.Equal(reference.Stop, fine.Stop);
        var coarseError = (coarse.Points[^1] - reference.Points[^1]).Length;
        var fineError = (fine.Points[^1] - reference.Points[^1]).Length;
        output.WriteLine(FormattableString.Invariant($"Error extremo línea (m) | paso 0.35 {coarseError:R} | paso 0.04 {fineError:R}"));
        Assert.True(fineError < coarseError);
        Assert.InRange(fineError, 0, 0.003);
        for (var i = 1; i < fine.Points.Length; i++)
        {
            var chord = fine.Points[i] - fine.Points[i - 1];
            var local = system.SampleAt(fine.Points[i - 1]).Field.Components.Value!.Value;
            Assert.True((chord / chord.Length).Dot(local / local.Length) > 0.995);
        }

        FieldLine Trace(FieldLineOptions settings) => FieldLines.Trace(system, Bounds, seed,
            FieldLineSense.AlongField, settings);
    }

    [Fact]
    public void BatchesRespectCancellation()
    {
        var system = new ElectrostaticSystem(Scene.Create());
        var token = new CancellationToken(canceled: true);
        var geometry = new GridGeometry(Bounds, 3, 3);
        Assert.Throws<OperationCanceledException>(() => FieldGrids.SampleVectors(system, geometry, token));
        Assert.Throws<OperationCanceledException>(() => FieldGrids.SamplePotential(system, geometry, token));
        Assert.Throws<OperationCanceledException>(() => Equipotentials.Extract(FieldGrids.SamplePotential(system, geometry), [], token));
        Assert.Throws<OperationCanceledException>(() => FieldLines.Generate(system, Bounds, FieldLineOptions.ForBounds(Bounds), token));
    }
}
