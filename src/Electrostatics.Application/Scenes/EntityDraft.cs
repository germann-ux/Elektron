using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Units;

namespace Electrostatics.Application.Scenes;

public sealed class EntityDraft
{
    private readonly SceneEditor editor;
    private readonly SceneSnapshot original;
    private readonly Guid id;
    private bool closed;

    internal EntityDraft(SceneEditor editor, SceneSnapshot original, Guid id) =>
        (this.editor, this.original, this.id, Preview) = (editor, original, id, original.Scene);

    public Scene Preview { get; private set; }

    public Scene Move(Vector2D position)
    {
        CheckOpen();
        return Preview = SceneEditor.MoveEntity(Preview, id, position);
    }

    public Scene EditCharge(string label, double magnitude, ChargeUnit unit, Vector2D position)
    {
        CheckOpen();
        var charge = new Charge(id, label, ChargeUnits.ToCoulombs(magnitude, unit), position);
        return Preview = SceneEditor.UpdateCharge(Preview, charge);
    }

    public Scene EditProbe(string label, Vector2D position)
    {
        CheckOpen();
        return Preview = SceneEditor.UpdateProbe(Preview, new Probe(id, label, position));
    }

    public bool Commit()
    {
        CheckOpen();
        closed = true;
        return editor.TryReplace(original, Preview);
    }

    public void Cancel()
    {
        CheckOpen();
        Preview = original.Scene;
        closed = true;
    }

    private void CheckOpen()
    {
        if (closed)
            throw new InvalidOperationException("La edición ya se cerró.");
    }
}
