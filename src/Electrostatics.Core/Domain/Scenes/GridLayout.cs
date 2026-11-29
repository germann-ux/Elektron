using System.Collections.Immutable;
using Electrostatics.Core.Domain.Entities;

namespace Electrostatics.Core.Domain.Scenes;

public sealed record GridLayout(double SpacingMeters, ImmutableArray<double> VerticalLines,
    ImmutableArray<double> HorizontalLines, bool ShowXAxis, bool ShowYAxis, bool ShowOrigin)
{
    public static GridLayout Calculate(Camera camera, Viewport viewport, double targetPixels,
        bool includeGrid = true, bool includeAxes = true)
    {
        var bounds = camera.VisibleBounds(viewport);
        var step = camera.GridSpacing(targetPixels);
        var xAxis = includeAxes && bounds.MinY <= 0 && bounds.MaxY >= 0;
        var yAxis = includeAxes && bounds.MinX <= 0 && bounds.MaxX >= 0;
        return new(step,
            includeGrid ? Ticks(bounds.MinX, bounds.MaxX, step) : [],
            includeGrid ? Ticks(bounds.MinY, bounds.MaxY, step) : [],
            xAxis, yAxis, includeAxes && bounds.Contains(Vector2D.Zero));
    }

    private static ImmutableArray<double> Ticks(double min, double max, double step)
    {
        var remainder = Math.IEEERemainder(min, step);
        var first = min + (remainder > 0 ? step - remainder : -remainder);
        var count = (int)Math.Ceiling((max - min) / step) + 1;
        var ticks = ImmutableArray.CreateBuilder<double>();
        for (var i = 0; i < count; i++)
        {
            var position = Math.FusedMultiplyAdd(i, step, first);
            if (position > max)
                break;
            if (position >= min && (ticks.Count == 0 || position > ticks[^1]))
                ticks.Add(position);
        }
        return ticks.ToImmutable();
    }
}
