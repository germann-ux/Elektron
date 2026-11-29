using System.Collections.Immutable;
using Electrostatics.Core.Domain.Entities;

namespace Electrostatics.Core.Physics;

public enum ReadingState { Undefined, Zero, Valid, OutOfRange }

public readonly record struct Reading<T> where T : struct
{
    private Reading(ReadingState state, T? value) => (State, Value) = (state, value);

    public ReadingState State { get; }
    public T? Value { get; }

    internal static Reading<T> Undefined => default;
    internal static Reading<T> OutOfRange => new(ReadingState.OutOfRange, null);
    internal static Reading<T> Zero => new(ReadingState.Zero, default(T));
    internal static Reading<T> Valid(T value) => new(ReadingState.Valid, value);
}

public readonly record struct VectorReading(Reading<double> X, Reading<double> Y,
    Reading<double> Magnitude, Reading<double> DirectionRadians)
{
    public Reading<Vector2D> Components
    {
        get
        {
            if (X.State == ReadingState.Undefined || Y.State == ReadingState.Undefined)
                return Reading<Vector2D>.Undefined;
            if (X.Value is not double x || Y.Value is not double y)
                return Reading<Vector2D>.OutOfRange;

            return X.State == ReadingState.Zero && Y.State == ReadingState.Zero
                ? Reading<Vector2D>.Zero : Reading<Vector2D>.Valid(new(x, y));
        }
    }
}

public readonly record struct FieldSample(VectorReading Field, Reading<double> Potential);
public readonly record struct SourceContribution(Guid ChargeId, FieldSample Sample);
public sealed record PointMeasurement(FieldSample Total, ImmutableArray<SourceContribution> Contributions);
public sealed record ProbeMeasurement(Probe Probe, PointMeasurement Measurement);
public readonly record struct ForceContribution(Guid SourceId, VectorReading Force);
public sealed record ForceAnalysis(Guid TargetId, VectorReading Total, ImmutableArray<ForceContribution> Contributions);
public readonly record struct PairEnergy(Guid FirstId, Guid SecondId, Reading<double> Energy);
public sealed record EnergyAnalysis(Reading<double> Total, ImmutableArray<PairEnergy> Pairs);
