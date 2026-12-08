using BoardGameClub.SharedKernel;

namespace BoardGameClub.Games.Domain;

/// <summary>A game, stored once, filled from BGG and refreshed on a schedule, never on page load.</summary>
public sealed class Game
{
    public static readonly TimeSpan StaleAfter = TimeSpan.FromDays(7);

    private Game() { }

    public GameId Id { get; private set; }
    public int BggId { get; private set; }
    public string Name { get; private set; } = "";
    public string? ImageUrl { get; private set; }
    public int MinPlayers { get; private set; }
    public int MaxPlayers { get; private set; }
    public int? BestPlayers { get; private set; }
    public int PlayingTimeMinutes { get; private set; }
    public decimal Weight { get; private set; }
    public decimal BggRating { get; private set; }
    public DateTimeOffset FetchedAt { get; private set; }

    private List<ExpansionLink> _expansions = [];

    /// <summary>BGG's expansions for this game, for hosts to choose from (FR-037).</summary>
    public IReadOnlyList<ExpansionLink> Expansions => _expansions;

    public static Game FromReference(GameReferenceData data, DateTimeOffset now)
    {
        var g = new Game { Id = GameId.New(), BggId = data.BggId };
        g.Update(data, now);
        return g;
    }

    public void Update(GameReferenceData data, DateTimeOffset now)
    {
        Name = data.Name;
        ImageUrl = data.ImageUrl;
        MinPlayers = Math.Max(1, data.MinPlayers);
        MaxPlayers = Math.Max(MinPlayers, data.MaxPlayers);
        BestPlayers = data.BestPlayers;
        PlayingTimeMinutes = Math.Max(0, data.PlayingTimeMinutes);
        Weight = data.Weight;
        BggRating = data.BggRating;
        _expansions = (data.Expansions ?? []).Where(e => e.BggId > 0 && e.Name.Length > 0).DistinctBy(e => e.BggId).ToList();
        FetchedAt = now;
    }

    public bool IsStale(DateTimeOffset now) => now - FetchedAt > StaleAfter;
}

/// <summary>Game details as a game reference source (BGG) returns them.</summary>
public sealed record GameReferenceData(
    int BggId,
    string Name,
    string? ImageUrl,
    int MinPlayers,
    int MaxPlayers,
    int? BestPlayers,
    int PlayingTimeMinutes,
    decimal Weight,
    decimal BggRating,
    IReadOnlyList<ExpansionLink>? Expansions = null);

/// <summary>An expansion BGG links to a game.</summary>
public sealed record ExpansionLink(int BggId, string Name);

/// <summary>Playing-time fit: a pure rule given the night's start and closing time.</summary>
public static class PlayingTimeFit
{
    /// <summary>True when playing time plus the teach allowance fits before closing.</summary>
    public static bool Fits(int playingTimeMinutes, int teachAllowanceMinutes, TimeOnly start, TimeOnly closing)
    {
        var available = closing > start ? (closing - start).TotalMinutes : (TimeSpan.FromHours(24) - (start - closing)).TotalMinutes;
        return playingTimeMinutes + teachAllowanceMinutes <= available;
    }
}
