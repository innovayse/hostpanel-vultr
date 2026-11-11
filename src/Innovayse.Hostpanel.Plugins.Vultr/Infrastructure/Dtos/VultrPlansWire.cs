using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// One page of the list of plans.
/// </summary>
/// <param name="Plans">The plans on the page, or <see langword="null"/> when the answer has none.</param>
/// <param name="Meta">The paging information.</param>
internal sealed record VultrPlansWire(
    [property: JsonPropertyName("plans")] List<VultrPlanWire>? Plans,
    [property: JsonPropertyName("meta")] VultrMetaWire? Meta);
