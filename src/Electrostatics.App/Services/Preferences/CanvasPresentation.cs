namespace Electrostatics.App.Services.Preferences;

public sealed record CanvasPresentation(bool Logarithmic = true, int OpacityPercent = 45,
    bool ForceContributions = true, bool ForceComponents = false, bool ShowLabels = true);
