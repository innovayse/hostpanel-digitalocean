using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// What the plugin derives from a droplet: its reference, whether it is suspended and the power state the host shows.
/// </summary>
public sealed class DigitalOceanDropletTests
{
    /// <summary>
    /// Builds a droplet in a status with some tags.
    /// </summary>
    /// <param name="status">The platform's status.</param>
    /// <param name="tags">The tags.</param>
    /// <returns>The droplet.</returns>
    private static DigitalOceanDroplet Droplet(DigitalOceanDropletStatus status, params string[] tags)
    {
        return new DigitalOceanDroplet(3000, "web-0142", status, "s-1vcpu-2gb", tags, false, null, null, null, null);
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

    /// <summary>
    /// The plan change mark is read from the tags: a droplet that carries it is waiting to be powered on again.
    /// </summary>
    [Fact]
    public void IsAwaitingPowerOn_FollowsTheMark()
    {
        Assert.True(Droplet(DigitalOceanDropletStatus.Off, DigitalOceanTags.WasRunning).IsAwaitingPowerOn);
        Assert.False(Droplet(DigitalOceanDropletStatus.Off, DigitalOceanTags.Suspended).IsAwaitingPowerOn);
    }

    /// <summary>
    /// The suspended tag wins over the platform's status, since a suspended droplet is off but must read as suspended.
    /// </summary>
    [Fact]
    public void PowerState_SuspendedTag_WinsOverTheStatus()
    {
        var droplet = Droplet(DigitalOceanDropletStatus.Off, DigitalOceanTags.Suspended);
        Assert.True(droplet.IsSuspended);
        Assert.Equal(VirtualServerPowerState.Suspended, droplet.PowerState);
    }

    /// <summary>
    /// A droplet without the tag is not suspended.
    /// </summary>
    [Fact]
    public void IsSuspended_WithoutTheTag_IsFalse()
    {
        Assert.False(Droplet(DigitalOceanDropletStatus.Off, "other").IsSuspended);
    }
}
