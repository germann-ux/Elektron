using System.Collections.Immutable;
using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Units;

namespace Electrostatics.Application.Scenes;

public sealed record SceneSnapshot(Scene Scene, long Revision);
public enum EntityKind { Charge, Probe }
public enum SceneTool { Select, CreateCharge, CreateProbe, Pan, Delete }
public sealed record SceneEntity(Guid Id, EntityKind Kind, string Label, Vector2D Position, double? Coulombs);

public sealed class SceneEditor
{
    private const int HistoryLimit = 100;
    private readonly object gate = new();
    private readonly List<HistoryEntry> undo = [];
    private readonly Stack<HistoryEntry> redo = new();
    private SceneSnapshot current;
    private Guid? selectedId;
    private SceneTool tool;

    public SceneEditor(Scene initial)
    {
        ArgumentNullException.ThrowIfNull(initial);
        current = new(initial, 0);
    }

    public event Action<SceneSnapshot>? Changed;

    public SceneSnapshot Snapshot { get { lock (gate) return current; } }
    public Guid? SelectedId { get { lock (gate) return selectedId; } }
    public bool CanUndo { get { lock (gate) return undo.Count > 0; } }
    public bool CanRedo { get { lock (gate) return redo.Count > 0; } }
    public SceneTool Tool { get { lock (gate) return tool; } }

    public void SetTool(SceneTool value)
    {
        if (!Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(nameof(value));
        lock (gate)
            tool = value;
    }

    public ImmutableArray<SceneEntity> ListEntities()
    {
        var scene = Snapshot.Scene;
        return scene.Charges.Select(c => new SceneEntity(c.Id, EntityKind.Charge, c.Label, c.Position, c.Coulombs))
            .Concat(scene.Probes.Select(p => new SceneEntity(p.Id, EntityKind.Probe, p.Label, p.Position, null)))
            .ToImmutableArray();
    }

    public void Select(Guid? id)
    {
        lock (gate)
        {
            if (id.HasValue && !Contains(current.Scene, id.Value))
                throw Missing(id.Value);
            selectedId = id;
        }
    }

    public void Locate(Guid id)
    {
        SceneSnapshot? updated;
        lock (gate)
        {
            var scene = current.Scene;
            var point = Position(scene, id);
            selectedId = id;
            updated = ApplyLocked(scene.With(camera: scene.Camera with { Center = point }), history: false);
        }
        Publish(updated);
    }

    public void Frame(Viewport viewport, double padding = 32) =>
        Apply(scene => scene.With(camera: Camera.Frame(
            scene.Charges.Select(c => c.Position).Concat(scene.Probes.Select(p => p.Position)), viewport, padding)),
            history: false);

    public void Pan(Vector2D pixelDelta, Viewport viewport) =>
        Apply(scene => scene.With(camera: scene.Camera.Pan(pixelDelta, viewport)), history: false);

    public void ZoomAt(double factor, Vector2D anchor, Viewport viewport) =>
        Apply(scene => scene.With(camera: scene.Camera.ZoomAt(factor, anchor, viewport)), history: false);

    public void RestoreOrigin() => Apply(scene => scene.With(camera: scene.Camera.AtOrigin()), history: false);

    public void Navigate(Camera camera) => Apply(scene => scene.With(camera: camera), history: false);

    public Vector2D ResolvePointer(Vector2D pixel, Viewport viewport)
    {
        var scene = Snapshot.Scene;
        var point = scene.Camera.ToWorld(pixel, viewport);
        return scene.Display.SnapToGrid ? scene.Camera.Snap(point, scene.Display.GridTargetPixels) : point;
    }

    public Guid AddCharge(string label, double magnitude, ChargeUnit unit, Vector2D position)
    {
        var charge = new Charge(Guid.NewGuid(), label, ChargeUnits.ToCoulombs(magnitude, unit), position);
        Apply(scene => scene.With(charges: scene.Charges.Add(charge)));
        return charge.Id;
    }

    public Guid AddProbe(string label, Vector2D position)
    {
        var probe = new Probe(Guid.NewGuid(), label, position);
        Apply(scene => scene.With(probes: scene.Probes.Add(probe)));
        return probe.Id;
    }

    public void EditCharge(Guid id, string label, double magnitude, ChargeUnit unit, Vector2D position)
    {
        var charge = new Charge(id, label, ChargeUnits.ToCoulombs(magnitude, unit), position);
        Apply(scene => UpdateCharge(scene, charge));
    }

    public void EditProbe(Guid id, string label, Vector2D position) =>
        Apply(scene => UpdateProbe(scene, new Probe(id, label, position)));

    public void Move(Guid id, Vector2D position) => Apply(scene => MoveEntity(scene, id, position));

    public Guid Duplicate(Guid id, Vector2D position)
    {
        var newId = Guid.NewGuid();
        Apply(scene =>
        {
            var charge = scene.Charges.FirstOrDefault(c => c.Id == id);
            if (charge is not null)
                return scene.With(charges: scene.Charges.Add(charge with { Id = newId, Position = position }));

            var probe = scene.Probes[ProbeIndex(scene, id)];
            return scene.With(probes: scene.Probes.Add(probe with { Id = newId, Position = position }));
        });
        return newId;
    }

    public void Delete(Guid id) => Apply(scene =>
    {
        var charge = scene.Charges.FirstOrDefault(c => c.Id == id);
        return charge is not null
            ? scene.With(charges: scene.Charges.Remove(charge))
            : scene.With(probes: scene.Probes.RemoveAt(ProbeIndex(scene, id)));
    });

    public void Rename(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        Apply(scene => scene.With(name: name));
    }

    public void SetDisplay(DisplaySettings display)
    {
        ArgumentNullException.ThrowIfNull(display);
        Apply(scene => scene.With(display: display));
    }

    public bool ClearEntities(bool confirmed)
    {
        if (!confirmed)
            return false;
        Apply(scene => scene.With(charges: [], probes: []));
        return true;
    }

    public EntityDraft BeginEdit(Guid id)
    {
        var snapshot = Snapshot;
        Position(snapshot.Scene, id);
        return new(this, snapshot, id);
    }

    public bool Undo() => Travel(back: true);
    public bool Redo() => Travel(back: false);

    public void Open(Scene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        SceneSnapshot updated;
        lock (gate)
        {
            undo.Clear();
            redo.Clear();
            selectedId = null;
            updated = UpdateLocked(scene);
        }
        Publish(updated);
    }

    public void Replace(Scene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        Apply(_ => scene);
    }

    public bool TryReplace(SceneSnapshot expected, Scene scene)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(scene);
        SceneSnapshot? updated;
        lock (gate)
        {
            if (!ReferenceEquals(current, expected))
                return false;
            updated = ApplyLocked(scene, history: true);
        }
        Publish(updated);
        return true;
    }

    internal static Scene UpdateCharge(Scene scene, Charge charge) =>
        scene.With(charges: scene.Charges.SetItem(ChargeIndex(scene, charge.Id), charge));

    internal static Scene UpdateProbe(Scene scene, Probe probe) =>
        scene.With(probes: scene.Probes.SetItem(ProbeIndex(scene, probe.Id), probe));

    internal static Scene MoveEntity(Scene scene, Guid id, Vector2D position)
    {
        var charge = scene.Charges.FirstOrDefault(c => c.Id == id);
        if (charge is not null)
            return scene.With(charges: scene.Charges.Replace(charge, charge with { Position = position }));

        var probe = scene.Probes[ProbeIndex(scene, id)];
        return scene.With(probes: scene.Probes.Replace(probe, probe with { Position = position }));
    }

    private void Apply(Func<Scene, Scene> change, bool history = true)
    {
        SceneSnapshot? updated;
        lock (gate)
            updated = ApplyLocked(change(current.Scene), history);
        Publish(updated);
    }

    private SceneSnapshot? ApplyLocked(Scene scene, bool history)
    {
        var previous = current.Scene;
        if (previous.Id == scene.Id && previous.Name == scene.Name && previous.Camera == scene.Camera &&
            previous.Display == scene.Display && previous.ExperimentKey == scene.ExperimentKey &&
            previous.Charges.SequenceEqual(scene.Charges) &&
            previous.Probes.SequenceEqual(scene.Probes))
            return null;
        if (history)
        {
            PushUndo(new(previous, previous.Id != scene.Id || previous.Camera != scene.Camera));
            redo.Clear();
        }
        return UpdateLocked(scene);
    }

    private bool Travel(bool back)
    {
        SceneSnapshot updated;
        lock (gate)
        {
            var scene = current.Scene;
            HistoryEntry previous;
            if (back)
            {
                if (undo.Count == 0)
                    return false;
                previous = undo[^1];
                undo.RemoveAt(undo.Count - 1);
                redo.Push(new(scene, previous.RestoreCamera));
            }
            else
            {
                if (!redo.TryPop(out previous))
                    return false;
                PushUndo(new(scene, previous.RestoreCamera));
            }

            updated = UpdateLocked(previous.RestoreCamera ? previous.Scene : previous.Scene.With(camera: scene.Camera));
        }
        Publish(updated);
        return true;
    }

    private SceneSnapshot UpdateLocked(Scene scene)
    {
        if (scene.Id != current.Scene.Id || (selectedId.HasValue && !Contains(scene, selectedId.Value)))
            selectedId = null;
        return current = new(scene, checked(current.Revision + 1));
    }

    private void PushUndo(HistoryEntry entry)
    {
        if (undo.Count == HistoryLimit)
            undo.RemoveAt(0);
        undo.Add(entry);
    }

    private void Publish(SceneSnapshot? updated)
    {
        if (updated is not null)
            Changed?.Invoke(updated);
    }

    private static bool Contains(Scene scene, Guid id) =>
        scene.Charges.Any(c => c.Id == id) || scene.Probes.Any(p => p.Id == id);

    private static Vector2D Position(Scene scene, Guid id) =>
        scene.Charges.FirstOrDefault(c => c.Id == id)?.Position ?? scene.Probes[ProbeIndex(scene, id)].Position;

    private static int ChargeIndex(Scene scene, Guid id) =>
        scene.Charges.IndexOf(scene.Charges.FirstOrDefault(c => c.Id == id) ?? throw Missing(id));

    private static int ProbeIndex(Scene scene, Guid id) =>
        scene.Probes.IndexOf(scene.Probes.FirstOrDefault(p => p.Id == id) ?? throw Missing(id));

    private static KeyNotFoundException Missing(Guid id) => new($"No se encontró la entidad {id}.");

    private readonly record struct HistoryEntry(Scene Scene, bool RestoreCamera);
}
