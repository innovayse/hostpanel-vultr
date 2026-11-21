using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Application;

/// <summary>
/// The promises of <see cref="IVirtualServerPlugin"/> that the compiler cannot see, checked with the SDK's own
/// <see cref="VirtualServerContract"/> against the fake Vultr.
/// </summary>
public sealed class VultrContractTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A repeated create creates one instance and answers the same reference every time.
    /// </summary>
    [Fact]
    public async Task Create_Repeated_CreatesOnceAndKeepsTheReference()
    {
        var first = await VirtualServerContract.AssertCreateIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.Create(),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, "instances"));
        Assert.Single(Harness.Cloud.Instances);
        Assert.Equal(ProviderHarness.Reference(Harness.Cloud.Find("web-0142")!), first.Value!.ProvisioningRef);
    }

    /// <summary>
    /// A create whose generated password was lost is answered AlreadyApplied with PasswordUnknown and no password.
    /// </summary>
    [Fact]
    public async Task Create_ForAnInstanceWhosePasswordWasLost_ReportsPasswordUnknown()
    {
        Harness.Cloud.AddInstance("web-0142", serviceId: 42);

        var instance = await VirtualServerContract.AssertLostPasswordIsReportedAsync(
            Harness.Provider,
            ProviderHarness.Create(),
            CancellationToken.None);

        Assert.Null(instance.GeneratedPassword);
    }

    /// <summary>
    /// A repeated start starts once.
    /// </summary>
    [Fact]
    public async Task Start_Repeated_StartsOnce()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");

        var first = await VirtualServerContract.AssertStartIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.On(instance),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/start"));
    }

    /// <summary>
    /// A repeated stop halts once.
    /// </summary>
    [Fact]
    public async Task Stop_Repeated_HaltsOnce()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var first = await VirtualServerContract.AssertStopIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.On(instance),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/halt"));
    }

    /// <summary>
    /// A repeated suspend tags and halts once.
    /// </summary>
    [Fact]
    public async Task Suspend_Repeated_SuspendsOnce()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var first = await VirtualServerContract.AssertSuspendIsIdempotentAsync(
            Harness.Provider,
            new PanelSuspendContext(
                ProviderHarness.Server(),
                ProviderHarness.Service(instance.Id.ToString("D")),
                "overdue"),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.True(await Harness.IsMarkedAsync(instance, VultrMark.Suspended));
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/halt"));
    }

    /// <summary>
    /// A repeated unsuspend lifts the suspension once.
    /// </summary>
    [Fact]
    public async Task Unsuspend_Repeated_UnsuspendsOnce()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        await Harness.MarkAsync(instance, VultrMark.Suspended);

        var first = await VirtualServerContract.AssertUnsuspendIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.On(instance),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.False(await Harness.IsMarkedAsync(instance, VultrMark.Suspended));
    }

    /// <summary>
    /// A repeated terminate deletes once and then answers that the instance is already gone.
    /// </summary>
    [Fact]
    public async Task Terminate_Repeated_DeletesOnce()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var first = await VirtualServerContract.AssertTerminateIsIdempotentAsync(
            Harness.Provider,
            new PanelTerminateContext(
                ProviderHarness.Server(),
                ProviderHarness.Service(instance.Id.ToString("D")),
                "cancelled"),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Empty(Harness.Cloud.Instances);
    }

    /// <summary>
    /// A repeated plan change moves the instance once.
    /// </summary>
    [Fact]
    public async Task ChangePlan_Repeated_MovesOnce()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var first = await VirtualServerContract.AssertChangePlanIsIdempotentAsync(
            Harness.Provider,
            new PanelChangePackageContext(
                ProviderHarness.Server(),
                ProviderHarness.Service(instance.Id.ToString("D")),
                new PanelPackage("vc2-2c-4gb")),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal("vc2-2c-4gb", instance.Plan);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Patch, $"instances/{instance.Id}"));
    }

    /// <summary>
    /// Every operation answers NotFound for an instance the platform does not hold, and the terminate answers
    /// AlreadyApplied.
    /// </summary>
    [Fact]
    public async Task UnknownServer_IsNotFound()
    {
        await VirtualServerContract.AssertUnknownServerIsNotFoundAsync(
            Harness.Provider,
            ProviderHarness.OnUnknown(),
            new PanelPackage("vc2-2c-4gb"),
            "215",
            CancellationToken.None);

        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "instances"));
        Assert.Empty(Harness.Cloud.Instances);
    }

    /// <summary>
    /// The plan and image lists are well formed: no entry without an id or a name, none twice.
    /// </summary>
    [Fact]
    public async Task Catalogue_IsWellFormed()
    {
        await VirtualServerContract.AssertCatalogIsWellFormedAsync(
            Harness.Provider,
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);
    }

    /// <summary>
    /// A suspended server is not started.
    /// </summary>
    [Fact]
    public async Task Start_SuspendedServer_IsRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        await Harness.MarkAsync(instance, VultrMark.Suspended);

        await VirtualServerContract.AssertSuspendedServerIsNotStartedAsync(
            Harness.Provider,
            ProviderHarness.On(instance),
            CancellationToken.None);

        Assert.Equal("stopped", instance.Power);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/start"));
    }

    /// <summary>
    /// The usage answers a value, and the console, which the platform has no call for, answers NotSupported.
    /// </summary>
    [Fact]
    public async Task Reads_OfAKnownServer_AnswerValuesOrNotSupported()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        await VirtualServerContract.AssertReadsAnswerValuesAsync(
            Harness.Provider,
            ProviderHarness.On(instance),
            CancellationToken.None);
    }

    /// <summary>
    /// The listing, followed page by page, returns every instance exactly once.
    /// </summary>
    [Fact]
    public async Task ListServers_FollowedToTheEnd_ReturnsEveryInstanceOnce()
    {
        const int total = 120;
        for (var index = 0; index < total; index++)
        {
            Harness.Cloud.AddInstance($"srv-{index}");
        }

        var all = await VirtualServerContract.AssertListServersIsCompleteAsync(
            Harness.Provider,
            ProviderHarness.Server(),
            5,
            CancellationToken.None);

        Assert.Equal(total, all.Count);
    }

    /// <summary>
    /// The connection test answers an outcome instead of throwing, whatever the platform does.
    /// </summary>
    [Fact]
    public async Task TestConnection_AnswersInsteadOfThrowing()
    {
        var connected = await VirtualServerContract.AssertTestConnectionAnswersAsync(
            Harness.Provider,
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);
        var refused = await VirtualServerContract.AssertTestConnectionAnswersAsync(
            Harness.Provider,
            new PanelTestConnectionContext(ProviderHarness.Server("wrong-key")),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, connected.Outcome);
        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, refused.Outcome);
    }
}
