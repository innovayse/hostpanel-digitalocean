using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// An image as DigitalOcean describes it; only the members the plugin reads.
/// </summary>
/// <param name="Slug">The slug, which identifies a public image; <see langword="null"/> for a private one.</param>
/// <param name="Name">The version name, for example <c>24.04 (LTS) x64</c>.</param>
/// <param name="Distribution">The distribution name, for example <c>Ubuntu</c>.</param>
/// <param name="Public">Whether the image is public.</param>
/// <param name="Status">The status word; an image can be installed when it is <c>available</c>.</param>
internal sealed record DigitalOceanImageWire(
    [property: JsonPropertyName("slug")] string? Slug,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("distribution")] string? Distribution,
    [property: JsonPropertyName("public")] bool? Public,
    [property: JsonPropertyName("status")] string? Status);
