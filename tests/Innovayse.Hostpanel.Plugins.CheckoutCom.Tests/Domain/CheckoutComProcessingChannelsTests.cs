using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Domain;

/// <summary>The shape check of the processing channel id.</summary>
public sealed class CheckoutComProcessingChannelsTests
{
    /// <summary>The <c>pc_</c> prefix followed by lower case letters and digits is a channel id.</summary>
    /// <param name="id">The id.</param>
    [Theory]
    [InlineData("pc_vxt5yeahbkeuhdpgmxsu6y2ppe")]
    [InlineData("pc_a")]
    public void IsValid_PrefixedLowerCaseId_IsAccepted(string id)
    {
        Assert.True(CheckoutComProcessingChannels.IsValid(id));
    }

    /// <summary>
    /// A missing prefix, an empty body, capitals, punctuation, spaces and an overlong id are refused.
    /// </summary>
    /// <param name="id">The text.</param>
    [Theory]
    [InlineData("vxt5yeahbkeuhdpgmxsu6y2ppe")]
    [InlineData("pc_")]
    [InlineData("PC_abc")]
    [InlineData("pc_ABC")]
    [InlineData("pc_a-b")]
    [InlineData("pc_a b")]
    [InlineData("pc_a\",\"x\":\"y")]
    [InlineData("")]
    public void IsValid_AnythingElse_IsRefused(string id)
    {
        Assert.False(CheckoutComProcessingChannels.IsValid(id));
    }

    /// <summary>The longest accepted id is 64 characters.</summary>
    [Fact]
    public void IsValid_Length_IsBoundedAtSixtyFour()
    {
        Assert.True(CheckoutComProcessingChannels.IsValid("pc_" + new string('a', 61)));
        Assert.False(CheckoutComProcessingChannels.IsValid("pc_" + new string('a', 62)));
    }
}
