namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

/// <summary>
/// One snapshot the fake Vultr holds. A snapshot the fake takes starts as <c>pending</c>; a test finishes it by setting
/// <see cref="Status"/>.
/// </summary>
internal sealed class FakeSnapshot
{
    /// <summary>
    /// Gets or sets the id.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the description the snapshot was taken with.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the <c>status</c> word.
    /// </summary>
    public string Status { get; set; } = "pending";

    /// <summary>
    /// Gets or sets the <c>date_created</c> text.
    /// </summary>
    public string DateCreated { get; set; } = "2026-11-11T09:00:00+00:00";

    /// <summary>
    /// Gets or sets the size in bytes.
    /// </summary>
    public long Size { get; set; } = 2048;
}
