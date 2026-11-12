namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

/// <summary>
/// How much of one answer the plugin reads and how long it waits for it. An answer that is larger, or does not arrive
/// in time, is thrown, because what it would have said is not known.
/// </summary>
/// <param name="MaxResponseBytes">The most bytes of one answer the plugin reads.</param>
/// <param name="Timeout">
/// The most time one call may take, from sending the request to the last byte of the answer.
/// </param>
internal sealed record DigitalOceanRequestLimits(int MaxResponseBytes, TimeSpan Timeout)
{
    /// <summary>
    /// The most bytes of one answer the plugin reads by default (8 MiB); the largest answer, a page of 200 droplets, is
    /// far smaller.
    /// </summary>
    public const int DefaultMaxResponseBytes = 8 * 1024 * 1024;

    /// <summary>
    /// The most seconds one call may take by default.
    /// </summary>
    public const int DefaultTimeoutSeconds = 30;

    /// <summary>
    /// Gets the limits the plugin works with.
    /// </summary>
    public static DigitalOceanRequestLimits Default { get; } =
        new(DefaultMaxResponseBytes, TimeSpan.FromSeconds(DefaultTimeoutSeconds));
}
