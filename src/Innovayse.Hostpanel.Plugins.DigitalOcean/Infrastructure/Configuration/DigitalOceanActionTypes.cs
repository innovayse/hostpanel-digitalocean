namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

/// <summary>
/// The <c>type</c> words of the droplet actions the plugin posts, and the kind of resource a tag is put on.
/// </summary>
public static class DigitalOceanActionTypes
{
    /// <summary>
    /// The action that powers a droplet on.
    /// </summary>
    public const string PowerOn = "power_on";

    /// <summary>
    /// The action that powers a droplet off, hard.
    /// </summary>
    public const string PowerOff = "power_off";

    /// <summary>
    /// The action that restarts a droplet, soft.
    /// </summary>
    public const string Reboot = "reboot";

    /// <summary>
    /// The action that moves a droplet to another size.
    /// </summary>
    public const string Resize = "resize";

    /// <summary>
    /// The action that reinstalls a droplet from an image.
    /// </summary>
    public const string Rebuild = "rebuild";

    /// <summary>
    /// The action that resets the root password.
    /// </summary>
    public const string PasswordReset = "password_reset";

    /// <summary>
    /// The kind of resource a tag is put on: a droplet.
    /// </summary>
    public const string DropletResource = "droplet";

    /// <summary>
    /// The <c>rel</c> word of the link that names the action of a create.
    /// </summary>
    public const string CreateRelation = "create";
}
