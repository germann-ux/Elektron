using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Validation;

namespace Electrostatics.Core.Domain.Scenes;

public readonly record struct Viewport(double Width, double Height)
{
    public Vector2D Center => new(Width / 2, Height / 2);

    internal void Validate()
    {
        Rules.Require(Width is >= 1 and <= 1_000_000, nameof(Width), "El ancho visible debe estar entre 1 y 1 000 000 píxeles.");
        Rules.Require(Height is >= 1 and <= 1_000_000, nameof(Height), "El alto visible debe estar entre 1 y 1 000 000 píxeles.");
    }
}

public readonly record struct WorldBounds(double MinX, double MinY, double MaxX, double MaxY)
{
    public double Width => MaxX - MinX;
    public double Height => MaxY - MinY;

    public bool Contains(Vector2D point) =>
        point.X >= MinX && point.X <= MaxX && point.Y >= MinY && point.Y <= MaxY;

    public void Validate()
    {
        Rules.Require(double.IsFinite(Width) && Width > 0, nameof(Width), "El intervalo X debe ser positivo y representable.");
        Rules.Require(double.IsFinite(Height) && Height > 0, nameof(Height), "El intervalo Y debe ser positivo y representable.");
    }
}

public readonly record struct Camera(Vector2D Center, double PixelsPerMeter)
{
    public const double MinScale = 1e-9;
    public const double MaxScale = 1e12;
    public static Camera Default => new(Vector2D.Zero, 100);

    internal void Validate()
    {
        Rules.Require(Center.IsFinite, nameof(Center), "El centro de cámara debe ser finito.");
        Rules.Require(PixelsPerMeter is >= MinScale and <= MaxScale, nameof(PixelsPerMeter),
            "La escala de cámara debe estar entre 1e-9 y 1e12 píxeles por metro.");
    }

    public Vector2D ToScreen(Vector2D world, Viewport viewport)
    {
        Validate();
        viewport.Validate();
        var delta = (world - Center) * PixelsPerMeter;
        return Finite(viewport.Center + new Vector2D(delta.X, -delta.Y));
    }

    public Vector2D ToWorld(Vector2D pixel, Viewport viewport)
    {
        Validate();
        viewport.Validate();
        var offset = (pixel - viewport.Center) / PixelsPerMeter;
        return Finite(Center + new Vector2D(offset.X, -offset.Y));
    }

    public Camera Pan(Vector2D pixelDelta, Viewport viewport) =>
        this with { Center = ToWorld(viewport.Center - pixelDelta, viewport) };

    public Camera ZoomAt(double factor, Vector2D pixelAnchor, Viewport viewport)
    {
        Rules.Require(double.IsFinite(factor) && factor > 0, nameof(factor), "El factor de zoom debe ser positivo y finito.");
        var anchor = ToWorld(pixelAnchor, viewport);
        var zoomed = this with { PixelsPerMeter = Math.Clamp(PixelsPerMeter * factor, MinScale, MaxScale) };
        if (zoomed.PixelsPerMeter == PixelsPerMeter)
            return this;
        var offset = (pixelAnchor - viewport.Center) / zoomed.PixelsPerMeter;
        return zoomed with { Center = Finite(anchor - new Vector2D(offset.X, -offset.Y)) };
    }

    public Camera AtOrigin() => this with { Center = Vector2D.Zero };

    public WorldBounds VisibleBounds(Viewport viewport)
    {
        var min = ToWorld(new(0, viewport.Height), viewport);
        var max = ToWorld(new(viewport.Width, 0), viewport);
        var bounds = new WorldBounds(min.X, min.Y, max.X, max.Y);
        bounds.Validate();
        return bounds;
    }

    public double GridSpacing(double targetPixels = 70)
    {
        Validate();
        Rules.Require(targetPixels is >= 20 and <= 250, nameof(targetPixels), "El objetivo debe estar entre 20 y 250 píxeles.");
        var ideal = targetPixels / PixelsPerMeter;
        var decade = Math.Pow(10, Math.Floor(Math.Log10(ideal)));
        var normalized = ideal / decade;
        return decade * (normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 5 ? 5 : 10);
    }

    public Vector2D Snap(Vector2D point, double targetPixels = 70)
    {
        var spacing = GridSpacing(targetPixels);
        return Finite(new(Math.Round(point.X / spacing) * spacing, Math.Round(point.Y / spacing) * spacing));
    }

    public static Camera Frame(IEnumerable<Vector2D> positions, Viewport viewport, double padding = 32)
    {
        ArgumentNullException.ThrowIfNull(positions);
        viewport.Validate();
        Rules.Require(double.IsFinite(padding) && padding >= 0 && padding < Math.Min(viewport.Width, viewport.Height) / 2,
            nameof(padding), "El margen debe dejar un área de encuadre positiva.");
        using var points = positions.GetEnumerator();
        if (!points.MoveNext())
            return Default;

        var min = Finite(points.Current);
        var max = min;
        while (points.MoveNext())
        {
            var next = Finite(points.Current);
            min = new(Math.Min(min.X, next.X), Math.Min(min.Y, next.Y));
            max = new(Math.Max(max.X, next.X), Math.Max(max.Y, next.Y));
        }

        var center = new Vector2D(Midpoint(min.X, max.X), Midpoint(min.Y, max.Y));
        var extent = max - min;
        if (extent == Vector2D.Zero)
        {
            var centered = Default with { Center = center };
            centered.VisibleBounds(viewport);
            return centered;
        }
        var scale = Math.Min((viewport.Width - 2 * padding) / extent.X, (viewport.Height - 2 * padding) / extent.Y);
        Rules.Require(scale >= MinScale, nameof(positions), "El conjunto supera la extensión de encuadre admitida.");
        var result = new Camera(center, Math.Min(scale, MaxScale));
        result.VisibleBounds(viewport);
        return result;
    }

    private static double Midpoint(double min, double max) =>
        double.IsFinite(max - min) ? min + (max - min) / 2 : min / 2 + max / 2;

    private static Vector2D Finite(Vector2D value)
    {
        Rules.Require(value.IsFinite, nameof(value), "Las coordenadas exceden el rango numérico de la cámara.");
        return value;
    }
}
