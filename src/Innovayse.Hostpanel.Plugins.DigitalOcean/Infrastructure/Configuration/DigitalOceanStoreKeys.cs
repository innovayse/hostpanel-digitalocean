using System.Globalization;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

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
    /// The start of the key that holds the action of a long running operation of a service.
    /// </summary>
    private const string PendingPrefix = "pending:";

    /// <summary>
    /// The start of the key that marks a service whose cloud firewall the plugin created.
    /// </summary>
    private const string FirewallPrefix = "firewall:";

    /// <summary>
    /// The word in a pending key for a snapshot being made.
    /// </summary>
    private const string SnapshotWord = "snapshot";

    /// <summary>
    /// The word in a pending key for a droplet being returned to a snapshot.
    /// </summary>
    private const string RestoreWord = "restore";

    /// <summary>
    /// The character between the parts of a pending key.
    /// </summary>
    private const char Separator = ':';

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

    /// <summary>
    /// Builds the key that holds the action of a long running operation of a service. The platform holds a droplet
    /// for one action at a time, so one key per service and kind is all the plugin needs.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="kind">The kind of operation.</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
    public static string Pending(int serviceId, DigitalOceanPendingKind kind)
    {
        var word = kind switch
        {
            DigitalOceanPendingKind.Snapshot => SnapshotWord,
            DigitalOceanPendingKind.Restore => RestoreWord,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The kind is not defined."),
        };
        return PendingPrefix + word + Separator + serviceId.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Builds the key that marks a service whose cloud firewall the plugin created, so a terminate looks for the
    /// firewall only when there is one.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns>The key.</returns>
    public static string Firewall(int serviceId)
    {
        return FirewallPrefix + serviceId.ToString(CultureInfo.InvariantCulture);
    }
}
