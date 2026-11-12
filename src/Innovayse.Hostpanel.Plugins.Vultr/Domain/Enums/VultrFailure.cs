namespace Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

/// <summary>
/// The final answers of Vultr that the plugin turns into an outcome instead of an exception. Every other answer (a rate
/// limit, a server error, any other client error, an answer that is not Vultr's own) leaves the result unknown and is
/// thrown. The values start at 1.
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
}
