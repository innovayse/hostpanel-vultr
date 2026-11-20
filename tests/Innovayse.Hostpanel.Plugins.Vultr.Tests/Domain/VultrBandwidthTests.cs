using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The traffic of an instance, added up for the month the host shows.
/// </summary>
public sealed class VultrBandwidthTests
{
    /// <summary>
    /// Only the days of the month of the moment are added, whatever the year of another month's day is.
    /// </summary>
    [Fact]
    public void OutgoingBytesInMonthOf_AddsTheDaysOfThatMonthOnly()
    {
        var bandwidth = new VultrBandwidth(
            new Dictionary<DateOnly, long>
            {
                [new DateOnly(2026, 10, 31)] = 900,
                [new DateOnly(2025, 11, 5)] = 700,
                [new DateOnly(2026, 11, 1)] = 10,
                [new DateOnly(2026, 11, 30)] = 5,
            });

        var used = bandwidth.OutgoingBytesInMonthOf(new DateTimeOffset(2026, 11, 11, 9, 30, 0, TimeSpan.Zero));

        Assert.Equal(15L, used);
    }

    /// <summary>
    /// The month is the one in UTC, so a moment that is already the next month in UTC counts the next month.
    /// </summary>
    [Fact]
    public void OutgoingBytesInMonthOf_UsesTheMonthInUtc()
    {
        var bandwidth = new VultrBandwidth(
            new Dictionary<DateOnly, long>
            {
                [new DateOnly(2026, 11, 30)] = 5,
                [new DateOnly(2026, 12, 1)] = 8,
            });

        var used = bandwidth.OutgoingBytesInMonthOf(new DateTimeOffset(2026, 12, 1, 1, 0, 0, TimeSpan.FromHours(3)));

        Assert.Equal(5L, used);
    }

    /// <summary>
    /// No days reported means no traffic used.
    /// </summary>
    [Fact]
    public void OutgoingBytesInMonthOf_NoDays_IsZero()
    {
        var bandwidth = new VultrBandwidth(new Dictionary<DateOnly, long>());

        Assert.Equal(0L, bandwidth.OutgoingBytesInMonthOf(DateTimeOffset.UnixEpoch));
    }
}
