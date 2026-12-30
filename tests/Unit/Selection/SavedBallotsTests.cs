using GameKnights.Api.Client.Screens;
using GameKnights.Library.Contracts;
using GameKnights.Selection.Contracts;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>A saved ballot put into the night a page already holds (#45): the newest stays, whatever order they come in.</summary>
public class SavedBallotsTests
{
    private static readonly DateTimeOffset At = new(2026, 1, 5, 19, 0, 0, TimeSpan.Zero);
    private static readonly GameView A = Game("Azul"), B = Game("Brass"), Gone = Game("Gone");
    private static readonly Guid Ann = Guid.NewGuid(), Bob = Guid.NewGuid();

    private static GameView Game(string name) => new(Guid.NewGuid(), 1, name, null, 1, 4, null, 60, 2, 7);

    private static BallotSaved Saved(Guid person, DateTimeOffset at, params Guid[] places) =>
        new(person, places, [B.Id], [], false, null, at, [], 0);

    private static OpenLinkView Night(DateTimeOffset? annSaved = null) => new(
        Guid.NewGuid(), "Club", new(2026, 1, 5), new(19, 0), new(23, 0), "Hall", null, 2, [],
        [new(A, ["Bob"], 1, true, [new("Bob", 1)]), new(B, [], 0, true, [])], null, 3,
        [
            new(Ann, "Ann", false, [], [], BallotUpdatedAt: annSaved),
            new(Bob, "Bob", false, [A.Id], [], PicksAreDefault: true, Places: [A.Id]),
        ],
        null);

    private static DemocracyNight Sheet(DateTimeOffset? annSaved = null) => new(
        new(Guid.NewGuid(), "Club", null, new(2026, 1, 5), new(19, 0), new(23, 0), "Hall", null, 2),
        [new(Ann, "Ann", false, [null, null, null], [], BallotUpdatedAt: annSaved)], [],
        [new(Bob, "Bob", false, [new(Guid.NewGuid(), A, 1, 4, 1), new(Guid.NewGuid(), B, 1, 4, 2)])],
        null, null, false, true, true, false, null);

    [Fact]
    public void The_Night_page_shows_the_picks_and_who_picked_each_game()
    {
        var night = Night().WithBallot(Saved(Ann, At, Guid.Empty, A.Id))!;

        var ann = night.Participants!.Single(p => p.Id == Ann);
        Assert.Equal([A.Id], ann.Picks);
        Assert.Equal([Guid.Empty, A.Id], ann.Places!);
        Assert.Equal([B.Id], ann.Ok);
        Assert.Equal(At, ann.BallotUpdatedAt);
        var azul = night.OfferedGames!.Single(g => g.Game.Id == A.Id);
        Assert.Equal([new PickerView("Bob", 1), new("Ann", 2)], azul.PickedBy);
        Assert.Equal(2, azul.RankedCount);
    }

    [Fact]
    public void A_hosts_first_own_ballot_replaces_their_default_picks()
    {
        var bob = Night().WithBallot(Saved(Bob, At, B.Id))!.Participants!.Single(p => p.Id == Bob);
        Assert.False(bob.PicksAreDefault);
        Assert.Equal([B.Id], bob.Picks);
    }

    [Fact]
    public void Sheet_view_shows_each_pick_in_its_own_place_and_a_game_no_longer_offered_as_empty()
    {
        var ann = Assert.Single(Sheet().WithBallot(Saved(Ann, At, Gone.Id, A.Id))!.Participants);
        Assert.Equal([null, A, null], ann.Ranks);
        Assert.Equal([B], ann.OkGames);
        Assert.Equal(At, ann.BallotUpdatedAt);
    }

    [Fact]
    public void An_older_ballot_that_comes_late_changes_nothing()
    {
        var (night, sheet) = (Night(At), Sheet(At));
        Assert.Same(night, night.WithBallot(Saved(Ann, At.AddSeconds(-1), B.Id)));
        Assert.Same(sheet, sheet.WithBallot(Saved(Ann, At.AddSeconds(-1), B.Id)));
        // The person's own save, already shown from its answer.
        Assert.Same(night, night.WithBallot(Saved(Ann, At, A.Id)));
        Assert.Same(sheet, sheet.WithBallot(Saved(Ann, At, A.Id)));
    }

    [Fact]
    public void Someone_the_page_does_not_have_has_it_read_the_night_again()
    {
        Assert.Null(Night().WithBallot(Saved(Guid.NewGuid(), At, A.Id)));
        Assert.Null(Sheet().WithBallot(Saved(Guid.NewGuid(), At, A.Id)));
        // Sheet view's heading names nobody.
        Assert.Null((Night() with { Participants = null }).WithBallot(Saved(Ann, At, A.Id)));
    }

    [Fact]
    public void The_answer_to_a_save_is_put_in_the_same_way_and_a_ballot_never_saved_is_not()
    {
        var answer = new BallotView(Ann, [A.Id], [B.Id], [], At, Places: [Guid.Empty, A.Id]);
        Assert.Equal([null, A, null], Assert.Single(Sheet().WithBallot(answer.AsSaved()!)!.Participants).Ranks);
        Assert.Null((answer with { UpdatedAt = null }).AsSaved());
    }

    [Fact]
    public void Night_control_shows_how_many_have_picked_in_its_number_and_votings_line()
    {
        var control = new NightControlView("Club", "Europe/London", [], new(
            Guid.NewGuid(), null, new(2026, 1, 5), new(19, 0), new(23, 0), "Hall", null, 8, true, 0,
            [new("HostCall", "Host call", "Closed", null, null, "", "2 games", false, PhasePurpose.HostCall), new("Voting", "Voting", "Open", null, null, "", "0 of 8 have picked", false, PhasePurpose.Voting)]));

        var night = control.WithPicked(7).Night!;
        Assert.Equal(7, night.Picked);
        Assert.Equal(["2 games", "7 of 8 have picked"], night.Phases.Select(p => p.Summary));
        Assert.Null((control with { Night = null }).WithPicked(7).Night);
    }
}
