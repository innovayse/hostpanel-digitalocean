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
        Assert.True(DigitalOceanSlugs.IsValid(DigitalOceanTags.Suspended));
        Assert.True(DigitalOceanSlugs.IsValid(DigitalOceanTags.WasRunning));
    }

    /// <summary>
    /// A droplet is waiting to be powered on again only when it carries the exact plan change mark.
    /// </summary>
    [Fact]
    public void WasRunningBeforeChange_OnlyTheExactTag_Counts()
    {
        Assert.True(DigitalOceanTags.WasRunningBeforeChange(["a", "hostpanel-was-running"]));
        Assert.False(DigitalOceanTags.WasRunningBeforeChange(["hostpanel-was-running-not"]));
        Assert.False(DigitalOceanTags.WasRunningBeforeChange(["HOSTPANEL-WAS-RUNNING"]));
        Assert.False(DigitalOceanTags.WasRunningBeforeChange([]));
    }

    /// <summary>
    /// A droplet is suspended only when it carries the exact suspended tag.
    /// </summary>
    [Fact]
    public void IsSuspended_OnlyTheExactTag_Counts()
    {
        Assert.True(DigitalOceanTags.IsSuspended(["a", "hostpanel-suspended"]));
        Assert.False(DigitalOceanTags.IsSuspended(["hostpanel-suspended-not"]));
        Assert.False(DigitalOceanTags.IsSuspended(["HOSTPANEL-SUSPENDED"]));
        Assert.False(DigitalOceanTags.IsSuspended([]));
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
}
