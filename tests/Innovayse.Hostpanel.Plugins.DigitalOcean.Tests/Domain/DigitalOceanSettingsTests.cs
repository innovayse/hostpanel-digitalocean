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

    /// <summary>
    /// A product that makes no choice leaves the settings as they are.
    /// </summary>
    [Fact]
    public void WithOptions_NoOptions_KeepsTheSettings()
    {
        var settings = DigitalOceanSettings.Read("fra1", "false", null, "true", null, "false");

        Assert.NotNull(settings);
        Assert.Equal(settings, settings.WithOptions(null));
        Assert.Equal(settings, settings.WithOptions(new Dictionary<string, string>()));
    }

    /// <summary>
    /// A choice of the product wins over the setting of the same name, and the other settings stay.
    /// </summary>
    [Fact]
    public void WithOptions_OptionsSet_WinOverTheSettings()
    {
        var settings = DigitalOceanSettings.Read("fra1", "true", "true", "false", null, "true");
        var options = new Dictionary<string, string>
        {
            [DigitalOceanOptionNames.Ipv6] = "false",
            [DigitalOceanOptionNames.Backups] = "true",
            [DigitalOceanOptionNames.VpcUuid] = "0A1B2C3D-0000-4000-8000-00000000ABCD",
            [DigitalOceanOptionNames.ResizeDisk] = "false",
        };

        var merged = settings?.WithOptions(options);

        Assert.NotNull(merged);
        Assert.Equal("fra1", merged.Region);
        Assert.False(merged.Droplet.Ipv6);
        Assert.True(merged.Droplet.Monitoring);
        Assert.True(merged.Droplet.Backups);
        Assert.Equal("0a1b2c3d-0000-4000-8000-00000000abcd", merged.Droplet.VpcUuid);
        Assert.False(merged.ResizeDisk);
    }

    /// <summary>
    /// An empty choice, and a name the plugin does not know, leave the setting in place.
    /// </summary>
    [Fact]
    public void WithOptions_EmptyOrUnknownOption_KeepsTheSetting()
    {
        var settings = DigitalOceanSettings.Read(
            "fra1",
            "false",
            null,
            null,
            "0a1b2c3d-0000-4000-8000-00000000abcd",
            null);
        var options = new Dictionary<string, string>
        {
            [DigitalOceanOptionNames.Ipv6] = " ",
            [DigitalOceanOptionNames.VpcUuid] = string.Empty,
            ["unknown"] = "x",
        };

        var merged = settings?.WithOptions(options);

        Assert.Equal(settings, merged);
    }

    /// <summary>
    /// A choice that is not a flag or not a UUID makes the whole configuration unusable.
    /// </summary>
    /// <param name="name">The name of the choice.</param>
    /// <param name="value">The value that cannot be read.</param>
    [Theory]
    [InlineData("ipv6", "maybe")]
    [InlineData("monitoring", "1")]
    [InlineData("backups", "yes")]
    [InlineData("vpcUuid", "not-a-uuid")]
    [InlineData("resizeDisk", "no")]
    public void WithOptions_UnusableOption_IsNull(string name, string value)
    {
        var settings = DigitalOceanSettings.Read("fra1", null, null, null, null, null);

        Assert.Null(settings?.WithOptions(new Dictionary<string, string> { [name] = value }));
    }
}
