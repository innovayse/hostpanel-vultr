using System.Net;
using Innovayse.Hostpanel.Plugins.Vultr.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure;
using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Infrastructure;

/// <summary>
/// The API client on its own: the addresses and headers it sends, how it follows pages, what it reads of an answer
/// and for how long, and how it waits for a state.
/// </summary>
public sealed class VultrApiClientTests
{
    /// <summary>
    /// The longest a call may take in the tests that make a platform stall, so they stay quick.
    /// </summary>
    private static readonly TimeSpan ShortDeadline = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// Gets the fake platform the client talks to.
    /// </summary>
    private FakeVultr Cloud { get; } = new();

    /// <summary>
    /// Gets the clock whose pauses take no time.
    /// </summary>
    private ManualTimeProvider Clock { get; } = new(ProviderHarness.Now);

    /// <summary>
    /// Gets the logger the client writes to.
    /// </summary>
    private RecordingLogger<VultrApiClientTests> Log { get; } = new();

    /// <summary>
    /// Builds a client over a platform.
    /// </summary>
    /// <param name="platform">The platform the client talks to.</param>
    /// <param name="limits">The limits of the client, or <see langword="null"/> for the defaults.</param>
    /// <returns>The client.</returns>
    private IVultrApi ClientOn(HttpMessageHandler platform, VultrLimits? limits = null)
    {
        var endpoint = VultrEndpoint.TryCreate(ProviderHarness.Server())!;
        return new VultrApiClient(
            new HttpClient(platform, disposeHandler: false),
            endpoint,
            Clock,
            Log,
            limits ?? VultrLimits.Default);
    }

    /// <summary>
    /// Builds a client over the fake platform.
    /// </summary>
    /// <returns>The client.</returns>
    private IVultrApi Client()
    {
        return ClientOn(Cloud);
    }

    /// <summary>
    /// Builds a list answer with a next cursor.
    /// </summary>
    /// <param name="key">The name of the list member.</param>
    /// <param name="next">The cursor of the next page.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage PageWithNext(string key, string next)
    {
        return FakeVultr.Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?>
            {
                [key] = new List<object>(),
                ["meta"] = new Dictionary<string, object?>
                {
                    ["total"] = 0,
                    ["links"] = new Dictionary<string, object?> { ["next"] = next },
                },
            });
    }

    /// <summary>
    /// A read is a GET over HTTPS to the version segment and the instance path, signed with the key in the
    /// authorization header only, and the key is in no address and no body.
    /// </summary>
    [Fact]
    public async Task GetInstance_SendsAGetWithTheKeyInTheHeaderOnly()
    {
        var instance = Cloud.AddInstance("web-0142");

        var result = await Client().GetInstanceAsync(instance.Id, CancellationToken.None);

        var request = Assert.Single(Cloud.Requests);
        Assert.Equal(instance.Id, result.Value.Id);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https", request.Scheme);
        Assert.Equal(ProviderHarness.Host, request.Host);
        Assert.Equal($"/v2/instances/{instance.Id}", request.Path);
        Assert.Equal("Bearer " + FakeVultr.Key, request.Authorization);
        Assert.DoesNotContain(FakeVultr.Key, request.Path + request.RawQuery + request.Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// A change carries its data as a JSON body, never in the address.
    /// </summary>
    [Fact]
    public async Task SetTags_SendsAPatchWithTheTagsAsJson()
    {
        var instance = Cloud.AddInstance("web-0142");

        var result = await Client().SetTagsAsync(instance.Id, ["a", "b"], CancellationToken.None);

        var request = Assert.Single(Cloud.Requests);
        Assert.Null(result.Failure);
        Assert.Equal(HttpMethod.Patch, request.Method);
        Assert.Equal("{\"tags\":[\"a\",\"b\"]}", request.Body);
        Assert.Equal(string.Empty, request.RawQuery);
    }

    /// <summary>
    /// Only the instances whose label equals the one asked for are answered, even when the platform ignores
    /// the filter.
    /// </summary>
    [Fact]
    public async Task FindInstancesByLabel_PlatformIgnoresTheFilter_KeepsExactLabelsOnly()
    {
        Cloud.IgnoreLabelFilter = true;
        Cloud.AddInstance("web-0142");
        Cloud.AddInstance("web-0142-old");
        Cloud.AddInstance("web-01420");
        Cloud.AddInstance("web-0142");

        var result = await Client().FindInstancesByLabelAsync("web-0142", CancellationToken.None);

        Assert.Equal(2, result.Value.Count);
        Assert.All(result.Value, instance => Assert.Equal("web-0142", instance.Label));
    }

    /// <summary>
    /// A label with characters of a query is sent escaped and arrives whole.
    /// </summary>
    [Fact]
    public async Task FindInstancesByLabel_LabelWithQueryCharacters_IsEscaped()
    {
        await Client().FindInstancesByLabelAsync("a b&c=d", CancellationToken.None);

        var request = Assert.Single(Cloud.Requests);
        Assert.Contains("label=a%20b%26c%3Dd", request.RawQuery, StringComparison.Ordinal);
        Assert.Equal("a b&c=d", request.Query["label"]);
        Assert.Equal("100", request.Query["per_page"]);
    }

    /// <summary>
    /// The first page of a listing sends no cursor, and the next page sends the cursor the platform handed out.
    /// </summary>
    [Fact]
    public async Task ListInstances_NextPage_SendsTheCursorTheCloudHandedOut()
    {
        Cloud.PageLimit = 1;
        Cloud.AddInstance("web-0142");
        Cloud.AddInstance("web-0143");

        var first = await Client().ListInstancesAsync(null, CancellationToken.None);
        var second = await Client().ListInstancesAsync(first.Value.NextCursor, CancellationToken.None);

        Assert.False(Cloud.Requests[0].Query.ContainsKey("cursor"));
        Assert.Equal("cur1", Cloud.Requests[1].Query["cursor"]);
        Assert.Equal(2, first.Value.Total);
        Assert.Null(second.Value.NextCursor);
    }

    /// <summary>
    /// A list whose next cursor never moves forward is not followed for ever: the client throws.
    /// </summary>
    [Fact]
    public async Task ListPlans_CursorThatDoesNotMoveForward_Throws()
    {
        Cloud.Override = _ => PageWithNext("plans", "same");

        await Assert.ThrowsAsync<VultrApiException>(() => Client().ListPlansAsync("ewr", CancellationToken.None));

        Assert.Equal(2, Cloud.Requests.Count);
    }

    /// <summary>
    /// A list that goes on with new cursors for ever is given up after the most pages the client follows.
    /// </summary>
    [Fact]
    public async Task ListImages_ListThatNeverEnds_ThrowsAfterTheMostPages()
    {
        var page = 0;
        Cloud.Override = _ => PageWithNext("os", "cursor" + page++);

        await Assert.ThrowsAsync<VultrApiException>(() => Client().ListImagesAsync(CancellationToken.None));

        Assert.Equal(VultrPaging.MaxPages, Cloud.Requests.Count);
    }

    /// <summary>
    /// An answer that is not JSON, empty, or of another shape is thrown, and the message names the call and the
    /// status only.
    /// </summary>
    /// <param name="body">The body of the answer.</param>
    [Theory]
    [InlineData("<html>")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    public async Task GetInstance_AnswerThatIsNotTheExpectedJson_Throws(string body)
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Matches(
            @"^Vultr get instance failed with HTTP 200: the answer is (empty|not the expected JSON)\.$",
            thrown.Message);
    }

    /// <summary>
    /// An answer that holds an instance without an id or a plan is not the platform's and is thrown, not guessed.
    /// </summary>
    /// <param name="instance">The instance member of the answer.</param>
    [Theory]
    [InlineData("{\"instance\":{\"label\":\"x\",\"plan\":\"vc2-1c-1gb\"}}")]
    [InlineData("{\"instance\":{\"id\":\"42\",\"plan\":\"vc2-1c-1gb\"}}")]
    [InlineData("{\"instance\":{\"id\":\"5b3a7f2e-11c4-4d0e-9a8b-6f1d2c3e4a5b\"}}")]
    [InlineData("{}")]
    public async Task GetInstance_InstanceWithoutIdOrPlan_Throws(string instance)
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(instance) };

        await Assert.ThrowsAsync<VultrApiException>(
            () => Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));
    }

    /// <summary>
    /// An answer that is larger than the limit, by its announced length, is thrown before it is read.
    /// </summary>
    [Fact]
    public async Task GetInstance_AnnouncedLengthAboveTheLimit_Throws()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(new string('x', 2048)),
        };
        var client = ClientOn(Cloud, new VultrLimits(TimeSpan.FromSeconds(5), 1024));

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => client.GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Contains("larger", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer whose length is not announced and that never ends is cut off at the limit.
    /// </summary>
    [Fact]
    public async Task GetInstance_EndlessAnswer_IsCutOffAtTheLimit()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new GeneratedContent(stalls: false),
        };
        var client = ClientOn(Cloud, new VultrLimits(TimeSpan.FromSeconds(30), 64 * 1024));

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => client.GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Contains("larger", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An error answer that is too large is thrown as well, not read to the end.
    /// </summary>
    [Fact]
    public async Task GetInstance_EndlessErrorAnswer_IsCutOffAtTheLimit()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new GeneratedContent(stalls: false),
        };
        var client = ClientOn(Cloud, new VultrLimits(TimeSpan.FromSeconds(30), 64 * 1024));

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => client.GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Contains("larger", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer whose body stops coming is given up at the deadline and thrown.
    /// </summary>
    [Fact]
    public async Task GetInstance_BodyThatStalls_ThrowsAtTheDeadline()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new GeneratedContent(stalls: true),
        };
        var client = ClientOn(Cloud, new VultrLimits(ShortDeadline, 1024 * 1024 * 1024));

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => client.GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Contains("deadline", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A platform that never answers is given up at the deadline and thrown.
    /// </summary>
    [Fact]
    public async Task GetInstance_PlatformThatNeverAnswers_ThrowsAtTheDeadline()
    {
        var client = ClientOn(new StalledPlatform(), new VultrLimits(ShortDeadline, 1024));

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => client.GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Contains("deadline", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A caller who gives up while the platform stalls gets the cancellation, not a platform fault.
    /// </summary>
    [Fact]
    public async Task GetInstance_CallerCancelsWhileThePlatformStalls_PropagatesTheCancellation()
    {
        var client = ClientOn(new StalledPlatform(), new VultrLimits(TimeSpan.FromSeconds(30), 1024));
        using var cancelled = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.GetInstanceAsync(Guid.NewGuid(), cancelled.Token));
    }

    /// <summary>
    /// An instance that vanishes while the client waits for it is not taken for a change that happened: the
    /// call throws.
    /// </summary>
    [Fact]
    public async Task Start_InstanceVanishesWhileWaiting_Throws()
    {
        var instance = Cloud.AddInstance("web-0142", "stopped");
        var start = $"instances/{instance.Id}/start";
        Cloud.Override = request => request.Method == HttpMethod.Get && Cloud.Count(HttpMethod.Post, start) > 0
            ? FakeVultr.Error(HttpStatusCode.NotFound)
            : null;

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Client().StartAsync(instance.Id, CancellationToken.None));

        Assert.Contains("could not be read while waiting", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A not found answer whose body does not repeat the status is not the platform's own, so a delete never takes
    /// it for an instance that is gone.
    /// </summary>
    [Fact]
    public async Task DeleteInstance_NotFoundWithoutTheStatusInTheBody_IsNeverTakenForGone()
    {
        var instance = Cloud.AddInstance("web-0142");
        Cloud.Override = request => request.Method == HttpMethod.Get
            ? new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{\"error\":\"gone\"}") }
            : null;

        await Assert.ThrowsAsync<VultrApiException>(
            () => Client().DeleteInstanceAsync(instance.Id, CancellationToken.None));
    }

    /// <summary>
    /// A refusal the client classifies is returned as a failure and logged as a warning with the call and the status.
    /// </summary>
    [Fact]
    public async Task GetInstance_UnknownInstance_IsAFailureAndLogsTheCallAndTheStatus()
    {
        var result = await Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(VultrFailure.NotFound, result.Failure);
        var warning = Assert.Single(Log.Entries);
        Assert.Equal("Vultr get instance was refused (HTTP 404).", warning.Text);
    }
}
