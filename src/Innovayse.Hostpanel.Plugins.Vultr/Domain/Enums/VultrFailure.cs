namespace Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

/// <summary>
/// The final answers of Vultr, and the one unfinished change, that the plugin turns into an outcome instead of an
/// exception. Every other answer (a rate limit, a server error, any other client error, an answer that is not Vultr's
/// own) leaves the result unknown and is thrown. The values start at 1.
/// </summary>
public enum VultrFailure
{
    /// <summary>
    /// The platform has no such resource: it answered HTTP 404 and its error body repeats the status 404.
    /// </summary>
    NotFound = 1,

    /// <summary>
    /// The API key is invalid or may not do this: HTTP 401 or 403 with an error body that repeats the status.
    /// </summary>
    AccessDenied = 2,

    /// <summary>
    /// The platform accepted a power change, a plan change or a delete, and had not shown the change when the bounded
    /// wait ended. It is not a refusal and not an unknown outcome: the host repeats the same call, which finds the
    /// state the platform has reached by then.
    /// </summary>
    Unfinished = 3,
}
