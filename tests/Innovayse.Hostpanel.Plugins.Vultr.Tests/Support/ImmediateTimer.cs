namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

/// <summary>
/// A timer that runs its callback once, at once, on another thread.
/// </summary>
internal sealed class ImmediateTimer : ITimer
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
