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
    Task<IReadOnlyList<Game>> SearchByNameAsync(string text, int take, CancellationToken ct);
    Task<IReadOnlyList<Game>> GetStaleAsync(DateTimeOffset now, int take, CancellationToken ct);
    void Add(Game game);
    IOutbox Outbox { get; }
    Task SaveAsync(CancellationToken ct);
}

internal static class GameMap
{
    public static GameDto ToDto(this Game g) =>
        new(g.Id, g.BggId, g.Name, g.ImageUrl, g.MinPlayers, g.MaxPlayers, g.BestPlayers, g.PlayingTimeMinutes, g.Weight, g.BggRating,
            g.Expansions.Select(e => new ExpansionLinkDto(e.BggId, e.Name)).ToList(), g.Mechanisms, g.Description);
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
            foreach (var r in remote.Where(r => hits.All(h => h.BggId != r.BggId)).Take(GameSearchHitView.MaxHits - hits.Count))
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
        var missing = hits.Where(h => h.Game is null).Select(h => h.BggId).ToList();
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

        var now = clock.GetUtcNow();
        var added = new Dictionary<int, GameDto>();
        foreach (var data in fetched.Where(d => missing.Contains(d.BggId)))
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

        return hits.Select(h => h.Game is null && added.TryGetValue(h.BggId, out var g)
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
            var data = await reference.GetAsync(game.BggId, ct);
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

    public bool FitsTheNight(GameDto game, int teachAllowanceMinutes, bool willingToTeach, TimeOnly start, TimeOnly closing) =>
        PlayingTimeFit.Fits(game.PlayingTimeMinutes, teachAllowanceMinutes, willingToTeach, start, closing);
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
        games.Outbox.Add(new GameImported(game.Id, game.BggId, game.Name, organiser) { OccurredAt = now });
        await games.SaveAsync(ct);
        return (game.ToDto(), true);
    }
}
