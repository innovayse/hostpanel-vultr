namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Configuration;

/// <summary>
/// The names of the query arguments the plugin sends.
/// </summary>
public static class VultrQuery
{
    /// <summary>
    /// The number of items on a page.
    /// </summary>
    public const string PerPage = "per_page";

    /// <summary>
    /// The cursor of the page wanted.
    /// </summary>
    public const string Cursor = "cursor";

    /// <summary>
    /// The filter on the label of an instance.
    /// </summary>
    public const string Label = "label";
}
