namespace AryPlus.Api.Services;

/// <summary>Upstream uses "", whitespace, null and the literal string "false" to mean "no value".</summary>
public static class ValueNormalizer
{
    public static string? Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string trimmed = value.Trim();

        bool isFalseLiteral = string.Equals(trimmed, "false", StringComparison.OrdinalIgnoreCase);
        bool isNullLiteral = string.Equals(trimmed, "null", StringComparison.OrdinalIgnoreCase)
                             || string.Equals(trimmed, "undefined", StringComparison.OrdinalIgnoreCase);
        if (isFalseLiteral || isNullLiteral)
        {
            return null;
        }

        return trimmed;
    }
}
