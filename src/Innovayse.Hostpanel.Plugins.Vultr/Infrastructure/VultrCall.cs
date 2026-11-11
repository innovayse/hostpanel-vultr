namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure;

/// <summary>
/// One call to the API, described before it is sent.
/// </summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Operation">
/// The label of the call, one of <c>VultrOperations</c>, used in log lines and exception messages.
/// </param>
/// <param name="Path">The path below the version segment.</param>
/// <param name="Query">The query arguments in clear text.</param>
/// <param name="Body">The object sent as the JSON body, or <see langword="null"/> for none.</param>
internal sealed record VultrCall(
    HttpMethod Method,
    string Operation,
    string Path,
    IReadOnlyList<KeyValuePair<string, string>> Query,
    object? Body)
{
    /// <summary>
    /// Describes a read.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="query">The query arguments.</param>
    /// <returns>The call.</returns>
    public static VultrCall Get(string operation, string path, IReadOnlyList<KeyValuePair<string, string>> query)
    {
        return new VultrCall(HttpMethod.Get, operation, path, query, null);
    }

    /// <summary>
    /// Describes a call that starts something.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="body">The JSON body, or <see langword="null"/> for none.</param>
    /// <returns>The call.</returns>
    public static VultrCall Post(string operation, string path, object? body)
    {
        return new VultrCall(HttpMethod.Post, operation, path, [], body);
    }

    /// <summary>
    /// Describes a call that changes members of something.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="body">The JSON body.</param>
    /// <returns>The call.</returns>
    public static VultrCall Patch(string operation, string path, object body)
    {
        return new VultrCall(HttpMethod.Patch, operation, path, [], body);
    }

    /// <summary>
    /// Describes a call that deletes something.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <returns>The call.</returns>
    public static VultrCall Delete(string operation, string path)
    {
        return new VultrCall(HttpMethod.Delete, operation, path, [], null);
    }
}
