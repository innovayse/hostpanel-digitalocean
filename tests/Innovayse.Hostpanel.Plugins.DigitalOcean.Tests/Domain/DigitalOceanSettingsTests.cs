using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The settings the operator saves for the plugin, and the defaults of the ones that were never saved.
/// </summary>
public sealed class DigitalOceanSettingsTests
{
    /// <summary>
    /// A plugin saved before the options existed behaves as it did: IPv6 and a grown disk on, nothing else.
    /// </summary>
    [Fact]
    public void Read_NothingSaved_UsesTheDefaults()
    {
        var settings = DigitalOceanSettings.Read(null, null, null, null, null, null);

        Assert.NotNull(settings);
        Assert.Null(settings.Region);
        Assert.True(settings.Droplet.Ipv6);
        Assert.True(settings.Droplet.Monitoring);
        Assert.False(settings.Droplet.Backups);
        Assert.Null(settings.Droplet.VpcUuid);
        Assert.True(settings.ResizeDisk);
    }

    /// <summary>
    /// Empty text counts as not saved, and a region is trimmed.
    /// </summary>
    [Fact]
    public void Read_EmptyText_UsesTheDefaults()
    {
        var settings = DigitalOceanSettings.Read("  fra1 ", "", " ", "", "", "");

        Assert.NotNull(settings);
        Assert.Equal("fra1", settings.Region);
        Assert.True(settings.Droplet.Ipv6);
        Assert.False(settings.Droplet.Backups);
        Assert.Null(settings.Droplet.VpcUuid);
    }

    /// <summary>
    /// Every flag can be turned the other way, and a private network id is kept in its lower case form.
    /// </summary>
    [Fact]
    public void Read_SavedValues_AreUsed()
    {
        var settings = DigitalOceanSettings.Read(
            "nyc3",
            "false",
            "False",
            "true",
            "0A1B2C3D-0000-4000-8000-00000000ABCD",
            "false");

        Assert.NotNull(settings);
        Assert.False(settings.Droplet.Ipv6);
        Assert.False(settings.Droplet.Monitoring);
        Assert.True(settings.Droplet.Backups);
        Assert.Equal("0a1b2c3d-0000-4000-8000-00000000abcd", settings.Droplet.VpcUuid);
        Assert.False(settings.ResizeDisk);
    }

    /// <summary>
    /// A flag that is neither true nor false, or a network id that is not a UUID, makes the whole configuration
    /// unusable, so nothing half understood reaches the platform.
    /// </summary>
    [Theory]
    [InlineData("yes", null, null, null, null)]
    [InlineData(null, "1", null, null, null)]
    [InlineData(null, null, "on", null, null)]
    [InlineData(null, null, null, "not-a-uuid", null)]
    [InlineData(null, null, null, "0a1b2c3d00004000800000000000abcd", null)]
    [InlineData(null, null, null, null, "no")]
    public void Read_UnusableValue_IsNull(
        string? ipv6,
        string? monitoring,
        string? backups,
        string? vpcUuid,
        string? resizeDisk)
    {
        Assert.Null(DigitalOceanSettings.Read("fra1", ipv6, monitoring, backups, vpcUuid, resizeDisk));
    }
}
