using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The droplet status words: only the four exact names are known, so a list, a number or another case is unknown.
/// </summary>
public sealed class DigitalOceanDropletStatusesTests
{
    /// <summary>
    /// Each of the words DigitalOcean uses reads as its status. The test is a loop, not a theory, because the status is
    /// internal to the plugin and a public test method cannot take it as a parameter.
    /// </summary>
    [Fact]
    public void Parse_ExactWord_ReadsTheStatus()
    {
        (string Word, DigitalOceanDropletStatus Expected)[] words =
        [
            ("new", DigitalOceanDropletStatus.New),
            ("active", DigitalOceanDropletStatus.Active),
            ("off", DigitalOceanDropletStatus.Off),
            ("archive", DigitalOceanDropletStatus.Archive),
        ];

        foreach (var (word, expected) in words)
        {
            Assert.Equal(expected, DigitalOceanDropletStatuses.Parse(word));
        }
    }

    /// <summary>
    /// Anything that is not one exact word is unknown: another case, a comma list, a number, a blank or nothing.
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
