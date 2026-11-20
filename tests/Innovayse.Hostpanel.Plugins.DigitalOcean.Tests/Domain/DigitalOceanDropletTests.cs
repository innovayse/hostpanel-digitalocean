using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// What the plugin derives from a droplet: its reference and the power state the platform reports.
/// </summary>
public sealed class DigitalOceanDropletTests
{
    /// <summary>
    /// Builds a droplet in a status.
    /// </summary>
    /// <param name="status">The platform's status.</param>
    /// <returns>The droplet.</returns>
    private static DigitalOceanDroplet Droplet(DigitalOceanDropletStatus status)
    {
        return new DigitalOceanDroplet(
            3000,
            "web-0142",
            status,
            "s-1vcpu-2gb",
            [],
            false,
            null,
            null,
            null,
            null,
            null);
    }

    /// <summary>
    /// The reference is the id as decimal text.
    /// </summary>
    [Fact]
    public void Reference_IsTheDecimalId()
    {
        Assert.Equal("3000", Droplet(DigitalOceanDropletStatus.Active).Reference);
    }

    /// <summary>
    /// The platform's status maps to the power state the host shows. The test is a loop, not a theory, because the
    /// status is internal to the plugin and a public test method cannot take it as a parameter.
    /// </summary>
    [Fact]
    public void PowerState_Status_IsMapped()
    {
        (DigitalOceanDropletStatus Status, VirtualServerPowerState? Expected)[] states =
        [
            (DigitalOceanDropletStatus.Active, VirtualServerPowerState.Running),
            (DigitalOceanDropletStatus.Off, VirtualServerPowerState.Stopped),
            (DigitalOceanDropletStatus.New, VirtualServerPowerState.Provisioning),
            (DigitalOceanDropletStatus.Archive, null),
            (DigitalOceanDropletStatus.Unknown, null),
        ];

        foreach (var (status, expected) in states)
        {
            Assert.Equal(expected, Droplet(status).PowerState);
        }
    }

    /// <summary>
    /// A status that is not defined has no power state to show: it is rejected, not guessed.
    /// </summary>
    [Fact]
    public void PowerState_UndefinedStatus_Throws()
    {
        var droplet = Droplet((DigitalOceanDropletStatus)99);

        Assert.Throws<ArgumentOutOfRangeException>(() => droplet.PowerState);
    }
}
