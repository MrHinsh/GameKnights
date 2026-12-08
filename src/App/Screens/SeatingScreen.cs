using BoardGameClub.App.Auth;
using BoardGameClub.GameNights.Contracts;
using BoardGameClub.Games.Contracts;
using BoardGameClub.Membership.Contracts;
using BoardGameClub.People.Contracts;
using BoardGameClub.Seating.Application;
using BoardGameClub.Seating.Contracts;
using BoardGameClub.Selection.Contracts;
using BoardGameClub.SharedKernel;
using BoardGameClub.Web.Api;

namespace BoardGameClub.App.Screens;

/// <summary>
/// The organiser seating screen and the read-only tables link (FR-022 to FR-026). Composes
/// GameNights, Selection, Seating, People and Games; the rules live in the modules.
/// </summary>
public sealed class SeatingScreen(
    IGameNightQueries nights,
    IMembershipQueries membership,
    ISelectionQueries selection,
    IChooseGamesThatRun choose,
    IArrangeSeating seating,
    ISeatingQueries published,
    IPeopleQueries people,
    IGameQueries games,
    ITableLinks tableLinks,
    CurrentMember current)
{
    public async Task<ApiResult<SeatingView>> GetCurrentAsync(CancellationToken ct)
    {
        var night = await nights.GetCurrentAsync(ct);
        return night is null
            ? ApiResult<SeatingView>.Fail("night-not-found", "There is no game night coming up.")
            : await GetAsync(night.Id, ct);
    }

    public async Task<ApiResult<SeatingView>> GetAsync(GameNightId night, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } organiser)
        {
            return SignInFirst<SeatingView>();
        }

        var draft = await seating.GetDraftAsync(night, organiser, ct);
        return draft.IsSuccess ? ApiResult<SeatingView>.Success(await ViewAsync(draft.Value!, ct)) : OpenLinkScreen.Fail<SeatingView>(draft.Refusal!);
    }

    public async Task<ApiResult<SeatingView>> ChooseGamesThatRunAsync(GameNightId night, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } organiser)
        {
            return SignInFirst<SeatingView>();
        }

        var chosen = await choose.ChooseAsync(night, organiser, ct);
        return chosen.IsSuccess ? await GetAsync(night, ct) : OpenLinkScreen.Fail<SeatingView>(chosen.Refusal!);
    }

    public Task<ApiResult<SeatingView>> SeatAsync(GameNightId night, PersonId person, int tableNo, CancellationToken ct) =>
        ChangeAsync(organiser => seating.SeatAsync(night, person, tableNo, organiser, ct), ct);

    public Task<ApiResult<SeatingView>> UnseatAsync(GameNightId night, PersonId person, CancellationToken ct) =>
        ChangeAsync(organiser => seating.UnseatAsync(night, person, organiser, ct), ct);

    public Task<ApiResult<SeatingView>> OverrideTableAsync(GameNightId night, int tableNo, PersonId host, int min, int max, CancellationToken ct) =>
        ChangeAsync(organiser => seating.OverrideTableAsync(night, tableNo, host, min, max, organiser, ct), ct);

    public async Task<ApiResult<PublishView>> PublishAsync(GameNightId night, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } organiser)
        {
            return SignInFirst<PublishView>();
        }

        var result = await seating.PublishAsync(night, organiser, ct);
        if (!result.IsSuccess)
        {
            return OpenLinkScreen.Fail<PublishView>(result.Refusal!);
        }

        var r = result.Value!;
        var names = await people.GetManyAsync(r.Changed.Concat(r.Unseated), ct);
        string Name(PersonId p) => names.TryGetValue(p, out var s) ? s.DisplayName : "someone";
        return ApiResult<PublishView>.Success(new PublishView(
            r.First, r.Changed.Select(Name).Order(StringComparer.CurrentCulture).ToList(), r.Unseated.Select(Name).ToList(), r.TablesBelowMinimum));
    }

    /// <summary>The tables members see through the signed link: first names only, no sign-in.</summary>
    public async Task<ApiResult<PublicTablesView>> GetPublishedAsync(string token, CancellationToken ct)
    {
        if (tableLinks.Read(token) is not { } nightId)
        {
            return ApiResult<PublicTablesView>.Fail("link-invalid", "This tables link has expired or is not valid. Ask an organiser for the latest one.");
        }

        var night = await nights.GetAsync(nightId, ct);
        var tables = await published.GetPublishedAsync(nightId, ct);
        if (night is null || tables is null)
        {
            return ApiResult<PublicTablesView>.Fail("not-published", "The tables haven't been published yet. Check back later.");
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        return ApiResult<PublicTablesView>.Success(new PublicTablesView(
            settings.Name, night.Date, night.StartTime, night.Venue, await PublicAsync(nightId, tables, ct)));
    }

    /// <summary>A signed link to a night's tables, valid until a week after the night ends (research R8).</summary>
    public async Task<string> TablesLinkAsync(GameNightDto night, CancellationToken ct)
    {
        var settings = await membership.GetClubSettingsAsync(ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        var ends = night.Date.ToDateTime(night.ClosingTime);
        var expires = new DateTimeOffset(ends, zone.GetUtcOffset(ends)).AddDays(7);
        return "/t/" + tableLinks.Create(night.Id, expires);
    }

    private async Task<ApiResult<SeatingView>> ChangeAsync(Func<PersonId, Task<Result<SeatingDto>>> change, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } organiser)
        {
            return SignInFirst<SeatingView>();
        }

        var result = await change(organiser);
        return result.IsSuccess ? ApiResult<SeatingView>.Success(await ViewAsync(result.Value!, ct)) : OpenLinkScreen.Fail<SeatingView>(result.Refusal!);
    }

    private async Task<SeatingView> ViewAsync(SeatingDto s, CancellationToken ct)
    {
        var night = (await nights.GetAsync(s.GameNightId, ct))!;
        var settings = await membership.GetClubSettingsAsync(ct);
        var sheet = await selection.GetScoreSheetAsync(s.GameNightId, ct);
        var running = (await selection.GetGamesThatRunAsync(s.GameNightId, ct)).Select(g => g.GameId).ToHashSet();
        var gameNames = await GameNamesAsync(sheet.Games.Select(g => g.GameId).Concat(s.Draft.Select(t => t.GameId)), ct);
        var tableName = await TableNamesAsync(s.GameNightId, gameNames, ct);
        var names = await people.GetManyAsync(s.Draft.SelectMany(t => t.Seats.Append(t.Host)).Concat(s.Unseated), ct);
        PersonView Person(PersonId p) => names.TryGetValue(p, out var x) ? OpenLinkScreen.ToView(x) : new PersonView(p.Value, "Unknown", false);

        return new SeatingView(
            s.GameNightId.Value,
            settings.Name,
            night.Date,
            sheet.Method,
            sheet.Games.Select(g => new ScoreView(gameNames.GetValueOrDefault(g.GameId, "?"), g.Score, g.Supporters, g.Elected, running.Contains(g.GameId))).ToList(),
            s.Draft.Select(t => new SeatingTableView(t.TableNo, tableName(t.GameId, t.Host), Person(t.Host), t.MinPlayers, t.MaxPlayers, t.Seats.Select(Person).ToList())).ToList(),
            s.Unseated.Select(Person).ToList(),
            s.TablesBelowMinimum,
            await PublicAsync(s.GameNightId, s.Draft, ct),
            s.Published is not null,
            s.HasUnpublishedChanges,
            s.PublishedAt,
            await TablesLinkAsync(night, ct));
    }

    private async Task<IReadOnlyList<PublicTableView>> PublicAsync(GameNightId nightId, IReadOnlyList<TableDto> tables, CancellationToken ct)
    {
        var tableName = await TableNamesAsync(nightId, await GameNamesAsync(tables.Select(t => t.GameId), ct), ct);
        var names = await people.GetManyAsync(tables.SelectMany(t => t.Seats.Append(t.Host)), ct);
        string First(PersonId p) => names.TryGetValue(p, out var x) ? OpenLinkScreen.FirstName(x.DisplayName) : "?";
        return tables.Select(t => new PublicTableView(
            t.TableNo, tableName(t.GameId, t.Host), First(t.Host), t.Seats.Select(First).ToList())).ToList();
    }

    /// <summary>A table's game as "Game + Expansion", with the expansions its host brings (FR-037).</summary>
    private async Task<Func<GameId, PersonId, string>> TableNamesAsync(GameNightId nightId, Dictionary<GameId, string> gameNames, CancellationToken ct)
    {
        var offered = await selection.GetOfferedGamesAsync(nightId, ct);
        return (game, host) =>
        {
            var name = gameNames.GetValueOrDefault(game, "?");
            var expansions = offered.FirstOrDefault(o => o.GameId == game)?.Hosts
                .FirstOrDefault(h => h.Host == host)?.Expansions ?? [];
            return expansions.Count == 0 ? name : $"{name} + {string.Join(" + ", expansions.Select(e => e.Name))}";
        };
    }

    private async Task<Dictionary<GameId, string>> GameNamesAsync(IEnumerable<GameId> ids, CancellationToken ct) =>
        (await games.GetManyAsync(ids.Distinct().ToList(), ct)).ToDictionary(kv => kv.Key, kv => kv.Value.Name);

    private static ApiResult<T> SignInFirst<T>() => ApiResult<T>.Fail("organisers-only", "Sign in as an organiser to seat people.");
}
