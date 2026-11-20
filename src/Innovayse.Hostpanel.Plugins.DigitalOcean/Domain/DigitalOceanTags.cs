using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// The one tag the plugin keeps on a droplet: it records which Hostpanel service created the droplet, which is how a
/// retried create tells its own earlier attempt from a droplet a stranger named the same. Every other piece of state
/// (suspended, powered off by a plan change) lives in the plugin's own store, so a tag someone else writes is never
/// lost and the customer's tag list stays clean. Tag names use lower case letters, digits and hyphens only, which
/// DigitalOcean accepts as they are.
/// </summary>
internal static class DigitalOceanTags
{
    /// <summary>
    /// The start of the tag that holds the id of the service the droplet was created for.
    /// </summary>
    public const string ServicePrefix = "hostpanel-service-";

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
    /// Tells whether the tags record the service as the one the droplet was created for.
    /// </summary>
    /// <param name="tags">The tags of a droplet.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns><see langword="true"/> when the droplet belongs to the service.</returns>
    public static bool IsOwnedBy(IReadOnlyList<string> tags, int serviceId)
    {
        return tags.Contains(ForService(serviceId), StringComparer.Ordinal);
    }

    /// <summary>
    /// Reads the id of the service a droplet was created for.
    /// </summary>
    /// <param name="tags">The tags of a droplet.</param>
    /// <returns>
    /// The id of the service, or <see langword="null"/> when no tag names a service (a droplet the plugin did not
    /// create). The first tag that holds a service id is used.
    /// </returns>
    public static int? ServiceIdOf(IReadOnlyList<string> tags)
    {
        foreach (var tag in tags)
        {
            if (tag.StartsWith(ServicePrefix, StringComparison.Ordinal)
                && int.TryParse(
                    tag.AsSpan(ServicePrefix.Length),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var serviceId))
            {
                return serviceId;
            }
        }

        return null;
    }
}
