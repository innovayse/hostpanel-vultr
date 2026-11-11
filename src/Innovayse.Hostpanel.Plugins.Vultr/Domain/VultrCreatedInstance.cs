namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// An instance Vultr created and brought up, with the root password it generated.
/// </summary>
/// <param name="Instance">The instance as it was when it came up.</param>
/// <param name="RootPassword">The generated root password; a secret that prints masked.</param>
public sealed record VultrCreatedInstance(VultrInstance Instance, VultrRootPassword RootPassword);
