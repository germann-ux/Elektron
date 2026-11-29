using Electrostatics.Core.Domain.Scenes;
using Electrostatics.App.Services.Preferences;

namespace Electrostatics.App.Services.Scenes;

public static class LegendText
{
    public static IReadOnlyList<(Layer Layer, string Name, string Symbol, string Style)> Layers { get; } =
    [
        (Layer.Grid, "Cuadrícula", "▦", "grid"),
        (Layer.Axes, "Ejes cartesianos", "┼", "grid"),
        (Layer.VectorField, "Campo vectorial", "↗", "vector"),
        (Layer.FieldLines, "Líneas de campo", "⤳", "vector"),
        (Layer.Equipotentials, "Equipotenciales", "┄", "probe"),
        (Layer.PotentialMap, "Mapa de potencial", "▰", "map"),
        (Layer.Forces, "Fuerzas", "⟶", "force")
    ];

    public static string Detail(Layer layer, DisplaySettings value, CanvasPresentation presentation) => layer switch
    {
        Layer.Grid => "Intervalos adaptativos en m",
        Layer.Axes => "+X a la derecha · +Y arriba",
        Layer.VectorField => $"{value.VectorColumns} × {value.VectorRows} · {(presentation.Logarithmic ? "Escala logarítmica" : "Escala lineal")} · " +
            $"21 px a {PhysicalText.Number(value.FieldScale)} N/C · recorte 32 px",
        Layer.FieldLines => $"{value.SeedsPerCharge} semillas por fuente · flechas en sentido de E",
        Layer.Equipotentials => $"{value.PotentialColumns} × {value.PotentialRows} · niveles en V · trazo discontinuo",
        Layer.PotentialMap => $"{value.PotentialColumns} × {value.PotentialRows} · {PhysicalText.Number(value.PotentialMin)} / 0 / +{PhysicalText.Number(value.PotentialMax)} V · {presentation.OpacityPercent} %",
        Layer.Forces => $"52 px a {PhysicalText.Number(value.ForceScale)} N · recorte 96 px" +
            (presentation.ForceContributions ? " · aportes discontinuos" : "") + (presentation.ForceComponents ? " · componentes cartesianas" : ""),
        _ => ""
    };

    public static string[] Describe(DisplaySettings display, CanvasPresentation presentation) =>
        ["+ positiva · − negativa · 0 nula · ◇ sonda", .. Layers.Where(x => display.EnabledLayers.HasFlag(x.Layer))
            .Select(x => $"{x.Name} · {Detail(x.Layer, display, presentation)}")];
}
