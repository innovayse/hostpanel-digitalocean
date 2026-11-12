using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

/// <summary>
/// A fake clock that only moves when time is moved. The one exception is the pause the plugin makes between two reads
/// of an action: a timer of exactly <see cref="DigitalOceanPolling.Interval"/> moves the clock on by that interval and
/// fires at once, so a wait takes no real time, the clock shows how long the plugin waited, and the number of timers is
/// the number of pauses. Every other timer, such as the deadline of one call, fires only when a test calls
/// <see cref="FakeTimeProvider.Advance"/>.
/// </summary>
internal sealed class ManualTimeProvider : FakeTimeProvider
{
    /// <summary>
    /// How many pauses the plugin has made.
    /// </summary>
    private int _pauses;

    /// <summary>
    /// Initializes the clock.
    /// </summary>
    /// <param name="now">The moment the clock shows.</param>
    public ManualTimeProvider(DateTimeOffset now)
        : base(now)
    {
    }

    /// <summary>
    /// Gets how many pauses between two reads the plugin has made.
    /// </summary>
    public int Pauses => Volatile.Read(ref _pauses);

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        if (dueTime == DigitalOceanPolling.Interval)
        {
            Interlocked.Increment(ref _pauses);

            // Moved on another thread: the timer has not been handed to its owner yet, and the owner must hold it
            // before its callback runs.
            Task.Run(() => Advance(dueTime));
        }

        return timer;
    }
}
