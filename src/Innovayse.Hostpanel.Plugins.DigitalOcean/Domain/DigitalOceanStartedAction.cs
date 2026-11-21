using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// An action the platform accepted and has not been waited for.
/// </summary>
/// <param name="Id">The platform's numeric id of the action.</param>
/// <param name="State">The state the call that started the action reported.</param>
internal sealed record DigitalOceanStartedAction(long Id, DigitalOceanActionState State);
