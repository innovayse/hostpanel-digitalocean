using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// The action of a long running operation as the plugin stores it: the id of the action and a digest of what the
/// action is for (the name of a snapshot, the id of the snapshot to return to). The digest keeps the stored value short
/// and free of arbitrary text, and it ties the action to one request, so a different request never takes an action that
/// belongs to another one. Before a destructive request is sent the plugin stores the intent to send it, which has no
/// action id yet and the moment it was recorded, so a repeat after a lost answer looks for the action the platform may
/// have started instead of sending a second request.
/// </summary>
/// <param name="ActionId">The platform's numeric id of the action, or 0 for an intent with no action yet.</param>
/// <param name="SubjectDigest">The lower case hexadecimal SHA-256 digest of the subject text.</param>
/// <param name="Since">The moment the intent was recorded; <see langword="null"/> once an action is known.</param>
/// <param name="Unlisted">
/// Whether the action ended while its result was not in the list the plugin reads, which it has seen once.
/// </param>
internal sealed record DigitalOceanPendingAction(
    long ActionId,
    string SubjectDigest,
    DateTimeOffset? Since = null,
    bool Unlisted = false)
{
    /// <summary>
    /// The character between the parts of the stored text.
    /// </summary>
    private const char Separator = ':';

    /// <summary>
    /// The word that ends the stored text of an action whose result the list did not show.
    /// </summary>
    private const string UnlistedWord = "unlisted";

    /// <summary>
    /// Gets a value indicating whether the platform has accepted the action and its id is known.
    /// </summary>
    public bool HasAction => ActionId > 0;

    /// <summary>
    /// Builds the pending action of an operation.
    /// </summary>
    /// <param name="actionId">The platform's numeric id of the action.</param>
    /// <param name="subject">What the action is for.</param>
    /// <returns>The pending action.</returns>
    public static DigitalOceanPendingAction For(long actionId, string subject)
    {
        return new DigitalOceanPendingAction(actionId, Digest(subject));
    }

    /// <summary>
    /// Builds the intent to start an action, which is stored before the request that starts it is sent.
    /// </summary>
    /// <param name="subject">What the action will be for.</param>
    /// <param name="since">The moment the intent is recorded.</param>
    /// <returns>The intent, which has no action id.</returns>
    public static DigitalOceanPendingAction Intent(string subject, DateTimeOffset since)
    {
        // The stored text keeps whole seconds, so the intent is cut to them to read back as it was written.
        return new DigitalOceanPendingAction(
            0,
            Digest(subject),
            DateTimeOffset.FromUnixTimeSeconds(since.ToUnixTimeSeconds()));
    }

    /// <summary>
    /// Reads the text the plugin stored.
    /// </summary>
    /// <param name="text">The stored text, or <see langword="null"/> when nothing is stored.</param>
    /// <param name="action">The action when the text is one the plugin wrote.</param>
    /// <returns>
    /// <see langword="true"/> when the text is an action id, a separator and a digest, with the word that marks an
    /// unlisted result when it is one, or an intent: no action id, a digest and the second it was recorded.
    /// </returns>
    public static bool TryParse(string? text, out DigitalOceanPendingAction action)
    {
        action = new DigitalOceanPendingAction(0, string.Empty);
        var parts = text?.Split(Separator);
        if (parts is not { Length: 2 or 3 }
            || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            || parts[1].Length == 0)
        {
            return false;
        }

        if (id > 0)
        {
            var listed = parts.Length == 2;
            if (!listed && parts[2] != UnlistedWord)
            {
                return false;
            }

            action = new DigitalOceanPendingAction(id, parts[1], null, !listed);
            return true;
        }

        if (parts.Length != 3
            || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            || seconds > DateTimeOffset.MaxValue.ToUnixTimeSeconds())
        {
            return false;
        }

        action = new DigitalOceanPendingAction(0, parts[1], DateTimeOffset.FromUnixTimeSeconds(seconds));
        return true;
    }

    /// <summary>
    /// Tells whether the action is for a subject.
    /// </summary>
    /// <param name="subject">What the new request is for.</param>
    /// <returns><see langword="true"/> when the action was started for the same subject.</returns>
    public bool IsFor(string subject)
    {
        return string.Equals(SubjectDigest, Digest(subject), StringComparison.Ordinal);
    }

    /// <summary>
    /// Notes that the action ended while the list did not show its result.
    /// </summary>
    /// <returns>The same action, marked as unlisted.</returns>
    public DigitalOceanPendingAction AsUnlisted()
    {
        return this with { Unlisted = true };
    }

    /// <summary>
    /// Writes the action as the text the plugin stores.
    /// </summary>
    /// <returns>
    /// The action id, a separator and the digest, then the word that marks an unlisted result; for an intent the id 0,
    /// the digest and the second it was recorded.
    /// </returns>
    public string ToStoreValue()
    {
        var head = ActionId.ToString(CultureInfo.InvariantCulture) + Separator + SubjectDigest;
        if (Since is { } since)
        {
            return head + Separator + since.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        }

        return Unlisted ? head + Separator + UnlistedWord : head;
    }

    /// <summary>
    /// Digests a subject.
    /// </summary>
    /// <param name="subject">The subject text.</param>
    /// <returns>The lower case hexadecimal SHA-256 digest of its UTF-8 bytes.</returns>
    private static string Digest(string subject)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(subject))).ToLowerInvariant();
    }
}
