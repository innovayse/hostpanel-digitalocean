using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The figures the plugin works out of the series the monitoring agent reports.
/// </summary>
public sealed class DigitalOceanMetricsTests
{
    /// <summary>
    /// Builds the series of one processor mode.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <param name="first">The counter at the start of the window.</param>
    /// <param name="last">The counter at the end of the window.</param>
    /// <returns>The series.</returns>
    private static DigitalOceanMetricSeries Mode(string mode, double first, double last)
    {
        return new DigitalOceanMetricSeries(mode, first, last);
    }

    /// <summary>
    /// The load is the share of the growth of the counters that was not idle, rounded to two decimals.
    /// </summary>
    [Fact]
    public void CpuPercent_CountersGrew_IsTheNonIdleShare()
    {
        var modes = new[] { Mode("idle", 100, 160), Mode("user", 10, 25), Mode("system", 5, 15) };

        var load = DigitalOceanMetrics.CpuPercent(modes);

        Assert.Equal(29.41, load);
    }

    /// <summary>
    /// A droplet that did nothing is at 0 and one that never idled is at 100.
    /// </summary>
    [Fact]
    public void CpuPercent_AllIdleOrNeverIdle_IsTheEnds()
    {
        Assert.Equal(0d, DigitalOceanMetrics.CpuPercent([Mode("idle", 0, 60), Mode("user", 5, 5)]));
        Assert.Equal(100d, DigitalOceanMetrics.CpuPercent([Mode("idle", 7, 7), Mode("user", 0, 60)]));
    }

    /// <summary>
    /// With no idle series, with a counter that went backwards (a restart inside the window) or with no growth at all,
    /// there is no load to report.
    /// </summary>
    [Fact]
    public void CpuPercent_UnusableCounters_IsNull()
    {
        Assert.Null(DigitalOceanMetrics.CpuPercent([]));
        Assert.Null(DigitalOceanMetrics.CpuPercent([Mode("user", 1, 5)]));
        Assert.Null(DigitalOceanMetrics.CpuPercent([Mode("idle", 100, 10), Mode("user", 1, 5)]));
        Assert.Null(DigitalOceanMetrics.CpuPercent([Mode("idle", 5, 5), Mode("user", 1, 1)]));
    }

    /// <summary>
    /// The latest value of a single series is its size in whole bytes.
    /// </summary>
    [Fact]
    public void LatestBytes_OneSeries_IsTheLastValue()
    {
        Assert.Equal(2_000_000_000L, DigitalOceanMetrics.LatestBytes([new DigitalOceanMetricSeries(null, 1, 2e9)]));
    }

    /// <summary>
    /// No series, several series, a negative value or one that is not a number is no size.
    /// </summary>
    [Fact]
    public void LatestBytes_NoSingleUsableSeries_IsNull()
    {
        Assert.Null(DigitalOceanMetrics.LatestBytes([]));
        Assert.Null(DigitalOceanMetrics.LatestBytes([Mode("a", 1, 2), Mode("b", 1, 2)]));
        Assert.Null(DigitalOceanMetrics.LatestBytes([Mode("a", 1, -2)]));
        Assert.Null(DigitalOceanMetrics.LatestBytes([Mode("a", 1, double.NaN)]));
        Assert.Null(DigitalOceanMetrics.LatestBytes([Mode("a", 1, double.PositiveInfinity)]));
    }

    /// <summary>
    /// The memory in use is the total less what is available, and unknown when either is missing or they contradict.
    /// </summary>
    [Fact]
    public void Readings_MemoryUsed_NeedsBothAndAConsistentPair()
    {
        Assert.Equal(1_500L, new DigitalOceanReadings(null, 2_000, 500).MemoryUsedBytes);
        Assert.Null(new DigitalOceanReadings(null, 2_000, null).MemoryUsedBytes);
        Assert.Null(new DigitalOceanReadings(null, null, 500).MemoryUsedBytes);
        Assert.Null(new DigitalOceanReadings(null, 500, 2_000).MemoryUsedBytes);
    }
}
