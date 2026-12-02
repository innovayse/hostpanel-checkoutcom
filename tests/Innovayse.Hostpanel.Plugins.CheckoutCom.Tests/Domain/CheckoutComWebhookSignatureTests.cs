using System.Text;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Domain;

/// <summary>The signature check of a webhook delivery.</summary>
public sealed class CheckoutComWebhookSignatureTests
{
    /// <summary>The body every test signs.</summary>
    private const string Body = "{\"type\":\"payment_approved\"}";

    /// <summary>A signature made with the key matches.</summary>
    [Fact]
    public void Matches_SignatureOfTheKey_IsTrue()
    {
        var signature = WebhookCalls.Sign(Body, WebhookCalls.Secret);

        Assert.True(CheckoutComWebhookSignature.Matches(Encoding.UTF8.GetBytes(Body), signature, WebhookCalls.Secret));
    }

    /// <summary>A missing, blank, short, long, non hex or foreign signature never matches.</summary>
    /// <param name="signature">The signature header value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abcd")]
    [InlineData("zzzz")]
    public void Matches_BadSignature_IsFalse(string? signature)
    {
        Assert.False(CheckoutComWebhookSignature.Matches(Encoding.UTF8.GetBytes(Body), signature, WebhookCalls.Secret));
    }

    /// <summary>A signature of another key never matches.</summary>
    [Fact]
    public void Matches_SignatureOfAnotherKey_IsFalse()
    {
        var signature = WebhookCalls.Sign(Body, "another-key");

        Assert.False(CheckoutComWebhookSignature.Matches(Encoding.UTF8.GetBytes(Body), signature, WebhookCalls.Secret));
    }
}
