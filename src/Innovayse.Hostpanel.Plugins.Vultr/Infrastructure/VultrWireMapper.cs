using System.Globalization;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure;

/// <summary>
/// The one place the platform's JSON shapes become Domain types. A member the plugin cannot do without (an instance's
/// id or plan) that is missing means the answer is not the platform's, and is thrown instead of guessed.
/// </summary>
internal static class VultrWireMapper
{
    /// <summary>
    /// The format of the day a bandwidth entry is keyed by.
    /// </summary>
    private const string DayFormat = "yyyy-MM-dd";

    /// <summary>
    /// Maps an instance.
    /// </summary>
    /// <param name="wire">
    /// The instance as the platform described it, or <see langword="null"/> when the answer held none.
    /// </param>
    /// <returns>The instance.</returns>
    /// <exception cref="VultrApiException">The instance, its id or its plan is missing.</exception>
    public static VultrInstance ToInstance(VultrInstanceWire? wire)
    {
        if (wire is null || !VultrReferences.TryParse(wire.Id, out var id) || string.IsNullOrEmpty(wire.Plan))
        {
            throw new VultrApiException(
                VultrApiFailureKind.Unexpected,
                "the answer holds an instance without an id or a plan");
        }

        return new VultrInstance(
            id,
            wire.Label ?? string.Empty,
            VultrInstanceStatuses.Parse(wire.Status),
            VultrPowerStatuses.Parse(wire.PowerStatus),
            VultrServerStatuses.Parse(wire.ServerStatus),
            wire.Plan,
            wire.OsId ?? 0,
            wire.Region ?? string.Empty,
            wire.Tags ?? [],
            VultrAddresses.Ipv4From(wire.MainIp),
            VultrAddresses.Ipv6From(wire.V6MainIp),
            VultrSizes.FromMegabytes(wire.Ram),
            VultrSizes.FromGigabytes(wire.Disk),
            VultrSizes.FromGigabytes(wire.AllowedBandwidth));
    }

    /// <summary>
    /// Maps the traffic of an instance. A day the plugin cannot read (a key that is not a date, a missing or negative
    /// count) is left out, so a figure it cannot trust is never added up.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <returns>The outbound traffic of each day that could be read.</returns>
    public static VultrBandwidth ToBandwidth(VultrBandwidthWire wire)
    {
        var days = new Dictionary<DateOnly, long>();
        if (wire.Bandwidth is { } wireDays)
        {
            foreach (var (key, day) in wireDays)
            {
                var isDay = DateOnly.TryParseExact(
                    key,
                    DayFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var date);
                if (isDay && day?.OutgoingBytes is { } outgoing and >= 0)
                {
                    days[date] = outgoing;
                }
            }
        }

        return new VultrBandwidth(days);
    }

    /// <summary>
    /// Reads the root password an answer carries.
    /// </summary>
    /// <param name="wire">
    /// The instance as the platform described it, or <see langword="null"/> when the answer held none.
    /// </param>
    /// <returns>The password; it holds no value when the answer carried none.</returns>
    public static VultrRootPassword ToPassword(VultrInstanceWire? wire)
    {
        var password = wire?.DefaultPassword;
        return new VultrRootPassword(string.IsNullOrEmpty(password) ? null : password);
    }

    /// <summary>
    /// Maps a plan, leaving it out unless the platform lists the region among the ones that offer it. A plan that names
    /// no regions is not offered anywhere.
    /// </summary>
    /// <param name="wire">The plan.</param>
    /// <param name="region">The id of the region the plan must be offered in.</param>
    /// <returns>
    /// The plan, or <see langword="null"/> for a plan without an id or one the region is not listed for.
    /// </returns>
    public static VirtualServerPlan? ToPlan(VultrPlanWire wire, string region)
    {
        if (string.IsNullOrEmpty(wire.Id) || wire.Locations is not { } locations || !locations.Contains(region))
        {
            return null;
        }

        return new VirtualServerPlan(
            wire.Id,
            wire.VcpuCount,
            VultrSizes.FromMegabytes(wire.Ram),
            VultrSizes.FromGigabytes(wire.Disk));
    }

    /// <summary>
    /// Maps an operating system. Its id is the number Vultr gives it, as text.
    /// </summary>
    /// <param name="wire">The system.</param>
    /// <returns>
    /// The image, or <see langword="null"/> for a system without an id or a name, or one that needs more than its id.
    /// </returns>
    public static VirtualServerImage? ToImage(VultrSystemWire wire)
    {
        var id = wire.Id.GetValueOrDefault();
        if (id <= 0 || string.IsNullOrWhiteSpace(wire.Name) || !VultrSystemFamilies.IsInstallable(wire.Family))
        {
            return null;
        }

        return new VirtualServerImage(VultrSystemIds.Format(id), wire.Name);
    }

    /// <summary>
    /// Maps a page of instances.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <returns>The page.</returns>
    public static VultrPage<VultrInstance> ToInstancePage(VultrInstancesWire wire)
    {
        var instances = (wire.Instances ?? []).Select(ToInstance).ToList();
        return new VultrPage<VultrInstance>(instances, NextCursor(wire.Meta), wire.Meta?.Total);
    }

    /// <summary>
    /// Maps a region to a location without its plans. The name is the city and the country code; a region without a
    /// well formed id or a city is left out, and a country code is kept only when it is two ASCII letters.
    /// </summary>
    /// <param name="wire">The region.</param>
    /// <returns>The location, or <see langword="null"/> for a region the plugin leaves out.</returns>
    public static VirtualServerLocation? ToLocation(VultrRegionWire wire)
    {
        if (wire.Id is not { } id || !VultrRegions.IsValid(id) || string.IsNullOrWhiteSpace(wire.City))
        {
            return null;
        }

        var country = wire.Country is { Length: 2 } code && code.All(char.IsAsciiLetter)
            ? code.ToUpperInvariant()
            : null;
        var name = country is null ? wire.City : $"{wire.City}, {country}";
        return new VirtualServerLocation(id, name, country, wire.City, null);
    }

    /// <summary>
    /// Maps a page of regions, leaving out the ones <see cref="ToLocation"/> leaves out.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <returns>The page.</returns>
    public static VultrPage<VirtualServerLocation> ToLocationPage(VultrRegionsWire wire)
    {
        var locations = (wire.Regions ?? []).Select(ToLocation).OfType<VirtualServerLocation>().ToList();
        return new VultrPage<VirtualServerLocation>(locations, NextCursor(wire.Meta), wire.Meta?.Total);
    }

    /// <summary>
    /// Maps a page of plans as the platform describes them, so the regions of each plan can be matched later.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <returns>The page.</returns>
    public static VultrPage<VultrPlanWire> ToPlanWirePage(VultrPlansWire wire)
    {
        return new VultrPage<VultrPlanWire>(
            (wire.Plans ?? []).OfType<VultrPlanWire>().ToList(),
            NextCursor(wire.Meta),
            wire.Meta?.Total);
    }

    /// <summary>
    /// Maps a page of plans, leaving out the ones the region does not offer.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <param name="region">The id of the region the plans must be offered in.</param>
    /// <returns>The page.</returns>
    public static VultrPage<VirtualServerPlan> ToPlanPage(VultrPlansWire wire, string region)
    {
        var plans = (wire.Plans ?? []).Select(plan => ToPlan(plan, region)).OfType<VirtualServerPlan>().ToList();
        return new VultrPage<VirtualServerPlan>(plans, NextCursor(wire.Meta), wire.Meta?.Total);
    }

    /// <summary>
    /// Maps a page of operating systems, leaving out the ones that cannot be installed by id.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <returns>The page.</returns>
    public static VultrPage<VirtualServerImage> ToImagePage(VultrSystemsWire wire)
    {
        var images = (wire.Systems ?? []).Select(ToImage).OfType<VirtualServerImage>().ToList();
        return new VultrPage<VirtualServerImage>(images, NextCursor(wire.Meta), wire.Meta?.Total);
    }

    /// <summary>
    /// Maps a page of snapshots, leaving out the ones without an id.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <returns>The page.</returns>
    public static VultrPage<VultrSnapshot> ToSnapshotPage(VultrSnapshotsWire wire)
    {
        var snapshots = (wire.Snapshots ?? []).Select(ToSnapshot).OfType<VultrSnapshot>().ToList();
        return new VultrPage<VultrSnapshot>(snapshots, NextCursor(wire.Meta), wire.Meta?.Total);
    }

    /// <summary>
    /// Maps a snapshot. A date or a size the plugin cannot read is left out, not guessed.
    /// </summary>
    /// <param name="wire">The snapshot.</param>
    /// <returns>The snapshot, or <see langword="null"/> for one without an id.</returns>
    private static VultrSnapshot? ToSnapshot(VultrSnapshotWire wire)
    {
        if (string.IsNullOrEmpty(wire.Id))
        {
            return null;
        }

        var created = DateTimeOffset.TryParse(
            wire.DateCreated,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var date)
            ? date
            : (DateTimeOffset?)null;
        return new VultrSnapshot(
            wire.Id,
            wire.Description ?? string.Empty,
            created,
            wire.Size is >= 0 ? wire.Size : null,
            VultrSnapshotStatuses.Parse(wire.Status));
    }

    /// <summary>
    /// Reads the cursor of the next page; Vultr answers an empty text on the last page.
    /// </summary>
    /// <param name="meta">The paging information of a page, or <see langword="null"/>.</param>
    /// <returns>The cursor, or <see langword="null"/> on the last page.</returns>
    /// <exception cref="VultrApiException">The cursor is not one the plugin can send back.</exception>
    private static string? NextCursor(VultrMetaWire? meta)
    {
        var next = meta?.Links?.Next;
        if (string.IsNullOrEmpty(next))
        {
            return null;
        }

        return VultrPaging.IsValidCursor(next)
            ? next
            : throw new VultrApiException(
                VultrApiFailureKind.Unexpected,
                "the answer holds a cursor the plugin cannot send back");
    }
}
