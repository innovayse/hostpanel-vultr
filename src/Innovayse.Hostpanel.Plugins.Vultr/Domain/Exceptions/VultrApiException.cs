using System.Net;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;

/// <summary>
/// An answer or a state of Vultr that leaves the outcome of an operation unknown: a rate limit, a server error,
/// any client error that is not a clear refusal, an answer that is not the platform's JSON, an answer that is too
/// large or too slow, a state change that did not happen in time, or an instance in the middle of another change.
/// The host treats the operation as unfinished and retries it. The message names the operation, the HTTP status
/// and a short problem, and nothing else: no response body, no address, no key and no name.
/// </summary>
public sealed class VultrApiException : Exception
{
    /// <summary>
    /// Initializes the exception for a problem that has no single HTTP status.
    /// </summary>
    /// <param name="problem">What was wrong, in words that carry no platform text and no caller value.</param>
    public VultrApiException(string problem)
        : base($"Vultr: {problem}.")
    {
    }

    /// <summary>
    /// Initializes the exception for a problem with one call that has no single HTTP status.
    /// </summary>
    /// <param name="operation">The label of the call, for example <c>get instance</c>.</param>
    /// <param name="problem">What was wrong, in words that carry no platform text and no caller value.</param>
    public VultrApiException(string operation, string problem)
        : base($"Vultr {operation}: {problem}.")
    {
    }

    /// <summary>
    /// Initializes the exception for an answer of the platform.
    /// </summary>
    /// <param name="operation">The label of the call, for example <c>get instance</c>.</param>
    /// <param name="httpStatus">The HTTP status the platform answered.</param>
    /// <param name="problem">
    /// What was wrong with the answer, in words that carry no platform text and no caller value.
    /// </param>
    public VultrApiException(string operation, HttpStatusCode httpStatus, string problem)
        : base($"Vultr {operation} failed with HTTP {(int)httpStatus}: {problem}.")
    {
    }
}
