using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// The paging information that comes with a list.
/// </summary>
/// <param name="Total">How many items the whole list holds.</param>
/// <param name="Links">The links to the neighbouring pages.</param>
internal sealed record VultrMetaWire(
    [property: JsonPropertyName("total")] int? Total,
    [property: JsonPropertyName("links")] VultrLinksWire? Links);
