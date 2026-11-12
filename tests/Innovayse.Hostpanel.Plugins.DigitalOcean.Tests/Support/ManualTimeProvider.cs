namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

/// <summary>
/// A clock that shows a moment the test chooses and whose timers fire at once, so a wait between two reads of an action
/// takes no real time. Every timer moves the clock on by the pause it was asked for, so a deadline measured on this
/// clock is reached after the pauses it allows. It counts the timers it created, which is the number of pauses the
/// plugin made.
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    /// <summary>
    /// The moment the clock shows.
    /// </summary>
    private DateTimeOffset _now;

    /// <summary>
    /// Initializes the clock.
    /// </summary>
    /// <param name="now">The moment the clock shows.</param>
    public ManualTimeProvider(DateTimeOffset now)
    {
        _now = now;
    }

    /// <summary>
    /// Gets how many timers, that is how many pauses, the plugin asked for.
    /// </summary>
    public int Pauses { get; private set; }

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Pauses++;
        _now += dueTime;
        return new ImmediateTimer(callback, state);
    }

    /// <summary>
    /// A timer that runs its callback once, at once, on another thread.
    /// </summary>
    private sealed class ImmediateTimer : ITimer
    {
        /// <summary>
        /// Starts the callback.
        /// </summary>
        /// <param name="callback">What to run.</param>
        /// <param name="state">The argument of the callback.</param>
        public ImmediateTimer(TimerCallback callback, object? state)
        {
            Task.Run(() => callback(state));
        }

        /// <inheritdoc/>
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            return true;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
        }

        /// <inheritdoc/>
        public ValueTask DisposeAsync()
        {
            return ValueTask.CompletedTask;
        }
    }
}
