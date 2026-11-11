using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;

/// <summary>
/// Waits for an action of DigitalOcean to end. It reads the action every
/// <see cref="DigitalOceanPolling.IntervalSeconds"/> seconds, at most <see cref="DigitalOceanPolling.MaxAttempts"/>
/// times. An action that failed, ended in a state the plugin does not know, or is still running after the last read
/// is thrown, because what it left behind is not known and the host retries the operation, which is safe because
/// every operation is idempotent.
/// </summary>
internal sealed class DigitalOceanActionWaiter
{
    /// <summary>
    /// Reads the actions.
    /// </summary>
    private readonly DigitalOceanSender _sender;

    /// <summary>
    /// The clock the pauses between two reads are measured on, so a test does not wait.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the waiter.
    /// </summary>
    /// <param name="sender">Reads the actions.</param>
    /// <param name="time">The clock the pauses are measured on.</param>
    public DigitalOceanActionWaiter(DigitalOceanSender sender, TimeProvider time)
    {
        _sender = sender;
        _time = time;
    }

    /// <summary>
    /// Waits until an action ended successfully.
    /// </summary>
    /// <param name="actionId">The id of the action.</param>
    /// <param name="initial">The state the call that started the action reported.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the action completed.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The action failed, ended in an unknown state, could not be read, or did not finish in time.
    /// </exception>
    public async Task WaitAsync(long actionId, DigitalOceanActionState initial, CancellationToken ct)
    {
        var state = initial;
        for (var attempt = 0; ; attempt++)
        {
            switch (state)
            {
                case DigitalOceanActionState.Completed:
                    return;
                case DigitalOceanActionState.InProgress:
                    break;
                case DigitalOceanActionState.Errored:
                    throw new DigitalOceanApiException(DigitalOceanOperations.GetAction, "the action failed");
                default:
                    throw new DigitalOceanApiException(
                        DigitalOceanOperations.GetAction,
                        "the action ended in a state the plugin does not know");
            }

            if (attempt >= DigitalOceanPolling.MaxAttempts)
            {
                throw new DigitalOceanApiException(
                    DigitalOceanOperations.GetAction,
                    "the action did not finish in time");
            }

            await Task.Delay(DigitalOceanPolling.Interval, _time, ct);
            var reply = await _sender.SendAsync<DigitalOceanActionEnvelopeWire>(
                DigitalOceanCall.Get(DigitalOceanOperations.GetAction, DigitalOceanPaths.Action(actionId), []),
                ct);
            if (reply.Failure is not null)
            {
                throw new DigitalOceanApiException(DigitalOceanOperations.GetAction, "the action could not be read");
            }

            var action = reply.Value.Action
                ?? throw new DigitalOceanApiException(DigitalOceanOperations.GetAction, "the answer holds no action");
            state = DigitalOceanActionStates.Parse(action.Status);
        }
    }
}
