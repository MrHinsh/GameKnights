using GameKnights.Library.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Library.Domain;

/// <summary>A game, stored once, filled from BGG and refreshed on a schedule, never on page load.</summary>
public sealed class Game
{
    public static readonly TimeSpan StaleAfter = TimeSpan.FromDays(7);

    private Game() { }

    public GameId Id { get; private set; }
    /// <summary>The game's BGG id; null for a game a host added that is not on BGG (FR-012d).</summary>
    public int? BggId { get; private set; }

    /// <summary>A link the host gave for a game not on BGG (FR-012d).</summary>
    public string? Link { get; private set; }

    /// <summary>The latest tutorial video link a host gave for the game; prefilled on the next nomination of it.</summary>
    public string? TutorialLink { get; private set; }

    /// <summary>A host gave or changed the tutorial link: it becomes the game's link for later nominations.</summary>
    public void SetTutorialLink(string? link) => TutorialLink = string.IsNullOrWhiteSpace(link) ? null : link.Trim();

    /// <summary>Who added a game not on BGG: they can edit it (FR-012d).</summary>
    public PersonId? AddedBy { get; private set; }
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

    private List<string> _gameTypes = [];

    /// <summary>
    /// The game's types, BGG's subdomains (FR-013, T248): from BGG's family ranks for a BGG game, from whoever
    /// adds or edits it for a game not on BGG. Empty shows as "Unclassified".
    /// </summary>
    public IReadOnlyList<string> GameTypes => _gameTypes;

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
        _gameTypes = Contracts.GameTypes.Normalise(data.GameTypes).ToList();
        FetchedAt = now;
    }

    /// <summary>A game not on BGG, as its host describes it (FR-012d); the BGG refresh skips it.</summary>
    public static Game NotOnBgg(OwnGameInput input, PersonId by, DateTimeOffset now)
    {
        var g = new Game { Id = GameId.New(), AddedBy = by };
        g.Describe(input, now);
        return g;
    }

    /// <summary>Change a game not on BGG (its host only; checked by the caller).</summary>
    public void Describe(OwnGameInput input, DateTimeOffset now)
    {
        Name = input.Name.Trim();
        MinPlayers = Math.Max(1, input.MinPlayers);
        MaxPlayers = Math.Max(MinPlayers, input.MaxPlayers);
        PlayingTimeMinutes = Math.Max(0, input.PlayingTimeMinutes);
        Weight = input.Weight ?? 0m;
        Link = string.IsNullOrWhiteSpace(input.Link) ? null : input.Link.Trim();
        ImageUrl = string.IsNullOrWhiteSpace(input.ImageUrl) ? null : input.ImageUrl.Trim();
        _gameTypes = Contracts.GameTypes.Normalise(input.GameTypes).ToList();
        FetchedAt = now;
    }

    public bool IsStale(DateTimeOffset now) => BggId is not null && now - FetchedAt > StaleAfter;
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
