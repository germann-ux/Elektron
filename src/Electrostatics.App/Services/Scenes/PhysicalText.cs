using System.Globalization;
using Electrostatics.Core.Physics;
using Electrostatics.Core.Units;
using Electrostatics.Core.Validation;

namespace Electrostatics.App.Services.Scenes;

public static class PhysicalText
{
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-MX");

    public static string Number(double value) => value.ToString("G7", Spanish);
    public static string Input(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    public static double Parse(string? text, string name)
    {
        if (!double.TryParse(text?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            || !double.IsFinite(value))
            throw new SceneValidationException(name, $"{name}: escribe un número finito.");
        if (value == 0 && text!.TakeWhile(c => c is not ('e' or 'E')).Any(c => c is >= '1' and <= '9'))
            throw new SceneValidationException(name, $"{name}: el valor queda fuera del rango numérico.");
        return value;
    }

    public static string Reading(Reading<double> reading, string unit) => reading.State switch
    {
        ReadingState.Undefined => "Indefinido",
        ReadingState.OutOfRange => "Fuera de rango",
        ReadingState.Zero => $"0 {unit} · Nulo",
        _ => $"{Number(reading.Value!.Value)} {unit}"
    };

    public static string Charge(double coulombs, ChargeUnit unit)
    {
        try { return $"{Number(ChargeUnits.FromCoulombs(coulombs, unit))} {ChargeUnits.Symbol(unit)}"; }
        catch (SceneValidationException) { return $"{Number(coulombs)} C"; }
    }
}
