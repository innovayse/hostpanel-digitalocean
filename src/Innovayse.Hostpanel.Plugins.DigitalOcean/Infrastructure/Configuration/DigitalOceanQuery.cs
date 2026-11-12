namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

/// <summary>
/// The names and values of the query arguments the plugin sends.
/// </summary>
internal static class DigitalOceanQuery
{
    /// <summary>
    /// The page number.
    /// </summary>
    public const string Page = "page";

    /// <summary>
    /// The page size.
    /// </summary>
    public const string PerPage = "per_page";

    /// <summary>
    /// The filter on the tag of a droplet.
    /// </summary>
    public const string TagName = "tag_name";

    /// <summary>
    /// The filter on the kind of image.
    /// </summary>
    public const string Type = "type";

    /// <summary>
    /// The kind of image the plugin installs: the operating system distributions the platform maintains.
    /// </summary>
    public const string TypeDistribution = "distribution";
}
