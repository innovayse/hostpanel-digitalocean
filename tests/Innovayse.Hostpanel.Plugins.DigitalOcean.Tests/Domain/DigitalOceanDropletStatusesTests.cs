using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The droplet status words: only the four exact names are known, so a list, a number or another case never reads
/// as a status.
/// </summary>
public sealed class DigitalOceanDropletStatusesTests
{
    /// <summary>
    /// Each of the words DigitalOcean uses reads as its status.
    /// </summary>
    /// <param name="word">The status word.</param>
    /// <param name="expected">The status it reads as.</param>
    [Theory]
    [InlineData("new", DigitalOceanDropletStatus.New)]
    [InlineData("active", DigitalOceanDropletStatus.Active)]
    [InlineData("off", DigitalOceanDropletStatus.Off)]
    [InlineData("archive", DigitalOceanDropletStatus.Archive)]
    public void Parse_ExactWord_ReadsTheStatus(string word, DigitalOceanDropletStatus expected)
    {
        Assert.Equal(expected, DigitalOceanDropletStatuses.Parse(word));
    }

    /// <summary>
    /// Anything that is not one exact word is unknown: another case, a comma list, a number, a blank and nothing
    /// at all.
    /// </summary>
    /// <param name="word">The status text.</param>
    [Theory]
    [InlineData("Active")]
    [InlineData("active,off")]
    [InlineData("2")]
    [InlineData("running")]
    [InlineData("")]
    [InlineData(null)]
    public void Parse_AnythingElse_IsUnknown(string? word)
    {
        Assert.Equal(DigitalOceanDropletStatus.Unknown, DigitalOceanDropletStatuses.Parse(word));
    }
}
