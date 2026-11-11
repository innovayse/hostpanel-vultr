using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// The links of a page of a list.
/// </summary>
/// <param name="Next">The cursor of the next page, empty or <see langword="null"/> on the last page.</param>
internal sealed record VultrLinksWire([property: JsonPropertyName("next")] string? Next);
