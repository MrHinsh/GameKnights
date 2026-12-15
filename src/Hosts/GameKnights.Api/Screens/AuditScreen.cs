using System.Globalization;
using GameKnights.Api.Auth;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Api.Screens;

/// <summary>
/// The audit viewer (FR-031): who did what, when and through which channel, filtered by night, person,
/// kind and date, a page at a time. Organisers only. Membership keeps the trail; names of people, nights
/// and games are filled in from People, GameNights and Games.
/// </summary>
public sealed class AuditScreen(
    IMembershipQueries membership,
    IPeopleQueries people,
    IGameNightQueries nights,
    IGameQueries games,
    IScheduleNights schedule,
    CurrentMember current)
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-GB");

    public async Task<ApiResult<AuditView>> GetAsync(AuditQuery query, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me || await membership.GetRoleAsync(me, ct) != RoleDto.Organiser)
        {
            return ApiResult<AuditView>.Fail("organisers-only", "Only organisers can see the audit trail.");
        }

        if (query.From is { } f && query.To is { } t && t < f)
        {
            return ApiResult<AuditView>.Fail("dates-invalid", "The end date is before the start date.");
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        DateTimeOffset StartOf(DateOnly d)
        {
            var local = d.ToDateTime(TimeOnly.MinValue);
            return new DateTimeOffset(local, zone.GetUtcOffset(local));
        }

        var page = Math.Max(1, query.Page);
        var size = Math.Clamp(query.PageSize, 1, 200);
        var found = await membership.FindAuditAsync(new AuditFilter(
            query.NightId?.ToString(),
            query.PersonId is { } p ? new PersonId(p) : null,
            string.IsNullOrWhiteSpace(query.Kind) ? null : query.Kind.Trim(),
            query.From is { } from ? StartOf(from) : null,
            query.To is { } to ? StartOf(to.AddDays(1)) : null,
            (page - 1) * size,
            size), ct);

        var names = await NamesAsync(found.Entries, me, ct);
        string Name(string part) => Guid.TryParse(part, out var g) && names.TryGetValue(g, out var n) ? n : part;

        var rows = found.Entries.Select(e => new AuditRowView(
            e.At,
            TimeZoneInfo.ConvertTime(e.At, zone).ToString("ddd d MMM yyyy, HH:mm", En),
            e.Actor?.Value,
            e.Actor is { } a ? Name(a.ToString()) : e.Channel == Channel.OpenLink ? "Someone on the club link" : "The app",
            e.Channel.ToString(),
            e.Action,
            string.Join(" / ", e.Subject.Split('/').Select(Name)),
            Hide(e) ? null : e.Before,
            Hide(e) ? "Details hidden: a Keep-apart pair. Expand to see them." : e.After,
            OriginLabel(e.Origin),
            e.Visibility == AuditVisibility.Restricted)).ToList();
        bool Hide(AuditEntryDto e) => e.Visibility == AuditVisibility.Restricted && !query.Expand;

        var upcoming = await nights.GetUpcomingAsync(ct);
        var nightChoices = upcoming.Select(n => new AuditChoiceView(n.Id.Value, NightName(n))).ToList();
        if (query.NightId is { } chosen && nightChoices.All(c => c.Id != chosen) && await nights.GetAsync(new GameNightId(chosen), ct) is { } past)
        {
            nightChoices.Insert(0, new AuditChoiceView(past.Id.Value, NightName(past)));
        }

        var everyone = (await people.GetAccountsAsync(ct)).Concat(await people.GetNameOnlyMembersAsync(ct))
            .Select(x => new AuditChoiceView(x.Id.Value, x.DisplayName))
            .OrderBy(x => x.Name, StringComparer.CurrentCulture)
            .ToList();

        return ApiResult<AuditView>.Success(new AuditView(rows, found.Total, page, size, found.Actions, nightChoices, everyone));
    }

    /// <summary>Readable origin (T263); entries from before origins were kept say so rather than guess.</summary>
    private static string OriginLabel(Origin? origin) => origin switch
    {
        Origin.Screen => "A screen",
        Origin.Api => "The API",
        Origin.Mcp => "An AI assistant",
        Origin.System => "The app",
        _ => "Not recorded",
    };

    private static string NightName(GameNightDto n) => $"{n.Name ?? "Game night"} {n.Date.ToString("ddd d MMM yyyy", En)}";

    /// <summary>Names for every id on the page: people, then nights, then series, then games; an id that is none of these stays as it is.</summary>
    private async Task<Dictionary<Guid, string>> NamesAsync(IReadOnlyList<AuditEntryDto> entries, PersonId me, CancellationToken ct)
    {
        var ids = entries.SelectMany(e => e.Subject.Split('/').Append(e.Actor?.ToString() ?? ""))
            .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
            .Where(g => g != Guid.Empty)
            .ToHashSet();
        var names = (await people.GetManyAsync(ids.Select(g => new PersonId(g)), ct)).ToDictionary(kv => kv.Key.Value, kv => kv.Value.DisplayName);
        foreach (var id in ids.Where(g => !names.ContainsKey(g)).ToList())
        {
            if (await nights.GetAsync(new GameNightId(id), ct) is { } night)
            {
                names[id] = NightName(night);
            }
        }

        // A series shows its name, never its id.
        if (ids.Any(g => !names.ContainsKey(g)) && (await schedule.ListSeriesAsync(me, ct)).Value is { } series)
        {
            foreach (var s in series.Where(s => ids.Contains(s.Id) && !names.ContainsKey(s.Id)))
            {
                names[s.Id] = $"Series: {s.Name}";
            }
        }

        var rest = ids.Where(g => !names.ContainsKey(g)).Select(g => new GameId(g)).ToList();
        if (rest.Count > 0)
        {
            foreach (var (gameId, game) in await games.GetManyAsync(rest, ct))
            {
                names[gameId.Value] = game.Name;
            }
        }

        return names;
    }
}
