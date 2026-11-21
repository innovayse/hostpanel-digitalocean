namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

/// <summary>
/// The kinds of long running work whose action the plugin remembers between two calls of the host, so a repeat of the
/// call finds the action instead of starting another one. The values start at 1.
/// </summary>
internal enum DigitalOceanPendingKind
{
    /// <summary>
    /// A snapshot of a droplet is being made.
    /// </summary>
    Snapshot = 1,

    /// <summary>
    /// A droplet is being returned to a snapshot, which replaces its disk.
    /// </summary>
    Restore = 2,
}
