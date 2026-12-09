using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Selection.GameOffering.HostPicks;

/// <summary>Host picks' settings: games per host (ClubSettings.MaxNominationsPerHost) and expansion limits.</summary>
public sealed record HostPicksSettings(int GamesPerHost = 3, int MaxExpansions = 10, int MaxExpansionNameLength = 100)
{
    public static HostPicksSettings From(SelectionClubSettings club) => new() { GamesPerHost = club.MaxNominationsPerHost };
}

/// <summary>
/// Each host picks the games they offer: up to the club's limit, within each game's player range,
/// with at most one preferred game, chosen by the host, and with the expansions they will bring (FR-011 to FR-013, FR-037).
/// </summary>
public sealed class HostPicks : IGameOfferingPolicy
{
    private static readonly HostPicksSettings Defaults = new();

    public string Name => "HostPicks";

    public OptionDescription Description { get; } = new(
        "Host picks",
        "Each host nominates up to a few games they will bring, may mark one as preferred, and sets the player range and expansions.",
        []);

    public Type SettingsType => typeof(HostPicksSettings);

    public Result<NewOffer> Offer(
        IReadOnlyList<OfferState> hostsActive, GameId game, PlayerRange bgg, int? min, int? max, bool preferred, SelectionClubSettings club)
    {
        var maxPerHost = HostPicksSettings.From(club).GamesPerHost;
        if (hostsActive.Count >= maxPerHost)
        {
            return Refuse.Conflict("nomination-limit", $"You can nominate up to {maxPerHost} games for a night.");
        }

        if (hostsActive.Any(n => n.GameId == game))
        {
            return Refuse.Conflict("already-nominated", "You've already nominated that game.");
        }

        var lo = min ?? bgg.Min;
        var hi = max ?? bgg.Max;
        if (lo < bgg.Min || hi > bgg.Max || lo > hi || lo < 1)
        {
            return Refuse.Invalid("players-out-of-range", $"Players must be within the game's range ({bgg.Min}–{bgg.Max}).");
        }

        // Preferred only when the host says so: never by the order games were added.
        return Result<NewOffer>.Ok(new NewOffer(lo, hi, preferred));
    }

    /// <summary>The most players allowed: BGG's maximum, or more when a chosen BGG expansion supports more.</summary>
    public int AllowedMax(OfferState offer, PlayerRange bgg) =>
        Math.Max(bgg.Max, offer.Expansions.Select(e => e.MaxPlayers ?? 0).DefaultIfEmpty(0).Max());

    /// <summary>Set the player range: from BGG's minimum up to <see cref="AllowedMax"/> (FR-037).</summary>
    public Result<PlayerRange> SetPlayers(OfferState offer, PlayerRange bgg, int min, int max)
    {
        var allowed = AllowedMax(offer, bgg);
        if (min < Math.Max(1, bgg.Min) || max > allowed || min > max)
        {
            var with = allowed > bgg.Max ? $" ({allowed} with the expansions)" : "";
            return Refuse.Invalid("players-out-of-range", $"Players must be within the game's range ({bgg.Min}–{bgg.Max}{with}).");
        }

        return Result<PlayerRange>.Ok(new PlayerRange(min, max));
    }

    /// <summary>Add an expansion; the same one twice, a blank name or more than the limit is refused.</summary>
    public Result<ExpansionDto> AddExpansion(OfferState offer, ExpansionDto expansion)
    {
        var name = (expansion.Name ?? "").Trim();
        if (name.Length == 0 || name.Length > Defaults.MaxExpansionNameLength)
        {
            return Refuse.Invalid("expansion-name", $"Give the expansion a name of up to {Defaults.MaxExpansionNameLength} characters.");
        }

        if (offer.Expansions.Count >= Defaults.MaxExpansions)
        {
            return Refuse.Conflict("expansion-limit", $"A game can have up to {Defaults.MaxExpansions} expansions.");
        }

        if (offer.Expansions.Any(e => (expansion.BggId is not null && e.BggId == expansion.BggId)
            || string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            return Refuse.Conflict("expansion-already-added", "That expansion is already on this game.");
        }

        return Result<ExpansionDto>.Ok(expansion with { Name = name, MaxPlayers = expansion.MaxPlayers is > 0 ? expansion.MaxPlayers : null });
    }

    /// <summary>Remove an expansion; a maximum it allowed shrinks back to what is still allowed.</summary>
    public Result<(ExpansionDto Removed, PlayerRange Players)> RemoveExpansion(OfferState offer, PlayerRange bgg, string name)
    {
        var expansion = offer.Expansions.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
        if (expansion is null)
        {
            return Refuse.NotFound("expansion-not-found", "That expansion isn't on this game.");
        }

        var allowed = AllowedMax(offer with { Expansions = offer.Expansions.Where(e => e != expansion).ToList() }, bgg);
        var players = offer.MaxPlayers > allowed
            ? new PlayerRange(Math.Min(offer.MinPlayers, allowed), allowed)
            : new PlayerRange(offer.MinPlayers, offer.MaxPlayers);
        return Result<(ExpansionDto, PlayerRange)>.Ok((expansion, players));
    }
}
