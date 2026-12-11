using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Votes;
using GameKnights.Selection.ParticipantChoice.RankedChoice;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Seating.Contracts;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>FR-016d: a voter's "Needs a teach" or "Knows the game" per listed game.</summary>
public class BallotTeachTests
{
    private static readonly GameId A = GameId.New(), B = GameId.New(), C = GameId.New();
    private static readonly HashSet<GameId> Offered = [A, B, C];
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 19, 0, 0, TimeSpan.Zero);

    private static Refusal? Cast(Ballot b, GameId[] ranks, GameId[]? ok = null, Dictionary<GameId, TeachAnswer>? teach = null) =>
        b.Cast(new RankedChoice(), new SelectionClubSettings(MaxRanks: 3), ranks, ok ?? [], [], Offered, Channel.OpenLink, false, Now, teach);

    private static Ballot New() => Ballot.Start(GameNightId.New(), PersonId.New());

    [Fact]
    public void A_ballot_with_no_answers_saves_and_every_game_is_unanswered()
    {
        var b = New();

        Assert.Null(Cast(b, [A, B]));
        Assert.Empty(b.Teach);
    }

    [Fact]
    public void Answers_are_kept_for_games_ranked_or_ticked_OK()
    {
        var b = New();

        Assert.Null(Cast(b, [A], ok: [B], teach: new() { [A] = TeachAnswer.NeedsTeach, [B] = TeachAnswer.KnowsGame }));
        Assert.Equal(TeachAnswer.NeedsTeach, b.Teach[A]);
        Assert.Equal(TeachAnswer.KnowsGame, b.Teach[B]);
    }

    [Fact]
    public void An_answer_goes_when_its_game_leaves_the_ballot()
    {
        var b = New();
        Cast(b, [A, B], teach: new() { [A] = TeachAnswer.NeedsTeach, [B] = TeachAnswer.KnowsGame });

        Cast(b, [A], teach: new() { [A] = TeachAnswer.NeedsTeach, [B] = TeachAnswer.KnowsGame, [C] = TeachAnswer.NeedsTeach });

        Assert.Equal([A], b.Teach.Keys);
    }

    [Fact]
    public void Saving_picks_without_answers_keeps_the_answers_for_games_still_listed()
    {
        var b = New();
        Cast(b, [A, B], teach: new() { [A] = TeachAnswer.NeedsTeach, [B] = TeachAnswer.KnowsGame });

        // Picks and teaching are one ballot: a save that sends no answers does not wipe them.
        Assert.Null(Cast(b, [B, C]));

        Assert.Equal(TeachAnswer.KnowsGame, Assert.Single(b.Teach).Value);
        Assert.Equal(B, b.Teach.Keys.Single());
    }

    [Fact]
    public void Saving_picks_with_answers_replaces_them()
    {
        var b = New();
        Cast(b, [A, B], teach: new() { [A] = TeachAnswer.NeedsTeach, [B] = TeachAnswer.KnowsGame });

        Cast(b, [A, B], teach: new() { [B] = TeachAnswer.NeedsTeach });

        Assert.Equal(TeachAnswer.NeedsTeach, Assert.Single(b.Teach).Value);
        Assert.Equal(B, b.Teach.Keys.Single());
    }

    [Fact]
    public void Answers_for_a_withdrawn_game_are_not_effective()
    {
        var b = New();
        Cast(b, [A, B], teach: new() { [A] = TeachAnswer.NeedsTeach, [B] = TeachAnswer.NeedsTeach });

        Assert.Equal([A], b.EffectiveTeach(new HashSet<GameId> { A, C }).Keys);
    }

    [Fact]
    public void Teach_answers_do_not_change_points()
    {
        var with = New();
        var without = New();
        Cast(with, [A, B], ok: [C], teach: new() { [A] = TeachAnswer.NeedsTeach, [C] = TeachAnswer.KnowsGame });
        Cast(without, [A, B], ok: [C]);
        var points = new PointsPerRank();

        foreach (var g in new[] { A, B, C })
        {
            Assert.Equal(
                points.For(g, [new VoterBallot(without.PersonId, without.Ranks, without.Ok)]),
                points.For(g, [new VoterBallot(with.PersonId, with.Ranks, with.Ok)]));
        }
    }

    [Fact]
    public void Text_answers_that_are_not_known_are_unanswered()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        var parsed = TeachAnswers.Parse(new Dictionary<Guid, string> { [a] = "needsteach", [b] = "maybe" });

        Assert.Equal(TeachAnswer.NeedsTeach, Assert.Single(parsed!).Value);
    }

    [Fact]
    public void No_answers_sent_parse_as_none_given_so_the_ballot_keeps_its_own()
    {
        Assert.Null(TeachAnswers.Parse(null));
    }
}
