using System.Net;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Infrastructure;

/// <summary>The message of a failed call: one sentence per kind, and a refusal of a kind that does not exist.</summary>
public sealed class CheckoutComApiExceptionTests
{
    /// <summary>Every kind is worded in its own way, with the status only where there is one to show.</summary>
    /// <param name="kind">The name of the kind.</param>
    /// <param name="expected">The message it must have.</param>
    [Theory]
    [InlineData(nameof(CheckoutComFailureKind.Timeout), "Checkout.com create refund failed: timed out.")]
    [InlineData(nameof(CheckoutComFailureKind.Transport), "Checkout.com create refund failed: could not be reached.")]
    [InlineData(
        nameof(CheckoutComFailureKind.Unreadable),
        "Checkout.com create refund failed: the answer was not readable.")]
    [InlineData(
        nameof(CheckoutComFailureKind.TooLarge),
        "Checkout.com create refund failed: the answer was too large.")]
    [InlineData(
        nameof(CheckoutComFailureKind.RedirectedAway),
        "Checkout.com create refund failed: the answer came from another address.")]
    [InlineData(nameof(CheckoutComFailureKind.NotFound), "Checkout.com create refund failed: HTTP 422.")]
    [InlineData(nameof(CheckoutComFailureKind.Refused), "Checkout.com create refund failed: HTTP 422.")]
    [InlineData(nameof(CheckoutComFailureKind.RateLimited), "Checkout.com create refund failed: HTTP 422.")]
    [InlineData(nameof(CheckoutComFailureKind.ServerError), "Checkout.com create refund failed: HTTP 422.")]
    public void Message_EveryKindHasItsOwnWording(string kind, string expected)
    {
        var exception = new CheckoutComApiException(
            "create refund",
            Enum.Parse<CheckoutComFailureKind>(kind),
            HttpStatusCode.UnprocessableEntity);

        Assert.Equal(expected, exception.Message);
    }

    /// <summary>A kind that status-bearing failures carry without a status says there was no usable response.</summary>
    [Fact]
    public void Message_AStatusKindWithoutAStatus_SaysThereWasNoUsableResponse()
    {
        var exception = new CheckoutComApiException("get payment", CheckoutComFailureKind.Refused);

        Assert.Equal("Checkout.com get payment failed: no usable response.", exception.Message);
    }

    /// <summary>A value that is not a defined kind is refused, never worded as some other kind.</summary>
    [Fact]
    public void Constructor_AnUndefinedKind_IsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new CheckoutComApiException("get payment", (CheckoutComFailureKind)0));
    }
}
