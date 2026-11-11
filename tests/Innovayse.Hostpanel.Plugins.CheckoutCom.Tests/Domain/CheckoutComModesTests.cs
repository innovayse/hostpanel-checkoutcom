using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Domain;

/// <summary>The names of the two environments, and which one is the other.</summary>
public sealed class CheckoutComModesTests
{
    /// <summary>Each mode is written the way the <c>mode</c> setting writes it.</summary>
    [Fact]
    public void Name_IsTheValueOfTheModeSetting()
    {
        Assert.Equal("sandbox", CheckoutComModes.Name(CheckoutComMode.Sandbox));
        Assert.Equal("production", CheckoutComModes.Name(CheckoutComMode.Production));
    }

    /// <summary>A mode is read from its name, whatever the case, and from nothing else.</summary>
    /// <param name="name">The name as saved.</param>
    /// <param name="expected">The name of the mode it must read as, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData("sandbox", nameof(CheckoutComMode.Sandbox))]
    [InlineData("Sandbox", nameof(CheckoutComMode.Sandbox))]
    [InlineData("production", nameof(CheckoutComMode.Production))]
    [InlineData("PRODUCTION", nameof(CheckoutComMode.Production))]
    [InlineData("live", null)]
    [InlineData("", null)]
    [InlineData(" sandbox", null)]
    [InlineData(null, null)]
    public void TryParse_ReadsTheNameOfAMode(string? name, string? expected)
    {
        var parsed = CheckoutComModes.TryParse(name, out var mode);

        Assert.Equal(expected is not null, parsed);
        if (expected is not null)
        {
            Assert.Equal(Enum.Parse<CheckoutComMode>(expected), mode);
        }
    }

    /// <summary>The other mode of the sandbox is production and the other way round.</summary>
    [Fact]
    public void Other_IsTheMirrorMode()
    {
        Assert.Equal(CheckoutComMode.Production, CheckoutComModes.Other(CheckoutComMode.Sandbox));
        Assert.Equal(CheckoutComMode.Sandbox, CheckoutComModes.Other(CheckoutComMode.Production));
    }

    /// <summary>An undefined mode never turns into production by default: both lookups refuse it.</summary>
    [Fact]
    public void UndefinedMode_IsRefusedNotTakenAsProduction()
    {
        var undefined = (CheckoutComMode)0;

        Assert.Throws<ArgumentOutOfRangeException>(() => CheckoutComModes.Name(undefined));
        Assert.Throws<ArgumentOutOfRangeException>(() => CheckoutComModes.Other(undefined));
    }
}
