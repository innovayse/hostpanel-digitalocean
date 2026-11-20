using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// What the plugin asks DigitalOcean to create. The user data holds the root password the host chose, so it is a secret
/// and the generated <c>ToString</c> prints it masked.
/// </summary>
/// <param name="Name">The droplet name the host chose; also its host name.</param>
/// <param name="Region">The slug of the region the droplet is created in.</param>
/// <param name="SizeSlug">The slug of the size to size the droplet by.</param>
/// <param name="ImageSlug">The slug of the image to install.</param>
/// <param name="ServiceId">
/// The host's id of the service, recorded in a tag so a retry can recognise the droplet.
/// </param>
/// <param name="UserData">
/// The cloud-init configuration that sets the root password and authorizes a key. Secret.
/// </param>
/// <param name="Options">The operator's options: IPv6, monitoring, backups and the private network.</param>
internal sealed record DigitalOceanNewDroplet(
    string Name,
    string Region,
    string SizeSlug,
    string ImageSlug,
    int ServiceId,
    string UserData,
    DigitalOceanDropletOptions Options)
{
    /// <summary>
    /// Prints the record without its secret member, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Name = ").Append(Name);
        builder.Append(", Region = ").Append(Region);
        builder.Append(", SizeSlug = ").Append(SizeSlug);
        builder.Append(", ImageSlug = ").Append(ImageSlug);
        builder.Append(", ServiceId = ").Append(ServiceId);
        builder.Append(", UserData = ").Append(SecretMask.Text);
        builder.Append(", Options = ").Append(Options);
        return true;
    }
}
