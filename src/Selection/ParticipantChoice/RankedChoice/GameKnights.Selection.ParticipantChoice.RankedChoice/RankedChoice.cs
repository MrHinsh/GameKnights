using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Selection.ParticipantChoice.RankedChoice;

/// <summary>Ranked choice's settings: how many games a participant may rank (ClubSettings.MaxRanks).</summary>
public sealed record RankedChoiceSettings(int MaxRanks = 3)
{
    public static RankedChoiceSettings From(SelectionClubSettings club) => new(club.MaxRanks);
}

/// <summary>
/// Participants rank the offered games in order and may mark others OK or no. Every offered game is
/// ranked, OK, no, or left unmarked; an unmarked game is neither OK nor no.
/// </summary>
public sealed class RankedChoice : IParticipantChoicePolicy
{
    public string Name => "RankedChoice";

    public OptionDescription Description { get; } = new(
        "Ranked choice",
        "Each participant ranks the games they most want to play, in order, and can tick others they'd be happy to play.",
        ["Voting: opens when the host call closes, closes on the club's voting deadline"]);

    public Type SettingsType => typeof(RankedChoiceSettings);

    public Refusal? Validate(
        IReadOnlyList<GameId> ranks, IReadOnlyCollection<GameId> ok, IReadOnlyCollection<GameId> no,
        IReadOnlySet<GameId> offered, SelectionClubSettings club) =>
        Validate(ranks, ok, no, offered, RankedChoiceSettings.From(club));

    public static Refusal? Validate(
        IReadOnlyList<GameId> ranks, IReadOnlyCollection<GameId> ok, IReadOnlyCollection<GameId> no,
        IReadOnlySet<GameId> offered, RankedChoiceSettings settings)
    {
        if (ranks.Count < 1)
        {
            return Refuse.Invalid("rank-at-least-one", "Rank at least one game.");
        }

        if (ranks.Count > settings.MaxRanks)
        {
            return Refuse.Invalid("too-many-ranks", $"You can rank up to {settings.MaxRanks} games.");
        }

        var all = ranks.Concat(ok).Concat(no).ToList();
        if (all.Count != all.Distinct().Count())
        {
            return Refuse.Invalid("game-marked-twice", "Each game can be ranked, OK or no, but only one of them.");
        }

        if (all.Any(g => !offered.Contains(g)))
        {
            return Refuse.Invalid("game-not-offered", "One of those games is no longer offered. Refresh the page.");
        }

        return null;
    }
}
