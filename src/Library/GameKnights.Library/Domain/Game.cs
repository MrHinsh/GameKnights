using GameKnights.Library.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Library.Domain;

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

    private List<string> _mechanisms = [];

    /// <summary>BGG's mechanisms for the game, cached with it (FR-013).</summary>
    public IReadOnlyList<string> Mechanisms => _mechanisms;

    /// <summary>BGG's description, as plain text, cached with the game (FR-013).</summary>
    public string? Description { get; private set; }

    /// <summary>The longest description kept: enough for a hover card.</summary>
    public const int DescriptionLength = 4000;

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
        _mechanisms = (data.Mechanisms ?? []).Where(m => m.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        Description = data.Description is { Length: > 0 } d ? (d.Length > DescriptionLength ? d[..DescriptionLength] : d) : null;
        FetchedAt = now;
    }

    public bool IsStale(DateTimeOffset now) => now - FetchedAt > StaleAfter;
}


/// <summary>Playing-time fit: a pure rule given the night's start and closing time.</summary>
public static class PlayingTimeFit
{
    /// <summary>
    /// True when the playing time fits before closing. The teach allowance is added only when the
    /// host is willing to teach (FR-014); the result is a gentle hint and never blocks anything.
    /// </summary>
    public static bool Fits(int playingTimeMinutes, int teachAllowanceMinutes, bool willingToTeach, TimeOnly start, TimeOnly closing)
    {
        var teach = willingToTeach ? teachAllowanceMinutes : 0;
        var available = closing > start ? (closing - start).TotalMinutes : (TimeSpan.FromHours(24) - (start - closing)).TotalMinutes;
        return playingTimeMinutes + teach <= available;
    }
}
