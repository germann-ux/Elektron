using System.Globalization;
using System.Text;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Physics;

namespace Electrostatics.Application.Exchange;

public static class ProbeCsv
{
    public static byte[] Encode(Scene scene, CancellationToken cancellationToken = default)
    {
        var text = new StringBuilder(
            "probe_id,label,x_m,y_m,ex_N_per_C,ex_state,ey_N_per_C,ey_state,e_N_per_C,e_state,direction_rad,direction_state,potential_V,potential_state\r\n");
        foreach (var row in new ElectrostaticSystem(scene).MeasureProbes(cancellationToken))
        {
            var probe = row.Probe;
            var sample = row.Measurement.Total;
            var field = sample.Field;
            var values = new[]
            {
                probe.Id.ToString("D"), EscapeLabel(probe.Label), Number(probe.Position.X), Number(probe.Position.Y),
                Number(field.X.Value), field.X.State.ToString(), Number(field.Y.Value), field.Y.State.ToString(),
                Number(field.Magnitude.Value), field.Magnitude.State.ToString(),
                Number(field.DirectionRadians.Value), field.DirectionRadians.State.ToString(),
                Number(sample.Potential.Value), sample.Potential.State.ToString()
            };
            text.AppendJoin(',', values).Append("\r\n");
        }
        return Encoding.UTF8.GetBytes(text.ToString());
    }

    private static string Number(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? "";

    private static string EscapeLabel(string label)
    {
        // Protect text when the exported CSV is opened in a spreadsheet.
        var leading = label.AsSpan().TrimStart();
        if (leading.Length > 0 && leading[0] is '=' or '+' or '-' or '@')
            label = "'" + label;
        return "\"" + label.Replace("\"", "\"\"") + "\"";
    }
}
