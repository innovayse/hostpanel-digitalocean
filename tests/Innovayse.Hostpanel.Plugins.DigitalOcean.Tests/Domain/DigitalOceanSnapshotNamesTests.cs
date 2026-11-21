using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The rule for the name of a snapshot.
/// </summary>
public sealed class DigitalOceanSnapshotNamesTests
{
    /// <summary>
    /// A readable name of up to 255 characters is acceptable, spaces and punctuation included.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData("nightly")]
    [InlineData("before upgrade 2026-11-21 (web-0142)")]
    [InlineData("a")]
    public void IsValid_ReadableName_IsTrue(string name)
    {
        Assert.True(DigitalOceanSnapshotNames.IsValid(name));
    }

    /// <summary>
    /// A missing, blank or control character name is not acceptable.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("two\nlines")]
    [InlineData("tab\there")]
    public void IsValid_UnusableName_IsFalse(string? name)
    {
        Assert.False(DigitalOceanSnapshotNames.IsValid(name));
    }

    /// <summary>
    /// The longest name is acceptable and one character more is not.
    /// </summary>
    [Fact]
    public void IsValid_LengthLimit_IsExact()
    {
        Assert.True(DigitalOceanSnapshotNames.IsValid(new string('x', DigitalOceanSnapshotNames.MaxLength)));
        Assert.False(DigitalOceanSnapshotNames.IsValid(new string('x', DigitalOceanSnapshotNames.MaxLength + 1)));
    }
}
