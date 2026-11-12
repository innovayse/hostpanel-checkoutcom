using System.Text.Json;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Infrastructure;

/// <summary>
/// An amount is read as a whole number of minor units or not at all: it is never rounded and never wraps.
/// </summary>
public sealed class CheckoutComExactIntegerConverterTests
{
    /// <summary>Reads the total refunded of a balances object holding one raw JSON token.</summary>
    /// <param name="token">The raw JSON token.</param>
    /// <returns>The value read.</returns>
    private static long? Read(string token)
    {
        return JsonSerializer.Deserialize<CheckoutComBalancesWire>($"{{ \"total_refunded\": {token} }}")?.TotalRefunded;
    }

    /// <summary>A whole number reads as itself, zero and the largest value included.</summary>
    /// <param name="token">The token.</param>
    /// <param name="expected">The value.</param>
    [Theory]
    [InlineData("0", 0L)]
    [InlineData("1050", 1050L)]
    [InlineData("9223372036854775807", long.MaxValue)]
    public void Read_WholeNumber_IsExact(string token, long expected)
    {
        Assert.Equal(expected, Read(token));
    }

    /// <summary>
    /// A fraction, an exponent, a value too big for a long, a string, a boolean, an object, an array and null read as
    /// unknown, never as a number.
    /// </summary>
    /// <param name="token">The token.</param>
    [Theory]
    [InlineData("10.5")]
    [InlineData("10.0")]
    [InlineData("1e3")]
    [InlineData("9223372036854775808")]
    [InlineData("1e400")]
    [InlineData("\"1050\"")]
    [InlineData("true")]
    [InlineData("{ \"a\": 1 }")]
    [InlineData("[1]")]
    [InlineData("null")]
    public void Read_AnythingElse_IsUnknown(string token)
    {
        Assert.Null(Read(token));
    }

    /// <summary>
    /// A negative whole number is read as it is: whether it is acceptable is for the caller to decide.
    /// </summary>
    [Fact]
    public void Read_NegativeNumber_IsKept()
    {
        Assert.Equal(-5L, Read("-5"));
    }

    /// <summary>A missing member reads as unknown.</summary>
    [Fact]
    public void Read_MissingMember_IsUnknown()
    {
        Assert.Null(JsonSerializer.Deserialize<CheckoutComBalancesWire>("{}")?.TotalRefunded);
    }

    /// <summary>The converter only reads: writing is refused instead of producing a half-made body.</summary>
    [Fact]
    public void Write_IsNotSupported()
    {
        Assert.Throws<NotSupportedException>(() => JsonSerializer.Serialize(new CheckoutComBalancesWire(5)));
    }
}
