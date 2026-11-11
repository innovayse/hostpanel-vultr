using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// An instance as Vultr describes it; only the members the plugin reads.
/// </summary>
/// <param name="Id">The UUID of the instance.</param>
/// <param name="Label">The label.</param>
/// <param name="Status">The status word.</param>
/// <param name="PowerStatus">The power status word.</param>
/// <param name="ServerStatus">The server status word.</param>
/// <param name="Plan">The id of the plan.</param>
/// <param name="OsId">The id of the installed operating system.</param>
/// <param name="Region">The id of the region.</param>
/// <param name="Tags">The tags, or <see langword="null"/> when the answer has none.</param>
/// <param name="MainIp">The primary IPv4 address; <c>0.0.0.0</c> until one is assigned.</param>
/// <param name="V6MainIp">The primary IPv6 address; empty when there is none.</param>
/// <param name="Ram">The memory of the plan in megabytes.</param>
/// <param name="Disk">The disk of the plan in gigabytes.</param>
/// <param name="AllowedBandwidth">The traffic the plan allows in a month, in gigabytes.</param>
/// <param name="DefaultPassword">
/// The generated root password; present in the answer of a create or a reinstall only.
/// </param>
internal sealed record VultrInstanceWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("label")] string? Label,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("power_status")] string? PowerStatus,
    [property: JsonPropertyName("server_status")] string? ServerStatus,
    [property: JsonPropertyName("plan")] string? Plan,
    [property: JsonPropertyName("os_id")] int? OsId,
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("tags")] List<string>? Tags,
    [property: JsonPropertyName("main_ip")] string? MainIp,
    [property: JsonPropertyName("v6_main_ip")] string? V6MainIp,
    [property: JsonPropertyName("ram")] long? Ram,
    [property: JsonPropertyName("disk")] long? Disk,
    [property: JsonPropertyName("allowed_bandwidth")] long? AllowedBandwidth,
    [property: JsonPropertyName("default_password")] string? DefaultPassword);
