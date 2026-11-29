using System.Collections.Immutable;
using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Validation;

namespace Electrostatics.Core.Physics;

public sealed class ElectrostaticSystem
{
    public const double CoulombConstant = 8.9875517923e9;
    private static readonly ScaledNumber K = ScaledNumber.FromDouble(CoulombConstant);
    private readonly Scene scene;

    public ElectrostaticSystem(Scene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        this.scene = scene;
        ActiveCharges = scene.Charges.Where(charge => charge.Coulombs != 0).ToImmutableArray();
    }

    public ImmutableArray<Charge> ActiveCharges { get; }

    public FieldSample SampleAt(Vector2D position) => Evaluate(position, null);

    // Integrators can still normalize a field whose magnitude cannot be represented in SI as a double.
    internal bool TryFieldDirection(Vector2D position, double minimum, out Vector2D direction)
    {
        var total = SumAt(position, null);
        var norm = ScaledNumber.Hypot(total.X, total.Y);
        if (!total.Defined || ScaledNumber.CompareMagnitude(norm, ScaledNumber.FromDouble(minimum)) <= 0)
        {
            direction = default;
            return false;
        }

        direction = new((total.X / norm).AtExponent(0), (total.Y / norm).AtExponent(0));
        return true;
    }

    public PointMeasurement Measure(Vector2D position)
    {
        var contributions = ImmutableArray.CreateBuilder<SourceContribution>(scene.Charges.Length);
        var total = Evaluate(position, contributions);
        return new(total, contributions.MoveToImmutable());
    }

    public ProbeMeasurement MeasureProbe(Guid id)
    {
        var probe = scene.Probes.FirstOrDefault(item => item.Id == id)
            ?? throw new KeyNotFoundException($"No se encontró la sonda {id}.");
        return new(probe, Measure(probe.Position));
    }

    public ImmutableArray<ProbeMeasurement> MeasureProbes(CancellationToken cancellationToken = default)
    {
        var result = ImmutableArray.CreateBuilder<ProbeMeasurement>(scene.Probes.Length);
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var probe in scene.Probes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            result.Add(new(probe, Measure(probe.Position)));
        }
        return result.MoveToImmutable();
    }

    public ForceAnalysis AnalyzeForce(Guid id)
    {
        var target = scene.Charges.FirstOrDefault(item => item.Id == id)
            ?? throw new KeyNotFoundException($"No se encontró la carga {id}.");
        var contributions = ImmutableArray.CreateBuilder<ForceContribution>(scene.Charges.Length - 1);
        var x = new ScaledSum();
        var y = new ScaledSum();
        var defined = true;
        foreach (var source in scene.Charges)
        {
            if (source.Id == id)
                continue;
            var term = ForceTerm(target, source);
            defined &= term.Defined;
            x.Add(term.X);
            y.Add(term.Y);
            contributions.Add(new(source.Id, Vector(term.X, term.Y, term.Defined)));
        }

        return new(id, Vector(x.Total, y.Total, defined), contributions.MoveToImmutable());
    }

    public EnergyAnalysis AnalyzeEnergy(CancellationToken cancellationToken = default)
    {
        var count = scene.Charges.Length;
        var pairs = ImmutableArray.CreateBuilder<PairEnergy>(count * (count - 1) / 2);
        var sum = new ScaledSum();
        cancellationToken.ThrowIfCancellationRequested();
        for (var i = 0; i < count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var first = scene.Charges[i];
            for (var j = i + 1; j < count; j++)
            {
                var second = scene.Charges[j];
                var energy = first.Coulombs == 0 || second.Coulombs == 0
                    ? default
                    : ChargeProduct(first, second) / Displacement(first.Position, second.Position).Distance;
                pairs.Add(new(first.Id, second.Id, energy.ToReading()));
                sum.Add(energy);
            }
        }

        return new(sum.Total.ToReading(), pairs.MoveToImmutable());
    }

    private FieldSample Evaluate(Vector2D position, ImmutableArray<SourceContribution>.Builder? contributions)
    {
        var total = SumAt(position, contributions);
        return new(Vector(total.X, total.Y, total.Defined),
            total.Defined ? total.Potential.ToReading() : Reading<double>.Undefined);
    }

    private (ScaledNumber X, ScaledNumber Y, ScaledNumber Potential, bool Defined) SumAt(
        Vector2D position, ImmutableArray<SourceContribution>.Builder? contributions)
    {
        Rules.Require(position.IsFinite, nameof(position), "El punto de observación debe tener coordenadas finitas.");
        var x = new ScaledSum();
        var y = new ScaledSum();
        var potential = new ScaledSum();
        var defined = true;
        var sources = contributions is null ? ActiveCharges : scene.Charges;

        foreach (var source in sources)
        {
            var term = FieldTerm(position, source);
            defined &= term.Defined;
            x.Add(term.X);
            y.Add(term.Y);
            potential.Add(term.Potential);
            contributions?.Add(new(source.Id, new(Vector(term.X, term.Y, term.Defined),
                term.Defined ? term.Potential.ToReading() : Reading<double>.Undefined)));
        }

        return (x.Total, y.Total, potential.Total, defined);
    }

    private static (ScaledNumber X, ScaledNumber Y, ScaledNumber Potential, bool Defined) FieldTerm(
        Vector2D position, Charge source)
    {
        if (source.Coulombs == 0)
            return (default, default, default, true);
        if (position == source.Position)
            return (default, default, default, false);

        var (x, y, distance) = Displacement(position, source.Position);
        var potential = K * ScaledNumber.FromDouble(source.Coulombs) / distance;
        var inverseSquareTerm = potential / distance;
        return (inverseSquareTerm * (x / distance), inverseSquareTerm * (y / distance), potential, true);
    }

    private static (ScaledNumber X, ScaledNumber Y, bool Defined) ForceTerm(Charge target, Charge source)
    {
        if (source.Coulombs == 0)
            return (default, default, true);
        if (target.Position == source.Position)
            return (default, default, false);
        if (target.Coulombs == 0)
            return (default, default, true);

        var (x, y, distance) = Displacement(target.Position, source.Position);
        var strength = ChargeProduct(target, source) / distance / distance;
        return (strength * (x / distance), strength * (y / distance), true);
    }

    private static ScaledNumber ChargeProduct(Charge first, Charge second) =>
        K * (ScaledNumber.FromDouble(first.Coulombs) * ScaledNumber.FromDouble(second.Coulombs));

    private static (ScaledNumber X, ScaledNumber Y, ScaledNumber Distance) Displacement(Vector2D to, Vector2D from)
    {
        var x = ScaledNumber.FromDouble(to.X) - ScaledNumber.FromDouble(from.X);
        var y = ScaledNumber.FromDouble(to.Y) - ScaledNumber.FromDouble(from.Y);
        return (x, y, ScaledNumber.Hypot(x, y));
    }

    private static VectorReading Vector(ScaledNumber x, ScaledNumber y, bool defined)
    {
        if (!defined)
            return default;
        if (x.IsZero && y.IsZero)
            return new(Reading<double>.Zero, Reading<double>.Zero, Reading<double>.Zero, Reading<double>.Undefined);

        var exponent = x.IsZero ? y.Exponent : y.IsZero ? x.Exponent : Math.Max(x.Exponent, y.Exponent);
        var direction = Math.Atan2(y.AtExponent(exponent), x.AtExponent(exponent));
        return new(x.ToReading(), y.ToReading(), ScaledNumber.Hypot(x, y).ToReading(), Reading<double>.Valid(direction));
    }
}
