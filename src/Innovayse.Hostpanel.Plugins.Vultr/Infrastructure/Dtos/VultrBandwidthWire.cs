using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// The answer of the bandwidth call of an instance.
/// </summary>
/// <param name="Bandwidth">
/// The traffic of each day, keyed by the day as <c>yyyy-MM-dd</c>, or <see langword="null"/> when the answer has none.
/// </param>
internal sealed record VultrBandwidthWire(
    [property: JsonPropertyName("bandwidth")] Dictionary<string, VultrBandwidthDayWire?>? Bandwidth);
