using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

/// <summary>
/// The paths of the DigitalOcean API below its version segment. A segment that holds a slug or a tag is built only from
/// text that passed <see cref="Domain.DigitalOceanSlugs"/>, so it can never change the path.
/// </summary>
internal static class DigitalOceanPaths
{
    /// <summary>
    /// The version segment every path starts with.
    /// </summary>
    public const string Version = "v2";

    /// <summary>
    /// The collection of droplets.
    /// </summary>
    public const string Droplets = "droplets";

    /// <summary>
    /// The collection of sizes, which the host calls plans.
    /// </summary>
    public const string Sizes = "sizes";

    /// <summary>
    /// The collection of images.
    /// </summary>
    public const string Images = "images";

    /// <summary>
    /// The collection of tags.
    /// </summary>
    public const string Tags = "tags";

    /// <summary>
    /// The collection of actions.
    /// </summary>
    private const string Actions = "actions";

    /// <summary>
    /// The resources a tag is put on.
    /// </summary>
    private const string Resources = "resources";

    /// <summary>
    /// Builds the path of one droplet.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <returns>The path.</returns>
    public static string Droplet(long id)
    {
        return $"{Droplets}/{id.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// Builds the path of the actions of one droplet, which a change is posted to.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <returns>The path.</returns>
    public static string DropletActions(long id)
    {
        return $"{Droplet(id)}/{Actions}";
    }

    /// <summary>
    /// Builds the path of one action, the unit of work behind a change.
    /// </summary>
    /// <param name="id">The platform's id of the action.</param>
    /// <returns>The path.</returns>
    public static string Action(long id)
    {
        return $"{Actions}/{id.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// Builds the path of one image.
    /// </summary>
    /// <param name="slug">The image slug.</param>
    /// <returns>The path.</returns>
    public static string Image(string slug)
    {
        return $"{Images}/{slug}";
    }

    /// <summary>
    /// Builds the path of one tag.
    /// </summary>
    /// <param name="tag">The tag.</param>
    /// <returns>The path.</returns>
    public static string Tag(string tag)
    {
        return $"{Tags}/{tag}";
    }

    /// <summary>
    /// Builds the path of the resources a tag is put on.
    /// </summary>
    /// <param name="tag">The tag.</param>
    /// <returns>The path.</returns>
    public static string TagResources(string tag)
    {
        return $"{Tag(tag)}/{Resources}";
    }
}
