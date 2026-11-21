using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// One page of the list of snapshots.
/// </summary>
/// <param name="Snapshots">The snapshots on the page, or <see langword="null"/> when the answer has none.</param>
/// <param name="Meta">The paging information.</param>
internal sealed record VultrSnapshotsWire(
    [property: JsonPropertyName("snapshots")] List<VultrSnapshotWire>? Snapshots,
    [property: JsonPropertyName("meta")] VultrMetaWire? Meta);
