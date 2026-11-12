using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// A plan as Vultr describes it; only the members the plugin reads.
/// </summary>
/// <param name="Id">The id of the plan.</param>
/// <param name="VcpuCount">The number of virtual processors.</param>
/// <param name="Ram">The memory in megabytes.</param>
/// <param name="Disk">The disk in gigabytes.</param>
/// <param name="Locations">
/// The ids of the regions the plan is offered in, or <see langword="null"/> when the answer has none.
/// </param>
internal sealed record VultrPlanWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("vcpu_count")] int? VcpuCount,
    [property: JsonPropertyName("ram")] long? Ram,
    [property: JsonPropertyName("disk")] long? Disk,
    [property: JsonPropertyName("locations")] List<string>? Locations);
