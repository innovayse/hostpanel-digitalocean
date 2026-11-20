using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The order for a droplet holds the root password in its user data, so it must never print it.
/// </summary>
public sealed class DigitalOceanNewDropletTests
{
    /// <summary>
    /// The printed order shows its plain members and masks the user data.
    /// </summary>
    [Fact]
    public void ToString_MasksTheUserData()
    {
        var userData = DigitalOceanUserData.Build("Sample-pass-9154", null);
        var options = new DigitalOceanDropletOptions(true, true, false, null);
        var order = new DigitalOceanNewDroplet(
            "web-0142",
            "fra1",
            "s-1vcpu-2gb",
            "ubuntu-24-04-x64",
            42,
            userData,
            options);
        var printed = order.ToString();
        Assert.DoesNotContain("Sample-pass-9154", printed, StringComparison.Ordinal);
        Assert.DoesNotContain("cloud-config", printed, StringComparison.Ordinal);
        Assert.Contains("Name = web-0142", printed, StringComparison.Ordinal);
        Assert.Contains("UserData = ***", printed, StringComparison.Ordinal);
        Assert.Contains("Options = ", printed, StringComparison.Ordinal);
    }
}
