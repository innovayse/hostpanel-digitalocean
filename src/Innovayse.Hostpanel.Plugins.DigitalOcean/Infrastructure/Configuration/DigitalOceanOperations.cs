namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

/// <summary>
/// The labels of the calls the plugin makes, used in log lines and exception messages instead of an address, so no
/// droplet id or name appears in either.
/// </summary>
public static class DigitalOceanOperations
{
    /// <summary>
    /// Reads one droplet.
    /// </summary>
    public const string GetDroplet = "get droplet";

    /// <summary>
    /// Looks a droplet up by the tag of its service.
    /// </summary>
    public const string FindDroplet = "find droplet";

    /// <summary>
    /// Reads a page of droplets.
    /// </summary>
    public const string ListDroplets = "list droplets";

    /// <summary>
    /// Reads the sizes.
    /// </summary>
    public const string ListPlans = "list sizes";

    /// <summary>
    /// Reads the distribution images.
    /// </summary>
    public const string ListImages = "list images";

    /// <summary>
    /// Reads one image.
    /// </summary>
    public const string GetImage = "get image";

    /// <summary>
    /// Creates a droplet.
    /// </summary>
    public const string CreateDroplet = "create droplet";

    /// <summary>
    /// Deletes a droplet.
    /// </summary>
    public const string DeleteDroplet = "delete droplet";

    /// <summary>
    /// Reads a tag to learn whether the account knows it.
    /// </summary>
    public const string GetTag = "get tag";

    /// <summary>
    /// Creates a tag.
    /// </summary>
    public const string CreateTag = "create tag";

    /// <summary>
    /// Puts a tag on a droplet.
    /// </summary>
    public const string TagDroplet = "tag droplet";

    /// <summary>
    /// Takes a tag off a droplet.
    /// </summary>
    public const string UntagDroplet = "untag droplet";

    /// <summary>
    /// Powers a droplet on.
    /// </summary>
    public const string PowerOn = "power on";

    /// <summary>
    /// Powers a droplet off.
    /// </summary>
    public const string PowerOff = "power off";

    /// <summary>
    /// Restarts a droplet.
    /// </summary>
    public const string Reboot = "reboot";

    /// <summary>
    /// Moves a droplet to another size.
    /// </summary>
    public const string Resize = "resize";

    /// <summary>
    /// Reinstalls a droplet.
    /// </summary>
    public const string Rebuild = "rebuild";

    /// <summary>
    /// Resets the root password.
    /// </summary>
    public const string ResetPassword = "reset password";

    /// <summary>
    /// Reads an action while waiting for it.
    /// </summary>
    public const string GetAction = "get action";
}
