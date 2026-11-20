using System.Text;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The body of a create call. The user data holds the root password, so it is a secret and prints masked.
/// </summary>
/// <param name="Name">The droplet name.</param>
/// <param name="Region">The slug of the region.</param>
/// <param name="Size">The slug of the size.</param>
/// <param name="Image">The slug of the image.</param>
/// <param name="Tags">The tags the droplet is created with.</param>
/// <param name="Ipv6">Whether the droplet gets an IPv6 address.</param>
/// <param name="Monitoring">Whether the monitoring agent is installed.</param>
/// <param name="Backups">Whether automatic backups are enabled.</param>
/// <param name="VpcUuid">The id of the private network, or <see langword="null"/> to leave it out.</param>
/// <param name="UserData">The cloud-init configuration. Secret.</param>
internal sealed record DigitalOceanCreateDropletWire(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("region")] string Region,
    [property: JsonPropertyName("size")] string Size,
    [property: JsonPropertyName("image")] string Image,
    [property: JsonPropertyName("tags")] IReadOnlyList<string> Tags,
    [property: JsonPropertyName("ipv6")] bool Ipv6,
    [property: JsonPropertyName("monitoring")] bool Monitoring,
    [property: JsonPropertyName("backups")] bool Backups,
    [property: JsonPropertyName("vpc_uuid")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? VpcUuid,
    [property: JsonPropertyName("user_data")] string UserData)
{
    /// <summary>
    /// Prints the record without its secret member, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Name = ").Append(Name);
        builder.Append(", UserData = ***");
        return true;
    }
}
