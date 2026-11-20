using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Domain;

/// <summary>Reading Checkout.com's status words, and what each payment status means for the host.</summary>
public sealed class CheckoutComStatusWordsTests
{
    /// <summary>A documented page status word reads as its member.</summary>
    /// <param name="raw">The word as Checkout.com writes it.</param>
    /// <param name="expected">The name of the member it names.</param>
    [Theory]
    [InlineData("Payment Received", nameof(CheckoutComPageStatus.PaymentReceived))]
    [InlineData("Expired", nameof(CheckoutComPageStatus.Expired))]
    public void Parse_KnownPageWord_ReadsTheMember(string raw, string expected)
    {
        var parsed = CheckoutComStatusWords.Parse(raw, CheckoutComPageStatus.Unknown);

        Assert.Equal(Enum.Parse<CheckoutComPageStatus>(expected), parsed);
    }

    /// <summary>A documented payment status word reads as its member; every member but the unknown has a row.</summary>
    /// <param name="raw">The word as Checkout.com writes it.</param>
    /// <param name="expected">The name of the member it names.</param>
    [Theory]
    [InlineData("Voided", nameof(CheckoutComPaymentStatus.Voided))]
    [InlineData("Captured", nameof(CheckoutComPaymentStatus.Captured))]
    [InlineData("Partially Refunded", nameof(CheckoutComPaymentStatus.PartiallyRefunded))]
    [InlineData("Refunded", nameof(CheckoutComPaymentStatus.Refunded))]
    [InlineData("Declined", nameof(CheckoutComPaymentStatus.Declined))]
    [InlineData("Canceled", nameof(CheckoutComPaymentStatus.Canceled))]
    [InlineData("Expired", nameof(CheckoutComPaymentStatus.Expired))]
    [InlineData("Paid", nameof(CheckoutComPaymentStatus.Paid))]
    public void Parse_KnownPaymentWord_ReadsTheMember(string raw, string expected)
    {
        var parsed = CheckoutComStatusWords.Parse(raw, CheckoutComPaymentStatus.Unknown);

        Assert.Equal(Enum.Parse<CheckoutComPaymentStatus>(expected), parsed);
    }

    /// <summary>The refund action type reads as the refund, and the other types of action as unknown.</summary>
    [Fact]
    public void Parse_ActionType_ReadsOnlyTheRefund()
    {
        Assert.Equal(
            CheckoutComActionType.Refund,
            CheckoutComStatusWords.Parse("Refund", CheckoutComActionType.Unknown));
        Assert.Equal(
            CheckoutComActionType.Unknown,
            CheckoutComStatusWords.Parse("Capture", CheckoutComActionType.Unknown));
    }

    /// <summary>
    /// A documented word in another case is not the status: only Checkout.com's own spelling reads, so a word that
    /// Checkout.com never wrote cannot read as money taken.
    /// </summary>
    /// <param name="raw">The word in another case.</param>
    [Theory]
    [InlineData("captured")]
    [InlineData("CAPTURED")]
    [InlineData("paid")]
    [InlineData("PAID")]
    [InlineData("partially refunded")]
    [InlineData("payment received")]
    [InlineData("PAYMENT RECEIVED")]
    public void Parse_DocumentedWordInAnotherCase_IsUnknown(string raw)
    {
        Assert.Equal(
            CheckoutComPaymentStatus.Unknown,
            CheckoutComStatusWords.Parse(raw, CheckoutComPaymentStatus.Unknown));
        Assert.Equal(
            CheckoutComPageStatus.Unknown,
            CheckoutComStatusWords.Parse(raw, CheckoutComPageStatus.Unknown));
    }

    /// <summary>A word of one enum never reads as a member of another: the page word is no payment status.</summary>
    [Fact]
    public void Parse_AWordOfAnotherEnum_IsUnknown()
    {
        Assert.Equal(
            CheckoutComPaymentStatus.Unknown,
            CheckoutComStatusWords.Parse("Payment Received", CheckoutComPaymentStatus.Unknown));
        Assert.Equal(
            CheckoutComPageStatus.Unknown,
            CheckoutComStatusWords.Parse("Captured", CheckoutComPageStatus.Unknown));
    }

    /// <summary>
    /// A multi word status reads with the space Checkout.com writes between its words, <c>Partially Refunded</c>, and
    /// does not read run together, as <c>PartiallyRefunded</c>.
    /// </summary>
    [Fact]
    public void Parse_MultiWordStatus_NeedsItsSpace()
    {
        Assert.Equal(
            CheckoutComPaymentStatus.PartiallyRefunded,
            CheckoutComStatusWords.Parse("Partially Refunded", CheckoutComPaymentStatus.Unknown));
        Assert.Equal(
            CheckoutComPaymentStatus.Unknown,
            CheckoutComStatusWords.Parse("PartiallyRefunded", CheckoutComPaymentStatus.Unknown));
    }

    /// <summary>
    /// An empty, numeric, unknown, list-like or oddly spaced word answers the unknown member, never throws and never
    /// reads as success. A status spelt out letter by letter, with or without word breaks, is not the status.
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
    [InlineData("C a p t u r e d")]
    [InlineData("C a p t u r e d ")]
    [InlineData("P a i d")]
    public void Parse_UnknownWord_AnswersTheUnknownMember(string? raw)
    {
        Assert.Equal(
            CheckoutComPaymentStatus.Unknown,
            CheckoutComStatusWords.Parse(raw, CheckoutComPaymentStatus.Unknown));
    }

    /// <summary>
    /// A comma list whose values add up to a defined member, as <c>Unknown,Expired</c> adds up to <c>Paid</c>, never
    /// reads as that member, and so never reads as paid.
    /// </summary>
    [Fact]
    public void Parse_ListThatSumsToAMember_IsNotThatMember()
    {
        var sum = (int)CheckoutComPaymentStatus.Unknown | (int)CheckoutComPaymentStatus.Expired;
        Assert.True(
            CheckoutComPaymentStates.IsPaid((CheckoutComPaymentStatus)sum),
            "The test needs a list that sums to a paid status.");

        var parsed = CheckoutComStatusWords.Parse("Unknown,Expired", CheckoutComPaymentStatus.Unknown);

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
    [InlineData(nameof(CheckoutComPaymentStatus.Unknown), false)]
    public void IsDeclined_SeparatesFinalFailuresFromTheRest(string status, bool expected)
    {
        Assert.Equal(expected, CheckoutComPaymentStates.IsDeclined(Enum.Parse<CheckoutComPaymentStatus>(status)));
    }

    /// <summary>An authorized payment reads as authorized, and that is not paid and not declined.</summary>
    [Fact]
    public void Parse_Authorized_IsNeitherPaidNorDeclined()
    {
        var parsed = CheckoutComStatusWords.Parse("Authorized", CheckoutComPaymentStatus.Unknown);

        Assert.Equal(CheckoutComPaymentStatus.Authorized, parsed);
        Assert.False(CheckoutComPaymentStates.IsPaid(parsed));
        Assert.False(CheckoutComPaymentStates.IsDeclined(parsed));
    }

    /// <summary>The void action type reads as the void, and only in Checkout.com's own spelling.</summary>
    [Fact]
    public void Parse_VoidActionType_ReadsOnlyTheExactWord()
    {
        var unknown = CheckoutComActionType.Unknown;

        Assert.Equal(CheckoutComActionType.Void, CheckoutComStatusWords.Parse("Void", unknown));
        Assert.Equal(unknown, CheckoutComStatusWords.Parse("void", unknown));
    }
}
