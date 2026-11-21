using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// One snapshot as the platform describes it.
/// </summary>
/// <param name="Id">The id of the snapshot.</param>
/// <param name="DateCreated">When the snapshot was made, as text.</param>
/// <param name="Description">The description the snapshot was taken with.</param>
/// <param name="Size">The size of the snapshot in bytes.</param>
/// <param name="Status">The status word.</param>
internal sealed record VultrSnapshotWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("date_created")] string? DateCreated,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("size")] long? Size,
    [property: JsonPropertyName("status")] string? Status);
