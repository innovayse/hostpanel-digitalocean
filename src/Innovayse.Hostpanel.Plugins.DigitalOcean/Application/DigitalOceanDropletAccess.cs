using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application;

/// <summary>
/// What every operation on an existing droplet shares: reading the droplet the host's reference names, turning a
/// failure into an outcome, and refusing to act on a droplet that is in the middle of another change.
/// </summary>
internal static class DigitalOceanDropletAccess
{
    /// <summary>
    /// Reads the droplet a service refers to. A reference the host never got, because a create ended before the answer
    /// reached it, is replaced by a search for the droplet that carries the tag of the service.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service; its reference is the platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The droplet, or <c>NotFound</c> when the reference is not one the plugin issued or the account holds none.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">The service has no reference and more than one droplet.</exception>
    public static async Task<DigitalOceanResult<DigitalOceanDroplet>> LoadAsync(
        IDigitalOceanApi api,
        PanelService service,
        CancellationToken ct)
    {
        if (DigitalOceanReferences.TryParse(service.ProvisioningRef, out var id))
        {
            return await api.GetDropletAsync(id, ct);
        }

        if (!string.IsNullOrWhiteSpace(service.ProvisioningRef))
        {
            return DigitalOceanResult<DigitalOceanDroplet>.Fail(DigitalOceanFailure.NotFound);
        }

        return await FindByTagAsync(api, service, ct);
    }

    /// <summary>
    /// Finds the one droplet that carries the tag of a service. It is the rule every operation on a service without a
    /// reference follows, a terminate included: one droplet is the answer, none is <c>NotFound</c>, and more than one
    /// cannot be told apart, so nothing is guessed.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service, whose tag is searched.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The droplet, or <c>NotFound</c> when the account holds none, or the refusal of the listing.</returns>
    /// <exception cref="DigitalOceanApiException">More than one droplet carries the tag of the service.</exception>
    public static async Task<DigitalOceanResult<DigitalOceanDroplet>> FindByTagAsync(
        IDigitalOceanApi api,
        PanelService service,
        CancellationToken ct)
    {
        var found = await api.ListServiceDropletsAsync(service.ServiceId, ct);
        if (found.Failure is { } failure)
        {
            return DigitalOceanResult<DigitalOceanDroplet>.Fail(failure);
        }

        return found.Value.Count switch
        {
            0 => DigitalOceanResult<DigitalOceanDroplet>.Fail(DigitalOceanFailure.NotFound),
            1 => DigitalOceanResult<DigitalOceanDroplet>.Accept(found.Value[0]),
            _ => throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.InvalidAnswer,
                "more than one droplet carries the tag of the service"),
        };
    }

    /// <summary>
    /// Turns a failure into the answer of an operation that returns no value.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns><c>NotFound</c> for a missing droplet, otherwise a refusal.</returns>
    public static PanelActionResult ActionFor(DigitalOceanFailure failure)
    {
        return failure == DigitalOceanFailure.NotFound
            ? PanelActionResult.NotFound()
            : PanelActionResult.Refused(DigitalOceanErrors.ToRefusal(failure));
    }

    /// <summary>
    /// Turns the result of a call that returns no value into the answer of an operation.
    /// </summary>
    /// <param name="result">The result of the call.</param>
    /// <param name="onSuccess">The answer when the call succeeded.</param>
    /// <returns><paramref name="onSuccess"/>, or the answer for the failure.</returns>
    public static PanelActionResult ActionFor(DigitalOceanResult result, PanelActionResult onSuccess)
    {
        return result.Failure is { } failure ? ActionFor(failure) : onSuccess;
    }

    /// <summary>
    /// Turns a failure into the answer of an operation that returns a value.
    /// </summary>
    /// <typeparam name="T">The kind of value.</typeparam>
    /// <param name="failure">The failure.</param>
    /// <returns><c>NotFound</c> for a missing droplet, otherwise a refusal.</returns>
    public static ValueResult<T, PanelRefusalReason> ValueFor<T>(DigitalOceanFailure failure)
        where T : class
    {
        return failure == DigitalOceanFailure.NotFound
            ? ValueResult<T, PanelRefusalReason>.NotFound()
            : ValueResult<T, PanelRefusalReason>.Refused(DigitalOceanErrors.ToRefusal(failure));
    }

    /// <summary>
    /// Makes sure a droplet is running or off and not held for another change, the two states an operation can act on.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <exception cref="DigitalOceanApiException">
    /// The droplet is being created, is locked by another change, is archived, or its status is unknown. The host
    /// retries the operation when the platform has finished.
    /// </exception>
    public static void RequireSettled(DigitalOceanDroplet droplet)
    {
        if (droplet.Locked || droplet.Status is not (DigitalOceanDropletStatus.Active or DigitalOceanDropletStatus.Off))
        {
            throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.Busy,
                "the droplet is changing state or its state is unknown");
        }
    }
}
