using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The tags the plugin keeps on a droplet.
/// </summary>
public sealed class DigitalOceanTagsTests
{
    /// <summary>
    /// The tag of a service holds its id.
    /// </summary>
    [Fact]
    public void ForService_ServiceId_BuildsTheTag()
    {
        Assert.Equal("hostpanel-service-42", DigitalOceanTags.ForService(42));
    }

    /// <summary>
    /// Every tag the plugin writes is a valid slug, which DigitalOcean accepts as it is and a path can carry safely.
    /// </summary>
    [Fact]
    public void Tags_AreValidSlugs()
    {
        Assert.True(DigitalOceanSlugs.IsValid(DigitalOceanTags.ForService(int.MaxValue)));
    }

    /// <summary>
    /// A droplet belongs to a service only when it carries the tag of that very service.
    /// </summary>
    [Fact]
    public void IsOwnedBy_OnlyTheTagOfTheService_Counts()
    {
        Assert.True(DigitalOceanTags.IsOwnedBy(["hostpanel-service-42"], 42));
        Assert.False(DigitalOceanTags.IsOwnedBy(["hostpanel-service-42"], 4));
        Assert.False(DigitalOceanTags.IsOwnedBy(["hostpanel-service-420"], 42));
        Assert.False(DigitalOceanTags.IsOwnedBy([], 42));
    }

    /// <summary>
    /// The service of a droplet is read from its service tag, and only from a tag that holds a whole number.
    /// </summary>
    [Fact]
    public void ServiceIdOf_ServiceTag_IsRead()
    {
        Assert.Equal(42, DigitalOceanTags.ServiceIdOf(["web", "hostpanel-service-42"]));
        Assert.Null(DigitalOceanTags.ServiceIdOf(["hostpanel-service-"]));
        Assert.Null(DigitalOceanTags.ServiceIdOf(["hostpanel-service-4x"]));
        Assert.Null(DigitalOceanTags.ServiceIdOf(["hostpanel-service--4"]));
        Assert.Null(DigitalOceanTags.ServiceIdOf(["HOSTPANEL-SERVICE-42"]));
        Assert.Null(DigitalOceanTags.ServiceIdOf(["customer-tag"]));
        Assert.Null(DigitalOceanTags.ServiceIdOf([]));
    }
}
