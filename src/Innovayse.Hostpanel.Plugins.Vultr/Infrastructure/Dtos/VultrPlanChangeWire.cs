using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// The body of a call that moves an instance to another plan.
/// </summary>
/// <param name="Plan">The id of the plan.</param>
internal sealed record VultrPlanChangeWire([property: JsonPropertyName("plan")] string Plan);
