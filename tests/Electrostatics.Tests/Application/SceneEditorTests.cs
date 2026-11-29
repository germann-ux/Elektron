using Electrostatics.Application.Scenes;
using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Physics;
using Electrostatics.Core.Units;
using Electrostatics.Core.Validation;
using static Electrostatics.Tests.TestScenes;

namespace Electrostatics.Tests.Application;

public sealed class SceneEditorTests
{
    [Fact]
    public void Vf04_CreatesEditsDuplicatesSelectsLocatesAndDeletesChargesAndProbes()
    {
        var editor = new SceneEditor(Scene.Create());
        var positive = editor.AddCharge("positiva", 1, ChargeUnit.Microcoulomb, new(-1, 0));
        var negative = editor.AddCharge("negativa", -1, ChargeUnit.Nanocoulomb, new(1, 0));
        var neutral = editor.AddCharge("neutra", 0, ChargeUnit.Coulomb, new(1, 0));
        var probe = editor.AddProbe("sonda", new(0, 1));
        editor.EditCharge(negative, "cambio de signo", 250, ChargeUnit.Nanocoulomb, new(2, 0));
        editor.EditProbe(probe, "sonda movida", new(0, 2));
        var otherCharge = editor.Duplicate(positive, new(-2, 0));
        var otherProbe = editor.Duplicate(probe, new(0, 2));
        Assert.Equal(6, editor.ListEntities().Length);
        Assert.Equal(6, editor.ListEntities().Select(entity => entity.Id).Distinct().Count());
        Assert.Equal(0, editor.ListEntities().Single(entity => entity.Id == neutral).Coulombs);
        Assert.InRange(Math.Abs(250e-9 - editor.ListEntities().Single(entity => entity.Id == negative).Coulombs!.Value),
            0, 1e-20);
        Assert.Equal("sonda movida", editor.ListEntities().Single(entity => entity.Id == otherProbe).Label);
        Assert.Equal(1e-6, editor.ListEntities().Single(entity => entity.Id == otherCharge).Coulombs);
        editor.Locate(otherProbe);
        Assert.Equal(otherProbe, editor.SelectedId);
        Assert.Equal(new Vector2D(0, 2), editor.Snapshot.Scene.Camera.Center);
        editor.Delete(otherCharge);
        editor.Delete(otherProbe);
        Assert.Null(editor.SelectedId);
        Assert.True(editor.Undo());
        Assert.Contains(editor.ListEntities(), entity => entity.Id == otherProbe);
        Assert.True(editor.Redo());
        Assert.DoesNotContain(editor.ListEntities(), entity => entity.Id == otherProbe);
        Assert.False(editor.ClearEntities(confirmed: false));
        Assert.Equal(4, editor.ListEntities().Length);
        Assert.True(editor.ClearEntities(confirmed: true));
        Assert.Empty(editor.ListEntities());
        Assert.True(editor.Undo());
        Assert.Equal(4, editor.ListEntities().Length);
    }

    [Fact]
    public void DraftCommitsOneRevisionOrCancelsAndRejectsStaleUpdates()
    {
        var charge = Source(1e-6, 0);
        var editor = new SceneEditor(WithCharges(charge, Source(-1e-6, 5)));
        var revisions = new List<long>();
        editor.Changed += snapshot => revisions.Add(snapshot.Revision);
        var original = editor.Snapshot;
        var first = editor.BeginEdit(charge.Id);
        first.Move(new(1, 0));
        var lastValid = first.Move(new(2, 0));
        Assert.Throws<SceneValidationException>(() => first.Move(new(5, 0)));
        Assert.Same(lastValid, first.Preview);
        Assert.Same(original, editor.Snapshot);
        first.Move(new(3, 0));
        Assert.True(first.Commit());
        Assert.Equal(new Vector2D(3, 0), editor.Snapshot.Scene.Charges[0].Position);
        Assert.Equal(new long[] { 1 }, revisions);
        Assert.True(editor.Undo());
        Assert.Equal(Vector2D.Zero, editor.Snapshot.Scene.Charges[0].Position);
        Assert.False(editor.CanUndo);
        Assert.True(editor.Redo());
        var canceled = editor.BeginEdit(charge.Id);
        var candidate = canceled.EditCharge("Provisional", -2, ChargeUnit.Nanocoulomb, new(4, 0));
        Assert.Equal("Provisional", candidate.Charges[0].Label);
        Assert.True(candidate.Charges[0].Coulombs < 0);
        canceled.Cancel();
        Assert.Throws<InvalidOperationException>(() => canceled.Commit());
        Assert.Equal(new Vector2D(3, 0), editor.Snapshot.Scene.Charges[0].Position);
        Assert.Equal(charge.Label, editor.Snapshot.Scene.Charges[0].Label);
        var stale = editor.BeginEdit(charge.Id);
        stale.Move(new(1, 0));
        editor.Rename("Nueva revisión");
        Assert.False(stale.Commit());
        Assert.Equal(new Vector2D(3, 0), editor.Snapshot.Scene.Charges[0].Position);
    }

    [Fact]
    public void ValidationAndNoOpEditsPreserveLastStateAndHistory()
    {
        var editor = new SceneEditor(WithCharges(Source(1e-6, 0), Source(-1e-6, 1)));
        var snapshot = editor.Snapshot;
        var charge = snapshot.Scene.Charges[0];
        Assert.Throws<SceneValidationException>(() => editor.Move(charge.Id, new(1, 0)));
        Assert.Throws<SceneValidationException>(() => editor.EditCharge(charge.Id, "", 1, ChargeUnit.Coulomb, Vector2D.Zero));
        editor.Move(charge.Id, charge.Position);
        Assert.Same(snapshot, editor.Snapshot);
        Assert.False(editor.CanUndo);
        editor.Rename("Nombre A");
        Assert.True(editor.Undo());
        editor.Rename("Nombre B");
        Assert.False(editor.CanRedo);
        editor.Open(Scene.Create());
        Assert.False(editor.CanUndo);
    }

    [Fact]
    public void PanZoomFrameAndPresentationKeepSiAndUndoPreservesCurrentCamera()
    {
        var editor = new SceneEditor(Scene.Create());
        var view = new Viewport(800, 600);
        var charge = editor.AddCharge("A", 1, ChargeUnit.Microcoulomb, new(-1, 0));
        var probe = editor.AddProbe("P", new(1, 0));
        editor.Frame(view);
        var camera = editor.Snapshot.Scene.Camera;
        var before = new ElectrostaticSystem(editor.Snapshot.Scene).MeasureProbe(probe).Measurement.Total;
        var anchor = new Vector2D(123, 456);
        var point = camera.ToWorld(anchor, view);
        editor.ZoomAt(2, anchor, view);
        Assert.InRange((editor.Snapshot.Scene.Camera.ToWorld(anchor, view) - point).Length, 0, 1e-10);
        editor.Pan(new(5, 5), view);
        editor.RestoreOrigin();
        editor.Locate(charge);
        var located = editor.Snapshot.Scene.Camera;
        var display = editor.Snapshot.Scene.Display;
        editor.SetDisplay(display with { ChargeUnit = ChargeUnit.Millicoulomb, SnapToGrid = true });
        var scene = editor.Snapshot.Scene;
        Assert.Equal(1e-6, scene.Charges[0].Coulombs);
        Assert.Equal(before, new ElectrostaticSystem(scene).MeasureProbe(probe).Measurement.Total);
        Assert.Equal(scene.Camera.Snap(scene.Camera.ToWorld(anchor, view)), editor.ResolvePointer(anchor, view));
        Assert.True(editor.Undo());
        Assert.Equal(located, editor.Snapshot.Scene.Camera);
        Assert.Equal(display.ChargeUnit, editor.Snapshot.Scene.Display.ChargeUnit);
        editor.SetTool(SceneTool.CreateProbe);
        Assert.Equal(SceneTool.CreateProbe, editor.Tool);
    }

    [Fact]
    public void CombinedGesturePublishesOneCameraRevisionOutsideEditHistory()
    {
        var editor = new SceneEditor(Scene.Create());
        var viewport = new Viewport(360, 608);
        var original = editor.Snapshot;
        var previousMidpoint = new Vector2D(160, 230);
        var midpoint = new Vector2D(183, 203);
        var anchor = original.Scene.Camera.ToWorld(previousMidpoint, viewport);
        var camera = original.Scene.Camera.Pan(midpoint - previousMidpoint, viewport).ZoomAt(1.5, midpoint, viewport);
        editor.Navigate(camera);

        Assert.Equal(original.Revision + 1, editor.Snapshot.Revision);
        Assert.InRange((camera.ToWorld(midpoint, viewport) - anchor).Length, 0, 1e-10);
        Assert.False(editor.CanUndo);
        Assert.Throws<SceneValidationException>(() => editor.Navigate(camera with { PixelsPerMeter = 0 }));
        Assert.Equal(camera, editor.Snapshot.Scene.Camera);
    }
}
