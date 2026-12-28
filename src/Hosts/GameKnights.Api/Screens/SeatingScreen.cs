using GameKnights.Api.Auth;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Api.Client;

namespace GameKnights.Api.Screens;

/// <summary>
/// The organiser seating screen and the published tables members see through the club link (FR-022 to FR-026). Composes
/// GameNights, Selection, Seating, People and Games; the rules live in the modules.
/// </summary>
public sealed class SeatingScreen(
    IGameNightQueries nights,
    IMembershipQueries membership,
    ISelectionQueries selection,
    IArrangeSeating seating,
    IRegister register,
    ISeatingQueries published,
    IPeopleQueries people,
    IGameQueries games,
    IClubLink clubLink,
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
        return draft.IsSuccess ? ApiResult<SeatingView>.Success(await ViewAsync(draft.Value!, organiser, ct)) : OpenLinkScreen.Fail<SeatingView>(draft.Refusal!);
    }

    /// <summary>The organiser ticks the games that run (FR-021).</summary>
    public Task<ApiResult<SeatingView>> SetGamesThatRunAsync(GameNightId night, IReadOnlyList<Guid> offerIds, CancellationToken ct) =>
        ChangeAsync(organiser => seating.SetGamesThatRunAsync(night, offerIds, organiser, ct), ct);

    /// <summary>Run a table building strategy (By hand or Borda) and take its draft.</summary>
    public Task<ApiResult<SeatingView>> BuildAsync(GameNightId night, string strategy, int? gamesToRun, CancellationToken ct) =>
        ChangeAsync(organiser => seating.BuildAsync(night, strategy, gamesToRun, organiser, ct), ct);

    /// <summary>Run a strategy and keep its draft to compare, leaving the draft as it is (T134).</summary>
    public Task<ApiResult<SeatingView>> ProposeAsync(GameNightId night, string strategy, int? gamesToRun, CancellationToken ct) =>
        ChangeAsync(organiser => seating.ProposeAsync(night, strategy, gamesToRun, organiser, ct), ct);

    public Task<ApiResult<SeatingView>> AdoptAsync(GameNightId night, Guid proposalId, CancellationToken ct) =>
        ChangeAsync(organiser => seating.AdoptAsync(night, proposalId, organiser, ct), ct);

    public Task<ApiResult<SeatingView>> SetGamesToRunAsync(GameNightId night, int? count, CancellationToken ct) =>
        ChangeAsync(organiser => seating.SetGamesToRunAsync(night, count, organiser, ct), ct);

    public Task<ApiResult<SeatingView>> SetPointsAsync(GameNightId night, PointsPerRank? points, CancellationToken ct) =>
        ChangeAsync(organiser => seating.SetPointsAsync(night, points, organiser, ct), ct);

    public Task<ApiResult<SeatingView>> AddTableAsync(GameNightId night, Guid offerId, CancellationToken ct) =>
        ChangeAsync(organiser => seating.AddTableAsync(night, offerId, organiser, ct), ct);

    public Task<ApiResult<SeatingView>> RemoveTableAsync(GameNightId night, int tableNo, CancellationToken ct) =>
        ChangeAsync(organiser => seating.RemoveTableAsync(night, tableNo, organiser, ct), ct);

    public Task<ApiResult<SeatingView>> SwapGameAsync(GameNightId night, int tableNo, Guid offerId, CancellationToken ct) =>
        ChangeAsync(organiser => seating.SwapGameAsync(night, tableNo, offerId, organiser, ct), ct);

    /// <summary>Seat someone; a latecomer who hasn't signed up is signed up in the same step, by the organiser (audited as proxy).</summary>
    public Task<ApiResult<SeatingView>> SeatAsync(GameNightId night, PersonId person, int tableNo, CancellationToken ct) =>
        ChangeAsync(async organiser =>
        {
            var seated = await seating.SeatAsync(night, person, tableNo, organiser, ct);
            if (seated.IsSuccess || seated.Refusal!.Code != "not-registered")
            {
                return seated;
            }

            var signedUp = await register.RegisterAsync(night, person, organiser, Channel.Proxy, ct);
            return signedUp.IsSuccess ? await seating.SeatAsync(night, person, tableNo, organiser, ct) : signedUp.Refusal!;
        }, ct);

    /// <summary>Seat everyone not seated yet whose 1st choice is the table's game, up to the table's most players.</summary>
    public Task<ApiResult<SeatingView>> SeatFirstChoicesAsync(GameNightId night, int tableNo, CancellationToken ct) =>
        ChangeAsync(organiser => seating.SeatFirstChoicesAsync(night, tableNo, organiser, ct), ct);

    public Task<ApiResult<SeatingView>> UnseatAsync(GameNightId night, PersonId person, CancellationToken ct) =>
        ChangeAsync(organiser => seating.UnseatAsync(night, person, organiser, ct), ct);

    public Task<ApiResult<SeatingView>> OverrideTableAsync(GameNightId night, int tableNo, PersonId? host, int min, int max, CancellationToken ct) =>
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
        var breaks = r.Breaks ?? [];
        var names = await people.GetManyAsync(r.Changed.Concat(r.Unseated).Concat(breaks.Select(b => b.PersonId)), ct);
        string Name(PersonId p) => names.TryGetValue(p, out var s) ? s.DisplayName : "someone";
        var tables = await published.GetPublishedAsync(night, ct) ?? [];
        var gameNames = await GameNamesAsync(tables.Select(t => t.GameId), ct);
        string Game(int tableNo) => tables.FirstOrDefault(t => t.TableNo == tableNo) is { } t ? gameNames.GetValueOrDefault(t.GameId, $"table {tableNo}") : $"table {tableNo}";
        return ApiResult<PublishView>.Success(new PublishView(
            r.First, r.Changed.Select(Name).Order(StringComparer.CurrentCulture).ToList(), r.Unseated.Select(Name).ToList(), r.TablesBelowMinimum,
            breaks.SelectMany(b => b.Results.Select(x => $"{Name(b.PersonId)} at {Game(b.TableNo)}: {x.Reason}")).ToList()));
    }

    /// <summary>
    /// The table analyses of the draft and each kept proposal, names in place of ids (FR-041, T109). No screen
    /// shows them until their board is approved; the API and the MCP server serve them.
    /// </summary>
    public async Task<ApiResult<TableAnalysesView>> AnalysesAsync(GameNightId night, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } organiser)
        {
            return SignInFirst<TableAnalysesView>();
        }

        var result = await seating.GetAnalysesAsync(night, organiser, ct);
        if (!result.IsSuccess)
        {
            return OpenLinkScreen.Fail<TableAnalysesView>(result.Refusal!);
        }

        var lines = result.Value!.Drafts.SelectMany(d => d.Analyses).SelectMany(a => a.Lines).SelectMany(l => new[] { l.Label, l.Value }).ToList();
        var named = WarningText.Named(lines);
        var names = await people.GetManyAsync(named.People, ct);
        var gameNames = await GameNamesAsync(named.Games, ct);
        var strategies = (await seating.GetVotersAsync(night, organiser, ct)).Value?.Strategies ?? [];
        string Words(string text) => WarningText.Resolve(text, p => names.TryGetValue(p, out var x) ? x.DisplayName : "someone", g => gameNames.GetValueOrDefault(g, "a game"));
        return ApiResult<TableAnalysesView>.Success(new TableAnalysesView(night.Value, result.Value.Drafts.Select(d => new DraftAnalysesView(
            d.ProposalId,
            d.ProposalId is null ? "Your draft" : strategies.FirstOrDefault(s => s.Name == d.Strategy)?.DisplayName ?? d.Strategy,
            d.Analyses.Select(a => new TableAnalysisView(a.Name, a.DisplayName, a.Lines.Select(l => l with { Label = Words(l.Label), Value = Words(l.Value) }).ToList())).ToList())).ToList()));
    }

    /// <summary>A night's published tables as members see them through the club link: each person by "Your name", no sign-in; null until published.</summary>
    public async Task<IReadOnlyList<PublicTableView>?> PublishedTablesAsync(GameNightId nightId, CancellationToken ct) =>
        (await PublicAsync(await published.GetPublishedAsync([nightId], ct), ct)).GetValueOrDefault(nightId);

    /// <summary>The same for the published tables of many nights, with one query for each kind of data.</summary>
    public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<PublicTableView>>> PublishedTablesAsync(
        IReadOnlyDictionary<GameNightId, IReadOnlyList<TableDto>> tables, CancellationToken ct) => PublicAsync(tables, ct);

    /// <summary>One table's game as its members see it: "Game + Expansion".</summary>
    public async Task<string> GameNameAsync(GameNightId night, TableDto table, CancellationToken ct) =>
        TableNames(await selection.GetOfferedGamesAsync(night, ct), await GameNamesAsync([table.GameId], ct))(table.GameId, table.Host);

    /// <summary>Where members see a night's tables: the club link, opened on that night.</summary>
    public async Task<string> TablesLinkAsync(GameNightDto night, CancellationToken ct) =>
        $"/n/{Uri.EscapeDataString(await clubLink.GetTokenAsync(ct))}/nights/{night.Id.Value}";

    private async Task<ApiResult<SeatingView>> ChangeAsync(Func<PersonId, Task<Result<SeatingDto>>> change, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } organiser)
        {
            return SignInFirst<SeatingView>();
        }

        var result = await change(organiser);
        return result.IsSuccess ? ApiResult<SeatingView>.Success(await ViewAsync(result.Value!, organiser, ct)) : OpenLinkScreen.Fail<SeatingView>(result.Refusal!);
    }

    private async Task<SeatingView> ViewAsync(SeatingDto s, PersonId organiser, CancellationToken ct)
    {
        var night = (await nights.GetAsync(s.GameNightId, ct))!;
        var settings = await membership.GetClubSettingsAsync(ct);
        var voters = (await seating.GetVotersAsync(s.GameNightId, organiser, ct)).Value!;
        var named = WarningText.Named((s.Warnings ?? []).Concat((s.Proposals ?? []).SelectMany(p => p.Warnings)));
        var details = await games.GetManyAsync(voters.Offers.Select(g => g.GameId).Concat(s.Draft.Select(t => t.GameId)).Concat(named.Games).Distinct().ToList(), ct);
        var gameNames = details.ToDictionary(kv => kv.Key, kv => kv.Value.Name);
        var offered = await selection.GetOfferedGamesAsync(s.GameNightId, ct);
        var tableName = TableNames(offered, gameNames);
        var learn = Learning(offered);
        var names = await people.GetManyAsync(
            s.Draft.SelectMany(t => t.Seats.Append(t.Host)).Concat(s.Unseated).Concat(voters.Offers.Select(o => o.Host)).Concat(voters.Ballots.Select(b => b.Voter))
                .Concat(named.People), ct);
        PersonView Person(PersonId p) => names.TryGetValue(p, out var x) ? OpenLinkScreen.ToView(x) : new PersonView(p.Value, "Unknown", false);
        // What a strategy could not satisfy names people and games by id; the organiser reads names (FR-045).
        string Words(string warning) => WarningText.Resolve(warning, p => Person(p).Name, g => gameNames.GetValueOrDefault(g, "a game"));
        var First = OpenLinkScreen.ShownNames(names);
        List<string> Firsts(IEnumerable<PersonId> ps) => ps.Select(First).Order(StringComparer.CurrentCulture).ToList();
        var ballots = voters.Ballots.ToDictionary(b => b.Voter);
        var runningGames = s.Draft.Select(t => t.GameId).ToHashSet();
        string GameName(GameId g) => gameNames.GetValueOrDefault(g, "?");
        string[] places = ["1st", "2nd", "3rd"];

        string Picks(PersonId p)
        {
            // Any game in place of picks (#113, FR-021), and how heavy where they said (FR-027); "No picks" is only for someone who chose nothing.
            if (ballots.TryGetValue(p, out var b) && b.AnyGame)
            {
                return AnyGameWords.NotSeated(HowHeavy(p));
            }

            if (b is null || (!b.Choices.Any() && b.Ok.Count == 0))
            {
                return "No picks";
            }

            var picks = b.Choices.Where(c => c.Place < 3).Select(c => $"{places[c.Place]} {GameName(c.Game)}{(runningGames.Contains(c.Game) ? "" : " (not running)")}");
            var line = string.Join(" · ", picks);
            return line.Length > 0 ? line : "OK with " + string.Join(", ", b.Ok.Select(GameName));
        }

        string Note(TableDto t, PersonId p)
        {
            if (p == t.Host)
            {
                return "Host";
            }

            if (!ballots.TryGetValue(p, out var b))
            {
                return "";
            }

            // Someone on any game says so, unless the organiser seated them at a game they marked "Not for me" (FR-021).
            return b.PlaceOf(t.GameId) is { } i && i < 3 ? places[i]
                : b.Ok.Contains(t.GameId) ? "OK"
                : b.AnyGame ? (NotForMe(p).Contains(t.GameId.Value) ? "Not for me" : AnyGameWords.Badge(HowHeavy(p)))
                : "";
        }

        bool OnAnyGame(PersonId p) => ballots.TryGetValue(p, out var b) && b.AnyGame;
        string? HowHeavy(PersonId p) => ballots.TryGetValue(p, out var b) ? b.PreferredComplexity?.ToString() : null;
        IReadOnlyList<Guid> NotForMe(PersonId p) => ballots.TryGetValue(p, out var b) ? [.. (b.No ?? []).Select(g => g.Value)] : [];
        SeatedView Seated(PersonId p)
        {
            var x = Person(p);
            return new SeatedView(x.Id, x.Name, x.HasAccount, OnAnyGame(p), NotForMe(p), HowHeavy(p));
        }

        // Placement rules on each seat (FR-045): a hard rule's block is a warning, a soft rule's prefer a hint; newcomers flagged (FR-022b).
        var newcomers = (s.Newcomers ?? []).ToHashSet();
        IReadOnlyList<SeatRuleView> SeatRules(int tableNo) =>
        [
            .. (s.SeatRules ?? []).Where(r => r.TableNo == tableNo).SelectMany(r => r.Results.Select(x =>
                new SeatRuleView(r.PersonId.Value, x.Rule, x.Verdict == PlacementVerdict.Block, x.Reason))),
            .. s.Draft.First(t => t.TableNo == tableNo).Seats.Where(newcomers.Contains).Select(p => new SeatRuleView(p.Value, "Newcomer", false, "New to the club")),
        ];

        Guid? OfferOf(TableDto t) => voters.Offers.FirstOrDefault(o => o.GameId == t.GameId && o.Host == t.Host)?.OfferId;
        int? TableNoOf(PersonId p) => s.Draft.FirstOrDefault(d => d.Seats.Contains(p))?.TableNo;
        // Who wants this (T280): everyone who voted for the table's game, best place first, with where they sit now; then the
        // people on any game, who can fill a seat, but for those who marked this game "Not for me" (FR-021).
        List<WantView> WantsOf(TableDto t) =>
        [
            .. voters.Ballots
                .Select(b => (b.Voter, Place: b.PlaceOf(t.GameId) is { } i && i < 3 ? i : b.Ok.Contains(t.GameId) ? 3 : -1))
                .Where(x => x.Place >= 0)
                .OrderBy(x => x.Place)
                .Select(x => new WantView(Person(x.Voter), x.Place, TableNoOf(x.Voter), No: NotForMe(x.Voter))),
            .. voters.Ballots
                .Where(b => b.AnyGame && !NotForMe(b.Voter).Contains(t.GameId.Value))
                .Select(b => new WantView(Person(b.Voter), null, TableNoOf(b.Voter), AnyGame: true, No: NotForMe(b.Voter), HowHeavy(b.Voter))),
        ];
        bool? TableTeachOf(TableDto t) => offered.FirstOrDefault(o => o.GameId == t.GameId)?.Hosts.FirstOrDefault(h => h.Host == t.Host)?.TableTeach;

        List<PickView> Ranked(PersonId p)
        {
            if (!ballots.TryGetValue(p, out var b))
            {
                return [];
            }

            IEnumerable<PickView> At(GameId g, int place) =>
                voters.Offers.Where(o => o.GameId == g).Select(o => new PickView(o.OfferId, tableName(o.GameId, o.Host), place));
            // Each choice at the place it holds (#113, FR-018).
            return [.. b.Choices.Where(c => c.Place < 3).SelectMany(c => At(c.Game, c.Place)), .. b.Ok.Where(g => b.PlaceOf(g) is not < 3).SelectMany(g => At(g, 3))];
        }

        decimal PointsOf(GameId g) => voters.Offers.FirstOrDefault(o => o.GameId == g)?.Points ?? 0;

        var build = new BuildTablesView(
            voters.Points,
            voters.TableLimit,
            voters.Strategies.Select(x => new StrategyView(x.Name, x.DisplayName, x.HowItWorks, x.PlainName, x.Plainly, x.Disallowed)).ToList(),
            voters.DefaultStrategy,
            voters.Offers.Select(o => new OfferPointsView(
                o.OfferId, o.GameId.Value, tableName(o.GameId, o.Host), Person(o.Host), o.Points, o.Runs, Firsts(o.First), Firsts(o.Second), Firsts(o.Third), Firsts(o.Ok))).ToList(),
            s.Unseated.Select(p => new UnseatedView(Person(p), Picks(p), Ranked(p), OnAnyGame(p), NotForMe(p), HowHeavy(p))).ToList(),
            (s.Warnings ?? []).Select(Words).ToList(),
            (s.Proposals ?? []).Reverse().Select(p => new ProposalView(
                p.Id,
                voters.Strategies.FirstOrDefault(x => x.Name == p.Strategy)?.DisplayName ?? p.Strategy,
                p.GamesToRun,
                p.At,
                p.Tables.Select(t => new ProposalTableView(t.TableNo, tableName(t.GameId, t.Host), First(t.Host), t.Seats.Select(First).ToList())).ToList(),
                p.Tables.Sum(t => t.Seats.Count),
                Firsts(p.Unseated),
                p.Warnings.Select(Words).ToList(),
                p.Tables.Sum(t => t.Seats.Count(x => ballots.TryGetValue(x, out var b) && b.PlaceOf(t.GameId) == 0)))).ToList(),
            s.GamesToRun,
            s.NightPoints is not null);

        return new SeatingView(
            s.GameNightId.Value,
            settings.Name,
            night.Date,
            build,
            s.Draft.Select(t => new SeatingTableView(
                t.TableNo, t.GameId.Value, tableName(t.GameId, t.Host), Person(t.Host), t.MinPlayers, t.MaxPlayers, t.Seats.Select(Seated).ToList(),
                PointsOf(t.GameId), t.Seats.Select(p => Note(t, p)).ToList(), learn(t.GameId, t.Host).Teaching, learn(t.GameId, t.Host).TutorialLink,
                SeatRules(t.TableNo), OfferOf(t), TableTeachOf(t), WantsOf(t),
                details.GetValueOrDefault(t.GameId)?.Weight ?? 0)).ToList(),
            s.Unseated.Select(Person).ToList(),
            s.TablesBelowMinimum,
            Public(s.Draft, tableName, learn, First),
            s.Published is not null,
            s.HasUnpublishedChanges,
            s.PublishedAt,
            await TablesLinkAsync(night, ct),
            Board(s, voters, offered, tableName, Person),
            await NightsAsync(night, ct));
    }

    /// <summary>The open nights not yet past, soonest first, for the night switcher; the night shown is always among them (T280).</summary>
    private async Task<IReadOnlyList<NightOptionView>> NightsAsync(GameNightDto shown, CancellationToken ct)
    {
        var open = (await nights.GetUpcomingAsync(ct)).Select(n => new NightOptionView(n.Id.Value, n.Date)).ToList();
        if (open.All(n => n.Id != shown.Id.Value))
        {
            open.Insert(0, new NightOptionView(shown.Id.Value, shown.Date));
        }

        return open;
    }

    /// <summary>History: the night's builds, newest first, with who built them and the method in plain words (T280, M138).</summary>
    public async Task<ApiResult<IReadOnlyList<TablesBuildView>>> BuildsAsync(GameNightId night, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } organiser)
        {
            return SignInFirst<IReadOnlyList<TablesBuildView>>();
        }

        var result = await seating.GetBuildsAsync(night, organiser, ct);
        if (!result.IsSuccess)
        {
            return OpenLinkScreen.Fail<IReadOnlyList<TablesBuildView>>(result.Refusal!);
        }

        var builds = result.Value!;
        var names = await people.GetManyAsync(builds.Select(b => b.By), ct);
        var strategies = (await seating.GetVotersAsync(night, organiser, ct)).Value?.Strategies ?? [];
        string Method(TablesBuildDto b) => b.Method == "Restore"
            ? "Restored"
            : strategies.FirstOrDefault(s => s.Name == b.Method) is { } s ? s.PlainName ?? s.DisplayName : b.Method;
        return ApiResult<IReadOnlyList<TablesBuildView>>.Success(builds.Select(b => new TablesBuildView(
            b.Id, b.At, names.TryGetValue(b.By, out var p) ? p.DisplayName : "someone", Method(b), b.SeatedCount, b.Draft.Count, b.ProblemCount, b.RestoredFrom)).ToList());
    }

    /// <summary>Restore an earlier build from History: it becomes the draft; after publishing, it only leaves changes to publish.</summary>
    public Task<ApiResult<SeatingView>> RestoreBuildAsync(GameNightId night, Guid buildId, CancellationToken ct) =>
        ChangeAsync(organiser => seating.RestoreBuildAsync(night, buildId, organiser, ct), ct);

    /// <summary>The board's method, changes by hand, first choices met and live problems and suggestions (T254).</summary>
    private static BoardView Board(
        SeatingDto s, VotersByGameDto voters, IReadOnlyList<OfferedGameDto> offered, Func<GameId, PersonId, string> tableName, Func<PersonId, PersonView> person)
    {
        bool Teaches(GameId g, PersonId host) =>
            offered.FirstOrDefault(o => o.GameId == g)?.Hosts.FirstOrDefault(h => h.Host == host)?.Teaching == TeachingChoice.WillingToTeach;
        var items = BoardCheck.Check(
            s.Draft.Select(t => new BoardTable(t.TableNo, t.GameId, t.Host, t.MaxPlayers, t.Seats, Teaches(t.GameId, t.Host))).ToList(),
            s.Unseated, s.SeatRules ?? [], s.Newcomers ?? [], voters.Ballots, s.NoWeight);
        string Name(PersonId p) => person(p).Name;
        string Where(int? no) => s.Draft.FirstOrDefault(t => t.TableNo == no) is { } t ? $"Table {t.TableNo}, {tableName(t.GameId, t.Host)}" : "";
        BoardItemView View(BoardItem i)
        {
            var last = i.People.Count > 0 ? i.People[^1] : (PersonId?)null;
            var who = last is { } p ? Name(p) : "";
            return i.Kind switch
            {
                BoardItemKind.KeepApart => new("KeepApart", "⊘", $"{Where(i.TableNo)}: a keep-apart pair", i.TableNo, last?.Value, $"Move {who} to…", i.People.Select(Name).ToList()),
                BoardItemKind.OverSeatLimit => new("OverSeatLimit", "▲", $"{Where(i.TableNo)}: over the seat limit", i.TableNo, last?.Value, $"Move {who} to…", i.People.Select(Name).ToList()),
                BoardItemKind.NotSeated => new("NotSeated", "○", $"{i.People.Count} {(i.People.Count == 1 ? "person" : "people")} not seated", null, i.People[0].Value, $"Seat {Name(i.People[0])} at…", i.People.Select(Name).ToList()),
                BoardItemKind.NewcomerAtHeavyGame => new("NewcomerAtHeavyGame", "ⓘ", $"{Where(i.TableNo)}: {who} is new and this is a heavy game", i.TableNo, last?.Value, $"Move {who} to…", [who]),
                BoardItemKind.NewcomerWithNoTeacher => new("NewcomerWithNoTeacher", "ⓘ", $"{Where(i.TableNo)}: {who} is new and nobody here teaches it", i.TableNo, last?.Value, $"Move {who} to…", [who]),
                BoardItemKind.NoWeight => new("NoWeight", "ⓘ", $"{Where(i.TableNo)}: no weight, so Newcomers off heavy games doesn't apply here", i.TableNo, null, "", []),
                _ => new("NeedsATeachWithNoTeacher", "ⓘ", $"{Where(i.TableNo)}: {who} needs a teach and nobody here teaches it", i.TableNo, last?.Value, $"Move {who} to…", [who]),
            };
        }

        // Only a 1st choice is a first choice to meet: a lone 3rd is not one (#113, FR-018).
        var firsts = voters.Ballots.SelectMany(b => b.Choices.Where(c => c.Place == 0).Select(c => (b.Voter, c.Game))).ToDictionary(x => x.Voter, x => x.Game);
        var met = s.Draft.Sum(t => t.Seats.Count(p => firsts.TryGetValue(p, out var g) && g == t.GameId));
        return new BoardView(
            s.AdoptedStrategy ?? "ByHand", s.AdoptedProposal, s.HandChanges, met, firsts.Count,
            items.Where(i => i.IsProblem).Select(View).ToList(), items.Where(i => !i.IsProblem).Select(View).ToList());
    }
    private async Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<PublicTableView>>> PublicAsync(
        IReadOnlyDictionary<GameNightId, IReadOnlyList<TableDto>> nights, CancellationToken ct)
    {
        if (nights.Count == 0)
        {
            return new Dictionary<GameNightId, IReadOnlyList<PublicTableView>>();
        }

        var all = nights.Values.SelectMany(t => t).ToList();
        var offered = await selection.GetOfferedGamesAsync(nights.Keys.ToList(), ct);
        var gameNames = await GameNamesAsync(all.Select(t => t.GameId), ct);
        var First = OpenLinkScreen.ShownNames(await people.GetManyAsync(all.SelectMany(t => t.Seats.Append(t.Host)), ct));
        return nights.ToDictionary(n => n.Key, n => (IReadOnlyList<PublicTableView>)
            Public(n.Value, TableNames(offered[n.Key], gameNames), Learning(offered[n.Key]), First));
    }

    private static List<PublicTableView> Public(
        IReadOnlyList<TableDto> tables, Func<GameId, PersonId, string> tableName, Func<GameId, PersonId, (string Teaching, string? TutorialLink)> learn, Func<PersonId, string> first) =>
        tables.Select(t => new PublicTableView(
            t.TableNo, tableName(t.GameId, t.Host), first(t.Host), t.Seats.Select(first).ToList(),
            learn(t.GameId, t.Host).Teaching, learn(t.GameId, t.Host).TutorialLink)).ToList();

    /// <summary>How a table's game is learned and its tutorial link, from its host's nomination (FR-012a, FR-012b).</summary>
    private static Func<GameId, PersonId, (string Teaching, string? TutorialLink)> Learning(IReadOnlyList<OfferedGameDto> offered) =>
        (game, host) =>
        {
            var nomination = offered.FirstOrDefault(o => o.GameId == game)?.Hosts.FirstOrDefault(h => h.Host == host);
            return ((nomination?.Teaching ?? TeachingChoice.WatchVideo).Words(), nomination?.TutorialLink);
        };

    /// <summary>A table's game as "Game + Expansion", with the expansions its host brings (FR-037).</summary>
    private static Func<GameId, PersonId, string> TableNames(IReadOnlyList<OfferedGameDto> offered, IReadOnlyDictionary<GameId, string> gameNames) =>
        (game, host) =>
        {
            var name = gameNames.GetValueOrDefault(game, "?");
            var expansions = offered.FirstOrDefault(o => o.GameId == game)?.Hosts
                .FirstOrDefault(h => h.Host == host)?.Expansions ?? [];
            return expansions.Count == 0 ? name : $"{name} + {string.Join(" + ", expansions.Select(e => e.Name))}";
        };

    private Task<IReadOnlyDictionary<GameId, string>> GameNamesAsync(IEnumerable<GameId> ids, CancellationToken ct) => games.GetNamesAsync(ids, ct);

    private static ApiResult<T> SignInFirst<T>() => ApiResult<T>.Fail("organisers-only", "Sign in as an organiser to seat people.");
}
