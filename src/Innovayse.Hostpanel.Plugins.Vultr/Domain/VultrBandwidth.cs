namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// The traffic Vultr reports for one instance, day by day. Vultr counts the outbound traffic against the allowance of
/// the plan, so only that direction is kept.
/// </summary>
/// <param name="OutgoingBytesByDay">The outbound traffic of each day the platform reported, in bytes.</param>
public sealed record VultrBandwidth(IReadOnlyDictionary<DateOnly, long> OutgoingBytesByDay)
{
    /// <summary>
    /// Adds up the outbound traffic of the calendar month a moment falls in, which is the period the host shows the
    /// allowance for.
    /// </summary>
    /// <param name="now">The moment; its month in UTC is the month that is added up.</param>
    /// <returns>The outbound traffic of that month in bytes; zero when the platform reported none.</returns>
    public long OutgoingBytesInMonthOf(DateTimeOffset now)
    {
        var utc = now.UtcDateTime;
        return OutgoingBytesByDay
            .Where(day => day.Key.Year == utc.Year && day.Key.Month == utc.Month)
            .Sum(day => day.Value);
    }
}
