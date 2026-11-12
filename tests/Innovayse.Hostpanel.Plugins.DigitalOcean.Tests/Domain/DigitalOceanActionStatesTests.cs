using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The action status words: only the three exact names are known, so a list, a number or another case is unknown.
/// </summary>
public sealed class DigitalOceanActionStatesTests
{
    /// <summary>
    /// Each of the three words DigitalOcean uses reads as its state. The test is a loop, not a theory, because the
    /// state is internal to the plugin and a public test method cannot take it as a parameter.
    /// </summary>
    [Fact]
    public void Parse_ExactWord_ReadsTheState()
    {
        (string Word, DigitalOceanActionState Expected)[] words =
        [
            ("in-progress", DigitalOceanActionState.InProgress),
            ("completed", DigitalOceanActionState.Completed),
            ("errored", DigitalOceanActionState.Errored),
        ];

        foreach (var (word, expected) in words)
        {
            Assert.Equal(expected, DigitalOceanActionStates.Parse(word));
        }
    }

    /// <summary>
    /// Anything that is not one exact word is unknown: another case, a comma list, a number, a blank or nothing.
    /// </summary>
    /// <param name="word">The status text.</param>
    [Theory]
    [InlineData("Completed")]
    [InlineData("completed,errored")]
    [InlineData("2")]
    [InlineData("in_progress")]
    [InlineData("")]
    [InlineData(null)]
    public void Parse_AnythingElse_IsUnknown(string? word)
    {
        Assert.Equal(DigitalOceanActionState.Unknown, DigitalOceanActionStates.Parse(word));
    }
}
