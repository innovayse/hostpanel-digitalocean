namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// Converts the sizes DigitalOcean reports, in megabytes and gigabytes, into bytes, the unit of the host.
/// </summary>
internal static class DigitalOceanSizes
{
    /// <summary>
    /// The number of bytes in one megabyte as the plugin counts them (1024 * 1024).
    /// </summary>
    public const long BytesPerMegabyte = 1_048_576;

    /// <summary>
    /// The number of bytes in one gigabyte as the plugin counts them (1024 * 1024 * 1024).
    /// </summary>
    public const long BytesPerGigabyte = 1_073_741_824;

    /// <summary>
    /// The number of bytes in one terabyte as the plugin counts them (1024 * 1024 * 1024 * 1024).
    /// </summary>
    public const long BytesPerTerabyte = 1_099_511_627_776;

    /// <summary>
    /// Converts a memory figure DigitalOcean reported, in megabytes, to whole bytes.
    /// </summary>
    /// <param name="megabytes">The figure, or <see langword="null"/> when the answer had none.</param>
    /// <returns>
    /// The size in bytes, or <see langword="null"/> when there is no usable figure (missing, negative or too large).
    /// </returns>
    public static long? MegabytesToBytes(long? megabytes)
    {
        return Scale(megabytes, BytesPerMegabyte);
    }

    /// <summary>
    /// Converts a disk figure DigitalOcean reported, in gigabytes, to whole bytes.
    /// </summary>
    /// <param name="gigabytes">The figure, or <see langword="null"/> when the answer had none.</param>
    /// <returns>
    /// The size in bytes, or <see langword="null"/> when there is no usable figure (missing, negative or too large).
    /// </returns>
    public static long? GigabytesToBytes(long? gigabytes)
    {
        return Scale(gigabytes, BytesPerGigabyte);
    }

    /// <summary>
    /// Converts the traffic a size includes, which DigitalOcean reports in terabytes and may give as a fraction, to
    /// whole bytes.
    /// </summary>
    /// <param name="terabytes">The figure, or <see langword="null"/> when the answer had none.</param>
    /// <returns>
    /// The size in bytes, or <see langword="null"/> when there is no usable figure (missing, negative, not a number or
    /// too large).
    /// </returns>
    public static long? TerabytesToBytes(double? terabytes)
    {
        return ScaleFraction(terabytes, BytesPerTerabyte);
    }

    /// <summary>
    /// Converts the size of a snapshot, which DigitalOcean reports in gigabytes and may give as a fraction, to bytes.
    /// </summary>
    /// <param name="gigabytes">The figure, or <see langword="null"/> when the answer had none.</param>
    /// <returns>
    /// The size in bytes, or <see langword="null"/> when there is no usable figure (missing, negative, not a number or
    /// too large).
    /// </returns>
    public static long? FractionalGigabytesToBytes(double? gigabytes)
    {
        return ScaleFraction(gigabytes, BytesPerGigabyte);
    }

    /// <summary>
    /// Multiplies a fractional figure by its unit without overflowing.
    /// </summary>
    /// <param name="amount">The figure, or <see langword="null"/>.</param>
    /// <param name="unit">The number of bytes in one unit of the figure.</param>
    /// <returns>
    /// The product, or <see langword="null"/> when the figure is missing, negative, not a number or too large.
    /// </returns>
    private static long? ScaleFraction(double? amount, long unit)
    {
        if (amount is not { } value || double.IsNaN(value) || value < 0 || value > long.MaxValue / unit)
        {
            return null;
        }

        return (long)(value * unit);
    }

    /// <summary>
    /// Multiplies a figure by its unit without overflowing.
    /// </summary>
    /// <param name="amount">The figure, or <see langword="null"/>.</param>
    /// <param name="unit">The number of bytes in one unit of the figure.</param>
    /// <returns>The product, or <see langword="null"/> when the figure is missing, negative or too large.</returns>
    private static long? Scale(long? amount, long unit)
    {
        if (amount is not { } value || value < 0 || value > long.MaxValue / unit)
        {
            return null;
        }

        return value * unit;
    }
}
