using System.Collections.Immutable;
using Electrostatics.Core.Units;
using Electrostatics.Core.Validation;

namespace Electrostatics.Core.Domain.Scenes;

[Flags]
public enum Layer
{
    None = 0,
    Grid = 1,
    Axes = 2,
    VectorField = 4,
    FieldLines = 8,
    Equipotentials = 16,
    PotentialMap = 32,
    Forces = 64,
    All = Grid | Axes | VectorField | FieldLines | Equipotentials | PotentialMap | Forces
}

public sealed record DisplaySettings
{
    public const int MaxGridDimension = 257;
    public const int MaxContourLevels = 64;
    public const int MaxSeedsPerCharge = 32;

    public Layer EnabledLayers { get; init; } = Layer.Grid | Layer.Axes | Layer.VectorField;
    public ChargeUnit ChargeUnit { get; init; } = ChargeUnit.Microcoulomb;
    public int VectorColumns { get; init; } = 20;
    public int VectorRows { get; init; } = 20;
    public int PotentialColumns { get; init; } = 65;
    public int PotentialRows { get; init; } = 65;
    public int SeedsPerCharge { get; init; } = 8;
    public double FieldScale { get; init; } = 10_000;
    public double ForceScale { get; init; } = 0.01;
    public double PotentialMin { get; init; } = -20_000;
    public double PotentialMax { get; init; } = 20_000;
    public ImmutableArray<double> ContourLevels { get; init; } = [-10_000, -5_000, 0, 5_000, 10_000];
    public bool SnapToGrid { get; init; }
    public double GridTargetPixels { get; init; } = 70;

    internal void Validate()
    {
        Rules.Require((EnabledLayers & ~Layer.All) == 0, nameof(EnabledLayers), "Hay una capa desconocida.");
        Rules.Require(Enum.IsDefined(ChargeUnit), nameof(ChargeUnit), "La unidad de carga no está admitida.");
        ValidateDimension(VectorColumns, nameof(VectorColumns));
        ValidateDimension(VectorRows, nameof(VectorRows));
        ValidateDimension(PotentialColumns, nameof(PotentialColumns));
        ValidateDimension(PotentialRows, nameof(PotentialRows));
        Rules.Require(SeedsPerCharge is >= 1 and <= MaxSeedsPerCharge, nameof(SeedsPerCharge),
            $"Usa entre 1 y {MaxSeedsPerCharge} semillas por carga.");
        Positive(FieldScale, nameof(FieldScale));
        Positive(ForceScale, nameof(ForceScale));
        Rules.Require(double.IsFinite(PotentialMin) && PotentialMin < 0, nameof(PotentialMin),
            "El mínimo de potencial debe ser finito y negativo.");
        Rules.Require(double.IsFinite(PotentialMax) && PotentialMax > 0, nameof(PotentialMax),
            "El máximo de potencial debe ser finito y positivo.");
        Rules.Require(!ContourLevels.IsDefault && ContourLevels.Length <= MaxContourLevels &&
            ContourLevels.All(double.IsFinite) && ContourLevels.Distinct().Count() == ContourLevels.Length,
            nameof(ContourLevels), $"Indica hasta {MaxContourLevels} niveles finitos y sin duplicados.");
        Rules.Require(GridTargetPixels is >= 20 and <= 250, nameof(GridTargetPixels),
            "La separación objetivo de cuadrícula debe estar entre 20 y 250 píxeles.");
    }

    internal static void ValidateDimension(int value, string parameter) =>
        Rules.Require(value is >= 2 and <= MaxGridDimension, parameter,
            $"Usa entre 2 y {MaxGridDimension} muestras por eje.");

    private static void Positive(double value, string parameter) =>
        Rules.Require(double.IsFinite(value) && value > 0, parameter, "Usa una escala positiva y finita.");
}
