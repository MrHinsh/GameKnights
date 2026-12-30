using GameKnights.Library.Contracts;
using GameKnights.Library.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.Logging;

namespace GameKnights.Library.Application;


/// <summary>Driven port: only one worker calls BGG at a time.</summary>
public interface ILease
{
    Task<bool> TryAcquireAsync(string name, TimeSpan duration, CancellationToken ct);
}

public interface IGameRepository
{
    Task<Game?> GetAsync(GameId id, CancellationToken ct);
    Task<Game?> FindByBggIdAsync(int bggId, CancellationToken ct);
    Task<IReadOnlyList<Game>> GetManyAsync(IReadOnlyCollection<GameId> ids, CancellationToken ct);
    /// <summary>Each game's weight, reading only that and its id; a game the club doesn't have is left out.</summary>
    Task<IReadOnlyDictionary<GameId, decimal>> GetWeightsAsync(IReadOnlyCollection<GameId> ids, CancellationToken ct);
    /// <summary>Each game's name, reading only that and its id; a game the club doesn't have is left out.</summary>
    Task<IReadOnlyDictionary<GameId, string>> GetNamesAsync(IReadOnlyCollection<GameId> ids, CancellationToken ct);
    /// <summary>
    /// The first games by name whose name holds the text, in any letter case, for a search: expansions and accessories are
    /// left out, and each game comes without its list of expansions.
    /// </summary>
    Task<IReadOnlyList<GameDto>> SearchByNameAsync(string text, int take, CancellationToken ct);
    /// <summary>The BGG ids of the games <see cref="SearchByNameAsync"/> gives, and nothing else of them; null for one not on BGG.</summary>
    Task<IReadOnlyList<int?>> GetBggIdsByNameAsync(string text, int take, CancellationToken ct);
    /// <summary>The saved games with these BGG ids, for a search: each without its list of expansions.</summary>
    Task<IReadOnlyList<GameDto>> GetWithoutExpansionListAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct);
    /// <summary>Whether the saved game with this BGG id is an expansion or accessory; null when the club has no such game.</summary>
    Task<bool?> FindAddOnMarkAsync(int bggId, CancellationToken ct);
    /// <summary>The name and most players of the saved game with this BGG id, and nothing else of it; null when the club has none.</summary>
    Task<(string Name, int MaxPlayers)?> FindNameAndMaxPlayersAsync(int bggId, CancellationToken ct);
    /// <summary>Marks the saved games among these BGG ids as expansions or accessories, writing only that, at once.</summary>
    Task MarkAddOnsAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct);
    /// <summary>The BGG ids of the next games, by BGG id after the one given, that BGG has not answered for yet.</summary>
    Task<IReadOnlyList<int>> GetNotLoadedAsync(int afterBggId, int take, CancellationToken ct);
    Task<IReadOnlyList<Game>> GetByBggIdsAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct);
    /// <summary>Hosts' games not on BGG (FR-012d), for the Collection.</summary>
    Task<IReadOnlyList<Game>> GetNotOnBggAsync(CancellationToken ct);
    /// <summary>Every game the club has, played or not (the club export, FR-053).</summary>
    Task<IReadOnlyList<Game>> GetAllAsync(CancellationToken ct);
    /// <summary>How many BGG games the club has.</summary>
    Task<int> CountGamesAsync(CancellationToken ct);
    void Add(Game game);
    IOutbox Outbox { get; }
    /// <summary>A change decided on what is stored now, one at a time: saved whole or not at all. BGG is never asked inside it.</summary>
    Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}

internal static class GameMap
{
    public static GameDto ToDto(this Game g) =>
        new(g.Id, g.BggId, g.Name, g.ImageUrl, g.MinPlayers, g.MaxPlayers, g.BestPlayers, g.PlayingTimeMinutes, g.Weight, g.BggRating,
            g.Expansions.Select(e => new ExpansionLinkDto(e.BggId, e.Name)).ToList(), g.Mechanisms, g.Description, g.Link, g.AddedBy, g.TutorialLink, g.GameTypes, g.AddOn);
}

/// <summary>The one place a game BGG has answered for is saved, whoever asked.</summary>
internal static class GamesFromBgg
{
    /// <summary>
    /// Find, fill in or add, and save each game as one change in its turn, so two callers with the same game save it once.
    /// <paramref name="unknown"/>: saved games BGG answered without knowing, which keep the details they have.
    /// </summary>
    public static Task<IReadOnlyDictionary<int, GameDto>> SaveAsync(
        IGameRepository games, IEnumerable<GameReferenceData> answered, IReadOnlyCollection<int> unknown, DateTimeOffset now, CancellationToken ct) =>
        games.InTurnAsync<IReadOnlyDictionary<int, GameDto>>(async () =>
        {
            var saved = new Dictionary<int, GameDto>();
            foreach (var data in answered.DistinctBy(d => d.BggId))
            {
                var game = await games.FindByBggIdAsync(data.BggId, ct);
                if (game?.BggAnsweredAt is null)
                {
                    if (game is null)
                    {
                        game = Game.FromReference(data, now);
                        games.Add(game);
                    }

                    game.LoadFromBgg(data, now);
                    games.Outbox.Add(new GameUpdated(game.Id) { OccurredAt = now });
                }

                saved[data.BggId] = game.ToDto();
            }

            foreach (var bggId in unknown)
            {
                (await games.FindByBggIdAsync(bggId, ct))?.MarkBggAnswered(now);
            }

            await games.SaveAsync(ct);
            return saved;
        }, ct);
}

public sealed class FindAGame(IGameRepository games, IGameReference reference, IRememberedBggSearches remembered, TimeProvider clock) : IFindAGame
{
    private static readonly Refusal BggUnavailable =
        Refuse.Conflict("bgg-unavailable", "BoardGameGeek isn't answering right now. Try again in a minute.");

    private static readonly Refusal SearchUnavailable =
        Refuse.Conflict("bgg-unavailable", "BoardGameGeek isn't answering right now. Try again in a minute. The club's own games can still be searched.");

    private static readonly Refusal LinkToAddOn =
        Refuse.NotFound("game-not-found", "That link is for an expansion or accessory, so it can't be offered as a game. Offer the main game, then add the expansion to it.");

    public async Task<Result<IReadOnlyList<GameSearchHit>>> SearchAsync(string query, bool clubGamesOnly, bool otherBggGamesOnly, CancellationToken ct)
    {
        if (clubGamesOnly && otherBggGamesOnly)
        {
            return Refuse.Invalid("invalid-filter", "Ask for clubGamesOnly or otherBggGamesOnly, not both.");
        }

        query = (query ?? "").Trim();
        if (query.Length < 2)
        {
            return Refuse.Invalid("query-too-short", "Type at least two letters, or paste a BGG link.");
        }

        if (BggLink.FindBggId(query) is { } bggId)
        {
            return await FindByLinkAsync(bggId, clubGamesOnly, otherBggGamesOnly, ct);
        }

        if (clubGamesOnly)
        {
            return Found(await ClubGamesAsync(query, ct));
        }

        // Where BGG's other games are all that is asked for, what the club has is read before the wait, and only by id: a game
        // saved meanwhile was not in the club's own answer, so it is still one to give here.
        var clubBefore = otherBggGamesOnly ? await games.GetBggIdsByNameAsync(query, GameSearchHitView.MaxHits, ct) : null;

        // For the whole search BGG comes first, so one it doesn't answer reads none of the club's games.
        RememberedSearch search;
        var key = RememberedSearch.KeyOf(query);
        try
        {
            search = await remembered.GetOrAskAsync(key, async asking => new RememberedSearch(await reference.SearchAsync(query, asking)), ct);
        }
        catch (BggUnavailableException)
        {
            return SearchUnavailable;
        }

        // Expansions and accessories are never games to host (FR-012c): saved copies are marked, and left out from now on.
        await games.MarkAddOnsAsync([.. search.Matches.Where(m => m.AddOn).Select(m => m.BggId).Union(search.AddOns)], ct);

        if (clubBefore is not null)
        {
            return Found(await OtherBggGamesAsync(clubBefore));
        }

        var club = await ClubGamesAsync(query, ct);
        return Found([.. club, .. await OtherBggGamesAsync([.. club.Select(h => h.BggId)])]);

        Task<IReadOnlyList<GameSearchHit>> OtherBggGamesAsync(IReadOnlyList<int?> clubGames) =>
            WithDetailsAsync(key, search, OnlyOnBgg(search, clubGames), ct);
    }

    private static Result<IReadOnlyList<GameSearchHit>> Found(IReadOnlyList<GameSearchHit> hits) => Result<IReadOnlyList<GameSearchHit>>.Ok(hits);

    private static GameSearchHit Hit(GameDto game, int? year = null) => new(game.BggId, game.Name, year, game);

    private async Task<Result<IReadOnlyList<GameSearchHit>>> FindByLinkAsync(int bggId, bool clubGamesOnly, bool otherBggGamesOnly, CancellationToken ct)
    {
        if (otherBggGamesOnly)
        {
            if (await games.FindAddOnMarkAsync(bggId, ct) is { } addOn)
            {
                return addOn ? LinkToAddOn : Found([]);
            }
        }
        else if (await games.GetWithoutExpansionListAsync([bggId], ct) is [var saved, ..])
        {
            return saved.AddOn ? LinkToAddOn : Found([Hit(saved)]);
        }

        if (clubGamesOnly)
        {
            return Found([]);
        }

        GameReferenceData? data;
        try
        {
            data = await reference.GetAsync(bggId, ct);
        }
        catch (BggUnavailableException)
        {
            return SearchUnavailable;
        }

        return data is null ? NoSuchGame(bggId)
            : data.AddOn ? LinkToAddOn
            : Found([Hit((await SaveAsync([data], ct))[data.BggId])]);
    }

    private async Task<IReadOnlyList<GameSearchHit>> ClubGamesAsync(string query, CancellationToken ct) =>
        [.. (await games.SearchByNameAsync(query, GameSearchHitView.MaxHits, ct)).Select(g => Hit(g))];

    /// <summary>
    /// BGG's matches that the club's games by name don't already hold, up to the limit. One that turns out to be an expansion
    /// or accessory keeps its place here, so a repeat of the search doesn't reach further down BGG's list than the first did.
    /// </summary>
    private static List<ReferenceSearchHit> OnlyOnBgg(RememberedSearch search, IReadOnlyList<int?> clubGames)
    {
        var listed = clubGames.ToHashSet();
        return [.. search.Matches.Where(m => !m.AddOn && !listed.Contains(m.BggId)).Take(GameSearchHitView.MaxHits - clubGames.Count)];
    }

    /// <summary>
    /// BGG's matches with their card details: from the club's saved games by BGG id, and for the rest in one batched BGG
    /// call, saved for good. A hit takes the game's primary name from its details: BGG's search can match an alternate name
    /// ("5211: Azul"). When BGG gives no details the names still come back: the host can still nominate.
    /// </summary>
    private async Task<IReadOnlyList<GameSearchHit>> WithDetailsAsync(string key, RememberedSearch search, List<ReferenceSearchHit> matches, CancellationToken ct)
    {
        if (matches.Count == 0)
        {
            return [];
        }

        var known = (await games.GetWithoutExpansionListAsync([.. matches.Select(m => m.BggId)], ct)).ToDictionary(g => g.BggId!.Value);
        var addOns = search.AddOns.Concat(known.Values.Where(g => g.AddOn).Select(g => g.BggId!.Value)).ToHashSet();
        var missing = matches.Select(m => m.BggId).Where(id => !known.ContainsKey(id) && !addOns.Contains(id) && !search.Unknown.Contains(id)).ToList();
        if (missing.Count > 0)
        {
            try
            {
                var details = await remembered.GetOrAskDetailsAsync(key, missing, reference.GetManyAsync, ct);
                addOns.UnionWith(details.Where(d => d.AddOn).Select(d => d.BggId));
                foreach (var (id, game) in await SaveAsync(details.Where(d => !d.AddOn && missing.Contains(d.BggId)), ct))
                {
                    known[id] = game;
                }
            }
            catch (BggUnavailableException)
            {
                // Names only, and asked for again next time.
            }
        }

        return [.. matches.Where(m => !addOns.Contains(m.BggId))
            .Select(m => known.TryGetValue(m.BggId, out var g) ? Hit(g, m.Year) : new GameSearchHit(m.BggId, m.Name, m.Year))];
    }

    private async Task<IReadOnlyDictionary<int, GameDto>> SaveAsync(IEnumerable<GameReferenceData> answered, CancellationToken ct)
    {
        var loaded = answered.ToList();
        return loaded.Count == 0 ? new Dictionary<int, GameDto>() : await GamesFromBgg.SaveAsync(games, loaded, [], clock.GetUtcNow(), ct);
    }

    private static Refusal NoSuchGame(int bggId) => Refuse.NotFound("game-not-found", $"No game with BGG id {bggId}.");

    public async Task<Result<GameDto>> GetOrFetchAsync(int bggId, CancellationToken ct)
    {
        if (await games.FindByBggIdAsync(bggId, ct) is { } saved)
        {
            return Result<GameDto>.Ok(saved.ToDto());
        }

        try
        {
            return await reference.GetAsync(bggId, ct) is { } data
                ? Result<GameDto>.Ok((await SaveAsync([data], ct))[data.BggId])
                : NoSuchGame(bggId);
        }
        catch (BggUnavailableException)
        {
            return BggUnavailable;
        }
    }

    public async Task<Result<ExpansionInfoDto>> GetExpansionAsync(int bggId, CancellationToken ct)
    {
        if (await games.FindNameAndMaxPlayersAsync(bggId, ct) is { } saved)
        {
            // BGG's 0, "not given", is saved as 1, and 1 raises no maximum: both are answered as none.
            return Result<ExpansionInfoDto>.Ok(new ExpansionInfoDto(bggId, saved.Name, saved.MaxPlayers > 1 ? saved.MaxPlayers : null));
        }

        try
        {
            return await reference.GetAsync(bggId, ct) is { } data
                ? Result<ExpansionInfoDto>.Ok(new ExpansionInfoDto(data.BggId, data.Name, data.MaxPlayers > 0 ? data.MaxPlayers : null))
                : Refuse.NotFound("expansion-not-found", $"No expansion with BGG id {bggId}.");
        }
        catch (BggUnavailableException)
        {
            return BggUnavailable;
        }
    }

    public async Task<Result<GameDto>> AddNotOnBggAsync(OwnGameInput input, PersonId by, CancellationToken ct)
    {
        if (Check(input) is { } refusal)
        {
            return refusal;
        }

        var now = clock.GetUtcNow();
        var game = Game.NotOnBgg(input, by, now);
        games.Add(game);
        games.Outbox.Add(new GameUpdated(game.Id) { OccurredAt = now });
        await games.SaveAsync(ct);
        return Result<GameDto>.Ok(game.ToDto());
    }

    public async Task<Result<GameDto>> SetTutorialLinkAsync(GameId id, string? link, CancellationToken ct)
    {
        var game = await games.GetAsync(id, ct);
        if (game is null)
        {
            return Refuse.NotFound("game-not-found", "That game isn't in the club's games.");
        }

        game.SetTutorialLink(link);
        await games.SaveAsync(ct);
        return Result<GameDto>.Ok(game.ToDto());
    }

    public async Task<Result<GameDto>> EditNotOnBggAsync(GameId id, OwnGameInput input, PersonId by, CancellationToken ct)
    {
        var game = await games.GetAsync(id, ct);
        if (game is null)
        {
            return Refuse.NotFound("game-not-found", "That game isn't in the club's games.");
        }

        if (game.BggId is not null || game.AddedBy != by)
        {
            return Refuse.Forbidden("not-your-game", "Only the host who added a game that isn't on BGG can change it.");
        }

        if (Check(input) is { } refusal)
        {
            return refusal;
        }

        var now = clock.GetUtcNow();
        game.Describe(input, now);
        games.Outbox.Add(new GameUpdated(game.Id) { OccurredAt = now });
        await games.SaveAsync(ct);
        return Result<GameDto>.Ok(game.ToDto());
    }

    /// <summary>A name, players and playing time are needed; weight is 1 to 5 when given (FR-012d).</summary>
    private static Refusal? Check(OwnGameInput input) =>
        string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 200 ? Refuse.Invalid("game-name", "Give the game's name.")
        : input.MinPlayers < 1 || input.MaxPlayers < input.MinPlayers ? Refuse.Invalid("game-players", "Give the fewest and most players, the most at least the fewest.")
        : input.PlayingTimeMinutes < 1 ? Refuse.Invalid("game-time", "Give the playing time in minutes.")
        : input.Weight is { } w && (w < 1 || w > 5) ? Refuse.Invalid("game-weight", "Weight is from 1 to 5, or leave it out.")
        : null;
}

/// <summary>
/// Loads the saved games BGG has not answered for yet, such as those from a club file, once each and a few at a time, holding
/// the lease so only one worker calls BGG. The same game is filled in: its id, tutorial link and nominations stay.
/// </summary>
public sealed class LoadImportedGames(
    IGameRepository games, IGameReference reference, ILease lease, IGameLoadingProgress progress, TimeProvider clock, ILogger<LoadImportedGames> log) : ILoadImportedGames
{
    /// <summary>One BGG request's worth, so a search never waits behind more than one of these calls.</summary>
    public const int GamesPerRun = 20;

    public async Task<int> LoadNextAsync(CancellationToken ct)
    {
        if (!await lease.TryAcquireAsync(SyncMemberCollections.LeaseName, TimeSpan.FromMinutes(2), ct))
        {
            return 0;
        }

        var next = await NextAsync(ct);
        if (next.Count == 0)
        {
            return 0;
        }

        IReadOnlyList<GameReferenceData> answered;
        try
        {
            answered = await reference.GetManyAsync(next, ct);
        }
        catch (BggUnavailableException e)
        {
            log.LogWarning(e, "BoardGameGeek didn't answer for {Count} saved games; the next run carries on after them.", next.Count);
            progress.CarryOnAfterBggId = next[^1];
            return 0;
        }

        var asked = answered.Where(d => next.Contains(d.BggId)).ToList();
        await GamesFromBgg.SaveAsync(games, asked, [.. next.Except(asked.Select(d => d.BggId))], clock.GetUtcNow(), ct);
        return next.Count;
    }

    /// <summary>The next BGG ids to ask for, from the start again once the end is reached.</summary>
    private async Task<IReadOnlyList<int>> NextAsync(CancellationToken ct)
    {
        var next = await games.GetNotLoadedAsync(progress.CarryOnAfterBggId, GamesPerRun, ct);
        if (next.Count == 0 && progress.CarryOnAfterBggId > 0)
        {
            progress.CarryOnAfterBggId = 0;
            next = await games.GetNotLoadedAsync(0, GamesPerRun, ct);
        }

        return next;
    }
}

public sealed class GameQueries(IGameRepository games) : IGameQueries
{
    public async Task<GameDto?> GetAsync(GameId id, CancellationToken ct) => (await games.GetAsync(id, ct))?.ToDto();

    public async Task<IReadOnlyDictionary<GameId, GameDto>> GetManyAsync(IEnumerable<GameId> ids, CancellationToken ct) =>
        (await games.GetManyAsync(ids.Distinct().ToList(), ct)).ToDictionary(g => g.Id, g => g.ToDto());

    public Task<IReadOnlyDictionary<GameId, decimal>> GetWeightsAsync(IEnumerable<GameId> ids, CancellationToken ct) =>
        games.GetWeightsAsync(ids.Distinct().ToList(), ct);

    public Task<IReadOnlyDictionary<GameId, string>> GetNamesAsync(IEnumerable<GameId> ids, CancellationToken ct) =>
        games.GetNamesAsync(ids.Distinct().ToList(), ct);

    public Task<int> CountGamesAsync(CancellationToken ct) => games.CountGamesAsync(ct);

    public bool FitsTheNight(GameDto game, int teachAllowanceMinutes, bool willingToTeach, TimeOnly start, TimeOnly closing) =>
        PlayingTimeFit.Fits(game.PlayingTimeMinutes, teachAllowanceMinutes, willingToTeach, start, closing);
}

/// <summary>Every game in the club's library, played or not, for the club export (FR-053).</summary>
public sealed class ListClubGames(IGameRepository games) : IListClubGames
{
    public async Task<IReadOnlyList<GameDto>> GetAllAsync(CancellationToken ct) =>
        [.. (await games.GetAllAsync(ct)).Select(g => g.ToDto()).OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)];
}

/// <summary>Adds games from the details a club's records carry, without calling BGG (the club import).</summary>
public sealed class RecordGames(IGameRepository games, TimeProvider clock) : IRecordGames
{
    public async Task<GameDto?> FindAsync(int bggId, CancellationToken ct) => (await games.FindByBggIdAsync(bggId, ct))?.ToDto();

    public Task<(GameDto Game, bool Added)> AddAsync(GameReferenceData data, PersonId organiser, CancellationToken ct) =>
        games.InTurnAsync(() => AddInTurnAsync(data, organiser, ct), ct);

    private async Task<(GameDto Game, bool Added)> AddInTurnAsync(GameReferenceData data, PersonId organiser, CancellationToken ct)
    {
        if (await games.FindByBggIdAsync(data.BggId, ct) is { } saved)
        {
            return (saved.ToDto(), false);
        }

        var now = clock.GetUtcNow();
        var game = Game.FromReference(data, now);
        games.Add(game);
        games.Outbox.Add(new GameUpdated(game.Id) { OccurredAt = now });
        games.Outbox.Add(new GameImported(game.Id, data.BggId, game.Name, organiser) { OccurredAt = now });
        await games.SaveAsync(ct);
        return (game.ToDto(), true);
    }
}