using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The provisioning reference: the decimal id of a droplet, and nothing else.
/// </summary>
public sealed class DigitalOceanReferencesTests
{
    /// <summary>
    /// A positive whole number is a reference.
    /// </summary>
    [Fact]
    public void TryParse_PositiveNumber_GivesTheId()
    {
        Assert.True(DigitalOceanReferences.TryParse("3000", out var id));
        Assert.Equal(3000L, id);
    }

    /// <summary>
    /// Text that is not a positive whole number is not a reference: zero, a sign, a space, a fraction, a word or none.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("+5")]
    [InlineData(" 5")]
    [InlineData("5.0")]
    [InlineData("web-0142")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_NotAPositiveNumber_IsRefused(string? text)
    {
        Assert.False(DigitalOceanReferences.TryParse(text, out _));
    }
}
