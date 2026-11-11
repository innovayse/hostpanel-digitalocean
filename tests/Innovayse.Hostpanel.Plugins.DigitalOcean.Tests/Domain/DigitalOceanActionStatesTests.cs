using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The action status words: only the three exact names are known, so a list, a number or another case never reads
/// as a state.
/// </summary>
public sealed class DigitalOceanActionStatesTests
{
    /// <summary>
    /// Each of the three words DigitalOcean uses reads as its state.
    /// </summary>
    /// <param name="word">The status word.</param>
    /// <param name="expected">The state it reads as.</param>
    [Theory]
    [InlineData("in-progress", DigitalOceanActionState.InProgress)]
    [InlineData("completed", DigitalOceanActionState.Completed)]
    [InlineData("errored", DigitalOceanActionState.Errored)]
    public void Parse_ExactWord_ReadsTheState(string word, DigitalOceanActionState expected)
    {
        Assert.Equal(expected, DigitalOceanActionStates.Parse(word));
    }

    /// <summary>
    /// Anything that is not one exact word is unknown: another case, a comma list, a number, a blank and nothing
    /// at all.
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
