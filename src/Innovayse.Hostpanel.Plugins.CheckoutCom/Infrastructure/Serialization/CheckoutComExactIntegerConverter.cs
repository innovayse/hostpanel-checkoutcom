using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Serialization;

/// <summary>
/// Reads an amount as a whole number of minor units, exactly. A value that is not a JSON number, has a fraction or an
/// exponent, or does not fit a <see langword="long"/> reads as <see langword="null"/> instead of being rounded or
/// wrapped, so an unreadable amount is an unknown one and never one that looks like the invoice amount.
/// </summary>
internal sealed class CheckoutComExactIntegerConverter : JsonConverter<long?>
{
    /// <inheritdoc/>
    public override long? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var value = JsonDocument.ParseValue(ref reader);
        var element = value.RootElement;
        return element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out var minor) ? minor : null;
    }

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">
    /// Always: the plugin only reads vendor answers, and writes its request bodies by hand.
    /// </exception>
    public override void Write(Utf8JsonWriter writer, long? value, JsonSerializerOptions options)
    {
        throw new NotSupportedException("This converter only reads.");
    }
}
