using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// Converting the sizes DigitalOcean reports into bytes.
/// </summary>
public sealed class DigitalOceanSizesTests
{
    /// <summary>
    /// Megabytes become bytes at 1024 by 1024.
    /// </summary>
    [Fact]
    public void MegabytesToBytes_Figure_IsMultipliedByTheUnit()
    {
        Assert.Equal(2048L * 1_048_576, DigitalOceanSizes.MegabytesToBytes(2048));
    }

    /// <summary>
    /// Gigabytes become bytes at 1024 by 1024 by 1024.
    /// </summary>
    [Fact]
    public void GigabytesToBytes_Figure_IsMultipliedByTheUnit()
    {
        Assert.Equal(50L * 1_073_741_824, DigitalOceanSizes.GigabytesToBytes(50));
    }

    /// <summary>
    /// Zero is a figure of its own.
    /// </summary>
    [Fact]
    public void GigabytesToBytes_Zero_IsZero()
    {
        Assert.Equal(0L, DigitalOceanSizes.GigabytesToBytes(0));
    }

    /// <summary>
    /// A missing, negative or too large figure gives nothing instead of a wrong number.
    /// </summary>
    [Fact]
    public void ToBytes_MissingNegativeOrTooLarge_GivesNothing()
    {
        Assert.Null(DigitalOceanSizes.MegabytesToBytes(null));
        Assert.Null(DigitalOceanSizes.MegabytesToBytes(-1));
        Assert.Null(DigitalOceanSizes.MegabytesToBytes(long.MaxValue));
        Assert.Null(DigitalOceanSizes.GigabytesToBytes(null));
        Assert.Null(DigitalOceanSizes.GigabytesToBytes(-1));
        Assert.Null(DigitalOceanSizes.GigabytesToBytes(long.MaxValue));
    }

    /// <summary>
    /// The traffic of a size, in terabytes that may be fractions, becomes whole bytes.
    /// </summary>
    [Fact]
    public void TerabytesToBytes_Figure_IsScaled()
    {
        Assert.Equal(2_199_023_255_552L, DigitalOceanSizes.TerabytesToBytes(2));
        Assert.Equal(549_755_813_888L, DigitalOceanSizes.TerabytesToBytes(0.5));
        Assert.Equal(0L, DigitalOceanSizes.TerabytesToBytes(0));
    }

    /// <summary>
    /// A missing, negative, not a number or too large figure gives nothing instead of a wrong number.
    /// </summary>
    [Fact]
    public void TerabytesToBytes_MissingNegativeOrTooLarge_GivesNothing()
    {
        Assert.Null(DigitalOceanSizes.TerabytesToBytes(null));
        Assert.Null(DigitalOceanSizes.TerabytesToBytes(-1));
        Assert.Null(DigitalOceanSizes.TerabytesToBytes(double.NaN));
        Assert.Null(DigitalOceanSizes.TerabytesToBytes(double.MaxValue));
    }

    /// <summary>
    /// The size of a snapshot, in gigabytes that may be fractions, becomes whole bytes.
    /// </summary>
    [Fact]
    public void FractionalGigabytesToBytes_Figure_IsScaled()
    {
        Assert.Equal(2_684_354_560L, DigitalOceanSizes.FractionalGigabytesToBytes(2.5));
        Assert.Equal(0L, DigitalOceanSizes.FractionalGigabytesToBytes(0));
    }

    /// <summary>
    /// A missing, negative, not a number or too large size gives nothing instead of a wrong number.
    /// </summary>
    [Fact]
    public void FractionalGigabytesToBytes_MissingNegativeOrTooLarge_GivesNothing()
    {
        Assert.Null(DigitalOceanSizes.FractionalGigabytesToBytes(null));
        Assert.Null(DigitalOceanSizes.FractionalGigabytesToBytes(-1));
        Assert.Null(DigitalOceanSizes.FractionalGigabytesToBytes(double.NaN));
        Assert.Null(DigitalOceanSizes.FractionalGigabytesToBytes(double.MaxValue));
    }
}
