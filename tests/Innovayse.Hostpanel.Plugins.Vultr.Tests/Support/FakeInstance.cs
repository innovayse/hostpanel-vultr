namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

/// <summary>
/// One instance the fake Vultr holds. A change shows its end state at once in the members of this class, and shows the
/// state before it for as many reads as the fake is told, which is how a test makes the plugin wait.
/// </summary>
internal sealed class FakeInstance
{
    /// <summary>
    /// Gets or sets the id.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the label.
    /// </summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the <c>status</c> word.
    /// </summary>
    public string Status { get; set; } = "active";

    /// <summary>
    /// Gets or sets the <c>power_status</c> word.
    /// </summary>
    public string Power { get; set; } = "running";

    /// <summary>
    /// Gets or sets the <c>server_status</c> word.
    /// </summary>
    public string Server { get; set; } = "ok";

    /// <summary>
    /// Gets or sets the id of the plan.
    /// </summary>
    public string Plan { get; set; } = "vc2-1c-1gb";

    /// <summary>
    /// Gets or sets the id of the installed system.
    /// </summary>
    public int OsId { get; set; } = 215;

    /// <summary>
    /// Gets or sets the id of the region.
    /// </summary>
    public string Region { get; set; } = "ewr";

    /// <summary>
    /// Gets or sets the tags.
    /// </summary>
    public List<string> Tags { get; set; } = [];

    /// <summary>
    /// Gets or sets the outbound traffic of each day the bandwidth call reports, keyed by the day as
    /// <c>yyyy-MM-dd</c>, in bytes.
    /// </summary>
    public Dictionary<string, long> OutgoingBytesByDay { get; set; } = [];

    /// <summary>
    /// Gets or sets the <c>main_ip</c> text.
    /// </summary>
    public string MainIp { get; set; } = "192.0.2.10";

    /// <summary>
    /// Gets or sets the <c>v6_main_ip</c> text.
    /// </summary>
    public string V6MainIp { get; set; } = "2001:db8::10";

    /// <summary>
    /// Gets or sets the disk of the plan in gigabytes.
    /// </summary>
    public int DiskGigabytes { get; set; } = 25;

    /// <summary>
    /// Gets or sets the user data the instance was created with, or <see langword="null"/>.
    /// </summary>
    public string? UserData { get; set; }

    /// <summary>
    /// Gets or sets the <c>backups</c> word the instance was created with, or <see langword="null"/>.
    /// </summary>
    public string? Backups { get; set; }

    /// <summary>
    /// Gets or sets the <c>enable_ipv6</c> value the instance was created with, or <see langword="null"/>.
    /// </summary>
    public bool? EnableIpv6 { get; set; }

    /// <summary>
    /// Gets or sets the host name the instance was created with, or <see langword="null"/>.
    /// </summary>
    public string? Hostname { get; set; }

    /// <summary>
    /// Gets or sets how many reads still show <see cref="Shown"/> instead of the end state.
    /// </summary>
    public int Pending { get; set; }

    /// <summary>
    /// Gets or sets the state reads show while <see cref="Pending"/> is above zero.
    /// </summary>
    public FakeState? Shown { get; set; }

    /// <summary>
    /// Gets or sets how many reads still show <see cref="Before"/>, ahead of <see cref="Shown"/>.
    /// </summary>
    public int StaleReads { get; set; }

    /// <summary>
    /// Gets or sets the state from before a change that reads show while <see cref="StaleReads"/> is above zero, which
    /// is how a platform shows an instance as it was for a moment after it accepted a call.
    /// </summary>
    public FakeState? Before { get; set; }

    /// <summary>
    /// Gets or sets how many reads still find the instance after it was deleted, or <see langword="null"/> when it was
    /// not.
    /// </summary>
    public int? DeleteReads { get; set; }

    /// <summary>
    /// Captures the end state.
    /// </summary>
    /// <returns>The state.</returns>
    public FakeState Snapshot()
    {
        return new FakeState(Status, Power, Server, Plan, OsId, MainIp);
    }

    /// <summary>
    /// Applies a change and makes the next reads show the state from before it.
    /// </summary>
    /// <param name="polls">How many reads show the state from before.</param>
    /// <param name="apply">The change.</param>
    public void Change(int polls, Action apply)
    {
        Shown = Snapshot();
        apply();
        Pending = polls;
    }

    /// <summary>
    /// Gets the state a read would show, without consuming the read.
    /// </summary>
    /// <returns>The state.</returns>
    public FakeState Peek()
    {
        if (StaleReads > 0 && Before is { } before)
        {
            return before;
        }

        return Pending > 0 && Shown is { } shown ? shown : Snapshot();
    }

    /// <summary>
    /// Consumes one read: the stale reads go first, then the reads that show the change under way.
    /// </summary>
    public void Consume()
    {
        if (StaleReads > 0)
        {
            StaleReads--;
        }
        else
        {
            Pending = Math.Max(0, Pending - 1);
        }
    }
}
