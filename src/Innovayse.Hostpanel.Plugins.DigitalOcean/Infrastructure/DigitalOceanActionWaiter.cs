using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;

/// <summary>
/// Waits for an action of DigitalOcean to end, or for a droplet to finish being created. It reads every
/// <see cref="DigitalOceanPolling.IntervalSeconds"/> seconds until a deadline on the injected clock, so a slow read
/// cannot stretch the wait. An action that failed, ended in a state the plugin does not know, or is still running at
/// the deadline is thrown, because what it left behind is not known and the host retries the operation, which is safe
/// because every operation is idempotent.
/// </summary>
internal sealed class DigitalOceanActionWaiter
{
    /// <summary>
    /// Reads the actions and the droplets.
    /// </summary>
    private readonly DigitalOceanSender _sender;

    /// <summary>
    /// The clock the deadline and the pauses between two reads are measured on, so a test does not wait.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the waiter.
    /// </summary>
    /// <param name="sender">Reads the actions and the droplets.</param>
    /// <param name="time">The clock the deadline and the pauses are measured on.</param>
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
    /// <param name="limit">The longest the wait may last.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the action completed.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The action failed, ended in an unknown state, could not be read, or did not finish in time.
    /// </exception>
    public async Task WaitAsync(long actionId, DigitalOceanActionState initial, TimeSpan limit, CancellationToken ct)
    {
        var deadline = _time.GetUtcNow() + limit;
        var state = initial;
        while (!HasCompleted(state))
        {
            await PauseAsync(DigitalOceanOperations.GetAction, deadline, ct);
            state = await ReadStateAsync(actionId, ct);
        }
    }

    /// <summary>
    /// Reads an action once.
    /// </summary>
    /// <param name="actionId">The id of the action.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The state of the action, which may be errored or unknown: the caller judges it.</returns>
    /// <exception cref="DigitalOceanApiException">The action could not be read.</exception>
    public async Task<DigitalOceanActionState> ReadStateAsync(long actionId, CancellationToken ct)
    {
        var reply = await _sender.SendAsync<DigitalOceanActionEnvelopeWire>(
            DigitalOceanCall.Get(DigitalOceanOperations.GetAction, DigitalOceanPaths.Action(actionId), []),
            ct);
        if (reply.Failure is not null)
        {
            // A refusal to show the action says nothing about how the action ended, so it is not an action that
            // failed.
            throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.InvalidAnswer,
                DigitalOceanOperations.GetAction,
                "the action could not be read");
        }

        var action = reply.Value.Action
            ?? throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.InvalidAnswer,
                DigitalOceanOperations.GetAction,
                "the answer holds no action");
        return DigitalOceanActionStates.Parse(action.Status);
    }

    /// <summary>
    /// Reads a droplet until the platform has finished creating it, so its addresses are known.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The droplet once it is no longer being created, or the refusal that read it.</returns>
    /// <exception cref="DigitalOceanApiException">The droplet is still being created at the deadline.</exception>
    public async Task<DigitalOceanResult<DigitalOceanDroplet>> WaitUntilCreatedAsync(long id, CancellationToken ct)
    {
        var deadline = _time.GetUtcNow() + DigitalOceanPolling.Deadline;
        while (true)
        {
            var reply = await _sender.SendAsync<DigitalOceanDropletEnvelopeWire>(
                DigitalOceanCall.Get(DigitalOceanOperations.GetDroplet, DigitalOceanPaths.Droplet(id), []),
                ct);
            if (reply.Failure is { } failure)
            {
                return DigitalOceanResult<DigitalOceanDroplet>.Fail(failure);
            }

            var droplet = DigitalOceanWireMapper.ToDroplet(reply.Value.Droplet);
            if (droplet.Status != DigitalOceanDropletStatus.New)
            {
                return DigitalOceanResult<DigitalOceanDroplet>.Accept(droplet);
            }

            await PauseAsync(DigitalOceanOperations.GetDroplet, deadline, ct);
        }
    }

    /// <summary>
    /// Tells whether an action has completed, and refuses to go on when it cannot.
    /// </summary>
    /// <param name="state">The state of the action.</param>
    /// <returns><see langword="true"/> when completed, <see langword="false"/> when still running.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The action errored or is in a state the plugin does not know.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="state"/> is not a defined state.</exception>
    private static bool HasCompleted(DigitalOceanActionState state)
    {
        return state switch
        {
            DigitalOceanActionState.Completed => true,
            DigitalOceanActionState.InProgress => false,
            DigitalOceanActionState.Errored => throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.ActionFailed,
                DigitalOceanOperations.GetAction,
                "the action failed"),
            DigitalOceanActionState.Unknown => throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.InvalidAnswer,
                DigitalOceanOperations.GetAction,
                "the action ended in a state the plugin does not know"),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "The state is not defined."),
        };
    }

    /// <summary>
    /// Waits one interval, unless the deadline has passed.
    /// </summary>
    /// <param name="operation">The label of the call being waited for.</param>
    /// <param name="deadline">The moment the wait ends, on the injected clock.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes after the pause.</returns>
    /// <exception cref="DigitalOceanApiException">The deadline has passed.</exception>
    private async Task PauseAsync(string operation, DateTimeOffset deadline, CancellationToken ct)
    {
        if (_time.GetUtcNow() >= deadline)
        {
            throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.ActionTimedOut,
                operation,
                "the wait did not end in time");
        }

        await Task.Delay(DigitalOceanPolling.Interval, _time, ct);
    }
}
