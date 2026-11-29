using System.Collections.Immutable;
using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Validation;

namespace Electrostatics.Core.Domain.Scenes;

public sealed class Scene
{
    public const int SchemaVersion = 1;
    public const int MaxCharges = 100;
    public const int MaxProbes = 100;
    public const int MaxNameLength = 120;
    public const int MaxLabelLength = 80;

    public Scene(Guid id, string name, ImmutableArray<Charge> charges, ImmutableArray<Probe> probes,
        Camera camera, DisplaySettings display, string? experimentKey = null)
    {
        Rules.Require(id != Guid.Empty, nameof(id), "La escena necesita un identificador válido.");
        Rules.Text(name, MaxNameLength, nameof(name));
        Rules.Require(!charges.IsDefault && charges.Length <= MaxCharges, nameof(charges),
            $"La escena admite hasta {MaxCharges} cargas.");
        Rules.Require(!probes.IsDefault && probes.Length <= MaxProbes, nameof(probes),
            $"La escena admite hasta {MaxProbes} sondas.");
        if (experimentKey is not null)
            Rules.Require(experimentKey.Length is >= 1 and <= 64 &&
                experimentKey.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'),
                nameof(experimentKey), "La clave de experiencia debe usar letras minúsculas ASCII, dígitos o guiones.");
        camera.Validate();
        ArgumentNullException.ThrowIfNull(display);
        display.Validate();

        var ids = new HashSet<Guid>();
        var sources = new HashSet<Vector2D>();
        for (var i = 0; i < charges.Length; i++)
        {
            var charge = charges[i];
            var path = $"charges[{i}]";
            Rules.Require(charge is not null, path, "Se esperaba una carga.");
            ValidateEntity(charge!.Id, charge.Label, charge.Position, path, ids);
            Rules.Require(double.IsFinite(charge.Coulombs), $"{path}.coulombs", "La carga debe ser finita.");
            Rules.Require(charge.Coulombs == 0 || sources.Add(charge.Position), $"{path}.position",
                "Dos cargas no nulas no pueden ocupar las mismas coordenadas.");
        }

        for (var i = 0; i < probes.Length; i++)
        {
            var probe = probes[i];
            var path = $"probes[{i}]";
            Rules.Require(probe is not null, path, "Se esperaba una sonda.");
            ValidateEntity(probe!.Id, probe.Label, probe.Position, path, ids);
        }

        Id = id;
        Name = name;
        Charges = charges;
        Probes = probes;
        Camera = camera;
        Display = display;
        ExperimentKey = experimentKey;
    }

    public Guid Id { get; }
    public string Name { get; }
    public ImmutableArray<Charge> Charges { get; }
    public ImmutableArray<Probe> Probes { get; }
    public Camera Camera { get; }
    public DisplaySettings Display { get; }
    public string? ExperimentKey { get; }

    public static Scene Create(string name = "Escena sin título") =>
        new(Guid.NewGuid(), name, [], [], Camera.Default, new DisplaySettings());

    public Scene With(string? name = null, ImmutableArray<Charge> charges = default,
        ImmutableArray<Probe> probes = default, Camera? camera = null, DisplaySettings? display = null) =>
        new(Id, name ?? Name, charges.IsDefault ? Charges : charges, probes.IsDefault ? Probes : probes,
            camera ?? Camera, display ?? Display, ExperimentKey);

    public Scene Copy(string? name = null) =>
        new(Guid.NewGuid(), name ?? Name, Charges, Probes, Camera, Display, ExperimentKey);

    private static void ValidateEntity(Guid id, string label, Vector2D position, string path, HashSet<Guid> ids)
    {
        Rules.Require(id != Guid.Empty && ids.Add(id), $"{path}.id",
            "Cada entidad necesita un identificador válido y único en la escena.");
        Rules.Text(label, MaxLabelLength, $"{path}.label");
        Rules.Require(double.IsFinite(position.X), $"{path}.position.x", "La coordenada X debe ser finita.");
        Rules.Require(double.IsFinite(position.Y), $"{path}.position.y", "La coordenada Y debe ser finita.");
    }
}
