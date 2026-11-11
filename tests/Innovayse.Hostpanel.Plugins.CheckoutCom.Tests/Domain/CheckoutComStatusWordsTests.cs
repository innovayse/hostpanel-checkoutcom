using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Domain;

/// <summary>Reading Checkout.com's status words, and what each payment status means for the host.</summary>
public sealed class CheckoutComStatusWordsTests
{
    /// <summary>A word with single spaces and any case reads as the member of the same letters.</summary>
    /// <param name="raw">The word as Checkout.com writes it.</param>
    /// <param name="expected">The name of the member it names.</param>
    [Theory]
    [InlineData("Payment Received", nameof(CheckoutComPageStatus.PaymentReceived))]
    [InlineData("payment pending", nameof(CheckoutComPageStatus.PaymentPending))]
    [InlineData("Expired", nameof(CheckoutComPageStatus.Expired))]
    public void Parse_KnownWord_ReadsTheMember(string raw, string expected)
    {
        var parsed = CheckoutComStatusWords.Parse(raw, CheckoutComPageStatus.Unknown);

        Assert.Equal(Enum.Parse<CheckoutComPageStatus>(expected), parsed);
    }

    /// <summary>
    /// An empty, numeric, unknown or list-like word answers the unknown member, never throws and never
    /// reads as success.
    /// </summary>
    /// <param name="raw">The word.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("5")]
    [InlineData("Brand New Status")]
    [InlineData("Captured,Paid")]
    [InlineData("Captured Paid")]
    [InlineData(" Captured")]
    [InlineData("Captured ")]
    [InlineData("Partially  Refunded")]
    [InlineData("Captured\n")]
    public void Parse_UnknownWord_AnswersTheUnknownMember(string? raw)
    {
        Assert.Equal(
            CheckoutComPaymentStatus.Unknown,
            CheckoutComStatusWords.Parse(raw, CheckoutComPaymentStatus.Unknown));
    }

    /// <summary>
    /// A comma list whose values add up to a defined member, as <c>Voided,Pending</c> adds up to
    /// <c>PartiallyRefunded</c>, never reads as that member, and so never reads as paid.
    /// </summary>
    [Fact]
    public void Parse_ListThatSumsToAMember_IsNotThatMember()
    {
        var sum = (int)CheckoutComPaymentStatus.Voided | (int)CheckoutComPaymentStatus.Pending;
        Assert.True(
            Enum.IsDefined(typeof(CheckoutComPaymentStatus), sum),
            "The test needs a list that sums to a member.");

        var parsed = CheckoutComStatusWords.Parse("Voided,Pending", CheckoutComPaymentStatus.Unknown);

        Assert.Equal(CheckoutComPaymentStatus.Unknown, parsed);
        Assert.False(CheckoutComPaymentStates.IsPaid(parsed));
    }

    /// <summary>
    /// A status text handed to the host is cut to 64 characters, and a short one or none is left alone.
    /// </summary>
    [Fact]
    public void ForHost_CutsALongTextAndLeavesAShortOne()
    {
        Assert.Equal(64, CheckoutComStatusWords.ForHost(new string('a', 500))?.Length);
        Assert.Equal("Captured", CheckoutComStatusWords.ForHost("Captured"));
        Assert.Null(CheckoutComStatusWords.ForHost(null));
    }

    /// <summary>The four statuses that mean the money was taken read as paid, and nothing else does.</summary>
    /// <param name="status">The name of the status.</param>
    /// <param name="expected">Whether it reads as paid.</param>
    [Theory]
    [InlineData(nameof(CheckoutComPaymentStatus.Captured), true)]
    [InlineData(nameof(CheckoutComPaymentStatus.Paid), true)]
    [InlineData(nameof(CheckoutComPaymentStatus.PartiallyRefunded), true)]
    [InlineData(nameof(CheckoutComPaymentStatus.Refunded), true)]
    [InlineData(nameof(CheckoutComPaymentStatus.Authorized), false)]
    [InlineData(nameof(CheckoutComPaymentStatus.Pending), false)]
    [InlineData(nameof(CheckoutComPaymentStatus.Declined), false)]
    [InlineData(nameof(CheckoutComPaymentStatus.Unknown), false)]
    public void IsPaid_SeparatesTakenMoneyFromTheRest(string status, bool expected)
    {
        Assert.Equal(expected, CheckoutComPaymentStates.IsPaid(Enum.Parse<CheckoutComPaymentStatus>(status)));
    }

    /// <summary>The four statuses that end without money read as declined, and nothing else does.</summary>
    /// <param name="status">The name of the status.</param>
    /// <param name="expected">Whether it reads as declined.</param>
    [Theory]
    [InlineData(nameof(CheckoutComPaymentStatus.Declined), true)]
    [InlineData(nameof(CheckoutComPaymentStatus.Canceled), true)]
    [InlineData(nameof(CheckoutComPaymentStatus.Expired), true)]
    [InlineData(nameof(CheckoutComPaymentStatus.Voided), true)]
    [InlineData(nameof(CheckoutComPaymentStatus.Captured), false)]
    [InlineData(nameof(CheckoutComPaymentStatus.Authorized), false)]
    [InlineData(nameof(CheckoutComPaymentStatus.Pending), false)]
    [InlineData(nameof(CheckoutComPaymentStatus.Unknown), false)]
    public void IsDeclined_SeparatesFinalFailuresFromTheRest(string status, bool expected)
    {
        Assert.Equal(expected, CheckoutComPaymentStates.IsDeclined(Enum.Parse<CheckoutComPaymentStatus>(status)));
    }
}
