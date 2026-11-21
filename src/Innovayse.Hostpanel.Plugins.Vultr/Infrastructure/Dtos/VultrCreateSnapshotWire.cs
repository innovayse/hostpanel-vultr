using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// The body of a call that takes a snapshot of an instance.
/// </summary>
/// <param name="InstanceId">The id of the instance.</param>
/// <param name="Description">The description the snapshot is taken with.</param>
internal sealed record VultrCreateSnapshotWire(
    [property: JsonPropertyName("instance_id")] string InstanceId,
    [property: JsonPropertyName("description")] string Description);
