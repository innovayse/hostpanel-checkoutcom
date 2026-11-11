using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Domain;

/// <summary>Reading Checkout.com's status words, and what each payment status means for the host.</summary>
public sealed class CheckoutComWireTests
{
    /// <summary>A word with spaces and any case reads as the member of the same letters.</summary>
    /// <param name="raw">The word as Checkout.com writes it.</param>
    /// <param name="expected">The name of the member it names.</param>
    [Theory]
    [InlineData("Payment Received", nameof(CheckoutComPageStatus.PaymentReceived))]
    [InlineData("payment pending", nameof(CheckoutComPageStatus.PaymentPending))]
    [InlineData("Expired", nameof(CheckoutComPageStatus.Expired))]
    public void Parse_KnownWord_ReadsTheMember(string raw, string expected)
    {
        Assert.Equal(Enum.Parse<CheckoutComPageStatus>(expected), CheckoutComWire.Parse(raw, CheckoutComPageStatus.Unknown));
    }

    /// <summary>An empty, numeric, unknown or list-like word answers the unknown member, never throws and never reads as success.</summary>
    /// <param name="raw">The word.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("5")]
    [InlineData("Brand New Status")]
    [InlineData("Captured,Paid")]
    public void Parse_UnknownWord_AnswersTheUnknownMember(string? raw)
    {
        Assert.Equal(CheckoutComPaymentStatus.Unknown, CheckoutComWire.Parse(raw, CheckoutComPaymentStatus.Unknown));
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
