using System.Collections.Immutable;
using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Units;
using Electrostatics.Core.Validation;
using static Electrostatics.Tests.TestScenes;

namespace Electrostatics.Tests.Domain;

public sealed class DomainTests
{
    [Theory]
    [InlineData(ChargeUnit.Coulomb, 1, "C")]
    [InlineData(ChargeUnit.Millicoulomb, 0.001, "mC")]
    [InlineData(ChargeUnit.Microcoulomb, 0.000001, "μC")]
    [InlineData(ChargeUnit.Nanocoulomb, 0.000000001, "nC")]
    public void ChargeUnitsRoundTripSignedValuesAndZero(ChargeUnit unit, double factor, string symbol)
    {
        Assert.Equal(symbol, ChargeUnits.Symbol(unit));
        Assert.Equal(-2.5 * factor, ChargeUnits.ToCoulombs(-2.5, unit));
        Assert.Equal(-2.5, ChargeUnits.FromCoulombs(-2.5 * factor, unit), 14);
        Assert.Equal(0, ChargeUnits.ToCoulombs(0, unit));
    }

    [Fact]
    public void ConversionsRejectInvalidInputAndUnrepresentableOutput()
    {
        Assert.Throws<SceneValidationException>(() => ChargeUnits.ToCoulombs(double.Epsilon, ChargeUnit.Nanocoulomb));
        Assert.Throws<SceneValidationException>(() => ChargeUnits.FromCoulombs(double.MaxValue, ChargeUnit.Microcoulomb));
        Assert.Throws<SceneValidationException>(() => ChargeUnits.ToCoulombs(double.NaN, ChargeUnit.Coulomb));
        Assert.Throws<SceneValidationException>(() => ChargeUnits.ToCoulombs(1, (ChargeUnit)10));
    }

    [Fact]
    public void VectorOperationsWorkWithoutFloatRoundingOrNaiveNormOverflow()
    {
        var a = new Vector2D(3, 4);
        var b = new Vector2D(-1, 2);
        Assert.Equal(new Vector2D(2, 6), a + b);
        Assert.Equal(new Vector2D(4, 2), a - b);
        Assert.Equal(new Vector2D(-3, -4), -a);
        Assert.Equal(a, a * 8 / 8);
        Assert.Equal(5, a.Dot(b));
        Assert.Equal(5, a.Length);
        Assert.InRange(new Vector2D(1e308, 1e308).Length, 1.4142e308, 1.4143e308);
        Assert.Equal(Math.BitIncrement(1.0) - 1.0, (new Vector2D(Math.BitIncrement(1.0), 0) - new Vector2D(1, 0)).X);
    }

    [Fact]
    public void CoincidenceUsesExactCoordinatesAndOnlyActiveSources()
    {
        var a = Source(1, 0);
        var b = Source(-1, -0.0);
        var error = Assert.Throws<SceneValidationException>(() => WithCharges(a, b));
        Assert.Equal("charges[1].position", error.ParamName);

        var near = b with { Position = new(double.Epsilon, 0) };
        Assert.Equal(2, WithCharges(a, near).Charges.Length);
        Assert.Single(WithCharges(a, b with { Coulombs = 0 }).With(probes: [Sensor(0)]).Probes);
    }

    [Fact]
    public void SceneValidatesFinitenessLimitsIdentityAndSettings()
    {
        var scene = Scene.Create();
        var a = Source(1, 0);
        Assert.Equal("probes[0].id", Assert.Throws<SceneValidationException>(() =>
            scene.With(charges: [a], probes: [Sensor(1) with { Id = a.Id }])).ParamName);
        Assert.Equal("charges[0].coulombs", Assert.Throws<SceneValidationException>(() =>
            scene.With(charges: [a with { Coulombs = double.PositiveInfinity }])).ParamName);
        Assert.Equal("probes[0].position.y", Assert.Throws<SceneValidationException>(() =>
            scene.With(probes: [Sensor(1, double.NaN)])).ParamName);
        Assert.Throws<SceneValidationException>(() => scene.With(name: " "));
        Assert.Throws<SceneValidationException>(() => scene.With(charges: [a with { Label = "x\n" }]));
        Assert.Throws<SceneValidationException>(() => scene.With(name: "\uD800"));
        Assert.Equal("Medición ⚡", scene.With(name: "Medición ⚡").Name);
        Assert.Equal("Laboratorio 🧪", scene.With(name: "Laboratorio 🧪").Name);
        var charges = Enumerable.Range(0, 101).Select(x => Source(1, x)).ToImmutableArray();
        var probes = Enumerable.Range(0, 101).Select(x => Sensor(x)).ToImmutableArray();
        Assert.Equal(100, scene.With(charges: charges[..100], probes: probes[..100]).Charges.Length);
        Assert.Throws<SceneValidationException>(() => scene.With(charges: charges));
        Assert.Throws<SceneValidationException>(() => scene.With(probes: probes));
        Assert.Throws<SceneValidationException>(() => scene.With(display: scene.Display with { EnabledLayers = (Layer)512 }));
        Assert.Throws<SceneValidationException>(() => scene.With(display: scene.Display with { VectorRows = 258 }));
        Assert.Throws<SceneValidationException>(() => scene.With(display: scene.Display with { PotentialMin = 0 }));
        Assert.Throws<SceneValidationException>(() => scene.With(display: scene.Display with { ContourLevels = [0, 0] }));
        Assert.Throws<SceneValidationException>(() => scene.With(camera: new(Vector2D.Zero, 0)));
    }

    [Fact]
    public void CameraIsReversibleAndZoomPreservesTheWorldAnchor()
    {
        var view = new Viewport(820, 640);
        var camera = new Camera(new(3, -2), 75);
        var point = new Vector2D(-0.25, 1.2);
        var pixel = camera.ToScreen(point, view);

        Assert.True(pixel.Y < view.Center.Y);
        Close(point, camera.ToWorld(pixel, view));
        var zoomed = camera.ZoomAt(1.7, pixel, view);
        Close(point, zoomed.ToWorld(pixel, view));
        Assert.Equal(Camera.MaxScale, camera.ZoomAt(double.MaxValue, pixel, view).PixelsPerMeter);
        Assert.Equal(Camera.MinScale, camera.ZoomAt(double.Epsilon, pixel, view).PixelsPerMeter);

        var delta = new Vector2D(50, -45);
        Close(pixel + delta, camera.Pan(delta, view).ToScreen(point, view));
        Assert.Equal(Vector2D.Zero, camera.AtOrigin().Center);
    }

    [Fact]
    public void FrameAndGridUseMetersPaddingAndAxisVisibility()
    {
        var view = new Viewport(800, 400);
        var p = new Vector2D(-3, -1);
        var q = new Vector2D(5, 1);
        var framed = Camera.Frame([p, q], view, 30);
        Assert.Equal(new Vector2D(1, 0), framed.Center);
        Assert.InRange(framed.ToScreen(p, view).X, 30, 770);
        Assert.InRange(framed.ToScreen(q, view).Y, 30, 370);
        Assert.Equal(1, Camera.Default.GridSpacing());
        Assert.Equal(2, new Camera(Vector2D.Zero, 40).GridSpacing());
        Assert.Equal(5, new Camera(Vector2D.Zero, 20).GridSpacing());
        Close(new(2, -1), Camera.Default.Snap(new(1.6, -1.2)));
        var grid = GridLayout.Calculate(Camera.Default, view, 70);
        Assert.True(grid.ShowXAxis && grid.ShowYAxis && grid.ShowOrigin);
        Assert.Equal(new double[] { -4, -3, -2, -1, 0, 1, 2, 3, 4 }, grid.VerticalLines);
        Assert.Equal(new double[] { -2, -1, 0, 1, 2 }, grid.HorizontalLines);
        var away = GridLayout.Calculate(new(new(50, 0), 100), view, 70, includeGrid: false);
        Assert.True(away.ShowXAxis);
        Assert.False(away.ShowYAxis || away.ShowOrigin);
        Assert.Empty(away.VerticalLines);
        Assert.Throws<SceneValidationException>(() => Camera.Frame([new(-1e20, 0), new(1e20, 0)], view));
    }

    private static void Close(Vector2D expected, Vector2D actual) =>
        Assert.InRange((expected - actual).Length, 0, 1e-10);
}
