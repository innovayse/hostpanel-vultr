namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

/// <summary>
/// One plan the fake Vultr offers.
/// </summary>
/// <param name="Id">The id of the plan.</param>
/// <param name="Cpu">The number of virtual processors.</param>
/// <param name="RamMegabytes">The memory in megabytes.</param>
/// <param name="DiskGigabytes">The disk in gigabytes.</param>
/// <param name="Locations">
/// The ids of the regions the plan is offered in, or <see langword="null"/> to leave the member out of the answer.
/// </param>
internal sealed record FakePlan(string Id, int Cpu, int RamMegabytes, int DiskGigabytes, string[]? Locations);
