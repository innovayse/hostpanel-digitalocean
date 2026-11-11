using System.Text.Json;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The first boot configuration: the password and the key reach it as quoted values and can never add a line.
/// </summary>
public sealed class DigitalOceanUserDataTests
{
    /// <summary>
    /// The password is written as one quoted <c>root:password</c> entry.
    /// </summary>
    [Fact]
    public void Build_Password_IsOneQuotedEntry()
    {
        var text = DigitalOceanUserData.Build("Sample-pass-9154", null);
        Assert.StartsWith("#cloud-config\n", text, StringComparison.Ordinal);
        Assert.Contains("ssh_pwauth: true\n", text, StringComparison.Ordinal);
        Assert.Contains("    - \"root:Sample-pass-9154\"\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("ssh_authorized_keys", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// A key is written under the root user as one quoted line.
    /// </summary>
    [Fact]
    public void Build_Key_IsAuthorizedForRoot()
    {
        var text = DigitalOceanUserData.Build("Sample-pass-9154", "ssh-ed25519 AAAAC3Example user@example.test");
        const string expected =
            "  - name: root\n    ssh_authorized_keys:\n      - \"ssh-ed25519 AAAAC3Example user@example.test\"\n";
        Assert.Contains(expected, text, StringComparison.Ordinal);
    }

    /// <summary>
    /// A password with a quote, a colon or a backslash is quoted, so it stays one value of one line.
    /// </summary>
    [Fact]
    public void Build_AwkwardPassword_StaysOneQuotedValue()
    {
        const string password = "a\"b:c\\d";
        var text = DigitalOceanUserData.Build(password, null);
        var entry = text.Split('\n').Single(line => line.StartsWith("    - ", StringComparison.Ordinal));
        Assert.Equal("root:" + password, JsonSerializer.Deserialize<string>(entry["    - ".Length..]));
    }

    /// <summary>
    /// A password passes when it is not blank, short enough and free of control characters.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <param name="expected">Whether it is acceptable.</param>
    [Theory]
    [InlineData("Sample-pass-9154", true)]
    [InlineData("with space and : colon", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("two\nlines", false)]
    [InlineData("tab\there", false)]
    public void IsValidPassword_Rule_IsApplied(string password, bool expected)
    {
        Assert.Equal(expected, DigitalOceanUserData.IsValidPassword(password));
    }

    /// <summary>
    /// A character outside the basic plane, which a JSON string writes as a pair of escapes that a YAML string cannot
    /// read, is refused, and a letter with an accent is not.
    /// </summary>
    [Fact]
    public void IsValidPassword_CharacterOutsideTheBasicPlane_IsRefused()
    {
        var emoji = "pass" + char.ConvertFromUtf32(0x1F600);

        Assert.False(DigitalOceanUserData.IsValidPassword(emoji));
        Assert.True(DigitalOceanUserData.IsValidPassword("passé"));
    }

    /// <summary>
    /// The password length limit is exact.
    /// </summary>
    [Fact]
    public void IsValidPassword_Limit_IsExact()
    {
        Assert.True(DigitalOceanUserData.IsValidPassword(new string('p', DigitalOceanUserData.MaxPasswordLength)));
        Assert.False(DigitalOceanUserData.IsValidPassword(new string('p', DigitalOceanUserData.MaxPasswordLength + 1)));
    }

    /// <summary>
    /// A key passes when it is one line that starts with an OpenSSH key type.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="expected">Whether it is acceptable.</param>
    [Theory]
    [InlineData("ssh-ed25519 AAAAC3Example user@example.test", true)]
    [InlineData("ecdsa-sha2-nistp256 AAAAE2Example", true)]
    [InlineData("sk-ssh-ed25519@openssh.com AAAAGnNrExample", true)]
    [InlineData("ssh-ed25519 AAAA\nruncmd: [x]", false)]
    [InlineData("not a key", false)]
    [InlineData("", false)]
    public void IsValidKey_Rule_IsApplied(string key, bool expected)
    {
        Assert.Equal(expected, DigitalOceanUserData.IsValidKey(key));
    }

    /// <summary>
    /// The key length limit is exact.
    /// </summary>
    [Fact]
    public void IsValidKey_Limit_IsExact()
    {
        var atLimit = "ssh-" + new string('k', DigitalOceanUserData.MaxKeyLength - 4);
        Assert.True(DigitalOceanUserData.IsValidKey(atLimit));
        Assert.False(DigitalOceanUserData.IsValidKey(atLimit + "k"));
    }
}
