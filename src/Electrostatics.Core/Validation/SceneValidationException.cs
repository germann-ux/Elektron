namespace Electrostatics.Core.Validation;

public sealed class SceneValidationException(string parameter, string message)
    : ArgumentException(message, parameter);

internal static class Rules
{
    internal static void Require(bool condition, string parameter, string message)
    {
        if (!condition)
            throw new SceneValidationException(parameter, message);
    }

    internal static void Text(string? value, int maximum, string parameter) =>
        Require(!string.IsNullOrWhiteSpace(value) && value.Length <= maximum && ValidCharacters(value),
            parameter, $"Escribe un texto de 1 a {maximum} caracteres, con Unicode válido y sin caracteres de control.");

    private static bool ValidCharacters(string value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            if (char.IsControl(value[i]))
                return false;
            if (char.IsSurrogate(value[i]))
            {
                if (!char.IsSurrogatePair(value, i))
                    return false;
                i++;
            }
        }
        return true;
    }
}
