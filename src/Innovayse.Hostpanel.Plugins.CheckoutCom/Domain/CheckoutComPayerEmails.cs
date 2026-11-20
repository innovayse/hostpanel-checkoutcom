namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>
/// Reads the e-mail address of the payer that the host hands over for a payment. It is personal data: it is sent to
/// Checkout.com for risk scoring and the receipt, and nowhere else.
/// </summary>
internal static class CheckoutComPayerEmails
{
    /// <summary>The most characters an address is sent with; a longer one is left out, not cut.</summary>
    private const int MaxLength = 254;

    /// <summary>The character every address holds once.</summary>
    private const char At = '@';

    /// <summary>Takes the address the host gave, or nothing when it cannot be sent as it is.</summary>
    /// <param name="email">The address the host gave, or <see langword="null"/> when it knows none.</param>
    /// <returns>
    /// The trimmed address, or <see langword="null"/> when it is missing, longer than 254 characters, holds white space
    /// or a control character, or does not have one at sign with text on both sides of it.
    /// </returns>
    public static string? Normalize(string? email)
    {
        var trimmed = email?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxLength)
        {
            return null;
        }

        if (trimmed.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            return null;
        }

        var at = trimmed.IndexOf(At);
        var wellPlaced = at > 0 && at < trimmed.Length - 1 && trimmed.IndexOf(At, at + 1) < 0;
        return wellPlaced ? trimmed : null;
    }
}
