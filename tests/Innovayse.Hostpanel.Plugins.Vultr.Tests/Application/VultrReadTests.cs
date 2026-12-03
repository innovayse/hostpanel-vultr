using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Application;

/// <summary>
/// The reads: usage, console, the plan and image lists, the instance listing and the connection test.
/// </summary>
public sealed class VultrReadTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// The usage reports the power state, the outbound traffic of the current month, the memory and disk of the plan and
    /// the traffic the plan allows, in bytes, stamped with the clock, and reports nothing the platform does not give.
    /// The days of other months are not added.
    /// </summary>
    [Fact]
    public async Task Usage_KnownInstance_ReportsWhatThePlatformGives()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        instance.OutgoingBytesByDay["2026-10-31"] = 900;
        instance.OutgoingBytesByDay["2026-11-01"] = 1_000;
        instance.OutgoingBytesByDay["2026-11-10"] = 2_500;

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(instance), CancellationToken.None);

        var usage = result.Value!;
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(VirtualServerPowerState.Running, usage.State);
        Assert.Equal(1024L * 1024 * 1024, usage.MemoryLimitBytes);
        Assert.Equal(25L * 1024 * 1024 * 1024, usage.DiskLimitBytes);
        Assert.Equal(1000L * 1024 * 1024 * 1024, usage.BandwidthLimitBytes);
        Assert.Null(usage.CpuPercent);
        Assert.Null(usage.MemoryUsedBytes);
        Assert.Null(usage.DiskUsedBytes);
        Assert.Equal(3_500L, usage.BandwidthUsedBytes);
        Assert.Equal(ProviderHarness.Now, usage.ReadAt);
    }

    /// <summary>
    /// An instance with no traffic reported has used none.
    /// </summary>
    [Fact]
    public async Task Usage_NoTrafficReported_ReportsZeroBytesUsed()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(0L, result.Value!.BandwidthUsedBytes);
    }

    /// <summary>
    /// The usage of a suspended instance shows it as suspended.
    /// </summary>
    [Fact]
    public async Task Usage_SuspendedInstance_ShowsSuspended()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        await Harness.MarkAsync(instance, VultrMark.Suspended);

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(VirtualServerPowerState.Suspended, result.Value!.State);
    }

    /// <summary>
    /// A refused read of the bandwidth leaves the traffic figure out and does not fail the usage: the power state and
    /// the figures of the plan are still reported.
    /// </summary>
    [Fact]
    public async Task Usage_BandwidthRefused_ReportsNoTrafficInsteadOfFailing()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        instance.OutgoingBytesByDay["2026-11-10"] = 2_500;
        Harness.Cloud.Override = request => request.Path.EndsWith("/bandwidth", StringComparison.Ordinal)
            ? FakeVultr.Error(HttpStatusCode.NotFound)
            : null;

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(instance), CancellationToken.None);

        var usage = result.Value!;
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(VirtualServerPowerState.Running, usage.State);
        Assert.Equal(1024L * 1024 * 1024, usage.MemoryLimitBytes);
        Assert.Null(usage.BandwidthUsedBytes);
    }

    /// <summary>
    /// The usage of an instance the platform does not hold is NotFound.
    /// </summary>
    [Fact]
    public async Task Usage_UnknownInstance_IsNotFound()
    {
        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.OnUnknown(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// The platform has no console call, so a known instance answers NotSupported and an unknown one NotFound.
    /// </summary>
    [Fact]
    public async Task Console_KnownAndUnknownInstance_AreNotSupportedAndNotFound()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var known = await Harness.Provider.CreateConsoleSessionAsync(
            ProviderHarness.On(instance),
            CancellationToken.None);
        var unknown = await Harness.Provider.CreateConsoleSessionAsync(
            ProviderHarness.OnUnknown(),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, known.Outcome);
        Assert.Equal(PanelOperationOutcome.NotFound, unknown.Outcome);
    }

    /// <summary>
    /// The images are the installable systems, once each, with the system id as the image id; entries that need more
    /// than an id are left out.
    /// </summary>
    [Fact]
    public async Task ListImages_ListsTheInstallableSystemsOnceEach()
    {
        var result = await Harness.Provider.ListImagesAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(
            new[]
            {
                new VirtualServerImage("215", "Ubuntu 24.04 LTS x64"),
                new VirtualServerImage("477", "Debian 12 x64"),
            },
            result.Value!);
    }

    /// <summary>
    /// The plans are the ones the region of the settings offers, once each, with their size in bytes.
    /// </summary>
    [Fact]
    public async Task ListPlans_ListsThePlansOfTheRegionOnceEach()
    {
        var result = await Harness.Provider.ListPlansAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(
            new[] { "vc2-1c-1gb", "vc2-2c-4gb", "vc2-4c-8gb" },
            result.Value!.Select(plan => plan.Name).ToArray());
        var second = result.Value!.Single(plan => plan.Name == "vc2-2c-4gb");
        Assert.Equal(2, second.CpuCores);
        Assert.Equal(4096L * 1024 * 1024, second.MemoryBytes);
        Assert.Equal(80L * 1024 * 1024 * 1024, second.DiskBytes);
    }

    /// <summary>
    /// A plan offered in another region is listed when the settings name that region.
    /// </summary>
    [Fact]
    public async Task ListPlans_OtherRegion_ListsThePlansOfThatRegion()
    {
        var harness = new ProviderHarness("fra");

        var result = await harness.Provider.ListPlansAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Contains(result.Value!, plan => plan.Name == "vc2-1c-512mb");
    }

    /// <summary>
    /// The locations are the regions of the platform once each, named by city and upper cased country code, with the
    /// plans that name the region; a region without a city is left out and one no plan names has no plan.
    /// </summary>
    [Fact]
    public async Task ListLocations_ListsTheRegionsWithThePlansTheyOffer()
    {
        var result = await Harness.Provider.ListLocationsAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(new[] { "ewr", "fra", "sgp" }, result.Value!.Select(location => location.Id).ToArray());
        var frankfurt = result.Value!.Single(location => location.Id == "fra");
        Assert.Equal("Frankfurt, DE", frankfurt.Name);
        Assert.Equal("DE", frankfurt.CountryCode);
        Assert.Equal("Frankfurt", frankfurt.City);
        Assert.Contains("vc2-1c-512mb", frankfurt.AvailablePlans!);
        Assert.Equal(
            new[] { "vc2-1c-1gb", "vc2-2c-4gb", "vc2-4c-8gb" },
            result.Value!.Single(location => location.Id == "ewr").AvailablePlans!.ToArray());
        Assert.Empty(result.Value!.Single(location => location.Id == "sgp").AvailablePlans!);
    }

    /// <summary>
    /// The location catalogue meets the SDK's contract when the plan list of the settings names every plan a location
    /// offers.
    /// </summary>
    [Fact]
    public async Task ListLocations_IsAWellFormedCatalogue()
    {
        var harness = new ProviderHarness("fra");

        await VirtualServerContract.AssertLocationsAreWellFormedAsync(
            harness.Provider,
            new VirtualServerCatalogContext(ProviderHarness.Server()));
    }

    /// <summary>
    /// The locations are read with GET only, from the regions and the plans, each list once.
    /// </summary>
    [Fact]
    public async Task ListLocations_ReadsTheRegionsAndThePlans()
    {
        await Harness.Provider.ListLocationsAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Single(Harness.Cloud.Requests, request => request.Path.EndsWith("/regions", StringComparison.Ordinal));
        Assert.Single(Harness.Cloud.Requests, request => request.Path.EndsWith("/plans", StringComparison.Ordinal));
        Assert.All(Harness.Cloud.Requests, request => Assert.Equal(HttpMethod.Get, request.Method));
    }

    /// <summary>
    /// Lists that span several pages are read to the end by following the platform's cursors.
    /// </summary>
    [Fact]
    public async Task Lists_SpanningSeveralPages_AreReadToTheEnd()
    {
        Harness.Cloud.PageLimit = 2;
        var catalogue = new VirtualServerCatalogContext(ProviderHarness.Server());

        var plans = await Harness.Provider.ListPlansAsync(catalogue, CancellationToken.None);
        var images = await Harness.Provider.ListImagesAsync(catalogue, CancellationToken.None);

        Assert.Equal(3, plans.Value!.Count);
        Assert.Equal(2, images.Value!.Count);
        Assert.Contains(Harness.Cloud.Requests, request => request.Query.ContainsKey("cursor"));
    }

    /// <summary>
    /// Without a usable region setting the plans cannot be listed, and nothing is sent.
    /// </summary>
    /// <param name="region">The value of the setting, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Not A Region")]
    public async Task ListPlans_RegionSettingUnusable_IsRefusedWithOtherAndSendsNothing(string? region)
    {
        var harness = new ProviderHarness(region);

        var result = await harness.Provider.ListPlansAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Cloud.Requests);
    }

    /// <summary>
    /// A page of the listing names the instances by reference, label, plan and state, and hands on the platform's
    /// cursor.
    /// </summary>
    [Fact]
    public async Task ListServers_FirstPage_ListsInstancesWithTheCursorOfTheNext()
    {
        var first = Harness.Cloud.AddInstance("web-0142");
        await Harness.MarkAsync(Harness.Cloud.AddInstance("web-0143", "stopped"), VultrMark.Suspended);
        Harness.Cloud.PageLimit = 1;

        var server = ProviderHarness.Server();
        var page = await Harness.Provider.ListServersAsync(
            new PanelListAccountsContext(server, null),
            CancellationToken.None);
        var next = await Harness.Provider.ListServersAsync(
            new PanelListAccountsContext(server, page.NextCursor),
            CancellationToken.None);

        var firstAccount = Assert.Single(page.Accounts);
        var secondAccount = Assert.Single(next.Accounts);
        Assert.Equal(
            new PanelAccount(
                ProviderHarness.Reference(first),
                "web-0142",
                PanelAccountStatus.Active,
                "vc2-1c-1gb",
                null),
            firstAccount);
        Assert.Equal("web-0143", secondAccount.Domain);
        Assert.Equal(PanelAccountStatus.Suspended, secondAccount.Status);
        Assert.Equal("cur1", page.NextCursor);
        Assert.Null(next.NextCursor);
    }

    /// <summary>
    /// A cursor that cannot be one this plugin handed out is refused with Other, as an outcome, before any request is
    /// sent: the result is not unknown, so nothing is thrown.
    /// </summary>
    /// <param name="cursor">The cursor.</param>
    [Theory]
    [InlineData("")]
    [InlineData("a&per_page=500")]
    [InlineData("../instances")]
    public async Task ListServers_CursorThatCannotBeOurs_IsRefusedWithOtherAndSendsNothing(string cursor)
    {
        var result = await Harness.Provider.ListServersAsync(
            new PanelListAccountsContext(ProviderHarness.Server(), cursor),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A reachable platform with a good key connects, and reports the number of instances and no version.
    /// </summary>
    [Fact]
    public async Task TestConnection_GoodKey_ConnectsWithTheNumberOfInstances()
    {
        Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.AddInstance("web-0143");

        var result = await Harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Equal(2, result.AccountCount);
        Assert.Null(result.Version);
    }

    /// <summary>
    /// A key the platform refuses is an authentication failure.
    /// </summary>
    [Fact]
    public async Task TestConnection_RefusedKey_IsAuthenticationFailed()
    {
        var result = await Harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server("wrong-key")),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
    }

    /// <summary>
    /// A platform that cannot be reached, drops the connection in the middle of the answer, answers a rate limit or a
    /// server error, answers something that is not its JSON, or sends a redirect is unreachable, and the test never
    /// throws.
    /// </summary>
    /// <param name="mode">How the platform misbehaves.</param>
    [Theory]
    [InlineData("refused")]
    [InlineData("io")]
    [InlineData("broken body")]
    [InlineData("rate limit")]
    [InlineData("error")]
    [InlineData("garbage")]
    [InlineData("redirect")]
    public async Task TestConnection_PlatformMisbehaves_IsUnreachable(string mode)
    {
        Harness.Cloud.Override = _ => mode switch
        {
            "refused" => throw new HttpRequestException("connection refused by api.vultr.com:443"),
            "io" => throw new HttpIOException(HttpRequestError.ResponseEnded, "reset by api.vultr.com:443"),
            "broken body" => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new GeneratedContent(GeneratedBody.Breaks),
            },
            "rate limit" => FakeVultr.Error(HttpStatusCode.TooManyRequests),
            "error" => FakeVultr.Error(HttpStatusCode.InternalServerError),
            "redirect" => new HttpResponseMessage(HttpStatusCode.Found),
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>") },
        };

        var result = await Harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>
    /// A platform that does not answer within the deadline is unreachable, and the test never throws: the deadline runs
    /// on the clock of the plugin, so the test moves the clock instead of waiting.
    /// </summary>
    [Fact]
    public async Task TestConnection_PlatformThatNeverAnswers_IsUnreachableAtTheDeadline()
    {
        Harness.Cloud.Stalled = true;
        var call = Harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Harness.Clock.Advance(TimeSpan.FromSeconds(30));
        var result = await call;

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>
    /// A caller who cancels the test gets the cancellation, not an unreachable answer.
    /// </summary>
    [Fact]
    public async Task TestConnection_Cancelled_PropagatesTheCancellation()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Harness.Provider.TestServerConnectionAsync(
                new PanelTestConnectionContext(ProviderHarness.Server()),
                cancelled.Token));
    }

    /// <summary>
    /// A server saved without SSL, or without a key, is not configured, and nothing is sent.
    /// </summary>
    /// <param name="useSsl">The SSL setting of the server.</param>
    /// <param name="key">The key of the server, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(false, FakeVultr.Key)]
    [InlineData(true, null)]
    [InlineData(true, "key with space")]
    public async Task TestConnection_ServerThatCannotBeCalled_IsNotConfigured(bool useSsl, string? key)
    {
        var result = await Harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server(key, useSsl)),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
        Assert.Empty(Harness.Cloud.Requests);
        Assert.Equal(0, Harness.Transport.ClientsCreated);
    }
}
