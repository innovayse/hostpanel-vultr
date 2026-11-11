using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Vultr.Application;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Application;

/// <summary>
/// What happens when the outcome is unknown: the operations throw so the host retries, a cancellation passes
/// through, an invalid key is a refusal, a server that cannot be called is not called, and no secret is in what is
/// thrown, returned or logged.
/// </summary>
public sealed class VultrFailureTests
{
    /// <summary>
    /// A message that echoes caller text; a plugin that read it could be made to refuse or to accept by
    /// choosing a label.
    /// </summary>
    private const string EchoedMessage = "label web-0142 is already used, plan not found, account limit reached";

    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds every operation that acts on an existing instance, each as a call the test can run.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="ct">The token every call is given.</param>
    /// <returns>The operations by name.</returns>
    private (string Name, Func<Task> Call)[] Operations(FakeInstance instance, CancellationToken ct)
    {
        var context = ProviderHarness.On(instance);
        var catalogue = new VirtualServerCatalogContext(context.Server);
        return
        [
            ("create", () => Harness.Provider.CreateServerAsync(ProviderHarness.Create("web-0999"), ct)),
            ("start", () => Harness.Provider.StartServerAsync(context, ct)),
            ("stop", () => Harness.Provider.StopServerAsync(context, ct)),
            ("reboot", () => Harness.Provider.RebootServerAsync(context, ct)),
            (
                "suspend",
                () => Harness.Provider.SuspendServerAsync(
                    new PanelSuspendContext(context.Server, context.Service, "x"),
                    ct)),
            ("unsuspend", () => Harness.Provider.UnsuspendServerAsync(context, ct)),
            (
                "terminate",
                () => Harness.Provider.TerminateServerAsync(
                    new PanelTerminateContext(context.Server, context.Service, "x"),
                    ct)),
            (
                "rebuild",
                () => Harness.Provider.RebuildServerAsync(
                    new VirtualServerRebuildContext(context.Server, context.Service, "477", "x"),
                    ct)),
            (
                "change plan",
                () => Harness.Provider.ChangePlanAsync(
                    new PanelChangePackageContext(context.Server, context.Service, new PanelPackage("vc2-2c-4gb")),
                    ct)),
            (
                "reset password",
                () => Harness.Provider.ResetRootPasswordAsync(
                    new PanelChangePasswordContext(context.Server, context.Service, "x"),
                    ct)),
            ("console", () => Harness.Provider.CreateConsoleSessionAsync(context, ct)),
            ("usage", () => Harness.Provider.GetServerUsageAsync(context, ct)),
            ("plans", () => Harness.Provider.ListPlansAsync(catalogue, ct)),
            ("images", () => Harness.Provider.ListImagesAsync(catalogue, ct)),
            (
                "list servers",
                () => Harness.Provider.ListServersAsync(new PanelListAccountsContext(context.Server, null), ct)),
        ];
    }

    /// <summary>
    /// Builds a provider that talks to the given platform with the region set.
    /// </summary>
    /// <param name="platform">The platform.</param>
    /// <returns>The provider.</returns>
    private VultrProvisioningProvider ProviderOn(HttpMessageHandler platform)
    {
        var settings = new Dictionary<string, string?> { ["integration:vultr:region"] = ProviderHarness.Region };
        return new VultrProvisioningProvider(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
            Harness.Log,
            new FakePanelTransport(platform),
            Harness.Clock);
    }

    /// <summary>
    /// Transient and unknown answers leave the outcome unknown for every operation: each throws instead of
    /// answering, and what it throws names neither the label nor the key.
    /// </summary>
    /// <param name="status">The HTTP status, repeated in the body as the platform does.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    public async Task EveryOperation_TransientOrUnknownAnswer_Throws(HttpStatusCode status)
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = _ => FakeVultr.Error(status, EchoedMessage);

        foreach (var (name, call) in Operations(instance, CancellationToken.None))
        {
            var thrown = await Assert.ThrowsAsync<VultrApiException>(call);
            Assert.Contains($"HTTP {(int)status}", thrown.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("web-0142", thrown.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(FakeVultr.Key, thrown.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("account limit", thrown.Message, StringComparison.Ordinal);
            Assert.True(thrown.Message.Length > 0, name);
        }
    }

    /// <summary>
    /// A message that echoes what the caller sent is never read: a limit or an unknown plan named in the text of an
    /// unrelated error changes nothing.
    /// </summary>
    [Fact]
    public async Task EchoedCallerText_IsNeverReadAsARefusal()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post
            ? FakeVultr.Error(HttpStatusCode.BadRequest, EchoedMessage)
            : null;

        await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create("web-0999"), CancellationToken.None));
        await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.RebootServerAsync(ProviderHarness.On(instance), CancellationToken.None));
    }

    /// <summary>
    /// A key the platform rejects is a refusal with AccessDenied, whatever the operation, and nothing is changed.
    /// </summary>
    [Fact]
    public async Task Operations_RejectedKey_AreRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.AcceptedKey = "another-key";
        var context = ProviderHarness.On(instance);
        var catalogue = new VirtualServerCatalogContext(context.Server);

        var answers = new[]
        {
            (await Harness.Provider.CreateServerAsync(
                ProviderHarness.Create("web-0999"),
                CancellationToken.None)).Reason,
            (await Harness.Provider.StopServerAsync(context, CancellationToken.None)).Reason,
            (await Harness.Provider.RebootServerAsync(context, CancellationToken.None)).Reason,
            (await Harness.Provider.TerminateServerAsync(
                new PanelTerminateContext(context.Server, context.Service, "x"),
                CancellationToken.None)).Reason,
            (await Harness.Provider.ListPlansAsync(catalogue, CancellationToken.None)).Reason,
            (await Harness.Provider.ListImagesAsync(catalogue, CancellationToken.None)).Reason,
            (await Harness.Provider.GetServerUsageAsync(context, CancellationToken.None)).Reason,
            (await Harness.Provider.ListServersAsync(
                new PanelListAccountsContext(context.Server, null),
                CancellationToken.None)).Reason,
        };

        Assert.All(answers, reason => Assert.Equal(PanelRefusalReason.AccessDenied, reason));
        Assert.Single(Harness.Cloud.Instances);
        Assert.Equal("running", instance.Power);
        Assert.DoesNotContain(
            Harness.Cloud.Requests,
            request => request.Method == HttpMethod.Post || request.Method == HttpMethod.Patch);
    }

    /// <summary>
    /// A refusal is logged once as a warning, with the label of the call and the HTTP status, and with nothing the
    /// platform or the caller said.
    /// </summary>
    [Fact]
    public async Task RefusedKey_LogsOneWarningWithTheCallAndTheStatus()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = _ => FakeVultr.Error(HttpStatusCode.Unauthorized, EchoedMessage);

        await Harness.Provider.StopServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        var warning = Assert.Single(Harness.Log.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal("Vultr get instance was refused (HTTP 401).", warning.Text);
    }

    /// <summary>
    /// The not found answer of the platform for a delete is logged as a warning with the call and the status.
    /// </summary>
    [Fact]
    public async Task Terminate_InstanceTheCloudDoesNotHold_LogsOneWarningWithTheCallAndTheStatus()
    {
        await Harness.Provider.TerminateServerAsync(
            new PanelTerminateContext(
                ProviderHarness.Server(),
                ProviderHarness.Service("00000000-0000-4000-8000-999999999999"),
                "x"),
            CancellationToken.None);

        var warning = Assert.Single(Harness.Log.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal("Vultr delete instance was refused (HTTP 404).", warning.Text);
    }

    /// <summary>
    /// A transient answer is thrown and not logged as a refusal.
    /// </summary>
    [Fact]
    public async Task TransientAnswer_IsNotLoggedAsARefusal()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = _ => FakeVultr.Error(HttpStatusCode.TooManyRequests);

        await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.StopServerAsync(ProviderHarness.On(instance), CancellationToken.None));

        Assert.DoesNotContain(Harness.Log.Entries, entry => entry.Level == LogLevel.Warning);
    }

    /// <summary>
    /// A server saved without SSL, or without a key, is refused with AccessDenied without a request, so the key never
    /// travels in clear text.
    /// </summary>
    [Fact]
    public async Task Operations_ServerThatCannotBeCalled_AreRefusedWithAccessDeniedWithoutARequest()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var service = ProviderHarness.Service(ProviderHarness.Reference(instance));
        var noSsl = new PanelAccountContext(ProviderHarness.Server(useSsl: false), service);
        var noKey = new PanelAccountContext(ProviderHarness.Server(null), noSsl.Service);

        var start = await Harness.Provider.StartServerAsync(noSsl, CancellationToken.None);
        var stop = await Harness.Provider.StopServerAsync(noKey, CancellationToken.None);
        var list = await Harness.Provider.ListServersAsync(
            new PanelListAccountsContext(noSsl.Server, null),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, start.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, stop.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, list.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A cancelled call passes the cancellation on for every operation, instead of turning it into an answer.
    /// </summary>
    [Fact]
    public async Task EveryOperation_Cancelled_PropagatesTheCancellation()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        foreach (var (_, call) in Operations(instance, cancelled.Token))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(call);
        }
    }

    /// <summary>
    /// A platform that cannot be reached throws for every kind of operation, so the host retries.
    /// </summary>
    [Fact]
    public async Task Operations_UnreachablePlatform_Throw()
    {
        var provider = ProviderOn(new UnreachablePlatform());
        var service = ProviderHarness.Service("00000000-0000-4000-8000-000000000001");
        var context = new PanelAccountContext(ProviderHarness.Server(), service);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.StartServerAsync(context, CancellationToken.None));
        await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.TerminateServerAsync(
                new PanelTerminateContext(context.Server, context.Service, "x"),
                CancellationToken.None));
        await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));
    }

    /// <summary>
    /// After operations that succeed, are refused and fail, the log holds none of the secrets and none of the labels.
    /// </summary>
    [Fact]
    public async Task Operations_NeverLogASecretOrALabel()
    {
        string[] secrets = [FakeVultr.Key, ProviderHarness.SamplePassword, FakeVultr.GeneratedPassword];
        var instance = Harness.Cloud.AddInstance("web-0142");
        var context = ProviderHarness.On(instance);

        await Harness.Provider.CreateServerAsync(ProviderHarness.Create("web-0999"), CancellationToken.None);
        await Harness.Provider.RebuildServerAsync(
            new VirtualServerRebuildContext(context.Server, context.Service, "215", ProviderHarness.SamplePassword),
            CancellationToken.None);
        await Harness.Provider.StopServerAsync(
            new PanelAccountContext(ProviderHarness.Server("wrong-key"), context.Service),
            CancellationToken.None);
        Harness.Cloud.Override = _ => FakeVultr.Error(HttpStatusCode.InternalServerError, EchoedMessage);
        await Assert.ThrowsAnyAsync<Exception>(
            () => Harness.Provider.StartServerAsync(context, CancellationToken.None));

        Assert.NotEmpty(Harness.Log.Entries);
        foreach (var line in Harness.Log.Lines)
        {
            Assert.All(secrets, secret => Assert.DoesNotContain(secret, line, StringComparison.Ordinal));
            Assert.DoesNotContain("web-0142", line, StringComparison.Ordinal);
            Assert.DoesNotContain("web-0999", line, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The results the host receives, and the contexts it sends, print without the root password or the key.
    /// </summary>
    [Fact]
    public async Task Results_PrintWithoutSecrets()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var context = ProviderHarness.On(instance);
        var created = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create("web-0999"),
            CancellationToken.None);
        var rebuilt = await Harness.Provider.RebuildServerAsync(
            new VirtualServerRebuildContext(context.Server, context.Service, "215", ProviderHarness.SamplePassword),
            CancellationToken.None);

        VirtualServerContract.AssertHidesSecrets(
            created,
            FakeVultr.GeneratedPassword,
            ProviderHarness.SamplePassword,
            FakeVultr.Key);
        VirtualServerContract.AssertHidesSecrets(rebuilt, FakeVultr.GeneratedPassword);
        VirtualServerContract.AssertHidesSecrets(
            ProviderHarness.Create(),
            ProviderHarness.SamplePassword,
            FakeVultr.Key);
        VirtualServerContract.AssertHidesSecrets(context, FakeVultr.Key);
    }
}
