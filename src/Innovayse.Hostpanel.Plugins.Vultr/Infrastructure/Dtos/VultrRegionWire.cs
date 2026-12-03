using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// A region as Vultr describes it in <c>GET /v2/regions</c>; only the members the plugin reads.
/// </summary>
/// <param name="Id">The id of the region, for example <c>ams</c>.</param>
/// <param name="City">The city, for example <c>Amsterdam</c>.</param>
/// <param name="Country">The two letter country code, for example <c>NL</c>.</param>
internal sealed record VultrRegionWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("city")] string? City,
    [property: JsonPropertyName("country")] string? Country);
