using GameKnights.GameNights.Domain;
using GameKnights.Membership.Domain;
using GameKnights.People.Domain;
using GameKnights.Seating.Allocators.Manual;
using GameKnights.Seating.Approaches.AllocatorWithReview;
using GameKnights.Seating.Domain;
using GameKnights.Selection.Domain.Votes;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Tests.Unit.People;

/// <summary>
/// Story 4: an organiser merges a name-only member into an account (data-model.md Person.Kind; PeopleMerged
/// repoints ids in every module), and the club keeps two organisers (data-model.md Membership.Role).
/// </summary>
public class MergeTests
{
    private static readonly ManualAllocator Hand = new();
    private static readonly AllocatorWithReview Review = new();

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    private static Person NameOnly(string name) => Person.CreateNameOnly(name, Now).Value!;

    private static Person Account(string name) =>
        Person.CreateAccount(name, $"{name.ToLowerInvariant()}@example.com", new SignInIdentity("test", name), Now).Value!;

    [Fact]
    public void A_name_only_member_merges_into_an_account()
    {
        var sam = NameOnly("Sam");
        var account = Account("Sam B");

        Assert.Null(Person.Merge(sam, account));

        Assert.Equal(account.Id, sam.MergedInto);
    }

    [Fact]
    public void Only_a_name_only_member_merges_and_only_into_an_account()
    {
        var a = Account("Ann");
        var b = Account("Ben");
        var c = NameOnly("Cat");
        var d = NameOnly("Dan");

        Assert.Equal("merge-kinds", Person.Merge(a, b)!.Code);
        Assert.Equal("merge-kinds", Person.Merge(c, d)!.Code);
    }

    [Fact]
    public void A_member_already_merged_cannot_merge_again()
    {
        var sam = NameOnly("Sam");
        Assert.Null(Person.Merge(sam, Account("Sam B")));

        Assert.Equal("already-merged", Person.Merge(sam, Account("Sam C"))!.Code);
    }

    [Fact]
    public void Registrations_move_to_the_account_and_never_count_twice()
    {
        var from = PersonId.New();
        var to = PersonId.New();
        var night = Night();
        night.Register(from, Channel.OpenLink, Now, byOrganiser: false);
        night.Register(to, Channel.SignedIn, Now, byOrganiser: false);

        night.Repoint(from, to);

        Assert.Equal([to], night.Active.Select(r => r.PersonId));
    }

    [Fact]
    public void A_ballot_moves_to_the_account_when_the_account_has_none()
    {
        var from = PersonId.New();
        var to = PersonId.New();
        var ballot = Ballot.Start(GameNightId.New(), from);

        Assert.False(ballot.MergeInto(to, accountsOwn: null));

        Assert.Equal(to, ballot.PersonId);
    }

    [Fact]
    public void The_accounts_own_ballot_wins_over_the_name_only_one()
    {
        var night = GameNightId.New();
        var from = Ballot.Start(night, PersonId.New());
        var own = Ballot.Start(night, PersonId.New());

        Assert.True(from.MergeInto(own.PersonId, own));
    }

    [Fact]
    public void Seats_and_hosting_move_to_the_account_in_draft_and_published_tables()
    {
        var from = PersonId.New();
        var to = PersonId.New();
        var other = PersonId.New();
        var game = GameId.New();
        var plan = SeatingPlan.Start(GameNightId.New());
        plan.SetGames(Hand, [new TableGame(game, from, 2, 4)]);
        plan.Seat(Hand, other, 1);
        plan.Publish(Review, [from, other], Now);

        plan.Repoint(from, to);

        Assert.Equal(to, plan.Draft[0].Host);
        Assert.Equal([to, other], plan.Draft[0].Seats);
        Assert.Equal([to, other], plan.Published![0].Seats);
    }

    [Fact]
    public void When_both_are_seated_the_name_only_seat_is_freed()
    {
        var from = PersonId.New();
        var to = PersonId.New();
        var plan = SeatingPlan.Start(GameNightId.New());
        plan.SetGames(Hand, [new TableGame(GameId.New(), PersonId.New(), 2, 4), new TableGame(GameId.New(), PersonId.New(), 2, 4)]);
        plan.Seat(Hand, from, 1);
        plan.Seat(Hand, to, 2);

        plan.Repoint(from, to);

        Assert.DoesNotContain(from, plan.Draft.SelectMany(t => t.Seats));
        Assert.Equal(2, plan.TableOf(to)!.TableNo);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void The_last_two_organisers_cannot_step_down(int organisers, bool allowed)
    {
        Assert.Equal(allowed, OrganiserRule.CanStopBeingOrganiser(organisers) is null);
    }

    private static GameNight Night() =>
        GameNight.Schedule(new DateOnly(2026, 12, 21), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 6, 24);
}
