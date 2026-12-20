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

    /// <summary>"Voting open" when the phase it runs (voting) opens, and its three "closes soon" reminders.</summary>
    public IReadOnlyList<PhaseMessage> Messages { get; } =
    [
        new("VotingOpen", PhaseMessageTrigger.Opened,
            "Voting is open for {day}",
            "Rank the games you'd like to play at {club} on {day}{?by}. Voting closes {by}{/by}.",
            "Vote now", PhaseMessageLink.NightPage,
            "Voting open", "When sign-up and picks open", 1),
        ClosesSoon("VotingClosesSoon", 1, "1st", "Only where voting's close is scheduled"),
        ClosesSoon("VotingClosesSoon2", 2, "2nd", ""),
        ClosesSoon("VotingClosesSoon3", 3, "3rd", ""),
    ];

    private static PhaseMessage ClosesSoon(string kind, int reminder, string nth, string help) =>
        new(kind, PhaseMessageTrigger.ReminderNo(reminder),
            "Voting closes {by}",
            "Voting for {club} on {day} closes {by}. If you haven't ranked your games yet, there's still time.",
            "Vote now", PhaseMessageLink.NightPage,
            $"Voting closes soon · {nth} reminder", help, 1 + reminder);
    public Refusal? Validate(
        IReadOnlyList<GameId> ranks, IReadOnlyCollection<GameId> ok, IReadOnlyCollection<GameId> no,
        IReadOnlySet<GameId> offered, SelectionClubSettings club) =>
        Validate(ranks, ok, no, offered, RankedChoiceSettings.From(club));

    public static Refusal? Validate(
        IReadOnlyList<GameId> ranks, IReadOnlyCollection<GameId> ok, IReadOnlyCollection<GameId> no,
        IReadOnlySet<GameId> offered, RankedChoiceSettings settings)
    {
        // No ranked game is fine: some people put their name down without picking.
        if (ranks.Count > settings.MaxRanks)
        {
            return Refuse.Invalid("too-many-ranks", $"You can rank up to {settings.MaxRanks} games.");
        }

        // An empty place (Guid.Empty) keeps a later pick at its own place: 1st, 2nd or 3rd on a night that is not Democracy.
        var all = ranks.Where(g => g.Value != Guid.Empty).Concat(ok).Concat(no).ToList();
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
