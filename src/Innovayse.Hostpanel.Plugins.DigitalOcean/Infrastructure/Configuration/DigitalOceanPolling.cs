namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

/// <summary>
/// How long the plugin waits for an action of DigitalOcean. A wait reads the action every
/// <see cref="IntervalSeconds"/> seconds and ends at an overall deadline measured on the injected clock, so a slow
/// read cannot stretch it: an action that is still running at the deadline is thrown, so the host retries instead of a
/// worker waiting for ever. A resize is the slowest change, so the deadline is longer than a power change needs.
/// </summary>
internal static class DigitalOceanPolling
{
    /// <summary>
    /// The seconds between two reads of a running action.
    /// </summary>
    public const int IntervalSeconds = 2;

    /// <summary>
    /// The seconds a wait may last in all, about three minutes.
    /// </summary>
    public const int DeadlineSeconds = 180;

    /// <summary>
    /// The seconds a graceful shutdown may last before the power is cut.
    /// </summary>
    public const int ShutdownSeconds = 60;

    /// <summary>
    /// The length of the window the usage figures are read over, in minutes: long enough for a few samples of the
    /// monitoring agent, short enough to describe the droplet now.
    /// </summary>
    public const int MetricsWindowMinutes = 5;

    /// <summary>
    /// Gets the pause between two reads of a running action.
    /// </summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(IntervalSeconds);

    /// <summary>
    /// Gets the longest a wait for an action or a droplet may last.
    /// </summary>
    public static readonly TimeSpan Deadline = TimeSpan.FromSeconds(DeadlineSeconds);

    /// <summary>
    /// Gets the longest a wait for a graceful shutdown may last.
    /// </summary>
    public static readonly TimeSpan Shutdown = TimeSpan.FromSeconds(ShutdownSeconds);

    /// <summary>
    /// Gets the window the usage figures are read over.
    /// </summary>
    public static readonly TimeSpan MetricsWindow = TimeSpan.FromMinutes(MetricsWindowMinutes);
}
