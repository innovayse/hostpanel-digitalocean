namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// The rule for the name of a snapshot. DigitalOcean keeps no snapshot name unique, so a name is only a label the host
/// can find the snapshot by. The plugin accepts a name of 1 to 255 characters with no control character and refuses
/// anything else before a request is sent, so a name never breaks the JSON it travels in or the line of a log.
/// </summary>
internal static class DigitalOceanSnapshotNames
{
    /// <summary>
    /// The most characters a name may have.
    /// </summary>
    public const int MaxLength = 255;

    /// <summary>
    /// Tells whether a name is acceptable.
    /// </summary>
    /// <param name="name">The name the host chose, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the name follows the rule.</returns>
    public static bool IsValid(string? name)
    {
        return !string.IsNullOrWhiteSpace(name) && name.Length <= MaxLength && !name.Any(char.IsControl);
    }
}
