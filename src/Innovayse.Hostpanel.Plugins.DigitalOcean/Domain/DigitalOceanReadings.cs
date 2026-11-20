namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// What the monitoring agent of a droplet reported over the last few minutes. A figure the platform did not report is
/// <see langword="null"/>.
/// </summary>
/// <param name="CpuPercent">The share of processor time in use, from 0 to 100, or <see langword="null"/>.</param>
/// <param name="MemoryTotalBytes">The memory the system sees, in bytes, or <see langword="null"/>.</param>
/// <param name="MemoryAvailableBytes">The memory still available, in bytes, or <see langword="null"/>.</param>
internal sealed record DigitalOceanReadings(double? CpuPercent, long? MemoryTotalBytes, long? MemoryAvailableBytes)
{
    /// <summary>
    /// Gets the memory in use: the total less what is available, or <see langword="null"/> when either is unknown or
    /// the figures contradict each other.
    /// </summary>
    public long? MemoryUsedBytes
    {
        get
        {
            if (MemoryTotalBytes is { } total && MemoryAvailableBytes is { } available && available <= total)
            {
                return total - available;
            }

            return null;
        }
    }
}
