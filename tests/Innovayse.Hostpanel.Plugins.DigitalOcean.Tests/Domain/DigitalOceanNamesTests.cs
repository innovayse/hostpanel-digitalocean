using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The rule for a droplet name: a lower case host name.
/// </summary>
public sealed class DigitalOceanNamesTests
{
    /// <summary>
    /// Names that follow the host name rule are valid.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData("web-0142")]
    [InlineData("a")]
    [InlineData("web.example.test")]
    [InlineData("0142")]
    public void IsValid_HostName_IsAccepted(string name)
    {
        Assert.True(DigitalOceanNames.IsValid(name));
    }

    /// <summary>
    /// Names that break the rule are invalid: capitals, underscores, spaces, hyphens at an end, empty labels
    /// and nothing.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData("Web-0142")]
    [InlineData("web_0142")]
    [InlineData("web 0142")]
    [InlineData("-web")]
    [InlineData("web-")]
    [InlineData("web..test")]
    [InlineData(".web")]
    [InlineData("")]
    [InlineData(null)]
    public void IsValid_BreaksTheRule_IsRefused(string? name)
    {
        Assert.False(DigitalOceanNames.IsValid(name));
    }

    /// <summary>
    /// The limits are exact: a label of 63 characters and a name of 253 pass, one more of either does not.
    /// </summary>
    [Fact]
    public void IsValid_Limits_AreExact()
    {
        Assert.True(DigitalOceanNames.IsValid(new string('a', DigitalOceanNames.MaxLabelLength)));
        Assert.False(DigitalOceanNames.IsValid(new string('a', DigitalOceanNames.MaxLabelLength + 1)));
        var label = new string('a', DigitalOceanNames.MaxLabelLength);
        var longest = string.Join('.', label, label, label, new string('a', 61));
        Assert.Equal(DigitalOceanNames.MaxLength, longest.Length);
        Assert.True(DigitalOceanNames.IsValid(longest));
        Assert.False(DigitalOceanNames.IsValid(longest + "a"));
    }
}
