using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Domain;

/// <summary>The id a refund is sent under: stable for one host refund id, different for every other, and short enough to be a reference.</summary>
public sealed class CheckoutComRequestIdsTests
{
    /// <summary>The longest reference a refund may carry.</summary>
    private const int MaxReferenceLength = 50;

    /// <summary>The same host refund id always gives the same id, so a retry repeats the first request.</summary>
    [Fact]
    public void ForRefund_SameHostId_GivesTheSameId()
    {
        Assert.Equal(CheckoutComRequestIds.ForRefund("refund-1"), CheckoutComRequestIds.ForRefund("refund-1"));
    }

    /// <summary>Host ids that differ, even only at the end, give different ids: the id is digested whole, never cut.</summary>
    [Fact]
    public void ForRefund_HostIdsThatShareABeginning_GiveDifferentIds()
    {
        var common = new string('a', 60);

        Assert.NotEqual(CheckoutComRequestIds.ForRefund(common + "1"), CheckoutComRequestIds.ForRefund(common + "2"));
    }

    /// <summary>An id fits a reference and uses only characters that are safe in a header and in JSON.</summary>
    [Fact]
    public void ForRefund_FitsAReferenceAndIsUrlSafe()
    {
        var id = CheckoutComRequestIds.ForRefund("refund-1");

        Assert.True(id.Length <= MaxReferenceLength);
        Assert.Matches("^hp-[A-Za-z0-9_-]{43}$", id);
    }

    /// <summary>Without a host id every call gives a new id: two refunds of the same amount are both legitimate.</summary>
    [Fact]
    public void ForRefund_WithoutAHostId_IsNewEveryTime()
    {
        Assert.NotEqual(CheckoutComRequestIds.ForRefund(), CheckoutComRequestIds.ForRefund());
        Assert.Matches("^hp-[A-Za-z0-9_-]{43}$", CheckoutComRequestIds.ForRefund());
    }

    /// <summary>A blank host id would protect nothing and is refused.</summary>
    /// <param name="refundId">The blank id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void ForRefund_BlankHostId_IsRefused(string? refundId)
    {
        Assert.ThrowsAny<ArgumentException>(() => CheckoutComRequestIds.ForRefund(refundId!));
    }
}
