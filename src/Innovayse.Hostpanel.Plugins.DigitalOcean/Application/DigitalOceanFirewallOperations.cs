using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application;

/// <summary>
/// The firewall rules of a droplet, kept as one DigitalOcean cloud firewall named for the service
/// (<see cref="DigitalOceanFirewallNames"/>) and applied to the droplet. The plugin only ever reads, replaces or
/// deletes a firewall of that name that holds the droplet, so the firewalls the customer made, and a droplet's
/// membership in them, are never touched; their rules add up with ours on the platform's side. A set of rules is
/// carried out as a
/// whole (see <see cref="DigitalOceanFirewallRules"/> for what a cloud firewall cannot say), and a set the droplet
/// already has is answered <c>AlreadyApplied</c> without a change. An empty set deletes the firewall, because a
/// firewall with no rule drops all traffic. The calls are synchronous, so none is answered as pending.
/// </summary>
internal sealed class DigitalOceanFirewallOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Where the mark of a service that has a firewall of ours is kept.
    /// </summary>
    private readonly IDigitalOceanServiceState _state;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="state">Where the state of a service is kept.</param>
    public DigitalOceanFirewallOperations(ILogger logger, IDigitalOceanServiceState state)
    {
        _logger = logger;
        _state = state;
    }

    /// <summary>
    /// Reads the rules of the firewall of a droplet.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The rules, empty for a droplet with no firewall of ours, or <c>NotFound</c> or a refusal.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The firewall holds a rule the plugin cannot describe, or the platform answered something that leaves the outcome
    /// unknown.
    /// </exception>
    public async Task<ValueResult<IReadOnlyList<VirtualServerFirewallRule>, PanelRefusalReason>> GetAsync(
        IDigitalOceanApi api,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ValueFor<IReadOnlyList<VirtualServerFirewallRule>>(missing);
        }

        var found = await FindOwnAsync(api, service.ServiceId, loaded.Value.Id, ct);
        if (found.Failure == DigitalOceanFailure.NotFound)
        {
            return ValueResult<IReadOnlyList<VirtualServerFirewallRule>, PanelRefusalReason>.Done([]);
        }

        if (found.Failure is { } failure)
        {
            return ValueResult<IReadOnlyList<VirtualServerFirewallRule>, PanelRefusalReason>.Refused(
                DigitalOceanErrors.ToRefusal(failure));
        }

        var rules = found.Value.Rules
            ?? throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.InvalidAnswer,
                "the firewall holds a rule the plugin cannot describe");
        return ValueResult<IReadOnlyList<VirtualServerFirewallRule>, PanelRefusalReason>.Done(
            DigitalOceanFirewallRules.ToHost(rules));
    }

    /// <summary>
    /// Makes the rules of the firewall of a droplet the set the host sent.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The droplet and the whole set of rules.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c> when the firewall was created, replaced or deleted, <c>AlreadyApplied</c> when it already is
    /// the set, <c>Other</c> for a set the platform cannot carry out (a rule that denies, one for any protocol, invalid
    /// ports or addresses), <c>NotFound</c> for a droplet the platform does not hold.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelActionResult> SetAsync(
        IDigitalOceanApi api,
        VirtualServerFirewallContext context,
        CancellationToken ct)
    {
        if (!DigitalOceanFirewallRules.TryBuild(context.Rules, out var wanted))
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ActionFor(missing);
        }

        var serviceId = context.Service.ServiceId;
        var droplet = loaded.Value;
        var found = await FindOwnAsync(api, serviceId, droplet.Id, ct);
        if (found.Failure is { } failure && failure != DigitalOceanFailure.NotFound)
        {
            return PanelActionResult.Refused(DigitalOceanErrors.ToRefusal(failure));
        }

        if (found.Failure is not null)
        {
            return wanted.IsEmpty
                ? await ForgetAsync(serviceId, ct)
                : await CreateAsync(api, serviceId, droplet.Id, wanted, ct);
        }

        var own = found.Value;
        if (wanted.IsEmpty)
        {
            return await DeleteOwnAsync(api, own, serviceId, ct);
        }

        if (own.Rules is { } current && current.IsSameAs(wanted))
        {
            return PanelActionResult.AlreadyDone();
        }

        var replaced = await api.ReplaceFirewallAsync(own.Id, own.Name, droplet.Id, wanted, ct);
        return replaced.Failure is { } notReplaced
            ? PanelActionResult.Refused(DigitalOceanErrors.ToRefusal(notReplaced))
            : PanelActionResult.Done();
    }

    /// <summary>
    /// Deletes the firewall the plugin made for a service, when it made one. A terminate calls it after the droplet is
    /// gone, so the firewall is found by its name alone. A refusal of the platform (a token that may not manage
    /// firewalls) does not hold the terminate back: an empty firewall costs nothing, a droplet that cannot be
    /// terminated bills, so the refusal is logged and the terminate goes on. An answer that leaves the outcome unknown
    /// is thrown, so the host retries.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the firewall is deleted or the platform refused to.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task ReleaseAsync(IDigitalOceanApi api, int serviceId, CancellationToken ct)
    {
        if (!await _state.HasFirewallAsync(serviceId, ct))
        {
            return;
        }

        var found = await api.FindFirewallsAsync(DigitalOceanFirewallNames.ForService(serviceId), ct);
        var refusal = found.Failure;
        foreach (var firewall in found.Failure is null ? found.Value : [])
        {
            refusal ??= (await api.DeleteFirewallAsync(firewall.Id, ct)).Failure;
        }

        if (refusal is not null and not DigitalOceanFailure.NotFound)
        {
            _logger.LogWarning("DigitalOcean firewall of service {ServiceId} was not deleted.", serviceId);
        }
    }

    /// <summary>
    /// Finds the firewall of ours that holds a droplet.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="dropletId">The platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The firewall, <c>NotFound</c> when the droplet has none of ours, or the refusal of the listing.
    /// </returns>
    private static async Task<DigitalOceanResult<DigitalOceanFirewall>> FindOwnAsync(
        IDigitalOceanApi api,
        int serviceId,
        long dropletId,
        CancellationToken ct)
    {
        var found = await api.FindFirewallsAsync(DigitalOceanFirewallNames.ForService(serviceId), ct);
        if (found.Failure is { } failure)
        {
            return DigitalOceanResult<DigitalOceanFirewall>.Fail(failure);
        }

        return found.Value.FirstOrDefault(firewall => firewall.DropletIds.Contains(dropletId)) is { } own
            ? DigitalOceanResult<DigitalOceanFirewall>.Accept(own)
            : DigitalOceanResult<DigitalOceanFirewall>.Fail(DigitalOceanFailure.NotFound);
    }

    /// <summary>
    /// Clears the mark of a service that has no firewall of ours.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>AlreadyApplied</c>: there is no firewall to delete.</returns>
    private async Task<PanelActionResult> ForgetAsync(int serviceId, CancellationToken ct)
    {
        await _state.SetFirewallAsync(serviceId, false, ct);
        return PanelActionResult.AlreadyDone();
    }

    /// <summary>
    /// Creates the firewall of a service and marks the service as one that has it.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="dropletId">The platform's id of the droplet.</param>
    /// <param name="rules">The rules.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c>, or the refusal.</returns>
    private async Task<PanelActionResult> CreateAsync(
        IDigitalOceanApi api,
        int serviceId,
        long dropletId,
        DigitalOceanFirewallRuleSet rules,
        CancellationToken ct)
    {
        var name = DigitalOceanFirewallNames.ForService(serviceId);
        var created = await api.CreateFirewallAsync(name, dropletId, rules, ct);
        if (created.Failure is { } failure)
        {
            return PanelActionResult.Refused(DigitalOceanErrors.ToRefusal(failure));
        }

        await _state.SetFirewallAsync(serviceId, true, ct);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Deletes the firewall of a service and clears the mark. A firewall the platform says is not there is gone.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="firewall">The firewall.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c> when it was deleted now, <c>AlreadyApplied</c> when gone, or the refusal.</returns>
    private async Task<PanelActionResult> DeleteOwnAsync(
        IDigitalOceanApi api,
        DigitalOceanFirewall firewall,
        int serviceId,
        CancellationToken ct)
    {
        var deleted = await api.DeleteFirewallAsync(firewall.Id, ct);
        if (deleted.Failure is { } failure && failure != DigitalOceanFailure.NotFound)
        {
            return PanelActionResult.Refused(DigitalOceanErrors.ToRefusal(failure));
        }

        await _state.SetFirewallAsync(serviceId, false, ct);
        return deleted.Failure is null ? PanelActionResult.Done() : PanelActionResult.AlreadyDone();
    }
}
