using GameKnights.Library.Contracts;
using GameKnights.Selection.Contracts;

namespace GameKnights.Api.Client.Screens;

/// <summary>
/// Puts one saved ballot into a night a page already holds, so nobody looking reads the night again for a pick. The night comes
/// back as it was when it holds that ballot or a newer one, and null when it does not have the person: then it is to be read again.
/// </summary>
public static class SavedBallots
{
    /// <summary>The Night page's and My picks' night: the person's picks, and who picked each game.</summary>
    public static OpenLinkView? WithBallot(this OpenLinkView night, BallotSaved ballot)
    {
        if (night.Participants?.FirstOrDefault(p => p.Id == ballot.PersonId) is not { } person)
        {
            return null;
        }

        if (!IsNewer(ballot.BallotUpdatedAt, person.BallotUpdatedAt))
        {
            return night;
        }

        var people = night.Participants.Select(p => p.Id != person.Id ? p : p with
        {
            Picks = ballot.Places.Where(g => g != Guid.Empty).ToList(),
            Places = ballot.Places,
            Ok = ballot.Ok,
            No = ballot.No,
            PicksAreDefault = false,
            AnyGame = ballot.AnyGame,
            PreferredComplexity = ballot.PreferredComplexity,
            BallotUpdatedAt = ballot.BallotUpdatedAt,
        }).ToList();
        var picks = people.Select(p => ((string?)p.Name, p.Places ?? p.Picks)).ToList();
        return night with
        {
            Participants = people,
            // Counted from the ballots the page now shows, not taken from the message: messages can come out of order.
            OfferedGames = night.OfferedGames?.Select(g =>
            {
                var (rankedCount, pickedBy) = WhoPicked(picks, g.Game.Id);
                return g with { PickedBy = pickedBy, RankedCount = rankedCount };
            }).ToList(),
        };
    }

    /// <summary>Sheet view's night: the person's card.</summary>
    public static DemocracyNight? WithBallot(this DemocracyNight night, BallotSaved ballot)
    {
        if (night.Participants.FirstOrDefault(p => p.Id == ballot.PersonId) is not { } person)
        {
            return null;
        }

        if (!IsNewer(ballot.BallotUpdatedAt, person.BallotUpdatedAt))
        {
            return night;
        }

        // A game no longer offered leaves its place empty, as when the night is read.
        GameView? Game(Guid id) => night.Hosts.SelectMany(h => h.Nominations).FirstOrDefault(n => n.Game.Id == id)?.Game;
        return night with
        {
            Participants = night.Participants.Select(p => p.Id != person.Id ? p : p with
            {
                Ranks = Enumerable.Range(0, night.MaxRanks).Select(i => i < ballot.Places.Count ? Game(ballot.Places[i]) : null).ToList(),
                OkGames = ballot.Ok.Select(Game).OfType<GameView>().ToList(),
                AnyGame = ballot.AnyGame,
                PreferredComplexity = ballot.PreferredComplexity,
                BallotUpdatedAt = ballot.BallotUpdatedAt,
            }).ToList(),
        };
    }

    /// <summary>
    /// What saving a ballot answered with, to put into the night the page that saved it holds, ahead of the message that tells the
    /// others. The answer gives no counts, so neither does this; null when nothing was saved.
    /// </summary>
    public static BallotSaved? AsSaved(this BallotView ballot) => ballot.UpdatedAt is { } savedAt
        ? new(ballot.PersonId, ballot.Places ?? ballot.Ranks, ballot.Ok, ballot.No, ballot.AnyGame, ballot.PreferredComplexity, savedAt, [], 0)
        : null;

    /// <summary>Night control's night: how many have picked, in its number and in voting's own line.</summary>
    public static NightControlView WithPicked(this NightControlView control, int picked) => control.Night is not { } night ? control : control with
    {
        Night = night with
        {
            Picked = picked,
            Phases = night.Phases.Select(p => p.Purpose == PhasePurpose.Voting ? p with { Summary = PickedSummary(picked, night.Registered) } : p).ToList(),
        },
    };

    /// <summary>"7 of 8 have picked", wherever a page says it: Home, Organise, and voting's count line on Night control.</summary>
    public static string PickedSummary(int picked, int registered) => $"{picked} of {registered} have picked";

    /// <summary>A host's default ballot was never saved, so it has no time and any saved one is newer.</summary>
    private static bool IsNewer(DateTimeOffset savedAt, DateTimeOffset? held) => held is not { } at || savedAt > at;

    /// <summary>
    /// How many people ranked a game, and who, by place and then name. <paramref name="picks"/> holds each person's name and
    /// their choices, each in its own place; someone with no name to show is counted and not listed.
    /// </summary>
    public static (int RankedCount, IReadOnlyList<PickerView> PickedBy) WhoPicked(IReadOnlyList<(string? Name, IReadOnlyList<Guid> Places)> picks, Guid game)
    {
        var ranked = picks.Where(p => p.Places.Contains(game)).ToList();
        return (ranked.Count, ranked.Where(p => p.Name is not null)
            .Select(p => new PickerView(p.Name!, p.Places.ToList().IndexOf(game) + 1))
            .OrderBy(p => p.Position).ThenBy(p => p.Name)
            .ToList());
    }
}
