using Electrostatics.Core.Validation;

namespace Electrostatics.Core.Units;

public enum ChargeUnit { Coulomb, Millicoulomb, Microcoulomb, Nanocoulomb }

public static class ChargeUnits
{
    public static double ToCoulombs(double value, ChargeUnit unit) => Convert(value, Factor(unit), divide: false);
    public static double FromCoulombs(double value, ChargeUnit unit) => Convert(value, Factor(unit), divide: true);

    public static string Symbol(ChargeUnit unit) => unit switch
    {
        ChargeUnit.Coulomb => "C",
        ChargeUnit.Millicoulomb => "mC",
        ChargeUnit.Microcoulomb => "μC",
        ChargeUnit.Nanocoulomb => "nC",
        _ => throw new SceneValidationException(nameof(unit), "La unidad de carga no está admitida.")
    };

    private static double Factor(ChargeUnit unit) => unit switch
    {
        ChargeUnit.Coulomb => 1,
        ChargeUnit.Millicoulomb => 1e-3,
        ChargeUnit.Microcoulomb => 1e-6,
        ChargeUnit.Nanocoulomb => 1e-9,
        _ => throw new SceneValidationException(nameof(unit), "La unidad de carga no está admitida.")
    };

    private static double Convert(double value, double factor, bool divide)
    {
        var result = divide ? value / factor : value * factor;
        Rules.Require(double.IsFinite(result) && (result != 0 || value == 0), nameof(value),
            "La magnitud queda fuera del rango numérico en la unidad solicitada.");
        return result;
    }
}
