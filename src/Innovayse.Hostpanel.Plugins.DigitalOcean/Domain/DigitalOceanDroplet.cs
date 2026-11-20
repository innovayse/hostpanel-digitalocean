using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// A droplet of DigitalOcean as far as the plugin needs to know it. Whether the host suspended it is not a fact of the
/// platform: the plugin keeps that in its own store (see <c>IDigitalOceanServiceState</c>).
/// </summary>
/// <param name="Id">The platform's numeric id of the droplet; its decimal text is the provisioning reference.</param>
/// <param name="Name">The droplet name. DigitalOcean does not keep names unique.</param>
/// <param name="Status">The status the platform reports.</param>
/// <param name="SizeSlug">The slug of the size the droplet runs on.</param>
/// <param name="Tags">Every tag the droplet carries.</param>
/// <param name="Locked">
/// Whether the platform holds the droplet for another change, so that every new change would be refused.
/// </param>
/// <param name="Ipv4Address">The public IPv4 address, or <see langword="null"/> when the droplet has none yet.</param>
/// <param name="Ipv6Address">The public IPv6 address, or <see langword="null"/> when the droplet has none.</param>
/// <param name="MemoryBytes">
/// The memory of the size in bytes, or <see langword="null"/> when the platform does not say.
/// </param>
/// <param name="DiskBytes">
/// The size of the disk in bytes, or <see langword="null"/> when the platform does not say.
/// </param>
/// <param name="TransferBytes">
/// The public traffic the size includes in bytes, or <see langword="null"/> when the platform does not say.
/// </param>
internal sealed record DigitalOceanDroplet(
    long Id,
    string Name,
    DigitalOceanDropletStatus Status,
    string SizeSlug,
    IReadOnlyList<string> Tags,
    bool Locked,
    string? Ipv4Address,
    string? Ipv6Address,
    long? MemoryBytes,
    long? DiskBytes,
    long? TransferBytes)
{
    /// <summary>
    /// Gets the provisioning reference of the droplet: its id as decimal text.
    /// </summary>
    public string Reference => Id.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Gets the power state the platform reports; a status in between has none. A suspension is not part of it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The status is not a defined status.</exception>
    public VirtualServerPowerState? PowerState
    {
        get
        {
            return Status switch
            {
                DigitalOceanDropletStatus.Active => VirtualServerPowerState.Running,
                DigitalOceanDropletStatus.Off => VirtualServerPowerState.Stopped,
                DigitalOceanDropletStatus.New => VirtualServerPowerState.Provisioning,
                DigitalOceanDropletStatus.Archive or DigitalOceanDropletStatus.Unknown => null,
                _ => throw new ArgumentOutOfRangeException(nameof(Status), Status, "The status is not defined."),
            };
        }
    }
}
