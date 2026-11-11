namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Configuration;

/// <summary>
/// How long the plugin waits for a change of state. A wait is bounded to a number of reads
/// <see cref="IntervalSeconds"/> seconds apart: <see cref="MaxAttempts"/> of them, about ninety seconds, for a
/// power change, a plan change, a reinstall or a delete, and <see cref="CreateMaxAttempts"/>, about three minutes,
/// for a create. A change that has not happened by then is thrown, so the host retries instead of a worker waiting
/// for ever.
/// </summary>
public static class VultrPolling
{
    /// <summary>
    /// The seconds between two reads of an instance that is changing.
    /// </summary>
    public const int IntervalSeconds = 3;

    /// <summary>
    /// The most times an instance is read again before the wait for a change is given up.
    /// </summary>
    public const int MaxAttempts = 30;

    /// <summary>
    /// The most times a new instance is read again before the wait for it to come up is given up.
    /// </summary>
    public const int CreateMaxAttempts = 60;

    /// <summary>
    /// Gets the pause between two reads of an instance that is changing.
    /// </summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(IntervalSeconds);
}
