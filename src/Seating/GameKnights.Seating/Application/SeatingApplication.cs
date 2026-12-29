using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Domain;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.Application;

public interface ISeatingRepository
{
    Task<SeatingPlan?> GetAsync(GameNightId night, CancellationToken ct);
    /// <summary>Every game night's plan (one per night; a club has a few hundred at most).</summary>
    Task<IReadOnlyList<SeatingPlan>> GetAllAsync(CancellationToken ct);
    /// <summary>The published tables alone of each of these nights, without drafts and proposals; a night not published is left out.</summary>
    Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<Table>>> GetPublishedAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);
    /// <summary>How many tables the night has published, counted in the database with none of them read; null until they are published.</summary>
    Task<int?> CountPublishedTablesAsync(GameNightId night, CancellationToken ct);
    /// <summary>The points an organiser set for the night, without its tables and proposals; null when none are.</summary>
    Task<PointsPerRank?> GetPointsAsync(GameNightId night, CancellationToken ct);
    /// <summary>Which of these nights are published.</summary>
    Task<IReadOnlySet<GameNightId>> GetNightsWithPublishedTablesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);
    void Add(SeatingPlan plan);
    /// <summary>
    /// The night's plan, started and saved if it has none yet. Two requests that open a night's first plan at once
    /// both get the one plan that was saved.
    /// </summary>
    Task<SeatingPlan> GetOrStartAsync(GameNightId night, CancellationToken ct);
    /// <summary>The night's saved History entries, newest first, their tables counted in the database and no draft read.</summary>
    Task<IReadOnlyList<TablesBuildDto>> GetBuildsAsync(GameNightId night, CancellationToken ct);
    /// <summary>One of the night's saved History entries, with its draft; null when it is not this night's.</summary>
    Task<TablesBuild?> GetBuildAsync(GameNightId night, Guid build, CancellationToken ct);
    void AddBuild(TablesBuild build);
    IOutbox Outbox { get; }
    Task SaveAsync(CancellationToken ct);
}

internal static class SeatingMap
{
    public static TableDto ToDto(this Table t) => new(t.TableNo, t.GameId, t.Host, t.MinPlayers, t.MaxPlayers, t.Seats.ToList());

}

/// <summary>The table building strategies registered (a snapshot per night is T101).</summary>
public sealed record ChosenSeatingOptions(IReadOnlyCollection<ITableBuildingStrategy> Strategies, IReadOnlyCollection<ITableAnalysis>? Analyses = null);

/// <summary>The table building strategies and table analyses, through their slots' registries. Seating never names or creates an option itself.</summary>
public sealed class SeatingOptions(OptionRegistry<ITableBuildingStrategy> strategies, OptionRegistry<ITableAnalysis>? analyses = null)
{
    public Task<ChosenSeatingOptions> ChosenAsync(CancellationToken ct) => Task.FromResult(new ChosenSeatingOptions(strategies.All, analyses?.All ?? []));
}

/// <summary>
/// Seat people by hand and publish. Reads the games that run from Selection and the participants
/// from GameNights; writes only the Seating plan.
/// </summary>
public sealed class ArrangeSeating(
    ISeatingRepository repo, IMembershipQueries membership, IGameNightQueries nights, ISelectionQueries selection, SeatingOptions options, TimeProvider clock,
    IManagePlacementRules? placement = null,
    ILockPhases? phaseLock = null,
    IProposalRuleData? ruleData = null,
    IPlacementSettingsRepository? settings = null,
    OfferedGameWeights? gameWeights = null)
    : IArrangeSeating
{
    public async Task<Result<SeatingDto>> GetDraftAsync(GameNightId night, PersonId organiser, CancellationToken ct)
    {
        var chosen = await options.ChosenAsync(ct);
        var loaded = await LoadAsync(night, organiser, chosen, ct);
        if (!loaded.IsSuccess)
        {
            return loaded.Refusal!;
        }

        await repo.SaveAsync(ct);
        return await ViewAsync(loaded.Value!, chosen, ct);
    }

    public Task<Result<SeatingDto>> SeatAsync(GameNightId night, PersonId person, int tableNo, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, async (plan, chosen) =>
        {
            if (!plan.Draft.Any(t => t.Host == person) && !await nights.IsRegisteredAsync(night, person, ct))
            {
                return Refuse.Conflict("not-registered", "Only people registered for the game night can be seated.");
            }

            var overridden = await OverriddenAsync(plan, person, tableNo, ct);
            var refused = plan.Seat(person, tableNo);
            if (refused is null)
            {
                repo.Outbox.Add(new SeatChanged(night, person, tableNo, organiser, overridden) { OccurredAt = clock.GetUtcNow() });
            }

            return refused;
        }, ct);

    public Task<Result<SeatingDto>> UnseatAsync(GameNightId night, PersonId person, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, (plan, chosen) =>
        {
            var wasSeated = plan.TableOf(person) is not null;
            var refused = plan.Unseat(person);
            if (refused is null && wasSeated)
            {
                repo.Outbox.Add(new SeatChanged(night, person, null, organiser) { OccurredAt = clock.GetUtcNow() });
            }

            return Task.FromResult(refused);
        }, ct);

    public Task<Result<SeatingDto>> OverrideTableAsync(GameNightId night, int tableNo, PersonId? host, int minPlayers, int maxPlayers, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, (plan, chosen) =>
        {
            var refused = plan.OverrideTable(tableNo, host, minPlayers, maxPlayers);
            if (refused is null)
            {
                repo.Outbox.Add(new TableOverridden(night, tableNo, plan.Draft.Single(t => t.TableNo == tableNo).Host, minPlayers, maxPlayers, organiser) { OccurredAt = clock.GetUtcNow() });
            }

            return Task.FromResult(refused);
        }, ct);

    public async Task<Result<PublishResultDto>> PublishAsync(GameNightId night, PersonId organiser, CancellationToken ct)
    {
        var chosen = await options.ChosenAsync(ct);
        var loaded = await LoadAsync(night, organiser, chosen, ct);
        if (!loaded.IsSuccess)
        {
            return loaded.Refusal!;
        }

        var plan = loaded.Value!;
        if (plan.Draft.Count == 0)
        {
            return Refuse.Conflict("no-tables", "Tick the games that run before publishing tables.");
        }

        var participants = await ParticipantsAsync(night, ct);
        // The review names each published seat a hard rule blocks; it never stops publishing (FR-025, FR-045a).
        var breaks = (await SeatRulesAsync(plan, ct))
            .Select(s => s with { Results = s.Results.Where(r => r is { Kind: PlacementRuleKind.Hard, Verdict: PlacementVerdict.Block }).ToList() })
            .Where(s => s.Results.Count > 0)
            .ToList();
        var now = clock.GetUtcNow();
        var published = plan.Publish(participants, now);
        repo.Outbox.Add(new TablesPublished(night, published.First, published.Changed, organiser) { OccurredAt = now });
        await repo.SaveAsync(ct);
        // Once tables are out, the night's phases can't be reopened or changed (FR-010).
        if (phaseLock is not null)
        {
            await phaseLock.LockAsync(night, ct);
        }

        return Result<PublishResultDto>.Ok(new PublishResultDto(
            published.First, published.Changed, published.Warnings.Unseated, published.Warnings.TablesBelowMinimum, breaks));
    }

    public async Task<Result<VotersByGameDto>> GetVotersAsync(GameNightId night, PersonId organiser, CancellationToken ct)
    {
        var chosen = await options.ChosenAsync(ct);
        var loaded = await LoadAsync(night, organiser, chosen, ct);
        if (!loaded.IsSuccess)
        {
            return loaded.Refusal!;
        }

        await repo.SaveAsync(ct);
        var input = await InputAsync(loaded.Value!, ct);
        var draft = loaded.Value!.Draft;
        return Result<VotersByGameDto>.Ok(new VotersByGameDto(
            input.Points,
            input.TableLimit,
            chosen.Strategies.Select(s => new StrategyDto(s.Name, s.Description.Name, s.Description.HowItWorks, s.PlainName, s.Plainly, s.Disallowed(input.Ballots))).ToList(),
            await NightStrategyAsync(night, chosen.Strategies, ct),
            input.Offers
                .Select(o => new OfferPointsDto(
                    o.OfferId, o.GameId, o.Host, o.MinPlayers, o.MaxPlayers, o.Preferred,
                    input.Points.For(o.GameId, input.Ballots),
                    draft.Any(t => t.GameId == o.GameId && t.Host == o.Host),
                    VotersAt(input.Ballots, o.GameId, 0), VotersAt(input.Ballots, o.GameId, 1), VotersAt(input.Ballots, o.GameId, 2),
                    input.Ballots.Where(b => b.Ok.Contains(o.GameId)).Select(b => b.Voter).ToList()))
                .OrderByDescending(o => o.Points)
                .ThenBy(o => o.GameId.Value)
                .ToList(),
            input.Ballots));
    }

    /// <summary>
    /// The table analyses of the draft and of each kept proposal, to compare them (FR-041, T109). The forecast
    /// is the night's strategy run on the ballots so far, with the same seed as a build; none by hand.
    /// </summary>
    public async Task<Result<TableAnalysesDto>> GetAnalysesAsync(GameNightId night, PersonId organiser, CancellationToken ct)
    {
        var chosen = await options.ChosenAsync(ct);
        var loaded = await LoadAsync(night, organiser, chosen, ct);
        if (!loaded.IsSuccess)
        {
            return loaded.Refusal!;
        }

        var plan = loaded.Value!;
        await repo.SaveAsync(ct);
        var input = await InputAsync(plan, ct);
        var strategy = await NightStrategyAsync(night, chosen.Strategies, ct);
        var seed = BitConverter.ToInt32(night.Value.ToByteArray(), 0);
        var forecast = strategy == DefaultStrategy || chosen.Strategies.FirstOrDefault(s => s.Name == strategy) is not { } runs
            ? null
            : runs.Propose((await WithWeightsAsync(input, runs.Name, ct)) with { GamesToRun = plan.GamesToRun, Seed = seed }).Tables;
        var analyses = chosen.Analyses ?? [];

        // A proposal is analysed with the rule data it was built with (#55, FR-005); one built before reads it as it
        // is now, as is the draft.
        async Task<DraftAnalysesDto> AnalyseAsync(Guid? proposal, string by, IReadOnlyList<TableDto> draft, SeatingSnapshot? built)
        {
            var with = built is not null && ruleData is { } rules
                ? input with { Rules = await rules.ForNightAsync(night, input.Ballots, built.RuleData, ct) }
                : input;
            return new(proposal, by,
                analyses.Select(a => new TableAnalysisDto(a.Name, a.Description.Name, a.Analyse(new TableAnalysisInput(with, draft, forecast)))).ToList());
        }

        List<DraftAnalysesDto> drafts = [await AnalyseAsync(null, "Draft", plan.DraftView, null)];
        foreach (var p in plan.Proposals)
        {
            drafts.Add(await AnalyseAsync(p.Id, p.Strategy, p.Tables, p.Snapshot));
        }

        return Result<TableAnalysesDto>.Ok(new TableAnalysesDto(night, drafts));
    }

    /// <summary>The default strategy for slice 1 (FR-019): By hand; Borda is offered.</summary>
    public const string DefaultStrategy = "ByHand";

    /// <summary>
    /// The strategy Build tables opens with: the night's own (fixed when it opened, T070, T100, #55) when the club
    /// offers it, else By hand. The club's default is never read here: a later change to it reaches only nights
    /// opened after it.
    /// </summary>
    private async Task<string> NightStrategyAsync(GameNightId night, IEnumerable<ITableBuildingStrategy> offered, CancellationToken ct)
    {
        var list = offered.ToList();
        string? Offered(string? name) => list.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))?.Name;
        var strategy = settings is null
            ? (await nights.GetAsync(night, ct))?.TableBuilding
            : await TableBuildingData.NightStrategyAsync(settings, nights, night, ct);
        return Offered(strategy) ?? DefaultStrategy;
    }

    public Task<Result<SeatingDto>> SetGamesThatRunAsync(GameNightId night, IReadOnlyList<Guid> offerIds, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, async (plan, chosen) =>
        {
            var input = await InputAsync(plan, ct);
            var byId = input.Offers.ToDictionary(o => o.OfferId);
            if (offerIds.FirstOrDefault(id => !byId.ContainsKey(id)) is var unknown && unknown != Guid.Empty)
            {
                return Refuse.NotFound("offer-not-found", "That game isn't offered for this night.");
            }

            var offers = offerIds.Distinct().Select(id => byId[id]).ToList();
            if (offers.GroupBy(o => o.Host).Any(g => g.Count() > 1))
            {
                return Refuse.Conflict("one-game-per-host", "A host runs one game. Untick their other game first.");
            }

            if (input.TableLimit is int limit && limit > 0 && offers.Count > limit)
            {
                return Refuse.Conflict("table-limit", $"The venue has {limit} tables, so at most {limit} games can run.");
            }

            // Tables already running keep their place; newly ticked games follow, in the order ticked.
            var ordered = plan.Draft
                .Select(t => offers.FirstOrDefault(o => o.GameId == t.GameId && o.Host == t.Host))
                .OfType<HostOfferDto>()
                .Concat(offers)
                .Distinct()
                .Select(o => new TableGame(o.GameId, o.Host, o.MinPlayers, o.MaxPlayers))
                .ToList();
            var hadTables = plan.Draft.Count > 0;
            plan.SetGames(ordered);
            repo.Outbox.Add(new GamesThatRunSet(night, ordered.Select(g => g.GameId).ToList(), organiser) { OccurredAt = clock.GetUtcNow() });
            if (hadTables && ordered.Count == 0)
            {
                // Clear all is a build too: History can bring back what was there (T280).
                await RecordBuildAsync(plan, TablesBuild.ByHandMethod, organiser, null, ct);
            }

            return null;
        }, ct);

    /// <summary>
    /// Run a strategy and keep its draft. With no draft yet it becomes the draft at once; a draft already
    /// there is never replaced: the new one is kept to compare until the organiser adopts it.
    /// </summary>
    public Task<Result<SeatingDto>> BuildAsync(GameNightId night, string strategy, int? gamesToRun, PersonId organiser, CancellationToken ct) =>
        RunAsync(night, strategy, gamesToRun, organiser, adopt: true, ct);

    public Task<Result<SeatingDto>> ProposeAsync(GameNightId night, string strategy, int? gamesToRun, PersonId organiser, CancellationToken ct) =>
        RunAsync(night, strategy, gamesToRun, organiser, adopt: false, ct);

    public Task<Result<SeatingDto>> AdoptAsync(GameNightId night, Guid proposalId, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, async (plan, chosen) =>
        {
            var refused = plan.AdoptProposal(proposalId);
            if (refused is null)
            {
                // Any built method can be used; one the night doesn't offer is noted in the club log (T254).
                var strategy = plan.Proposals.First(p => p.Id == proposalId).Strategy;
                var tonights = string.Equals(strategy, await NightStrategyAsync(night, chosen.Strategies, ct), StringComparison.OrdinalIgnoreCase);
                repo.Outbox.Add(new ProposalAdopted(night, strategy, proposalId, organiser, tonights) { OccurredAt = clock.GetUtcNow() });
                await RecordBuildAsync(plan, strategy, organiser, null, ct);
            }

            return refused;
        }, ct);

    public Task<Result<SeatingDto>> SetGamesToRunAsync(GameNightId night, int? count, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, async (plan, _) =>
        {
            if (count is < 1)
            {
                return Refuse.Invalid("games-to-run-invalid", "The number of games to run must be at least 1.");
            }

            var limit = (await InputAsync(plan, ct)).TableLimit;
            if (count is { } c && limit is { } l && c > l)
            {
                return Refuse.Conflict("table-limit", $"The venue has {l} tables, so at most {l} games can run.");
            }

            plan.SetGamesToRun(count);
            repo.Outbox.Add(new TableSettingsChanged(night, "GamesToRun", count?.ToString(System.Globalization.CultureInfo.InvariantCulture), organiser) { OccurredAt = clock.GetUtcNow() });
            return null;
        }, ct);

    public Task<Result<SeatingDto>> SetPointsAsync(GameNightId night, PointsPerRank? points, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, (plan, _) =>
        {
            if (points is { } p && new[] { p.First, p.Second, p.Third, p.Ok }.Any(v => v < 0))
            {
                return Task.FromResult<Refusal?>(Refuse.Invalid("points-invalid", "Points can't be negative."));
            }

            plan.SetPoints(points);
            repo.Outbox.Add(new TableSettingsChanged(night, "Points", points is { } q ? $"{q.First}/{q.Second}/{q.Third}/OK {q.Ok}" : null, organiser) { OccurredAt = clock.GetUtcNow() });
            return Task.FromResult<Refusal?>(null);
        }, ct);

    public Task<Result<SeatingDto>> AddTableAsync(GameNightId night, Guid offerId, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, async (plan, _) =>
        {
            var input = await InputAsync(plan, ct);
            if (input.Offers.FirstOrDefault(o => o.OfferId == offerId) is not { } o)
            {
                return Refuse.NotFound("offer-not-found", "That game isn't offered for this night.");
            }

            var refused = plan.AddTable(new TableGame(o.GameId, o.Host, o.MinPlayers, o.MaxPlayers), input.TableLimit);
            if (refused is null)
            {
                repo.Outbox.Add(new DraftTableChanged(night, plan.Draft[^1].TableNo, "Added", o.GameId, organiser) { OccurredAt = clock.GetUtcNow() });
            }

            return refused;
        }, ct);

    public Task<Result<SeatingDto>> RemoveTableAsync(GameNightId night, int tableNo, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, (plan, _) =>
        {
            var refused = plan.RemoveTable(tableNo);
            if (refused is null)
            {
                repo.Outbox.Add(new DraftTableChanged(night, tableNo, "Dropped", null, organiser) { OccurredAt = clock.GetUtcNow() });
            }

            return Task.FromResult(refused);
        }, ct);

    public Task<Result<SeatingDto>> SwapGameAsync(GameNightId night, int tableNo, Guid offerId, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, async (plan, _) =>
        {
            var input = await InputAsync(plan, ct);
            if (input.Offers.FirstOrDefault(o => o.OfferId == offerId) is not { } o)
            {
                return Refuse.NotFound("offer-not-found", "That game isn't offered for this night.");
            }

            var refused = plan.SwapGame(tableNo, new TableGame(o.GameId, o.Host, o.MinPlayers, o.MaxPlayers));
            if (refused is null)
            {
                repo.Outbox.Add(new DraftTableChanged(night, tableNo, "Game changed to", o.GameId, organiser) { OccurredAt = clock.GetUtcNow() });
            }

            return refused;
        }, ct);

    public Task<Result<SeatingDto>> SeatFirstChoicesAsync(GameNightId night, int tableNo, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, async (plan, _) =>
        {
            if (plan.Draft.FirstOrDefault(t => t.TableNo == tableNo) is not { } table)
            {
                return Refuse.NotFound("table-not-found", $"There's no table {tableNo} in the draft.");
            }

            var input = await InputAsync(plan, ct);
            var firsts = input.Ballots.Where(b => b.PlaceOf(table.GameId) == 0).Select(b => b.Voter).ToHashSet();
            foreach (var person in plan.Unseated(input.Participants).Where(firsts.Contains))
            {
                if (plan.Draft.First(t => t.TableNo == tableNo).IsFull)
                {
                    break;
                }

                var overridden = await OverriddenAsync(plan, person, tableNo, ct);
                if (plan.Seat(person, tableNo) is null)
                {
                    repo.Outbox.Add(new SeatChanged(night, person, tableNo, organiser, overridden) { OccurredAt = clock.GetUtcNow() });
                }
            }

            return null;
        }, ct);

    private async Task<Result<SeatingDto>> RunAsync(GameNightId night, string strategy, int? gamesToRun, PersonId organiser, bool adopt, CancellationToken ct)
    {
        IReadOnlyList<string> warnings = [];
        var result = await ChangeAsync(night, organiser, async (plan, chosen) =>
        {
            var option = chosen.Strategies.FirstOrDefault(s => string.Equals(s.Name, strategy, StringComparison.OrdinalIgnoreCase));
            if (option is null)
            {
                return Refuse.Invalid("strategy-unavailable", $"'{strategy}' isn't a table building strategy this club offers.");
            }

            if (gamesToRun is < 1)
            {
                return Refuse.Invalid("games-to-run-invalid", "The number of games to run must be at least 1.");
            }

            // The organiser's stored number of games counts when none is given (T145).
            var games = gamesToRun ?? plan.GamesToRun;
            // The seed comes from the night, so the same ballots give the same tables; it is in the audit trail.
            var seed = BitConverter.ToInt32(night.Value.ToByteArray(), 0);
            var now = clock.GetUtcNow();
            var proposal = option.Propose((await WithWeightsAsync(await InputAsync(plan, ct), option.Name, ct)) with { GamesToRun = games, Seed = seed });
            // The proposal keeps the rule data it was built with, so its analyses never move (#55, FR-005).
            var snapshot = ruleData is { } rules ? new SeatingSnapshot(await rules.RuleDataAsync(night, ct)) : null;
            var kept = plan.Keep(option.Name, games, seed, now, proposal, snapshot);
            warnings = proposal.Warnings ?? [];
            if (adopt && plan.Draft.Count == 0)
            {
                plan.AdoptProposal(kept.Id);
                await RecordBuildAsync(plan, option.Name, organiser, null, ct);
            }
            else if (adopt)
            {
                warnings = [.. warnings, $"The {option.Description.Name} draft is kept to compare; your tables stay as they are until you use it."];
            }
            repo.Outbox.Add(new TablesBuilt(night, option.Name, games, seed, organiser) { OccurredAt = now });
            return null;
        }, ct);
        return result.IsSuccess ? Result<SeatingDto>.Ok(result.Value! with { Warnings = warnings }) : result;
    }
    public async Task<Result<IReadOnlyList<TablesBuildDto>>> GetBuildsAsync(GameNightId night, PersonId organiser, CancellationToken ct)
    {
        var chosen = await options.ChosenAsync(ct);
        var loaded = await LoadAsync(night, organiser, chosen, ct);
        if (!loaded.IsSuccess)
        {
            return loaded.Refusal!;
        }

        await repo.SaveAsync(ct);
        return Result<IReadOnlyList<TablesBuildDto>>.Ok(await repo.GetBuildsAsync(night, ct));
    }

    public Task<Result<SeatingDto>> RestoreBuildAsync(GameNightId night, Guid buildId, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, async (plan, _) =>
        {
            if (await repo.GetBuildAsync(night, buildId, ct) is not { } earlier)
            {
                return Refuse.NotFound("build-not-found", "That build isn't in this night's History.");
            }

            var refused = plan.RestoreBuild(earlier);
            if (refused is not null)
            {
                return refused;
            }

            var restored = await RecordBuildAsync(plan, TablesBuild.RestoreMethod, organiser, earlier.Id, ct);
            repo.Outbox.Add(new TablesBuildRestored(night, restored.Id, earlier.Id, organiser) { OccurredAt = restored.At });
            return null;
        }, ct);

    /// <summary>Write a History entry for the draft as it stands, with its problems counted as Build tables counts them (T254, T280).</summary>
    private async Task<TablesBuild> RecordBuildAsync(SeatingPlan plan, string method, PersonId by, Guid? restoredFrom, CancellationToken ct)
    {
        var input = await InputAsync(plan, ct);
        var problems = BoardCheck.Check(
                plan.DraftView.Select(t => new BoardTable(t.TableNo, t.GameId, t.Host, t.MaxPlayers, t.Seats, false)).ToList(),
                plan.Unseated(input.Participants), await SeatRulesAsync(plan, ct), [], input.Ballots)
            .Count(i => i.IsProblem);
        var build = TablesBuild.Record(plan, method, by, clock.GetUtcNow(), problems, restoredFrom);
        repo.AddBuild(build);
        return build;
    }

    private static List<PersonId> VotersAt(IReadOnlyList<VoterBallot> ballots, GameId game, int place) =>
        ballots.Where(b => b.PlaceOf(game) == place).Select(b => b.Voter).ToList();

    /// <summary>What a strategy works from: the night's offers, ballots, participants, draft, table limit and points.</summary>
    private async Task<TableBuildingInput> InputAsync(SeatingPlan plan, CancellationToken ct)
    {
        // Read once per request (this service is scoped): the night's offers, ballots, participants and rules don't change
        // while seating; the draft and points come from the plan each time.
        if (_input is { } cached && cached.Night == plan.GameNightId)
        {
            return cached.Input with { Draft = plan.DraftView, Points = plan.Points ?? cached.ClubPoints };
        }

        var read = await ReadInputAsync(plan, ct);
        _input = (plan.GameNightId, read.Input, read.ClubPoints);
        return read.Input;
    }

    private (GameNightId Night, TableBuildingInput Input, PointsPerRank ClubPoints)? _input;

    /// <summary>
    /// The input with how heavy each offered game is, for the people on any game who said how heavy they would like (#113, FR-027).
    /// Only a strategy that builds tables uses it, and only when someone said, so nothing else reads the weights.
    /// </summary>
    private async Task<TableBuildingInput> WithWeightsAsync(TableBuildingInput input, string strategy, CancellationToken ct)
    {
        if (gameWeights is null || strategy == DefaultStrategy || !input.Ballots.Any(b => b.AnyGame && b.PreferredComplexity is not null))
        {
            return input;
        }

        var weights = await gameWeights.GetAsync(input.Offers.Select(o => o.GameId), ct);
        return input with { Offers = input.Offers.Select(o => o with { Weight = weights.GetValueOrDefault(o.GameId) }).ToList() };
    }

    private async Task<(TableBuildingInput Input, PointsPerRank ClubPoints)> ReadInputAsync(SeatingPlan plan, CancellationToken ct)
    {
        var night = plan.GameNightId;
        var offers = (await selection.GetOfferedGamesAsync(night, ct))
            .SelectMany(g => g.Hosts.Select(h => new HostOfferDto(h.NominationId, g.GameId, h.Host, h.MinPlayers, h.MaxPlayers, h.Preferred)))
            .ToList();
        var ballots = (await selection.GetBallotsAsync(night, ct))
            .Select(b => new VoterBallot(b.PersonId, b.Places ?? b.Ranks, b.Ok, b.Teach?.ToDictionary(kv => kv.Key, kv => kv.Value == TeachAnswer.NeedsTeach), b.No, b.AnyGame, b.PreferredComplexity))
            .ToList();
        // The ranks the night opened with (Selection's snapshot) and the points (Seating's, #117), not the club's current settings.
        var snapshot = await selection.GetNightSettingsAsync(night, ct);
        var tables = (await nights.GetAsync(night, ct))?.Tables;
        var club = settings is null
            ? new PointsPerRank(snapshot.BordaFirst ?? 3, snapshot.BordaSecond ?? 2, snapshot.BordaThird ?? 1, snapshot.BordaOk ?? 0.5m)
            : await TableBuildingData.NightPointsAsync(settings, selection, night, ct);
        return (new TableBuildingInput(
            offers,
            ballots,
            await ParticipantsAsync(night, ct),
            plan.DraftView,
            tables is > 0 ? tables : null,
            plan.Points ?? club,
            MaxRanks: snapshot.MaxRanks,
            Rules: placement is null ? null : await placement.ForNightAsync(night, ballots, ct)), club);
    }

    /// <summary>The hard rules a seat breaks, named for the audit trail (FR-045a); null when none.</summary>
    private async Task<string?> OverriddenAsync(SeatingPlan plan, PersonId person, int tableNo, CancellationToken ct)
    {
        var table = plan.DraftView.FirstOrDefault(t => t.TableNo == tableNo);
        if (placement is null || table is null)
        {
            return null;
        }

        var rules = (await InputAsync(plan, ct)).PlacementRules;
        var broken = rules.Check(person, table.GameId, table.Host, table.Seats.Where(p => p != person).ToList())
            .Where(r => r is { Kind: PlacementRuleKind.Hard, Verdict: PlacementVerdict.Block })
            .Select(r => r.Rule)
            .ToList();
        return broken.Count == 0 ? null : string.Join(", ", broken);
    }

    /// <summary>Each seated person's rule results at their table: a hard rule's block as a warning, a soft rule's prefer as a hint.</summary>
    private async Task<IReadOnlyList<SeatRulesDto>> SeatRulesAsync(SeatingPlan plan, CancellationToken ct)
    {
        if (placement is null)
        {
            return [];
        }

        var rules = (await InputAsync(plan, ct)).PlacementRules;
        return plan.DraftView
            .SelectMany(t => t.Seats.Where(p => p != t.Host).Select(p => new SeatRulesDto(t.TableNo, p, rules.Check(p, t.GameId, t.Host, t.Seats.Where(s => s != p).ToList()))))
            .Where(s => s.Results.Count > 0)
            .ToList();
    }

    private async Task<Result<SeatingDto>> ChangeAsync(
        GameNightId night, PersonId organiser, Func<SeatingPlan, ChosenSeatingOptions, Task<Refusal?>> change, CancellationToken ct)
    {
        var chosen = await options.ChosenAsync(ct);
        var loaded = await LoadAsync(night, organiser, chosen, ct);
        if (!loaded.IsSuccess)
        {
            return loaded.Refusal!;
        }

        var refused = await change(loaded.Value!, chosen);
        if (refused is not null)
        {
            return refused;
        }

        await repo.SaveAsync(ct);
        return await ViewAsync(loaded.Value!, chosen, ct);
    }

    /// <summary>The night's plan, with one draft table per game that runs (organisers only).</summary>
    private async Task<Result<SeatingPlan>> LoadAsync(GameNightId night, PersonId organiser, ChosenSeatingOptions chosen, CancellationToken ct)
    {
        if (await membership.GetRoleAsync(organiser, ct) != RoleDto.Organiser)
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can seat people.");
        }

        if (await nights.GetAsync(night, ct) is null)
        {
            return Refuse.NotFound("night-not-found", "That game night doesn't exist.");
        }

        var plan = await repo.GetOrStartAsync(night, ct);

        // Seating keeps its own tables: the organiser (or a strategy) decides the games that run (T130).
        return Result<SeatingPlan>.Ok(plan);
    }

    private async Task<IReadOnlyList<PersonId>> ParticipantsAsync(GameNightId night, CancellationToken ct) =>
        (await nights.GetRegistrationsAsync(night, ct)).OrderBy(r => r.RegisteredAt).Select(r => r.PersonId).ToList();

    private async Task<Result<SeatingDto>> ViewAsync(SeatingPlan plan, ChosenSeatingOptions chosen, CancellationToken ct)
    {
        var participants = await ParticipantsAsync(plan.GameNightId, ct);
        var warnings = plan.Check(participants);
        return Result<SeatingDto>.Ok(new SeatingDto(
            plan.GameNightId,
            plan.Draft.Select(t => t.ToDto()).ToList(),
            plan.Published?.Select(t => t.ToDto()).ToList(),
            plan.PublishedAt,
            plan.HasUnpublishedChanges,
            warnings.Unseated,
            warnings.TablesBelowMinimum,
            Proposals: plan.Proposals.Select(p =>
            {
                var seated = p.Tables.SelectMany(t => t.Seats).ToHashSet();
                return new ProposalDto(p.Id, p.Strategy, p.GamesToRun, p.Seed, p.At, p.Tables, participants.Where(x => !seated.Contains(x)).ToList(), p.Warnings);
            }).ToList(),
            GamesToRun: plan.GamesToRun,
            NightPoints: plan.Points,
            SeatRules: await SeatRulesAsync(plan, ct),
            Newcomers: placement is null ? null : await placement.GetNewcomersAsync(plan.GameNightId, ct),
            AdoptedProposal: plan.AdoptedProposal?.Id,
            AdoptedStrategy: plan.AdoptedProposal?.Strategy,
            HandChanges: plan.HandChanges,
            NoWeight: placement is null ? null : await placement.GamesWithNoWeightAsync(plan.GameNightId, ct)));
    }
}

public sealed class SeatingQueries(
    ISeatingRepository repo, IPlacementSettingsRepository settings, IGameNightQueries gameNights, ISelectionQueries selection) : ISeatingQueries
{
    public async Task<ClubTableBuildingDefaults> GetClubTableBuildingDefaultsAsync(CancellationToken ct) =>
        TableBuildingData.Club(await settings.GetAllAsync(ct));

    public Task<string> GetNightTableBuildingAsync(GameNightId night, CancellationToken ct) =>
        TableBuildingData.NightStrategyAsync(settings, gameNights, night, ct);

    public Task<PointsPerRank> GetNightOpeningPointsAsync(GameNightId night, CancellationToken ct) =>
        TableBuildingData.NightPointsAsync(settings, selection, night, ct);

    public async Task<IReadOnlyList<TableDto>?> GetPublishedAsync(GameNightId night, CancellationToken ct) =>
        (await GetPublishedAsync([night], ct)).GetValueOrDefault(night);

    public async Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<TableDto>>> GetPublishedAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
        (await repo.GetPublishedAsync(nights, ct)).ToDictionary(n => n.Key, n => (IReadOnlyList<TableDto>)n.Value.Select(t => t.ToDto()).ToList());

    public Task<IReadOnlySet<GameNightId>> GetNightsWithPublishedTablesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
        repo.GetNightsWithPublishedTablesAsync(nights, ct);

    public Task<int?> CountPublishedTablesAsync(GameNightId night, CancellationToken ct) => repo.CountPublishedTablesAsync(night, ct);

    public async Task<TableDto?> GetTableOfAsync(GameNightId night, PersonId person, CancellationToken ct) =>
        (await GetPublishedAsync(night, ct))?.FirstOrDefault(t => t.Host == person || t.Seats.Contains(person));

    public Task<PointsPerRank?> GetNightPointsAsync(GameNightId night, CancellationToken ct) => repo.GetPointsAsync(night, ct);
}

/// <summary>
/// Tables published, from the outbox: Selection closes whatever phase of the night is still open, through its own
/// contract (FR-010). Publishing locks the phases at once; this closes them, and republishing changes nothing.
/// </summary>
public sealed class ClosePhasesWhenTablesPublished(ILockPhases phases) : IDomainEventHandler<TablesPublished>
{
    public Task HandleAsync(TablesPublished domainEvent, CancellationToken cancellationToken) =>
        phases.CloseForPublishedTablesAsync(domainEvent.GameNightId, domainEvent.Actor, cancellationToken);
}

/// <summary>A merged name-only member's seats and hosting move to their account, on every game night.</summary>
/// <remarks>
/// When the account already has a seat, the name-only member's seat is freed; the merge record keeps every
/// touched table's host and seats as they were, so <see cref="UndoMergedSeats"/> puts them back (FR-006a).
/// </remarks>
public sealed class RepointMergedSeats(ISeatingRepository repo, IMergeRecords<SeatingPlan> records, TimeProvider clock) : IDomainEventHandler<People.Contracts.PeopleMerged>
{
    public async Task HandleAsync(People.Contracts.PeopleMerged domainEvent, CancellationToken cancellationToken)
    {
        var kept = new List<PlanTables>();
        foreach (var plan in await repo.GetAllAsync(cancellationToken))
        {
            if (plan.SnapshotOf(domainEvent.From, domainEvent.To) is { Count: > 0 } tables)
            {
                kept.Add(new PlanTables(plan.GameNightId.Value, tables));
            }

            plan.Repoint(domainEvent.From, domainEvent.To);
        }

        records.Add(domainEvent.From, domainEvent.To, System.Text.Json.JsonSerializer.Serialize(kept, MergeJson.Options), clock.GetUtcNow());
        await repo.SaveAsync(cancellationToken);
    }
}

/// <summary>An organiser undid a claim: the touched tables' hosts and seats go back as the merge record kept them.</summary>
public sealed class UndoMergedSeats(ISeatingRepository repo, IMergeRecords<SeatingPlan> records, TimeProvider clock) : IDomainEventHandler<People.Contracts.NameClaimUndone>
{
    public async Task HandleAsync(People.Contracts.NameClaimUndone domainEvent, CancellationToken cancellationToken)
    {
        if (await records.FindAsync(domainEvent.NameOnly, domainEvent.Account, cancellationToken) is not { } record)
        {
            return;
        }

        foreach (var kept in System.Text.Json.JsonSerializer.Deserialize<List<PlanTables>>(record.Payload, MergeJson.Options) ?? [])
        {
            (await repo.GetAsync(new GameNightId(kept.Night), cancellationToken))?.Restore(kept.Tables);
        }

        record.UndoneAt = clock.GetUtcNow();
        await repo.SaveAsync(cancellationToken);
    }
}

/// <summary>A night's tables touched by a merge, as they stood before it.</summary>
public sealed record PlanTables(Guid Night, IReadOnlyList<TableSnapshot> Tables);

/// <summary>A past night's tables, written straight as published (the club import); nobody is told.</summary>
public sealed class RecordPastTables(ISeatingRepository repo, IMembershipQueries membership, TimeProvider clock) : IRecordPastTables
{
    public async Task<Result<IReadOnlyList<TableDto>>> RecordAsync(GameNightId night, IReadOnlyList<PastTable> tables, PersonId organiser, CancellationToken ct)
    {
        if (await membership.GetRoleAsync(organiser, ct) != RoleDto.Organiser)
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can bring in the club's history.");
        }

        var dtos = tables.Select((t, i) => new TableDto(i + 1, t.GameId, t.Host, t.MinPlayers, t.MaxPlayers,
            t.Seats.Prepend(t.Host).Distinct().ToList())).ToList();
        var now = clock.GetUtcNow();

        // A night with a plan that never published (left unpublished, or opened by its series) takes the record; published tables are kept.
        var plan = await repo.GetAsync(night, ct);
        if (plan is not null)
        {
            if (plan.RecordAsRan(dtos, now) is { } refused)
            {
                return refused;
            }
        }
        else
        {
            plan = SeatingPlan.Record(night, dtos, now);
            repo.Add(plan);
        }

        repo.Outbox.Add(new PastTablesRecorded(night, dtos.Count, dtos.Sum(t => t.Seats.Count), organiser) { OccurredAt = now });
        await repo.SaveAsync(ct);
        return Result<IReadOnlyList<TableDto>>.Ok(plan.PublishedView!);
    }
}
