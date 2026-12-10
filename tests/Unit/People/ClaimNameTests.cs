using GameKnights.People.Domain;

namespace GameKnights.Tests.Unit.People;

/// <summary>FR-006a, T234: a signed-in member answers "Are you one of these people?" once; an organiser can undo a claim.</summary>
public class ClaimNameTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    private static Person NameOnly(string name) => Person.CreateNameOnly(name, Now).Value!;

    private static Person Account(string name) =>
        Person.CreateAccount(name, $"{name.Replace(" ", "").ToLowerInvariant()}@example.com", new SignInIdentity("test", name), Now).Value!;

    [Fact]
    public void Claiming_a_name_merges_it_into_the_account_and_ends_the_step()
    {
        var sam = NameOnly("Sam");
        var me = Account("Sam B");

        Assert.Null(me.AnswerClaimStep(sam, Now));

        Assert.Equal(me.Id, sam.MergedInto);
        Assert.Equal(sam.Id, me.ClaimedPersonId);
        Assert.Equal(Now, me.ClaimStepDoneAt);
    }

    [Fact]
    public void None_of_these_ends_the_step_without_a_merge()
    {
        var me = Account("Sam B");

        Assert.Null(me.AnswerClaimStep(null, Now));

        Assert.Null(me.ClaimedPersonId);
        Assert.NotNull(me.ClaimStepDoneAt);
    }

    [Fact]
    public void A_second_answer_is_refused()
    {
        var me = Account("Sam B");
        Assert.Null(me.AnswerClaimStep(null, Now));

        Assert.Equal("already-claimed", me.AnswerClaimStep(NameOnly("Sam"), Now)!.Code);
    }

    [Fact]
    public void An_account_cannot_be_claimed()
    {
        Assert.Equal("claim-name-only", Account("Sam B").AnswerClaimStep(Account("Ann"), Now)!.Code);
    }

    [Fact]
    public void Undo_brings_the_name_only_member_back_and_takes_the_line_off_the_dashboard()
    {
        var sam = NameOnly("Sam");
        var me = Account("Sam B");
        Assert.Null(me.AnswerClaimStep(sam, Now));

        Assert.Null(me.UndoClaim(sam));

        Assert.Null(sam.MergedInto);
        Assert.Null(me.ClaimedPersonId);
        Assert.True(me.ClaimNoticeDismissed);
        Assert.Equal("no-claim", me.UndoClaim(sam)!.Code);
    }
}
