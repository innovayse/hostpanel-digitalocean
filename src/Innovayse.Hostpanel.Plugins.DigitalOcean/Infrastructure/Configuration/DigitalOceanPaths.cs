using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

/// <summary>
/// The paths of the DigitalOcean API below its version segment. A segment that holds a slug or a tag is built only from
/// text that passed <see cref="Domain.DigitalOceanSlugs"/>, so it can never change the path.
/// </summary>
internal static class DigitalOceanPaths
{
    /// <summary>
    /// The version segment every path starts with.
    /// </summary>
    public const string Version = "v2";

    /// <summary>
    /// The collection of droplets.
    /// </summary>
    public const string Droplets = "droplets";

    /// <summary>
    /// The collection of sizes, which the host calls plans.
    /// </summary>
    public const string Sizes = "sizes";

    /// <summary>
    /// The collection of regions.
    /// </summary>
    public const string Regions = "regions";

    /// <summary>
    /// The collection of images.
    /// </summary>
    public const string Images = "images";

    /// <summary>
    /// The collection of snapshots.
    /// </summary>
    public const string Snapshots = "snapshots";

    /// <summary>
    /// The collection of cloud firewalls.
    /// </summary>
    public const string Firewalls = "firewalls";

    /// <summary>
    /// The path of the processor time counters of a droplet, as the monitoring agent reports them.
    /// </summary>
    public const string CpuMetrics = "monitoring/metrics/droplet/cpu";

    /// <summary>
    /// The path of the total memory of a droplet, in bytes.
    /// </summary>
    public const string MemoryTotalMetrics = "monitoring/metrics/droplet/memory_total";

    /// <summary>
    /// The path of the memory a droplet can still hand out, in bytes.
    /// </summary>
    public const string MemoryAvailableMetrics = "monitoring/metrics/droplet/memory_available";

    /// <summary>
    /// The collection of actions.
    /// </summary>
    private const string Actions = "actions";

    /// <summary>
    /// Builds the path of one droplet.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <returns>The path.</returns>
    public static string Droplet(long id)
    {
        return $"{Droplets}/{id.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// Builds the path of the actions of one droplet, which a change is posted to.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <returns>The path.</returns>
    public static string DropletActions(long id)
    {
        return $"{Droplet(id)}/{Actions}";
    }

    /// <summary>
    /// Builds the path of one action, the unit of work behind a change.
    /// </summary>
    /// <param name="id">The platform's id of the action.</param>
    /// <returns>The path.</returns>
    public static string Action(long id)
    {
        return $"{Actions}/{id.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// Builds the path of one image.
    /// </summary>
    /// <param name="slug">The image slug.</param>
    /// <returns>The path.</returns>
    public static string Image(string slug)
    {
        return $"{Images}/{slug}";
    }

    /// <summary>
    /// Builds the path of the snapshots of one droplet.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <returns>The path.</returns>
    public static string DropletSnapshots(long id)
    {
        return $"{Droplet(id)}/{Snapshots}";
    }

    /// <summary>
    /// Builds the path of one snapshot.
    /// </summary>
    /// <param name="id">The platform's id of the snapshot.</param>
    /// <returns>The path.</returns>
    public static string Snapshot(long id)
    {
        return $"{Snapshots}/{id.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// Builds the path of one firewall.
    /// </summary>
    /// <param name="id">The platform's id of the firewall, a UUID that the plugin has read as one.</param>
    /// <returns>The path.</returns>
    public static string Firewall(string id)
    {
        return $"{Firewalls}/{id}";
    }
}
