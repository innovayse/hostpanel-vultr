using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// The body of a call that restores an instance from a snapshot.
/// </summary>
/// <param name="SnapshotId">The id of the snapshot.</param>
internal sealed record VultrRestoreWire([property: JsonPropertyName("snapshot_id")] string SnapshotId);
