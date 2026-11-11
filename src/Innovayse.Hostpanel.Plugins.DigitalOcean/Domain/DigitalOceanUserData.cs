using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// Builds the cloud-init configuration a droplet receives at its first boot. DigitalOcean cannot be told a root
/// password when a droplet is created, so the plugin hands the password the host chose to the first boot, together
/// with an optional SSH public key for the root user. Every value is checked and written as a quoted JSON string,
/// which is also a valid YAML string, so a value with a line break or a quote can never add a line to the
/// configuration. The result holds the password and is a secret.
/// </summary>
public static class DigitalOceanUserData
{
    /// <summary>
    /// The most characters a public key may have.
    /// </summary>
    public const int MaxKeyLength = 8192;

    /// <summary>
    /// The most characters a root password may have.
    /// </summary>
    public const int MaxPasswordLength = 128;

    /// <summary>
    /// The configuration up to the place the quoted <c>root:password</c> pair goes.
    /// </summary>
    private const string PasswordPrefix =
        "#cloud-config\nssh_pwauth: true\nchpasswd:\n  expire: false\n  list:\n    - ";

    /// <summary>
    /// The configuration up to the place the quoted key goes.
    /// </summary>
    private const string KeyPrefix = "users:\n  - name: root\n    ssh_authorized_keys:\n      - ";

    /// <summary>
    /// The end of a configuration line.
    /// </summary>
    private const string LineEnd = "\n";

    /// <summary>
    /// The user the password and the key belong to.
    /// </summary>
    private const string RootUser = "root";

    /// <summary>
    /// The separator between the user and the password in a <c>chpasswd</c> entry.
    /// </summary>
    private const string PairSeparator = ":";

    /// <summary>
    /// The words an OpenSSH public key type starts with.
    /// </summary>
    private static readonly string[] KeyTypePrefixes = ["ssh-", "ecdsa-", "sk-"];

    /// <summary>
    /// Tells whether a text looks like one OpenSSH public key on one line.
    /// </summary>
    /// <param name="key">The key the host sent.</param>
    /// <returns>
    /// <see langword="true"/> when the key is one line, within the size limit and starts with an OpenSSH key type.
    /// </returns>
    public static bool IsValidKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > MaxKeyLength || key.Any(char.IsControl))
        {
            return false;
        }

        return KeyTypePrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal));
    }

    /// <summary>
    /// Tells whether a root password can be written into the configuration safely.
    /// </summary>
    /// <param name="password">The password the host sent.</param>
    /// <returns>
    /// <see langword="true"/> when the password is not blank, within the size limit and holds no control character
    /// and no character outside the basic plane, which a JSON string writes as a pair of escapes that a YAML string
    /// cannot read.
    /// </returns>
    public static bool IsValidPassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length > MaxPasswordLength)
        {
            return false;
        }

        return password.All(character => !char.IsControl(character) && !char.IsSurrogate(character));
    }

    /// <summary>
    /// Builds the configuration.
    /// </summary>
    /// <param name="password">A password that passed <see cref="IsValidPassword"/>.</param>
    /// <param name="sshPublicKey">
    /// A key that passed <see cref="IsValidKey"/>, or <see langword="null"/> for none.
    /// </param>
    /// <returns>The cloud-init text.</returns>
    public static string Build(string password, string? sshPublicKey)
    {
        var configuration = PasswordPrefix + JsonSerializer.Serialize(RootUser + PairSeparator + password) + LineEnd;
        return sshPublicKey is null
            ? configuration
            : configuration + KeyPrefix + JsonSerializer.Serialize(sshPublicKey) + LineEnd;
    }
}
