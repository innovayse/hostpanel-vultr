using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure;

/// <summary>
/// Waits for an instance to reach a state. It reads the instance, then every
/// <see cref="VultrPolling.IntervalSeconds"/> seconds again, at most the given number of times. An instance that has
/// not reached the state after the last read, or that cannot be read, is thrown, because what the change left
/// behind is not known and the host retries the operation, which is safe because every operation is idempotent.
/// </summary>
internal sealed class VultrWaiter
{
    /// <summary>
    /// Reads one instance.
    /// </summary>
    private readonly Func<Guid, CancellationToken, Task<VultrResult<VultrInstance>>> _read;

    /// <summary>
    /// The clock the pauses between two reads are measured on, so a test does not wait.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the waiter.
    /// </summary>
    /// <param name="read">Reads one instance by its id.</param>
    /// <param name="time">The clock the pauses are measured on.</param>
    public VultrWaiter(Func<Guid, CancellationToken, Task<VultrResult<VultrInstance>>> read, TimeProvider time)
    {
        _read = read;
        _time = time;
    }

    /// <summary>
    /// Waits until an instance is in the wanted state.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="operation">The label of the call that started the change, for the exception.</param>
    /// <param name="reached">Tells whether an instance is in the wanted state.</param>
    /// <param name="maxAttempts">The most times the instance is read again before the wait is given up.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The instance as it was when it reached the state.</returns>
    /// <exception cref="VultrApiException">
    /// The instance could not be read, or did not reach the state in time.
    /// </exception>
    public async Task<VultrInstance> WaitForAsync(
        Guid id,
        string operation,
        Func<VultrInstance, bool> reached,
        int maxAttempts,
        CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            var read = await _read(id, ct);
            if (read.Failure is not null)
            {
                throw new VultrApiException(operation, "the instance could not be read while waiting");
            }

            if (reached(read.Value))
            {
                return read.Value;
            }

            if (attempt >= maxAttempts)
            {
                throw new VultrApiException(operation, "the instance did not reach the wanted state in time");
            }

            await Task.Delay(VultrPolling.Interval, _time, ct);
        }
    }

    /// <summary>
    /// Waits until the platform itself answers that an instance does not exist.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="operation">The label of the call that started the deletion, for the exception.</param>
    /// <param name="maxAttempts">The most times the instance is read again before the wait is given up.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the instance is gone.</returns>
    /// <exception cref="VultrApiException">
    /// The instance could not be read, or still exists after the last read.
    /// </exception>
    public async Task WaitUntilGoneAsync(Guid id, string operation, int maxAttempts, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            var read = await _read(id, ct);
            if (read.Failure == VultrFailure.NotFound)
            {
                return;
            }

            if (read.Failure is not null)
            {
                throw new VultrApiException(operation, "the instance could not be read while waiting");
            }

            if (attempt >= maxAttempts)
            {
                throw new VultrApiException(operation, "the instance still exists");
            }

            await Task.Delay(VultrPolling.Interval, _time, ct);
        }
    }
}
