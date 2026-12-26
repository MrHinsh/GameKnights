using GameKnights.People.Application;
using GameKnights.People.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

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

    [Fact]
    public async Task A_new_account_with_no_club_history_gets_the_step()
    {
        var people = new InMemoryPeople();
        var me = Account("Sam B");
        people.Add(me);

        Assert.True(await new ClaimName(people, new MergeRecordList<Person>(), new FakeTimeProvider(Now)).NeedsStepAsync(me.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_linked_test_account_is_already_a_club_person_and_never_gets_the_step()
    {
        var people = new InMemoryPeople();
        var clock = new FakeTimeProvider(Now);
        var scenario = NameOnly("Tester One");
        people.Add(scenario);
        Assert.True((await new TestAccountLinks(people, clock).PreLinkAsync(scenario.Id, null, "auth0", "google-oauth2|1", ["Organiser"], TestContext.Current.CancellationToken)).IsSuccess);
        var claim = new ClaimName(people, new MergeRecordList<Person>(), clock);

        Assert.Equal(PersonKind.Account, scenario.Kind);
        Assert.False(await claim.NeedsStepAsync(scenario.Id, TestContext.Current.CancellationToken));
        Assert.Equal("already-claimed", (await claim.ClaimAsync(scenario.Id, NameOnly("Sam").Id, TestContext.Current.CancellationToken)).Refusal!.Code);
    }

    [Fact]
    public async Task An_account_an_organiser_merged_club_history_into_never_gets_the_step()
    {
        var people = new InMemoryPeople();
        var clock = new FakeTimeProvider(Now);
        var sam = NameOnly("Sam");
        var me = Account("Sam B");
        people.Add(sam);
        people.Add(me);
        Assert.True((await new MergePeople(people, new MergeRecordList<Person>(), clock).MergeAsync(sam.Id, me.Id, PersonId.New(), TestContext.Current.CancellationToken)).IsSuccess);

        Assert.False(await new ClaimName(people, new MergeRecordList<Person>(), clock).NeedsStepAsync(me.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Undoing_a_claim_takes_back_the_Democracy_view_the_account_took_from_the_name()
    {
        var people = new InMemoryPeople();
        var clock = new FakeTimeProvider(Now);
        var sam = NameOnly("Sam");
        Assert.Null(sam.SetNightPresentation(NightPresentation.Guided));
        var me = Account("Sam B");
        people.Add(sam);
        people.Add(me);
        var claim = new ClaimName(people, new MergeRecordList<Person>(), clock);

        Assert.True((await claim.ClaimAsync(me.Id, sam.Id, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.Equal(NightPresentation.Guided, me.NightPresentation);

        Assert.True((await claim.UndoAsync(me.Id, PersonId.New(), TestContext.Current.CancellationToken)).IsSuccess);
        Assert.Null(me.NightPresentation);
        Assert.Equal(NightPresentation.Guided, sam.NightPresentation);
    }

    [Fact]
    public async Task Undoing_a_claim_keeps_the_account_s_own_Democracy_view()
    {
        var people = new InMemoryPeople();
        var clock = new FakeTimeProvider(Now);
        var sam = NameOnly("Sam");
        Assert.Null(sam.SetNightPresentation(NightPresentation.Guided));
        var me = Account("Sam B");
        Assert.Null(me.SetNightPresentation(NightPresentation.WholeNight));
        people.Add(sam);
        people.Add(me);
        var claim = new ClaimName(people, new MergeRecordList<Person>(), clock);

        Assert.True((await claim.ClaimAsync(me.Id, sam.Id, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.True((await claim.UndoAsync(me.Id, PersonId.New(), TestContext.Current.CancellationToken)).IsSuccess);

        Assert.Equal(NightPresentation.WholeNight, me.NightPresentation);
    }
}

/// <summary>Merge records in a list, as a module's DbContext keeps them.</summary>
internal sealed class MergeRecordList<TModule> : IMergeRecords<TModule>
{
    private readonly List<MergeRecord> _all = [];

    public void Add(PersonId from, PersonId to, string payload, DateTimeOffset at) =>
        _all.Add(new MergeRecord { Id = Guid.NewGuid(), Kind = typeof(TModule).Name, From = from.Value, To = to.Value, Payload = payload, At = at });

    public Task<MergeRecord?> FindAsync(PersonId from, PersonId to, CancellationToken ct) =>
        Task.FromResult(_all.Where(r => r.From == from.Value && r.To == to.Value && r.UndoneAt == null).OrderByDescending(r => r.At).FirstOrDefault());

    public Task<IReadOnlyList<MergeRecord>> GetMergedIntoAsync(PersonId to, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<MergeRecord>>([.. _all.Where(r => r.To == to.Value && r.UndoneAt == null).OrderByDescending(r => r.At)]);
}