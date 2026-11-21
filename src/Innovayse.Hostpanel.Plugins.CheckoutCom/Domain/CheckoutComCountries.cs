namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>Checks the country code of the billing address sent with a payment page.</summary>
internal static class CheckoutComCountries
{
    /// <summary>The length of an ISO 3166-1 alpha-2 country code.</summary>
    private const int Alpha2Length = 2;

    /// <summary>Tells whether a text has the shape of an ISO 3166-1 alpha-2 country code.</summary>
    /// <param name="code">The code as saved, in any case.</param>
    /// <returns><see langword="true"/> for exactly two ASCII letters.</returns>
    public static bool IsAlpha2(string code)
    {
        return code.Length == Alpha2Length && code.All(char.IsAsciiLetter);
    }

    /// <summary>Takes the billing country the host gave, or nothing when it cannot be sent as it is.</summary>
    /// <param name="code">The code the host gave, or <see langword="null"/> when it knows none.</param>
    /// <returns>
    /// The code in capitals, or <see langword="null"/> when it is missing or is not two ASCII letters.
    /// </returns>
    public static string? Normalize(string? code)
    {
        var trimmed = code?.Trim();
        return trimmed is not null && IsAlpha2(trimmed) ? trimmed.ToUpperInvariant() : null;
    }
}
