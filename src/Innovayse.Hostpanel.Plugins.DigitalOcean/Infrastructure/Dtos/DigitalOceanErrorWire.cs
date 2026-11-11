using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The body of an error answer. Only the short id is read; the message is never read, kept or logged.
/// </summary>
/// <param name="Id">The platform's short error id, or <see langword="null"/> when there is none.</param>
internal sealed record DigitalOceanErrorWire([property: JsonPropertyName("id")] string? Id);
