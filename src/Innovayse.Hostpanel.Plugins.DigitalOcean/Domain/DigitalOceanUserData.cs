using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// Builds the cloud-init configuration a droplet receives at its first boot. DigitalOcean cannot be told a root
/// password when a droplet is created, so the plugin hands the password the host chose to the first boot, together with
/// an optional SSH public key for the root user. Password login over SSH is switched on only when no key is given; with
/// a key the password stays for the console and SSH accepts the key alone. Every value is checked and written as a
/// quoted JSON string, which is also a valid YAML string, so a value with a line break or a quote can never add a line
/// to the configuration. The result holds the password and is a secret. DigitalOcean keeps the user data with the
/// droplet and serves it to the droplet's own processes through the metadata service for as long as the droplet lives,
/// so anyone who can run a command inside the droplet can read the password.
/// </summary>
internal static class DigitalOceanUserData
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
    /// The first line of every configuration, which tells cloud-init what the text is.
    /// </summary>
    private const string Header = "#cloud-config\n";

    /// <summary>
    /// The start of the line that tells whether SSH accepts a password; the word <c>true</c> or <c>false</c> follows.
    /// </summary>
    private const string PasswordLoginPrefix = "ssh_pwauth: ";

    /// <summary>
    /// The configuration up to the place the quoted password goes, in the current <c>users</c> form of
    /// <c>chpasswd</c>.
    /// </summary>
    private const string PasswordPrefix =
        "chpasswd:\n  expire: false\n  users:\n    - name: root\n      type: text\n      password: ";

    /// <summary>
    /// The configuration up to the place the quoted key goes.
    /// </summary>
    private const string KeyPrefix = "users:\n  - name: root\n    ssh_authorized_keys:\n      - ";

    /// <summary>
    /// The end of a configuration line.
    /// </summary>
    private const string LineEnd = "\n";

    /// <summary>
    /// The YAML word that switches a setting on.
    /// </summary>
    private const string On = "true";

    /// <summary>
    /// The YAML word that switches a setting off.
    /// </summary>
    private const string Off = "false";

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
        var passwordLogin = sshPublicKey is null ? On : Off;
        var configuration = Header
            + PasswordLoginPrefix + passwordLogin + LineEnd
            + PasswordPrefix + JsonSerializer.Serialize(password) + LineEnd;
        return sshPublicKey is null
            ? configuration
            : configuration + KeyPrefix + JsonSerializer.Serialize(sshPublicKey) + LineEnd;
    }
}
