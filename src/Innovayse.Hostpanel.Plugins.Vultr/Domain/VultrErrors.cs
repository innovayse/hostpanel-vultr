using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// Decides what an error answer of Vultr means. The decision uses the HTTP status and the <c>status</c> member of the
/// error body only, never the message text: the message can echo what the caller sent (a label, a plan), and a refusal
/// read from such text could be forged by choosing the label. The body must repeat the HTTP status, which is what tells
/// an answer of Vultr from an answer of a proxy in front of it. An answer that is not one of the clear, final refusals
/// below is not classified, and the caller throws, so the host retries.
/// </summary>
public static class VultrErrors
{
    /// <summary>
    /// Decides whether an error answer is one of the clear, final refusals.
    /// </summary>
    /// <param name="httpStatus">The HTTP status of the answer.</param>
    /// <param name="bodyStatus">
    /// The <c>status</c> member of the error body, or <see langword="null"/> when the body has none (for example the
    /// answer of a proxy).
    /// </param>
    /// <returns>
    /// The failure, or <see langword="null"/> when the answer is transient or unknown and the caller must throw.
    /// </returns>
    public static VultrFailure? Classify(HttpStatusCode httpStatus, int? bodyStatus)
    {
        if (bodyStatus != (int)httpStatus)
        {
            return null;
        }

        return httpStatus switch
        {
            HttpStatusCode.NotFound => VultrFailure.NotFound,
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => VultrFailure.AccessDenied,
            _ => null,
        };
    }

    /// <summary>
    /// Turns a failure into the reason the host shows.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The refusal reason.</returns>
    /// <exception cref="VultrApiException">
    /// <paramref name="failure"/> is <see cref="VultrFailure.NotFound"/> or <see cref="VultrFailure.Unfinished"/>: each
    /// is an outcome of its own where it is expected, and anywhere else it is an answer the plugin cannot act on.
    /// </exception>
    public static PanelRefusalReason ToRefusal(VultrFailure failure)
    {
        return failure switch
        {
            VultrFailure.AccessDenied => PanelRefusalReason.AccessDenied,
            _ => throw new VultrApiException(
                VultrApiFailureKind.Unexpected,
                "the platform answered something that is no refusal where a refusal was expected"),
        };
    }

    /// <summary>
    /// Decides why an error answer that is not a clear refusal leaves the outcome unknown.
    /// </summary>
    /// <param name="httpStatus">The HTTP status of the answer.</param>
    /// <returns>
    /// <see cref="VultrApiFailureKind.RateLimited"/> for 429, <see cref="VultrApiFailureKind.ServerError"/> for 500 and
    /// above, otherwise <see cref="VultrApiFailureKind.Unexpected"/>.
    /// </returns>
    public static VultrApiFailureKind KindOf(HttpStatusCode httpStatus)
    {
        return httpStatus switch
        {
            HttpStatusCode.TooManyRequests => VultrApiFailureKind.RateLimited,
            >= HttpStatusCode.InternalServerError => VultrApiFailureKind.ServerError,
            _ => VultrApiFailureKind.Unexpected,
        };
    }
}
