using System.Globalization;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Application;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Seating.Application;

/// <summary>
/// Seating's own club defaults and each night's fixed strategy and points (#117), kept in Seating's key/value store
/// beside the placement rule data. Reads and writes; never saves.
/// </summary>
internal static class TableBuildingData
{
    public const string ClubStrategyKey = "club:table-building";
    public const string ClubPointsKey = "club:points";
    public const string ClubNewcomerNightsKey = "club:newcomer-nights";

    public static string NightStrategyKey(GameNightId night) => $"night:{night.Value}:table-building";

    public static string NightPointsKey(GameNightId night) => $"night:{night.Value}:points";

    public static ClubTableBuildingDefaults Club(IReadOnlyDictionary<string, string> all)
    {
        var unset = ClubTableBuildingDefaults.Unset;
        return new ClubTableBuildingDefaults(
            all.GetValueOrDefault(ClubStrategyKey) ?? unset.TableBuilding,
            PointsFrom(all.GetValueOrDefault(ClubPointsKey)) ?? unset.Points,
            int.TryParse(all.GetValueOrDefault(ClubNewcomerNightsKey), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : unset.NewcomerNights);
    }

    /// <summary>The club's strategy and points as they stood from a moment on, kept so a night fixes those in force when it opened.</summary>
    private const string HistoryPrefix = "club:defaults-from:";

    private static string HistoryKey(DateTimeOffset from) => HistoryPrefix + from.UtcTicks.ToString("D19", CultureInfo.InvariantCulture);

    /// <summary>
    /// The club's defaults in force at <paramref name="asOf"/> (a night's opening), else now: the last change made at
    /// or before it. Defaults never changed since this was kept are the current ones.
    /// </summary>
    public static ClubTableBuildingDefaults ClubAt(IReadOnlyDictionary<string, string> all, DateTimeOffset? asOf)
    {
        var club = Club(all);
        if (asOf is not { } when)
        {
            return club;
        }

        var upTo = HistoryKey(when);
        var entry = all.Where(kv => kv.Key.StartsWith(HistoryPrefix, StringComparison.Ordinal) && string.CompareOrdinal(kv.Key, upTo) <= 0)
            .OrderBy(kv => kv.Key, StringComparer.Ordinal).LastOrDefault().Value;
        if (entry?.Split('|') is not [var strategy, var points])
        {
            return club;
        }

        return club with { TableBuilding = strategy, Points = PointsFrom(points) ?? club.Points };
    }

    public static async Task SetClubAsync(IPlacementSettingsRepository repo, ClubTableBuildingDefaults d, DateTimeOffset now, CancellationToken ct)
    {
        var all = await repo.GetAllAsync(ct);
        if (!all.Keys.Any(k => k.StartsWith(HistoryPrefix, StringComparison.Ordinal)))
        {
            // What was in force before the first change kept here.
            var before = Club(all);
            await repo.SetAsync(HistoryKey(DateTimeOffset.MinValue), before.TableBuilding + "|" + PointsText(before.Points), ct);
        }

        await repo.SetAsync(HistoryKey(now), d.TableBuilding + "|" + PointsText(d.Points), ct);
        await repo.SetAsync(ClubStrategyKey, d.TableBuilding, ct);
        await repo.SetAsync(ClubPointsKey, PointsText(d.Points), ct);
        await repo.SetAsync(ClubNewcomerNightsKey, d.NewcomerNights.ToString(CultureInfo.InvariantCulture), ct);
    }

    /// <summary>
    /// Points as "first;second;third;ok", each written as SQLite writes a decimal column ("4.0", "0.5"), so a value read
    /// back shows exactly as Membership's copy did (#117, SC-004).
    /// </summary>
    public static string PointsText(PointsPerRank p) =>
        string.Join(';', new[] { p.First, p.Second, p.Third, p.Ok }.Select(d => d.ToString("0.0###########################", CultureInfo.InvariantCulture)));

    public static PointsPerRank? PointsFrom(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var d = text.Split(';').Select(s => decimal.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        return new PointsPerRank(d[0], d[1], d[2], d[3]);
    }

    /// <summary>
    /// The night's strategy (FR-006): fixed by Seating, else fixed now (the night's chosen or stored one, else the
    /// club's default), as Selection takes its snapshot on first read. By hand for a night GameNights does not know.
    /// </summary>
    public static async Task<string> NightStrategyAsync(
        IPlacementSettingsRepository repo, IGameNightQueries nights, GameNightId night, DateTimeOffset? openedAt, CancellationToken ct)
    {
        var all = await repo.GetAllAsync(ct);
        if (all.GetValueOrDefault(NightStrategyKey(night)) is { } fixedOne)
        {
            return fixedOne;
        }

        if (await nights.GetAsync(night, ct) is not { } details)
        {
            return ClubTableBuildingDefaults.ByHand;
        }

        // Insert-once: a second scope fixing the same night at the same moment keeps the first one's value.
        return await repo.AddOnceAsync(NightStrategyKey(night), details.TableBuilding ?? ClubAt(all, openedAt).TableBuilding, ct);
    }

    /// <summary>
    /// The points the night opened with (FR-003): fixed by Seating, else those Selection stored for a night opened
    /// before this change, else fixed now from the club's defaults.
    /// </summary>
    public static async Task<PointsPerRank> NightPointsAsync(
        IPlacementSettingsRepository repo, ISelectionQueries selection, GameNightId night, DateTimeOffset? openedAt, CancellationToken ct)
    {
        var all = await repo.GetAllAsync(ct);
        if (PointsFrom(all.GetValueOrDefault(NightPointsKey(night))) is { } fixedPoints)
        {
            return fixedPoints;
        }

        var stored = await selection.GetNightSettingsAsync(night, ct);
        if (stored is { BordaFirst: { } f, BordaSecond: { } s, BordaThird: { } t, BordaOk: { } ok })
        {
            return new PointsPerRank(f, s, t, ok);
        }

        return PointsFrom(await repo.AddOnceAsync(NightPointsKey(night), PointsText(ClubAt(all, openedAt).Points), ct))!;
    }
}

/// <summary>Set the club's table building defaults (#117); organisers only, the same checks Club settings has always made.</summary>
internal sealed class SetClubTableBuildingDefaults(IPlacementSettingsRepository repo, IMembershipQueries membership, TimeProvider clock) : ISetClubTableBuildingDefaults
{
    public async Task<Result<ClubTableBuildingDefaults>> SetAsync(ClubTableBuildingDefaults defaults, PersonId organiser, CancellationToken ct)
    {
        if (await membership.GetRoleAsync(organiser, ct) != RoleDto.Organiser)
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can change the club's defaults.");
        }

        if (Problem(defaults) is { } refused)
        {
            return refused;
        }

        await TableBuildingData.SetClubAsync(repo, defaults, clock.GetUtcNow(), ct);
        await repo.SaveAsync(ct);
        return Result<ClubTableBuildingDefaults>.Ok(defaults);
    }

    public static Refusal? Problem(ClubTableBuildingDefaults d) =>
        d.NewcomerNights is < 0 or > 52 ? Refuse.Invalid("settings-out-of-range", "One of the settings is outside its allowed range.")
        : new[] { d.Points.First, d.Points.Second, d.Points.Third, d.Points.Ok }.Any(v => v < 0) ? Refuse.Invalid("points-invalid", "Points can't be negative.")
        : d.TableBuilding is { Length: 0 or > 64 } ? Refuse.Invalid("option-invalid", "Choose one of the options offered.")
        : null;
}

/// <summary>
/// When a night opens Seating fixes its table building strategy (the night's chosen one, else the club's default) and
/// its points per rank (the club's), so a later change to the club's defaults leaves it as it was (#117, FR-003, FR-006).
/// A night already fixed is left alone.
/// </summary>
internal sealed class FixNightTableBuilding(IPlacementSettingsRepository repo, IGameNightQueries nights, ISelectionQueries selection)
    : IDomainEventHandler<GameNightOpened>
{
    public async Task HandleAsync(GameNightOpened domainEvent, CancellationToken cancellationToken)
    {
        // The defaults in force when the night opened, however late this runs (#117).
        await TableBuildingData.NightStrategyAsync(repo, nights, domainEvent.GameNightId, domainEvent.OccurredAt, cancellationToken);
        await TableBuildingData.NightPointsAsync(repo, selection, domainEvent.GameNightId, domainEvent.OccurredAt, cancellationToken);
    }
}

/// <summary>
/// The copy-first move (#117, FR-002): on the first start after the upgrade, each table building default Seating does
/// not hold yet is copied from Membership's club settings, value for value. A second run changes nothing. Membership's
/// columns stay, and are still written, until a later release drops them.
/// </summary>
internal sealed class CopyClubTableBuildingDefaults(IPlacementSettingsRepository repo, IMembershipQueries membership) : IUpgradeStep
{
    public async Task RunAsync(CancellationToken ct)
    {
        var all = await repo.GetAllAsync(ct);
        var club = await membership.GetClubSettingsAsync(ct);
        var copies = new List<(string Key, string Value)>();
        if (!all.ContainsKey(TableBuildingData.ClubStrategyKey))
        {
            copies.Add((TableBuildingData.ClubStrategyKey, club.TableBuilding));
        }

        if (!all.ContainsKey(TableBuildingData.ClubPointsKey))
        {
            copies.Add((TableBuildingData.ClubPointsKey, TableBuildingData.PointsText(new PointsPerRank(club.Borda.First, club.Borda.Second, club.Borda.Third, club.Borda.Ok))));
        }

        if (!all.ContainsKey(TableBuildingData.ClubNewcomerNightsKey))
        {
            copies.Add((TableBuildingData.ClubNewcomerNightsKey, club.NewcomerNights.ToString(CultureInfo.InvariantCulture)));
        }

        foreach (var (key, value) in copies)
        {
            await repo.SetAsync(key, value, ct);
        }

        if (copies.Count > 0)
        {
            await repo.SaveAsync(ct);
        }
    }
}

/// <summary>
/// The upgrade for nights opened before a night kept its own table building strategy (#55 FR-004a, moved to Seating by
/// #117 FR-008): every open night Seating has fixed no strategy for takes GameNights' stored one, else Seating's
/// default. A fixed strategy is never changed, closed and cancelled nights are left alone, and a second run changes nothing.
/// </summary>
internal sealed class FillNightTableBuilding(IPlacementSettingsRepository repo, IGameNightQueries nights) : IUpgradeStep
{
    public async Task RunAsync(CancellationToken ct)
    {
        var all = await repo.GetAllAsync(ct);
        var club = TableBuildingData.Club(all).TableBuilding;
        var empty = (await nights.GetOpenAsync(ct)).Where(n => !all.ContainsKey(TableBuildingData.NightStrategyKey(n.Id))).ToList();
        foreach (var night in empty)
        {
            await repo.SetAsync(TableBuildingData.NightStrategyKey(night.Id), night.TableBuilding ?? club, ct);
        }

        if (empty.Count > 0)
        {
            await repo.SaveAsync(ct);
        }
    }
}
