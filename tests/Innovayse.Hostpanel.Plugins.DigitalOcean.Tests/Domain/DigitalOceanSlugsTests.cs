using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The rule for a slug: nothing that could change the path of a request.
/// </summary>
public sealed class DigitalOceanSlugsTests
{
    /// <summary>
    /// Slugs the platform uses are valid.
    /// </summary>
    /// <param name="slug">The slug.</param>
    [Theory]
    [InlineData("ubuntu-24-04-x64")]
    [InlineData("s-1vcpu-2gb")]
    [InlineData("fra1")]
    public void IsValid_PlatformSlug_IsAccepted(string slug)
    {
        Assert.True(DigitalOceanSlugs.IsValid(slug));
    }

    /// <summary>
    /// Anything that could add a path segment, an argument or a space is refused.
    /// </summary>
    /// <param name="slug">The slug.</param>
    [Theory]
    [InlineData("ubuntu/../account")]
    [InlineData("ubuntu?x=1")]
    [InlineData("Ubuntu")]
    [InlineData("ubuntu 24")]
    [InlineData("ubuntu%2f")]
    [InlineData("")]
    [InlineData(null)]
    public void IsValid_CouldChangeTheRequest_IsRefused(string? slug)
    {
        Assert.False(DigitalOceanSlugs.IsValid(slug));
    }

    /// <summary>
    /// The length limit is exact.
    /// </summary>
    [Fact]
    public void IsValid_Limit_IsExact()
    {
        Assert.True(DigitalOceanSlugs.IsValid(new string('a', DigitalOceanSlugs.MaxLength)));
        Assert.False(DigitalOceanSlugs.IsValid(new string('a', DigitalOceanSlugs.MaxLength + 1)));
    }
}
