using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Domain;

/// <summary>Reading the payment method lists of the settings: only ids, each once, and never more than the limit.</summary>
public sealed class CheckoutComPaymentMethodsTests
{
    /// <summary>A list of ids is read in the order it was written, trimmed, each id once.</summary>
    [Fact]
    public void TryParse_AListOfIds_ReadsThemTrimmedAndOnce()
    {
        var read = CheckoutComPaymentMethods.TryParse(" card , applepay,card,google_pay2 ", out var methods);

        Assert.True(read);
        Assert.Equal(new[] { "card", "applepay", "google_pay2" }, methods.ToArray());
    }

    /// <summary>No list is a list of nothing, and that is not a failure.</summary>
    /// <param name="saved">A missing or blank list.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryParse_NoList_IsEmptyAndReadable(string? saved)
    {
        var read = CheckoutComPaymentMethods.TryParse(saved, out var methods);

        Assert.True(read);
        Assert.Empty(methods);
    }

    /// <summary>A list with a name that is not an id is refused whole, and holds nothing.</summary>
    /// <param name="saved">The saved list.</param>
    [Theory]
    [InlineData("card,,ideal")]
    [InlineData("Card")]
    [InlineData("card ideal")]
    [InlineData("card;ideal")]
    [InlineData("kärte")]
    [InlineData("a-b")]
    public void TryParse_ANameThatIsNotAnId_IsRefusedWhole(string saved)
    {
        var read = CheckoutComPaymentMethods.TryParse(saved, out var methods);

        Assert.False(read);
        Assert.Empty(methods);
    }

    /// <summary>An id of the longest length is read, one a character longer is not.</summary>
    [Fact]
    public void TryParse_TheLongestId_IsInclusive()
    {
        Assert.True(CheckoutComPaymentMethods.TryParse(new string('a', 32), out _));
        Assert.False(CheckoutComPaymentMethods.TryParse(new string('a', 33), out _));
    }

    /// <summary>A list of the most ids is read, one id more is not.</summary>
    [Fact]
    public void TryParse_TheLongestList_IsInclusive()
    {
        var most = string.Join(',', Enumerable.Range(0, 32).Select(i => "m" + i));
        var tooMany = most + ",extra";

        Assert.True(CheckoutComPaymentMethods.TryParse(most, out var methods));
        Assert.Equal(32, methods.Count);
        Assert.False(CheckoutComPaymentMethods.TryParse(tooMany, out _));
    }
}
