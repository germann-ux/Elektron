using System.Collections.Immutable;
using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Physics;
using Electrostatics.Core.Validation;

namespace Electrostatics.Core.Numerics;

public enum FieldLineSense { AlongField, AgainstField }
public enum LineStop { Boundary, Source, WeakField, StepLimit, PrecisionLimit }

public sealed record FieldLineOptions(
    double SeedRadius, double CaptureRadius, double MinimumStep, double MaximumStep,
    double PositionTolerance, double MinimumField, int MaxAttempts = 1024, int SeedsPerCharge = 8)
{
    public static FieldLineOptions ForBounds(WorldBounds bounds, int seedsPerCharge = 8)
    {
        bounds.Validate();
        var span = Math.Min(bounds.Width, bounds.Height);
        var options = new FieldLineOptions(span / 100, span / 500, span / 100_000, span / 45,
            span / 100_000, 1e-12, SeedsPerCharge: seedsPerCharge);
        options.Validate();
        return options;
    }

    internal void Validate()
    {
        Positive(CaptureRadius, nameof(CaptureRadius));
        Positive(SeedRadius, nameof(SeedRadius));
        Positive(MinimumStep, nameof(MinimumStep));
        Positive(MaximumStep, nameof(MaximumStep));
        Positive(PositionTolerance, nameof(PositionTolerance));
        Rules.Require(SeedRadius > CaptureRadius, nameof(SeedRadius), "La semilla debe quedar fuera del radio de detención.");
        Rules.Require(MaximumStep >= MinimumStep, nameof(MaximumStep), "El paso máximo debe ser igual o mayor que el mínimo.");
        Rules.Require(double.IsFinite(MinimumField) && MinimumField >= 0, nameof(MinimumField),
            "El umbral de campo debe ser finito y no negativo.");
        Rules.Require(MaxAttempts is >= 1 and <= 8192, nameof(MaxAttempts), "Usa entre 1 y 8192 intentos por línea.");
        Rules.Require(SeedsPerCharge is >= 1 and <= DisplaySettings.MaxSeedsPerCharge, nameof(SeedsPerCharge),
            $"Usa entre 1 y {DisplaySettings.MaxSeedsPerCharge} semillas por carga.");
    }

    private static void Positive(double value, string parameter) =>
        Rules.Require(double.IsFinite(value) && value > 0, parameter, "Usa una longitud positiva y finita.");
}

public sealed record FieldLine(ImmutableArray<Vector2D> Points, FieldLineSense Sense, LineStop Stop,
    Guid? SeedChargeId, Guid? ReachedChargeId);

public static class FieldLines
{
    public static ImmutableArray<FieldLine> Generate(ElectrostaticSystem system, WorldBounds bounds,
        FieldLineOptions options, CancellationToken cancellationToken = default)
    {
        bounds.Validate();
        options.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        var lines = ImmutableArray.CreateBuilder<FieldLine>();
        foreach (var charge in system.ActiveCharges)
        {
            var sense = charge.Coulombs > 0 ? FieldLineSense.AlongField : FieldLineSense.AgainstField;
            for (var i = 0; i < options.SeedsPerCharge; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var angle = Math.Tau * i / options.SeedsPerCharge;
                var seed = charge.Position + new Vector2D(Math.Cos(angle), Math.Sin(angle)) * options.SeedRadius;
                if (bounds.Contains(seed) && (seed - charge.Position).Length > options.CaptureRadius)
                    lines.Add(Integrate(system, bounds, seed, sense, options, charge.Id, cancellationToken));
            }
        }

        return lines.ToImmutable();
    }

    public static FieldLine Trace(ElectrostaticSystem system, WorldBounds bounds, Vector2D seed,
        FieldLineSense sense, FieldLineOptions options, CancellationToken cancellationToken = default)
    {
        bounds.Validate();
        options.Validate();
        Rules.Require(bounds.Contains(seed), nameof(seed), "La semilla debe estar en la región de cálculo.");
        Rules.Require(Enum.IsDefined(sense), nameof(sense), "El sentido de integración no está admitido.");
        return Integrate(system, bounds, seed, sense, options, null, cancellationToken);
    }

    private static FieldLine Integrate(ElectrostaticSystem system, WorldBounds bounds, Vector2D position,
        FieldLineSense sense, FieldLineOptions options, Guid? seedId, CancellationToken token)
    {
        var points = ImmutableArray.CreateBuilder<Vector2D>();
        points.Add(position);
        var step = options.MaximumStep;
        var sign = sense == FieldLineSense.AlongField ? 1 : -1;

        for (var attempt = 0; attempt < options.MaxAttempts; attempt++)
        {
            token.ThrowIfCancellationRequested();
            var nearest = Nearest(system, position);
            if (nearest.Distance <= options.CaptureRadius)
                return Finish(LineStop.Source, nearest.Id);
            if (!system.TryFieldDirection(position, options.MinimumField, out var direction))
                return Finish(LineStop.WeakField);

            var localStep = Math.Max(options.MinimumStep, (nearest.Distance - options.CaptureRadius / 2) / 2);
            var h = Math.Min(step, localStep);
            var tangent = position + direction * (sign * h);
            if (tangent == position)
            {
                if (h >= Math.Min(options.MaximumStep, localStep))
                    return Finish(LineStop.PrecisionLimit);
                step = Math.Min(options.MaximumStep, step * 2);
                continue;
            }

            if (!TryRk4(position, h, out var full) || !TryRk4(position, h / 2, out var midpoint) ||
                !TryRk4(midpoint, h / 2, out var refined))
            {
                if (h > options.MinimumStep)
                {
                    step = Math.Max(options.MinimumStep, h / 2);
                    continue;
                }

                if (tangent.IsFinite && TryStop(position, tangent, bounds, system, options.CaptureRadius, out var hit))
                    return AtEvent(position, tangent, hit);
                return Finish(tangent.IsFinite ? LineStop.WeakField : LineStop.PrecisionLimit);
            }

            var error = (refined - full).Length / 15;
            if (error > options.PositionTolerance)
            {
                if (h <= options.MinimumStep)
                    return Finish(LineStop.PrecisionLimit);
                step = Math.Max(options.MinimumStep, h / 2);
                continue;
            }
            if (TryStop(position, midpoint, bounds, system, options.CaptureRadius, out var firstHit))
                return AtEvent(position, midpoint, firstHit);
            if (TryStop(midpoint, refined, bounds, system, options.CaptureRadius, out var secondHit))
            {
                if (midpoint != position)
                    points.Add(midpoint);
                return AtEvent(midpoint, refined, secondHit);
            }
            if (refined == position)
                return Finish(LineStop.PrecisionLimit);

            position = refined;
            points.Add(position);
            step = error < options.PositionTolerance / 32 ? Math.Min(options.MaximumStep, h * 2) : h;
        }

        return Finish(LineStop.StepLimit);

        bool TryRk4(Vector2D start, double length, out Vector2D end)
        {
            end = default;
            var signed = sign * length;
            if (!DirectionAt(start, out var k1) ||
                !DirectionAt(start + k1 * (signed / 2), out var k2) ||
                !DirectionAt(start + k2 * (signed / 2), out var k3) ||
                !DirectionAt(start + k3 * signed, out var k4))
                return false;

            end = start + ((k1 + k2 * 2 + k3 * 2 + k4) / 6) * signed;
            return end.IsFinite;
        }

        bool DirectionAt(Vector2D point, out Vector2D direction)
        {
            direction = default;
            return point.IsFinite && system.TryFieldDirection(point, options.MinimumField, out direction);
        }

        FieldLine AtEvent(Vector2D first, Vector2D last, StopEvent hit)
        {
            var endpoint = first + (last - first) * hit.Fraction;
            endpoint = new(Math.Clamp(endpoint.X, bounds.MinX, bounds.MaxX),
                Math.Clamp(endpoint.Y, bounds.MinY, bounds.MaxY));
            if (endpoint != points[^1])
                points.Add(endpoint);
            return Finish(hit.Stop, hit.Id);
        }

        FieldLine Finish(LineStop stop, Guid? id = null) => new(points.ToImmutable(), sense, stop, seedId, id);
    }

    private static (double Distance, Guid? Id) Nearest(ElectrostaticSystem system, Vector2D point)
    {
        var distance = double.PositiveInfinity;
        Guid? id = null;
        foreach (var source in system.ActiveCharges)
        {
            var d = (point - source.Position).Length;
            if (d < distance)
                (distance, id) = (d, source.Id);
        }
        return (distance, id);
    }

    private readonly record struct StopEvent(double Fraction, LineStop Stop, Guid? Id);

    private static bool TryStop(Vector2D start, Vector2D end, WorldBounds bounds, ElectrostaticSystem system,
        double radius, out StopEvent hit)
    {
        var delta = end - start;
        var earliest = double.PositiveInfinity;
        if (end.X < bounds.MinX) earliest = Math.Min(earliest, (bounds.MinX - start.X) / delta.X);
        if (end.X > bounds.MaxX) earliest = Math.Min(earliest, (bounds.MaxX - start.X) / delta.X);
        if (end.Y < bounds.MinY) earliest = Math.Min(earliest, (bounds.MinY - start.Y) / delta.Y);
        if (end.Y > bounds.MaxY) earliest = Math.Min(earliest, (bounds.MaxY - start.Y) / delta.Y);
        hit = new(earliest, LineStop.Boundary, null);

        var length = delta.Length;
        if (length > 0 && double.IsFinite(length))
        {
            var tangent = delta / length;
            foreach (var source in system.ActiveCharges)
            {
                var offset = source.Position - start;
                if (offset.Length - radius > length)
                    continue;

                var projection = offset.Dot(tangent);
                var perpendicular = Math.Abs(offset.X * tangent.Y - offset.Y * tangent.X);
                if (projection <= 0 || perpendicular > radius)
                    continue;
                var relative = perpendicular / radius;
                var chord = radius * Math.Sqrt((1 - relative) * (1 + relative));
                var time = Math.Max(0, (projection - chord) / length);
                if (time <= 1 && time <= hit.Fraction)
                    hit = new(time, LineStop.Source, source.Id);
            }
        }

        return double.IsFinite(hit.Fraction);
    }
}
