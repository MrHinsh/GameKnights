using System.Text.RegularExpressions;
using GameKnights.Library.Contracts;
using GameKnights.Library.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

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
    Task<IReadOnlyList<Game>> SearchByNameAsync(string text, int take, CancellationToken ct);
    Task<IReadOnlyList<Game>> GetStaleAsync(DateTimeOffset now, int take, CancellationToken ct);
    Task<IReadOnlyList<Game>> GetByBggIdsAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct);
    /// <summary>Hosts' games not on BGG (FR-012d), for the Collection.</summary>
    Task<IReadOnlyList<Game>> GetNotOnBggAsync(CancellationToken ct);
    /// <summary>Every game the club has, played or not (the club export, FR-053).</summary>
    Task<IReadOnlyList<Game>> GetAllAsync(CancellationToken ct);
    /// <summary>How many BGG games the club has.</summary>
    Task<int> CountGamesAsync(CancellationToken ct);
    void Add(Game game);
    IOutbox Outbox { get; }
    Task SaveAsync(CancellationToken ct);
}

internal static class GameMap
{
    public static GameDto ToDto(this Game g) =>
        new(g.Id, g.BggId, g.Name, g.ImageUrl, g.MinPlayers, g.MaxPlayers, g.BestPlayers, g.PlayingTimeMinutes, g.Weight, g.BggRating,
            g.Expansions.Select(e => new ExpansionLinkDto(e.BggId, e.Name)).ToList(), g.Mechanisms, g.Description, g.Link, g.AddedBy, g.TutorialLink, g.GameTypes);
}

public sealed partial class FindAGame(IGameRepository games, IGameReference reference, TimeProvider clock) : IFindAGame
{
    [GeneratedRegex(@"boardgamegeek\.com/(?:boardgame|boardgameexpansion)/(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex BggLink();

    /// <summary>Extract a BGG id from a pasted link, or null.</summary>
    public static int? ParseBggLink(string text)
    {
        var m = BggLink().Match(text ?? "");
        return m.Success && int.TryParse(m.Groups[1].Value, out var id) ? id : null;
    }

    public async Task<Result<IReadOnlyList<GameSearchHit>>> SearchAsync(string query, CancellationToken ct)
    {
        query = (query ?? "").Trim();
        if (query.Length < 2)
        {
            return Refuse.Invalid("query-too-short", "Type at least two letters, or paste a BGG link.");
        }

        if (ParseBggLink(query) is { } bggId)
        {
            var one = await GetOrFetchAsync(bggId, ct);
            return one.IsSuccess
                ? Result<IReadOnlyList<GameSearchHit>>.Ok([new GameSearchHit(bggId, one.Value!.Name, null, one.Value.Id, one.Value)])
                : one.Refusal!;
        }

        var cached = await games.SearchByNameAsync(query, GameSearchHitView.MaxHits, ct);
        var hits = cached.Select(g => new GameSearchHit(g.BggId, g.Name, null, g.Id, g.ToDto())).ToList();
        try
        {
            var remote = await reference.SearchAsync(query, ct);
            // Expansions and accessories are never games to host (FR-012c), cached copies of them included.
            var addOns = remote.Where(r => r.AddOn).Select(r => r.BggId).ToHashSet();
            hits.RemoveAll(h => h.BggId is { } id && addOns.Contains(id));
            foreach (var r in remote.Where(r => !r.AddOn && hits.All(h => h.BggId != r.BggId)).Take(GameSearchHitView.MaxHits - hits.Count))
            {
                hits.Add(new GameSearchHit(r.BggId, r.Name, r.Year, null));
            }
        }
        catch (HttpRequestException)
        {
            // BGG is slow or down: cached games still work.
            if (hits.Count == 0)
            {
                return Refuse.Conflict("bgg-unavailable", "BoardGameGeek isn't answering right now. Try again in a minute.");
            }
        }

        return Result<IReadOnlyList<GameSearchHit>>.Ok(await WithDetailsAsync(hits, ct));
    }

    /// <summary>
    /// Card details for the hits not yet cached, in one batched BGG call, added to the cache. A hit takes
    /// the game's primary name from its details: BGG's search can match an alternate name ("5211: Azul").
    /// </summary>
    private async Task<IReadOnlyList<GameSearchHit>> WithDetailsAsync(List<GameSearchHit> hits, CancellationToken ct)
    {
        var missing = hits.Where(h => h.Game is null && h.BggId is not null).Select(h => h.BggId!.Value).ToList();
        if (missing.Count == 0)
        {
            return hits;
        }

        IReadOnlyList<GameReferenceData> fetched;
        try
        {
            fetched = await reference.GetManyAsync(missing, ct);
        }
        catch (HttpRequestException)
        {
            return hits; // Names only: the host can still nominate.
        }

        // A hit BGG's details show to be an expansion or accessory is dropped, and not cached as a game.
        var addOns = fetched.Where(d => d.AddOn).Select(d => d.BggId).ToHashSet();
        hits.RemoveAll(h => h.BggId is { } id && addOns.Contains(id));

        var now = clock.GetUtcNow();
        var added = new Dictionary<int, GameDto>();
        foreach (var data in fetched.Where(d => !d.AddOn && missing.Contains(d.BggId)))
        {
            if (added.ContainsKey(data.BggId))
            {
                continue;
            }

            var game = await games.FindByBggIdAsync(data.BggId, ct);
            if (game is null)
            {
                game = Game.FromReference(data, now);
                games.Add(game);
                games.Outbox.Add(new GameUpdated(game.Id) { OccurredAt = now });
            }

            added[data.BggId] = game.ToDto();
        }

        if (added.Count > 0)
        {
            await games.SaveAsync(ct);
        }

        return hits.Select(h => h.Game is null && h.BggId is { } id && added.TryGetValue(id, out var g)
            ? h with { Name = g.Name, CachedId = g.Id, Game = g }
            : h).ToList();
    }

    public async Task<Result<GameDto>> GetOrFetchAsync(int bggId, CancellationToken ct)
    {
        var cached = await games.FindByBggIdAsync(bggId, ct);
        if (cached is not null)
        {
            return Result<GameDto>.Ok(cached.ToDto());
        }

        GameReferenceData? data;
        try
        {
            data = await reference.GetAsync(bggId, ct);
        }
        catch (HttpRequestException)
        {
            return Refuse.Conflict("bgg-unavailable", "BoardGameGeek isn't answering right now. Try again in a minute.");
        }

        if (data is null)
        {
            return Refuse.NotFound("game-not-found", $"No game with BGG id {bggId}.");
        }

        var game = Game.FromReference(data, clock.GetUtcNow());
        games.Add(game);
        games.Outbox.Add(new GameUpdated(game.Id) { OccurredAt = clock.GetUtcNow() });
        await games.SaveAsync(ct);
        return Result<GameDto>.Ok(game.ToDto());
    }

    public async Task<Result<ExpansionInfoDto>> GetExpansionAsync(int bggId, CancellationToken ct)
    {
        GameReferenceData? data;
        try
        {
            data = await reference.GetAsync(bggId, ct);
        }
        catch (HttpRequestException)
        {
            return Refuse.Conflict("bgg-unavailable", "BoardGameGeek isn't answering right now. Try again in a minute.");
        }

        return data is null
            ? Refuse.NotFound("expansion-not-found", $"No expansion with BGG id {bggId}.")
            : Result<ExpansionInfoDto>.Ok(new ExpansionInfoDto(data.BggId, data.Name, data.MaxPlayers > 0 ? data.MaxPlayers : null));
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

/// <summary>Refresh stale games, holding a lease so only one worker calls BGG.</summary>
public sealed class RefreshGames(IGameRepository games, IGameReference reference, ILease lease, TimeProvider clock)
{
    public async Task<int> RefreshDueAsync(int batch, CancellationToken ct)
    {
        if (!await lease.TryAcquireAsync("bgg-refresh", TimeSpan.FromMinutes(2), ct))
        {
            return 0;
        }

        var refreshed = 0;
        foreach (var game in await games.GetStaleAsync(clock.GetUtcNow(), batch, ct))
        {
            if (game.BggId is not { } bggId)
            {
                continue; // A game not on BGG is never refreshed (FR-012d).
            }

            var data = await reference.GetAsync(bggId, ct);
            if (data is null)
            {
                continue;
            }

            game.Update(data, clock.GetUtcNow());
            games.Outbox.Add(new GameUpdated(game.Id) { OccurredAt = clock.GetUtcNow() });
            refreshed++;
        }

        await games.SaveAsync(ct);
        return refreshed;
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

    public async Task<(GameDto Game, bool Added)> AddAsync(GameReferenceData data, PersonId organiser, CancellationToken ct)
    {
        if (await games.FindByBggIdAsync(data.BggId, ct) is { } cached)
        {
            return (cached.ToDto(), false);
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
