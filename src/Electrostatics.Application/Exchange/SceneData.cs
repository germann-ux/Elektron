using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Units;
using Electrostatics.Core.Validation;

namespace Electrostatics.Application.Exchange;

internal sealed record UnitData(string Position, string Charge, string CameraScale, string Field, string Potential, string Force);
internal sealed record PositionData(double X, double Y)
{
    internal Vector2D ToVector() => new(X, Y);
    internal static PositionData From(Vector2D vector) => new(vector.X, vector.Y);
}

internal sealed record ChargeData(Guid Id, string Label, double Coulombs, PositionData Position);
internal sealed record ProbeData(Guid Id, string Label, PositionData Position);
internal sealed record CameraData(PositionData Center, double PixelsPerMeter);
internal sealed record DisplayData(int EnabledLayers, string ChargeUnit, int VectorColumns, int VectorRows,
    int PotentialColumns, int PotentialRows, int SeedsPerCharge, double FieldScale, double ForceScale,
    double PotentialMin, double PotentialMax, double[] ContourLevels, bool SnapToGrid, double GridTargetPixels)
{
    internal DisplaySettings ToDisplay()
    {
        foreach (var unit in Enum.GetValues<ChargeUnit>())
        {
            if (ChargeUnits.Symbol(unit) != ChargeUnit)
                continue;
            return new()
            {
                EnabledLayers = (Layer)EnabledLayers, ChargeUnit = unit, VectorColumns = VectorColumns,
                VectorRows = VectorRows, PotentialColumns = PotentialColumns, PotentialRows = PotentialRows,
                SeedsPerCharge = SeedsPerCharge, FieldScale = FieldScale, ForceScale = ForceScale,
                PotentialMin = PotentialMin, PotentialMax = PotentialMax,
                ContourLevels = ContourLevels.ToImmutableArray(), SnapToGrid = SnapToGrid,
                GridTargetPixels = GridTargetPixels
            };
        }
        throw new SceneValidationException("display.chargeUnit", "La unidad de presentación debe ser C, mC, μC o nC.");
    }

    internal static DisplayData From(DisplaySettings settings) => new((int)settings.EnabledLayers,
        ChargeUnits.Symbol(settings.ChargeUnit), settings.VectorColumns, settings.VectorRows,
        settings.PotentialColumns, settings.PotentialRows, settings.SeedsPerCharge, settings.FieldScale,
        settings.ForceScale, settings.PotentialMin, settings.PotentialMax, settings.ContourLevels.ToArray(),
        settings.SnapToGrid, settings.GridTargetPixels);
}

internal sealed record SceneData(int SchemaVersion, Guid Id, string Name, UnitData Units,
    ChargeData[] Charges, ProbeData[] Probes, CameraData Camera, DisplayData Display, string? ExperimentKey)
{
    private static readonly UnitData Si = new("m", "C", "px/m", "N/C", "V", "N");

    internal static SceneData From(Scene scene) => new(Scene.SchemaVersion, scene.Id, scene.Name, Si,
        scene.Charges.Select(charge => new ChargeData(charge.Id, charge.Label, charge.Coulombs,
            PositionData.From(charge.Position))).ToArray(),
        scene.Probes.Select(probe => new ProbeData(probe.Id, probe.Label, PositionData.From(probe.Position))).ToArray(),
        new(PositionData.From(scene.Camera.Center), scene.Camera.PixelsPerMeter), DisplayData.From(scene.Display), scene.ExperimentKey);

    internal Scene ToScene()
    {
        if (SchemaVersion != Scene.SchemaVersion)
            throw new SceneFormatException(SceneFormatError.UnsupportedVersion, "schemaVersion",
                $"La versión de escena {SchemaVersion} no es compatible.");
        if (Units != Si)
            throw new SceneValidationException("units", "El archivo debe declarar metros, coulombs, px/m, N/C, V y N.");
        if (Charges.Length > Scene.MaxCharges)
            throw new SceneValidationException("charges", $"La escena admite hasta {Scene.MaxCharges} cargas.");
        if (Probes.Length > Scene.MaxProbes)
            throw new SceneValidationException("probes", $"La escena admite hasta {Scene.MaxProbes} sondas.");

        var charges = Charges.Select((charge, i) => charge is null
            ? throw new SceneValidationException($"charges[{i}]", "Se esperaba una carga.")
            : new Charge(charge.Id, charge.Label, charge.Coulombs, charge.Position.ToVector())).ToImmutableArray();
        var probes = Probes.Select((probe, i) => probe is null
            ? throw new SceneValidationException($"probes[{i}]", "Se esperaba una sonda.")
            : new Probe(probe.Id, probe.Label, probe.Position.ToVector())).ToImmutableArray();
        return new(Id, Name, charges, probes, new(Camera.Center.ToVector(), Camera.PixelsPerMeter), Display.ToDisplay(), ExperimentKey);
    }
}

internal sealed record WorkspaceData(int SchemaVersion, SceneData[] Saved, SceneData? Recovery);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true,
    RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(SceneData))]
[JsonSerializable(typeof(WorkspaceData))]
internal partial class ExchangeJsonContext : JsonSerializerContext;
