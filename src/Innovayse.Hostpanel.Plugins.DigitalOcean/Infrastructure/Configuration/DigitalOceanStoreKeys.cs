using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

/// <summary>
/// The keys the plugin writes in its own store: one per service and kind of state, so a key exists only while the
/// state holds. The store is scoped to the plugin, so the keys carry no plugin prefix.
/// </summary>
internal static class DigitalOceanStoreKeys
{
    /// <summary>
    /// The value stored under a key that is set; the presence of the key is the state, the value is never read.
    /// </summary>
    public const string Marked = "1";

    /// <summary>
    /// The start of the key that marks a suspended service.
    /// </summary>
    private const string SuspendedPrefix = "suspended:";

    /// <summary>
    /// The start of the key that marks a service whose droplet a plan change powered off while it was running.
    /// </summary>
    private const string WasRunningPrefix = "was-running:";

    /// <summary>
    /// Builds the key that marks a service as suspended.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns>The key.</returns>
    public static string Suspended(int serviceId)
    {
        return SuspendedPrefix + serviceId.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Builds the key that marks a service as one to be powered on again after a plan change.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns>The key.</returns>
    public static string WasRunning(int serviceId)
    {
        return WasRunningPrefix + serviceId.ToString(CultureInfo.InvariantCulture);
    }
}
