namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// The rule for a slug, the short name DigitalOcean gives a region, a size or an image. The plugin accepts lower case
/// letters, digits and hyphens, so a slug can never change the path of a request or add an argument to it. Anything
/// else is refused before a request is sent.
/// </summary>
internal static class DigitalOceanSlugs
{
    /// <summary>
    /// The most characters a slug may have.
    /// </summary>
    public const int MaxLength = 64;

    /// <summary>
    /// The hyphen, allowed inside a slug.
    /// </summary>
    private const char Hyphen = '-';

    /// <summary>
    /// Tells whether a slug is acceptable.
    /// </summary>
    /// <param name="slug">The slug, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the slug follows the rule.</returns>
    public static bool IsValid(string? slug)
    {
        if (string.IsNullOrEmpty(slug) || slug.Length > MaxLength)
        {
            return false;
        }

        return slug.All(character => character is (>= 'a' and <= 'z') or (>= '0' and <= '9') or Hyphen);
    }
}
