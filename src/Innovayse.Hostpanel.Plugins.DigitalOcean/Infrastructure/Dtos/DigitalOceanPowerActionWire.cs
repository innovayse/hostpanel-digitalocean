using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The body of an action that needs nothing but its type: power on, power off, reboot and password reset.
/// </summary>
/// <param name="Type">The action type, one of <c>DigitalOceanActionTypes</c>.</param>
internal sealed record DigitalOceanPowerActionWire([property: JsonPropertyName("type")] string Type);
