using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

/// <summary>
/// A small Vultr API written from its documentation: instances, plans and operating systems, kept in memory, with the
/// key check and the error shape the plugin depends on. It records every request. A test can force any answer or fault
/// through <see cref="Override"/>, or make the platform never answer with <see cref="Stalled"/>. A change takes effect
/// at once and is shown to the first <see cref="ActionPolls"/> reads of the instance as the state from before it, which
/// is how the plugin is made to wait. A reinstall and a system change are shown, for the first <see cref="StaleReads"/>
/// reads, as the instance was before the call at all.
/// </summary>
internal sealed class FakeVultr : HttpMessageHandler
{
    /// <summary>
    /// The API key the fake accepts; synthetic.
    /// </summary>
    public const string Key = "key-SAMPLE-0123456789ABCDEFGHIJ";

    /// <summary>
    /// The root password the fake generates; synthetic.
    /// </summary>
    public const string GeneratedPassword = "Generated-pass-7731";

    /// <summary>
    /// The path prefix of the API.
    /// </summary>
    private const string Prefix = "/v2/";

    /// <summary>
    /// The start of every cursor the fake hands out; the rest is the offset of the next page.
    /// </summary>
    private const string CursorPrefix = "cur";

    /// <summary>
    /// The regions <c>GET /v2/regions</c> lists: one twice, one with a lower case country code, one that no plan names,
    /// and one without a city.
    /// </summary>
    private static readonly (string Id, string? City, string Country)[] RegionList =
    [
        ("ewr", "New Jersey", "US"),
        ("fra", "Frankfurt", "de"),
        ("ewr", "New Jersey", "US"),
        ("sgp", "Singapore", "SG"),
        ("xxx", null, "US"),
    ];

    /// <summary>
    /// The plans the fake offers: one is offered in a single region, one is listed twice and one names no region.
    /// </summary>
    private static readonly FakePlan[] Plans =
    [
        new("vc2-1c-1gb", 1, 1024, 25, ["ewr", "fra"]),
        new("vc2-2c-4gb", 2, 4096, 80, ["ewr", "fra"]),
        new("vc2-4c-8gb", 4, 8192, 160, ["ewr", "fra"]),
        new("vc2-1c-512mb", 1, 512, 10, ["fra"]),
        new("vc2-1c-1gb", 1, 1024, 25, ["ewr", "fra"]),
        new("vc2-2c-2gb", 2, 2048, 55, null),
    ];

    /// <summary>
    /// The systems the fake lists: one twice, and four that need more than an id.
    /// </summary>
    private static readonly (int Id, string Name, string Family)[] Systems =
    [
        (215, "Ubuntu 24.04 LTS x64", "ubuntu"),
        (215, "Ubuntu 24.04 LTS x64", "ubuntu"),
        (477, "Debian 12 x64", "debian"),
        (159, "Custom", "iso"),
        (164, "Snapshot", "snapshot"),
        (180, "Backup", "backup"),
        (186, "Application", "application"),
    ];

    /// <summary>
    /// The number the next instance gets.
    /// </summary>
    private int _nextNumber = 1;

    /// <summary>
    /// Gets the instances by id.
    /// </summary>
    public Dictionary<Guid, FakeInstance> Instances { get; } = [];

    /// <summary>
    /// Gets the snapshots of the account, in the order they were taken.
    /// </summary>
    public List<FakeSnapshot> Snapshots { get; } = [];

    /// <summary>
    /// Gets every request, in order.
    /// </summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>
    /// Gets or sets how many reads show the state from before a change; zero shows the end state at once.
    /// </summary>
    public int ActionPolls { get; set; } = 1;

    /// <summary>
    /// Gets or sets how many reads right after a reinstall or a system change still show the instance as it was before
    /// the call, up, running and unchanged; zero shows the change under way at once.
    /// </summary>
    public int StaleReads { get; set; } = 1;

    /// <summary>
    /// Gets or sets a value indicating whether the answers of a create, a reinstall and a system change leave out the
    /// generated root password.
    /// </summary>
    public bool OmitPassword { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the fake accepts every request and never answers it, until the caller
    /// gives up.
    /// </summary>
    public bool Stalled { get; set; }

    /// <summary>
    /// Gets or sets the most items the fake puts on a page, whatever the request asks for.
    /// </summary>
    public int PageLimit { get; set; } = 100;

    /// <summary>
    /// Gets or sets a value indicating whether the fake ignores the label filter of a list and answers every instance.
    /// </summary>
    public bool IgnoreLabelFilter { get; set; }

    /// <summary>
    /// Gets or sets a function that may answer a request in place of the fake, or return <see langword="null"/> to let
    /// it through.
    /// </summary>
    public Func<RecordedRequest, HttpResponseMessage?>? Override { get; set; }

    /// <summary>
    /// Gets or sets the key the fake accepts.
    /// </summary>
    public string AcceptedKey { get; set; } = Key;

    /// <summary>
    /// Builds an error answer in the shape of the platform: the message and the status repeated in the body.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="message">The message; a test puts caller text in it to prove the plugin never reads it.</param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage Error(HttpStatusCode status, string message = "synthetic message")
    {
        return Json(status, new Dictionary<string, object?> { ["error"] = message, ["status"] = (int)status });
    }

    /// <summary>
    /// Builds a JSON answer.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="value">The body.</param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage Json(HttpStatusCode status, object value)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json"),
        };
    }

    /// <summary>
    /// Adds an instance that is up.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <param name="power">The <c>power_status</c> word.</param>
    /// <param name="serviceId">The service the instance is tagged for, or <see langword="null"/> for no tag.</param>
    /// <param name="plan">The id of the plan.</param>
    /// <returns>The instance.</returns>
    public FakeInstance AddInstance(
        string label,
        string power = "running",
        int? serviceId = 42,
        string plan = "vc2-1c-1gb")
    {
        var number = _nextNumber++;
        var instance = new FakeInstance
        {
            Id = new Guid($"00000000-0000-4000-8000-{number:D12}"),
            Label = label,
            Power = power,
            Plan = plan,
            DiskGigabytes = Plans.First(candidate => candidate.Id == plan).DiskGigabytes,
            MainIp = "192.0.2." + (number % 250 + 1).ToString(CultureInfo.InvariantCulture),
            V6MainIp = "2001:db8::" + (number % 250 + 1).ToString("x", CultureInfo.InvariantCulture),
        };
        if (serviceId is { } id)
        {
            instance.Tags.Add("hostpanel-service-" + id.ToString(CultureInfo.InvariantCulture));
        }

        Instances[instance.Id] = instance;
        return instance;
    }

    /// <summary>
    /// Finds an instance by label.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <returns>The first instance with the label, or <see langword="null"/>.</returns>
    public FakeInstance? Find(string label)
    {
        return Instances.Values.FirstOrDefault(instance => instance.Label == label);
    }

    /// <summary>
    /// Counts the requests with a method and a path.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <returns>How many were sent.</returns>
    public int Count(HttpMethod method, string path)
    {
        return Requests.Count(request => request.Method == method && request.Path == Prefix + path);
    }

    /// <summary>
    /// Answers a request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The answer.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var answer = await RespondAsync(request, cancellationToken);

        // The real handler sets it to the request the answer finally came from, after any redirect; a test that
        // simulates a redirect sets its own.
        answer.RequestMessage ??= request;
        return answer;
    }

    /// <summary>
    /// Answers a request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The answer.</returns>
    private async Task<HttpResponseMessage> RespondAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var recorded = new RecordedRequest(
            request.Method,
            uri.Scheme,
            uri.Host,
            uri.Port,
            uri.AbsolutePath,
            uri.Query,
            ParseQuery(uri.Query),
            body,
            request.Headers.Authorization?.ToString() ?? string.Empty);
        Requests.Add(recorded);

        if (Override?.Invoke(recorded) is { } forced)
        {
            return forced;
        }

        if (Stalled)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        if (recorded.Authorization != "Bearer " + AcceptedKey)
        {
            return Error(HttpStatusCode.Unauthorized);
        }

        return Route(recorded);
    }

    /// <summary>
    /// Reads a query string.
    /// </summary>
    /// <param name="query">The query, with its leading question mark.</param>
    /// <returns>The arguments, decoded.</returns>
    private static Dictionary<string, string> ParseQuery(string query)
    {
        return query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(
                parts => Uri.UnescapeDataString(parts[0]),
                parts => parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : string.Empty);
    }

    /// <summary>
    /// Describes an instance in the state a read shows.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="state">The state to show.</param>
    /// <param name="password">Whether the answer carries the generated root password.</param>
    /// <returns>The description as the API gives it.</returns>
    private static Dictionary<string, object?> InstanceJson(FakeInstance instance, FakeState state, bool password)
    {
        var plan = Plans.First(candidate => candidate.Id == state.Plan);
        var json = new Dictionary<string, object?>
        {
            ["id"] = instance.Id.ToString("D"),
            ["label"] = instance.Label,
            ["hostname"] = instance.Hostname ?? instance.Label,
            ["status"] = state.Status,
            ["power_status"] = state.Power,
            ["server_status"] = state.Server,
            ["plan"] = state.Plan,
            ["os_id"] = state.OsId,
            ["region"] = instance.Region,
            ["tags"] = instance.Tags,
            ["main_ip"] = state.MainIp,
            ["v6_main_ip"] = instance.V6MainIp,
            ["vcpu_count"] = plan.Cpu,
            ["ram"] = plan.RamMegabytes,
            ["disk"] = instance.DiskGigabytes,
            ["allowed_bandwidth"] = 1000,
        };
        if (password)
        {
            json["default_password"] = GeneratedPassword;
        }

        return json;
    }

    /// <summary>
    /// Builds an answer that holds one instance.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="instance">The instance.</param>
    /// <param name="state">The state to show.</param>
    /// <param name="password">Whether the answer carries the generated root password.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Envelope(
        HttpStatusCode status,
        FakeInstance instance,
        FakeState state,
        bool password)
    {
        return Json(status, new Dictionary<string, object?> { ["instance"] = InstanceJson(instance, state, password) });
    }

    /// <summary>
    /// Describes a plan.
    /// </summary>
    /// <param name="plan">The plan.</param>
    /// <returns>The description as the API gives it.</returns>
    private static Dictionary<string, object?> PlanJson(FakePlan plan)
    {
        var json = new Dictionary<string, object?>
        {
            ["id"] = plan.Id,
            ["vcpu_count"] = plan.Cpu,
            ["ram"] = plan.RamMegabytes,
            ["disk"] = plan.DiskGigabytes,
        };
        if (plan.Locations is { } locations)
        {
            json["locations"] = locations;
        }

        return json;
    }

    /// <summary>
    /// Describes an operating system.
    /// </summary>
    /// <param name="system">The system.</param>
    /// <returns>The description as the API gives it.</returns>
    private static Dictionary<string, object?> SystemJson((int Id, string Name, string Family) system)
    {
        return new Dictionary<string, object?>
        {
            ["id"] = system.Id,
            ["name"] = system.Name,
            ["arch"] = "x64",
            ["family"] = system.Family,
        };
    }

    /// <summary>
    /// Builds a list answer.
    /// </summary>
    /// <param name="key">The name of the list member.</param>
    /// <param name="all">Every item.</param>
    /// <param name="query">The request's arguments.</param>
    /// <returns>The answer, holding the requested page.</returns>
    private HttpResponseMessage Page(
        string key,
        List<Dictionary<string, object?>> all,
        IReadOnlyDictionary<string, string> query)
    {
        var offset = query.TryGetValue("cursor", out var cursor)
            ? int.Parse(cursor[CursorPrefix.Length..], CultureInfo.InvariantCulture)
            : 0;
        var asked = query.TryGetValue("per_page", out var perPage)
            ? int.Parse(perPage, CultureInfo.InvariantCulture)
            : 25;
        var size = Math.Min(asked, PageLimit);
        var next = offset + size >= all.Count
            ? string.Empty
            : CursorPrefix + (offset + size).ToString(CultureInfo.InvariantCulture);
        return Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?>
            {
                [key] = all.Skip(offset).Take(size).ToList(),
                ["meta"] = new Dictionary<string, object?>
                {
                    ["total"] = all.Count,
                    ["links"] = new Dictionary<string, object?> { ["next"] = next, ["prev"] = string.Empty },
                },
            });
    }

    /// <summary>
    /// Answers a request by its method and path.
    /// </summary>
    /// <param name="request">The request, already recorded and authorized.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Route(RecordedRequest request)
    {
        var path = request.Path[Prefix.Length..].Split('/');
        return (request.Method.Method, path) switch
        {
            ("GET", ["instances"]) => ListInstances(request),
            ("POST", ["instances"]) => CreateInstance(request),
            ("GET", ["instances", var id]) => WithInstance(id, ReadInstance),
            ("GET", ["instances", var id, "bandwidth"]) => WithInstance(id, Bandwidth),
            ("PATCH", ["instances", var id]) => WithInstance(id, instance => Patch(instance, request)),
            ("DELETE", ["instances", var id]) => WithInstance(id, Delete),
            ("POST", ["instances", var id, "restore"]) => WithInstance(id, _ => RestoreFromSnapshot(request)),
            ("POST", ["instances", var id, var action]) => WithInstance(id, instance => RunAction(instance, action)),
            ("GET", ["snapshots"]) => Page("snapshots", Snapshots.Select(SnapshotJson).ToList(), request.Query),
            ("POST", ["snapshots"]) => TakeSnapshot(request),
            ("DELETE", ["snapshots", var id]) => DeleteSnapshot(id),
            ("GET", ["plans"]) => Page("plans", Plans.Select(PlanJson).ToList(), request.Query),
            ("GET", ["regions"]) => Page(
                "regions",
                RegionList
                    .Select(region => new Dictionary<string, object?>
                    {
                        ["id"] = region.Id,
                        ["city"] = region.City,
                        ["country"] = region.Country,
                        ["continent"] = "Somewhere",
                        ["options"] = new[] { "ddos_protection" },
                    })
                    .ToList(),
                request.Query),
            ("GET", ["os"]) => Page("os", Systems.Select(SystemJson).ToList(), request.Query),
            _ => Error(HttpStatusCode.NotFound),
        };
    }

    /// <summary>
    /// Describes a snapshot.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <returns>The description as the API gives it.</returns>
    private static Dictionary<string, object?> SnapshotJson(FakeSnapshot snapshot)
    {
        return new Dictionary<string, object?>
        {
            ["id"] = snapshot.Id,
            ["date_created"] = snapshot.DateCreated,
            ["description"] = snapshot.Description,
            ["size"] = snapshot.Size,
            ["status"] = snapshot.Status,
        };
    }

    /// <summary>
    /// Takes a snapshot of an instance from the body of a create call; it starts pending.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage TakeSnapshot(RecordedRequest request)
    {
        using var body = JsonDocument.Parse(request.Body);
        var instanceId = body.RootElement.GetProperty("instance_id").GetString();
        if (!Guid.TryParse(instanceId, out var guid) || !Instances.ContainsKey(guid))
        {
            return Error(HttpStatusCode.NotFound);
        }

        var snapshot = new FakeSnapshot
        {
            Id = "snap-" + (Snapshots.Count + 1).ToString(CultureInfo.InvariantCulture),
            Description = body.RootElement.GetProperty("description").GetString() ?? string.Empty,
        };
        Snapshots.Add(snapshot);
        return Json(HttpStatusCode.Created, new Dictionary<string, object?> { ["snapshot"] = SnapshotJson(snapshot) });
    }

    /// <summary>
    /// Deletes a snapshot, or answers not found.
    /// </summary>
    /// <param name="id">The id of the snapshot.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage DeleteSnapshot(string id)
    {
        return Snapshots.RemoveAll(snapshot => snapshot.Id == id) > 0
            ? new HttpResponseMessage(HttpStatusCode.NoContent)
            : Error(HttpStatusCode.NotFound);
    }

    /// <summary>
    /// Accepts a restore of an instance from a snapshot the body names, or answers not found.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage RestoreFromSnapshot(RecordedRequest request)
    {
        using var body = JsonDocument.Parse(request.Body);
        var snapshotId = body.RootElement.GetProperty("snapshot_id").GetString();
        return Snapshots.Any(snapshot => snapshot.Id == snapshotId)
            ? new HttpResponseMessage(HttpStatusCode.NoContent)
            : Error(HttpStatusCode.NotFound);
    }

    /// <summary>
    /// Runs a function on the instance an id names, or answers not found.
    /// </summary>
    /// <param name="id">The id as text.</param>
    /// <param name="run">The function.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage WithInstance(string id, Func<FakeInstance, HttpResponseMessage> run)
    {
        return Guid.TryParse(id, out var guid) && Instances.TryGetValue(guid, out var instance)
            ? run(instance)
            : Error(HttpStatusCode.NotFound);
    }

    /// <summary>
    /// Lists instances, filtered by label when asked.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage ListInstances(RecordedRequest request)
    {
        var all = Instances.Values
            .OrderBy(instance => instance.Id)
            .Where(instance => IgnoreLabelFilter
                || !request.Query.TryGetValue("label", out var label)
                || instance.Label == label)
            .Select(instance => InstanceJson(instance, instance.Snapshot(), false))
            .ToList();
        return Page("instances", all, request.Query);
    }

    /// <summary>
    /// Reads an instance, moving it one read towards its end state, or answers that a deleted one is gone.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage ReadInstance(FakeInstance instance)
    {
        if (instance.DeleteReads is { } reads)
        {
            if (reads <= 0)
            {
                Instances.Remove(instance.Id);
                return Error(HttpStatusCode.NotFound);
            }

            instance.DeleteReads = reads - 1;
        }

        var state = instance.Peek();
        instance.Consume();
        return Envelope(HttpStatusCode.OK, instance, state, false);
    }

    /// <summary>
    /// Creates an instance from the body of a create call.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage CreateInstance(RecordedRequest request)
    {
        using var body = JsonDocument.Parse(request.Body);
        var root = body.RootElement;
        var planId = root.GetProperty("plan").GetString() ?? string.Empty;
        var region = root.GetProperty("region").GetString() ?? string.Empty;
        var osId = root.GetProperty("os_id").GetInt32();
        var plan = Plans.FirstOrDefault(candidate => candidate.Id == planId);
        if (plan is null || plan.Locations?.Contains(region) != true || Systems.All(system => system.Id != osId))
        {
            return Error(HttpStatusCode.BadRequest);
        }

        var instance = AddInstance(root.GetProperty("label").GetString() ?? string.Empty, "running", null, planId);
        instance.Region = region;
        instance.OsId = osId;
        instance.Hostname = root.GetProperty("hostname").GetString();
        instance.Backups = root.GetProperty("backups").GetString();
        instance.EnableIpv6 = root.GetProperty("enable_ipv6").GetBoolean();
        instance.UserData = root.TryGetProperty("user_data", out var userData) ? userData.GetString() : null;
        instance.Tags = root.GetProperty("tags")
            .EnumerateArray()
            .Select(tag => tag.GetString() ?? string.Empty)
            .ToList();
        instance.Shown = new FakeState("pending", "running", "none", planId, osId, "0.0.0.0");
        instance.Pending = ActionPolls;
        return Envelope(HttpStatusCode.Accepted, instance, instance.Peek(), !OmitPassword);
    }

    /// <summary>
    /// Answers the traffic of an instance: the outbound and a fixed inbound figure of each day it holds.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Bandwidth(FakeInstance instance)
    {
        var days = instance.OutgoingBytesByDay.ToDictionary(
            day => day.Key,
            day => new Dictionary<string, object?> { ["incoming_bytes"] = 1L, ["outgoing_bytes"] = day.Value });
        return Json(HttpStatusCode.OK, new Dictionary<string, object?> { ["bandwidth"] = days });
    }

    /// <summary>
    /// Changes an instance from the body of an update call: its plan or its system.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Patch(FakeInstance instance, RecordedRequest request)
    {
        using var body = JsonDocument.Parse(request.Body);
        var root = body.RootElement;
        if (root.TryGetProperty("plan", out var planElement))
        {
            var plan = Plans.FirstOrDefault(candidate => candidate.Id == planElement.GetString());
            if (plan is null)
            {
                return Error(HttpStatusCode.BadRequest);
            }

            instance.Change(
                ActionPolls,
                () =>
                {
                    instance.Plan = plan.Id;
                    instance.DiskGigabytes = Math.Max(instance.DiskGigabytes, plan.DiskGigabytes);
                });
            instance.Shown = instance.Shown! with { Status = "resizing" };
        }

        var system = false;
        if (root.TryGetProperty("os_id", out var osElement))
        {
            var before = instance.Snapshot();
            instance.Change(ActionPolls, () => instance.OsId = osElement.GetInt32());
            instance.Shown = instance.Shown! with { Server = "installingbooting" };
            ShowBefore(instance, before);
            system = true;
        }

        return Envelope(HttpStatusCode.Accepted, instance, instance.Peek(), system && !OmitPassword);
    }

    /// <summary>
    /// Deletes an instance; it is still found for as many reads as <see cref="ActionPolls"/> says.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Delete(FakeInstance instance)
    {
        instance.DeleteReads = ActionPolls;
        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }

    /// <summary>
    /// Makes the first reads after a reinstall or a system change show the instance as it was before the call.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="before">The state from before the call.</param>
    private void ShowBefore(FakeInstance instance, FakeState before)
    {
        instance.Before = before;
        instance.StaleReads = StaleReads;
    }

    /// <summary>
    /// Runs one action on an instance.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="action">The action name.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage RunAction(FakeInstance instance, string action)
    {
        switch (action)
        {
            case "start":
                instance.Change(ActionPolls, () => instance.Power = "running");
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            case "halt":
                instance.Change(ActionPolls, () => instance.Power = "stopped");
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            case "reboot":
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            case "reinstall":
                var before = instance.Snapshot();
                instance.Change(ActionPolls, () => instance.Server = "ok");
                instance.Shown = instance.Shown! with { Server = "installingbooting" };
                ShowBefore(instance, before);
                return Envelope(HttpStatusCode.Accepted, instance, instance.Peek(), !OmitPassword);
            default:
                return Error(HttpStatusCode.NotFound);
        }
    }
}
