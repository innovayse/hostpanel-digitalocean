namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// Turns the series DigitalOcean reports into the figures of the usage. Processor time arrives as counters of seconds
/// spent per mode that only ever grow, so the load is the share of the growth that was not idle.
/// </summary>
internal static class DigitalOceanMetrics
{
    /// <summary>
    /// The label of the mode in which a processor does nothing.
    /// </summary>
    public const string IdleMode = "idle";

    /// <summary>
    /// The most the load can be, in percent.
    /// </summary>
    private const double FullLoad = 100;

    /// <summary>
    /// The number of decimals the load is rounded to.
    /// </summary>
    private const int LoadDecimals = 2;

    /// <summary>
    /// Works out the processor load over the window of a processor time answer.
    /// </summary>
    /// <param name="modes">One series per processor mode.</param>
    /// <returns>
    /// The load in percent, or <see langword="null"/> when no mode is idle, a counter went backwards (the droplet
    /// restarted inside the window) or no time passed.
    /// </returns>
    public static double? CpuPercent(IReadOnlyList<DigitalOceanMetricSeries> modes)
    {
        var idle = modes.FirstOrDefault(mode => mode.Label == IdleMode);
        if (idle is null || modes.Any(mode => mode.Last < mode.First))
        {
            return null;
        }

        var total = modes.Sum(mode => mode.Last - mode.First);
        if (total <= 0)
        {
            return null;
        }

        var load = (1 - ((idle.Last - idle.First) / total)) * FullLoad;
        return Math.Round(Math.Clamp(load, 0, FullLoad), LoadDecimals);
    }

    /// <summary>
    /// Reads a figure that is not a counter, such as memory, from the series of its answer.
    /// </summary>
    /// <param name="series">The series of the answer; one per droplet.</param>
    /// <returns>
    /// The latest value as whole bytes, or <see langword="null"/> when there is not exactly one series or its value is
    /// not a usable size.
    /// </returns>
    public static long? LatestBytes(IReadOnlyList<DigitalOceanMetricSeries> series)
    {
        if (series.Count != 1)
        {
            return null;
        }

        var value = series[0].Last;
        return double.IsNaN(value) || value < 0 || value >= long.MaxValue ? null : (long)value;
    }
}
