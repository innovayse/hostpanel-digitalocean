using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// The tags the plugin keeps on a droplet. The first records which Hostpanel service created the droplet, which is how
/// a retried create tells its own earlier attempt from a droplet a stranger named the same. The second records that the
/// host suspended the droplet, because DigitalOcean has no suspension of its own. The third marks a droplet that was
/// running when a plan change powered it off, so a retry that finds it off can start it again. Tag names use lower case
/// letters, digits and hyphens only, which DigitalOcean accepts as they are.
/// </summary>
internal static class DigitalOceanTags
{
    /// <summary>
    /// The start of the tag that holds the id of the service the droplet was created for.
    /// </summary>
    public const string ServicePrefix = "hostpanel-service-";

    /// <summary>
    /// The tag that marks a suspended droplet.
    /// </summary>
    public const string Suspended = "hostpanel-suspended";

    /// <summary>
    /// The tag that marks a droplet a plan change powered off and has yet to power on again.
    /// </summary>
    public const string WasRunning = "hostpanel-was-running";

    /// <summary>
    /// Builds the tag that records the service a droplet is created for.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns>The tag.</returns>
    public static string ForService(int serviceId)
    {
        return ServicePrefix + serviceId.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Tells whether the tags mark the droplet as suspended.
    /// </summary>
    /// <param name="tags">The tags of a droplet.</param>
    /// <returns><see langword="true"/> when the droplet is suspended.</returns>
    public static bool IsSuspended(IReadOnlyList<string> tags)
    {
        return tags.Contains(Suspended, StringComparer.Ordinal);
    }

    /// <summary>
    /// Tells whether the tags mark the droplet as one a plan change powered off while it was running.
    /// </summary>
    /// <param name="tags">The tags of a droplet.</param>
    /// <returns><see langword="true"/> when the droplet is to be powered on again.</returns>
    public static bool WasRunningBeforeChange(IReadOnlyList<string> tags)
    {
        return tags.Contains(WasRunning, StringComparer.Ordinal);
    }

    /// <summary>
    /// Tells whether the tags record the service as the one the droplet was created for.
    /// </summary>
    /// <param name="tags">The tags of a droplet.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns><see langword="true"/> when the droplet belongs to the service.</returns>
    public static bool IsOwnedBy(IReadOnlyList<string> tags, int serviceId)
    {
        return tags.Contains(ForService(serviceId), StringComparer.Ordinal);
    }
}
