namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

/// <summary>
/// How long the plugin waits for an action of DigitalOcean. A call is bounded to <see cref="MaxAttempts"/> reads
/// <see cref="IntervalSeconds"/> seconds apart, about three minutes in all; an action that is still running then is
/// thrown, so the host retries instead of a worker waiting for ever. A resize is the slowest change, which is why the
/// bound is longer than a power change needs.
/// </summary>
public static class DigitalOceanPolling
{
    /// <summary>
    /// The seconds between two reads of a running action.
    /// </summary>
    public const int IntervalSeconds = 2;

    /// <summary>
    /// The most times a running action is read again before the wait is given up.
    /// </summary>
    public const int MaxAttempts = 90;

    /// <summary>
    /// Gets the pause between two reads of a running action.
    /// </summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(IntervalSeconds);
}
