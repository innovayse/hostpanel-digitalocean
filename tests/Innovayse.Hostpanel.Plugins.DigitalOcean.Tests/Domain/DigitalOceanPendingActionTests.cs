using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The action of a long running operation as the plugin stores it: bound to what it is for, and read back only when
/// the plugin wrote it.
/// </summary>
public sealed class DigitalOceanPendingActionTests
{
    /// <summary>
    /// An action is for the subject it was made for and for no other.
    /// </summary>
    [Fact]
    public void IsFor_SameSubject_IsTrueAndAnotherIsFalse()
    {
        var action = DigitalOceanPendingAction.For(7001, "nightly");

        Assert.True(action.IsFor("nightly"));
        Assert.False(action.IsFor("weekly"));
        Assert.False(action.IsFor("Nightly"));
    }

    /// <summary>
    /// The stored text holds the action id and a digest, never the subject, and reads back to the same action.
    /// </summary>
    [Fact]
    public void StoreValue_HoldsNoSubjectAndReadsBack()
    {
        var action = DigitalOceanPendingAction.For(7001, "customer secret name");

        var text = action.ToStoreValue();

        Assert.StartsWith("7001:", text, StringComparison.Ordinal);
        Assert.DoesNotContain("customer", text, StringComparison.Ordinal);
        Assert.True(DigitalOceanPendingAction.TryParse(text, out var read));
        Assert.Equal(action, read);
    }

    /// <summary>
    /// The digest is the lower case SHA-256 of the subject, 64 characters.
    /// </summary>
    [Fact]
    public void Digest_IsLowerCaseSha256()
    {
        var action = DigitalOceanPendingAction.For(1, "abc");

        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", action.SubjectDigest);
    }

    /// <summary>
    /// The intent to start an action has no action id, keeps the second it was recorded and reads back to the same
    /// intent, with no subject in the text.
    /// </summary>
    [Fact]
    public void Intent_HasNoActionAndReadsBack()
    {
        var since = new DateTimeOffset(2026, 11, 11, 9, 30, 15, 750, TimeSpan.Zero);

        var intent = DigitalOceanPendingAction.Intent("customer secret name", since);

        Assert.False(intent.HasAction);
        Assert.True(intent.IsFor("customer secret name"));
        var text = intent.ToStoreValue();
        Assert.StartsWith("0:", text, StringComparison.Ordinal);
        Assert.DoesNotContain("customer", text, StringComparison.Ordinal);
        Assert.True(DigitalOceanPendingAction.TryParse(text, out var read));
        Assert.Equal(intent, read);
        Assert.Equal(new DateTimeOffset(2026, 11, 11, 9, 30, 15, TimeSpan.Zero), read.Since);
    }

    /// <summary>
    /// An action whose result the list did not show reads back marked, and a plain action reads back unmarked.
    /// </summary>
    [Fact]
    public void AsUnlisted_ReadsBackMarked()
    {
        var action = DigitalOceanPendingAction.For(7001, "nightly");

        var marked = action.AsUnlisted();

        Assert.False(action.Unlisted);
        Assert.EndsWith(":unlisted", marked.ToStoreValue(), StringComparison.Ordinal);
        Assert.True(DigitalOceanPendingAction.TryParse(marked.ToStoreValue(), out var read));
        Assert.Equal(marked, read);
    }

    /// <summary>
    /// Text that is not an action id and a digest, an unlisted mark or an intent is not an action.
    /// </summary>
    /// <param name="text">The stored text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("7001")]
    [InlineData("7001:")]
    [InlineData(":abc")]
    [InlineData("0:abc")]
    [InlineData("-5:abc")]
    [InlineData("abc:def")]
    [InlineData("1:2:3")]
    [InlineData("7001:abc:other")]
    [InlineData("0:abc:-1")]
    [InlineData("0:abc:unlisted")]
    [InlineData("0:abc:99999999999999999")]
    public void TryParse_NotAnAction_IsFalse(string? text)
    {
        Assert.False(DigitalOceanPendingAction.TryParse(text, out _));
    }
}
