using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.People.Domain;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>
/// FR-008 (#113, User Story 4, scenario 4a): the first person waiting moves up automatically only while the host call or voting is open.
/// At any other time, a withdrawal moves nobody up and the people waiting stay on the list in order.
/// </summary>
public class GivePlacesTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly InMemoryPeople _people = new();
    private readonly FakeMembership _membership = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private PersonId NameOnly(string name)
    {
        var p = Person.CreateNameOnly(name, _clock.GetUtcNow()).Value!;
        _people.Add(p);
        return p.Id;
    }

    private (GameNight Night, PersonId Coming, PersonId First, PersonId Second) FullNight()
    {
        var coming = NameOnly("Ann");
        var first = NameOnly("Ben");
        var second = NameOnly("Cat");
        var night = GameNight.Schedule(new DateOnly(2026, 12, 31), new TimeOnly(18, 30), new TimeOnly(22, 30), "Hall", null, 1);
        night.Register(coming, Channel.OpenLink, _clock.GetUtcNow(), false);
        night.WaitForPlace(first, Channel.OpenLink, _clock.GetUtcNow());
        night.WaitForPlace(second, Channel.OpenLink, _clock.GetUtcNow());
        _nights.Add(night);
        return (night, coming, first, second);
    }

    [Fact]
    public async Task While_a_phase_is_open_a_withdrawal_moves_the_first_person_waiting_up()
    {
        var (night, coming, first, second) = FullNight();
        var register = new RegisterUseCase(_nights, _people, _membership, _clock, new Phases(open: true));

        Assert.True((await register.WithdrawAsync(night.Id, coming, null, Channel.OpenLink, Ct)).IsSuccess);

        Assert.True(night.IsRegistered(first));
        Assert.Equal([second], night.WaitingList.Select(r => r.PersonId).ToArray());
    }

    [Fact]
    public async Task While_no_phase_is_open_a_withdrawal_moves_nobody_up_and_the_people_waiting_stay_in_order()
    {
        var (night, coming, first, second) = FullNight();
        var register = new RegisterUseCase(_nights, _people, _membership, _clock, new Phases(open: false));

        Assert.True((await register.WithdrawAsync(night.Id, coming, null, Channel.OpenLink, Ct)).IsSuccess);

        Assert.False(night.IsRegistered(first));
        Assert.Empty(night.Active);
        Assert.Equal([first, second], night.WaitingList.Select(r => r.PersonId).ToArray());
        Assert.DoesNotContain(_nights.Events.Events.OfType<WaitingListChanged>(), e => e.Reason == WaitingListReason.GotPlace);
    }

    [Fact]
    public async Task Someone_waiting_leaving_the_list_raises_no_registration_change_and_a_coming_person_withdrawing_does()
    {
        var (night, coming, first, second) = FullNight();
        var register = new RegisterUseCase(_nights, _people, _membership, _clock, new Phases(open: false));

        Assert.True((await register.WithdrawAsync(night.Id, second, null, Channel.OpenLink, Ct)).IsSuccess);
        Assert.Equal([first], night.WaitingList.Select(r => r.PersonId).ToArray());
        Assert.Empty(_nights.Events.Events.OfType<RegistrationChanged>());

        Assert.True((await register.WithdrawAsync(night.Id, coming, null, Channel.OpenLink, Ct)).IsSuccess);
        var changed = Assert.Single(_nights.Events.Events.OfType<RegistrationChanged>());
        Assert.Equal(coming, changed.PersonId);
        Assert.False(changed.Registered);
    }

    /// <summary>Who joined, left or was taken off the waiting list, who did it and how: one record for each change, saved with it.</summary>
    [Theory]
    [InlineData("themself, by the club link", Channel.OpenLink, "joined the waiting list", "left the waiting list")]
    [InlineData("themself, signed in", Channel.SignedIn, "joined the waiting list", "left the waiting list")]
    [InlineData("an organiser", Channel.Proxy, "added to the waiting list by an organiser", "taken off the waiting list by an organiser")]
    public async Task Joining_and_leaving_the_waiting_list_are_each_audited_once(string by, Channel recorded, string joined, string left)
    {
        var (night, _, _, _) = FullNight();
        var organiser = PersonId.New();
        _membership.Roles[organiser] = GameKnights.Membership.Contracts.RoleDto.Organiser;
        var account = Person.CreateAccount("Dot", "dot@example.test", new SignInIdentity("test", "Dot"), _clock.GetUtcNow()).Value!;
        _people.Add(account);
        var (person, actor, channel) = by switch
        {
            "an organiser" => (NameOnly("Eve"), (PersonId?)organiser, Channel.SignedIn),
            "themself, signed in" => (account.Id, account.Id, Channel.SignedIn),
            _ => (NameOnly("Eve"), null, Channel.OpenLink),
        };
        var register = new RegisterUseCase(_nights, _people, _membership, _clock, new Phases(open: true));

        Assert.True((await register.WaitForPlaceAsync(night.Id, person, actor, channel, Ct)).IsSuccess);
        var first = Assert.Single(_nights.Events.Events.OfType<WaitingListChanged>());
        Assert.Equal((night.Id, person, WaitingListChange.Joined, (WaitingListReason?)null, actor, recorded, joined), (first.GameNightId, first.PersonId, first.Change, first.Reason, first.Actor, first.Channel, first.After));
        Assert.Equal("WaitingListChanged", first.Action);

        // Refused, so nothing is recorded.
        Assert.False((await register.WaitForPlaceAsync(night.Id, person, actor, channel, Ct)).IsSuccess);
        Assert.Single(_nights.Events.Events.OfType<WaitingListChanged>());

        Assert.True((await register.WithdrawAsync(night.Id, person, actor, channel, Ct)).IsSuccess);
        // Why they left: they stopped waiting, or an organiser took them off (the approved values).
        WaitingListReason? reason = by == "an organiser" ? WaitingListReason.TakenOff : WaitingListReason.Stopped;
        var last = _nights.Events.Events.OfType<WaitingListChanged>().Skip(1).Single();
        Assert.Equal((night.Id, person, WaitingListChange.Left, reason, actor, recorded, left), (last.GameNightId, last.PersonId, last.Change, last.Reason, last.Actor, last.Channel, last.After));
        Assert.Empty(_nights.Events.Events.OfType<RegistrationChanged>());
    }

    /// <summary>The reasons are exactly the approved ones, and joining the list has none.</summary>
    [Fact]
    public void A_waiting_list_change_has_a_reason_only_when_someone_leaves()
    {
        Assert.Equal(["Stopped", "TakenOff", "GotPlace"], Enum.GetNames<WaitingListReason>());
        Assert.True(new WaitingListChanged(GameNightId.New(), PersonId.New(), WaitingListChange.Joined, null, null, Channel.OpenLink).Audited);
        Assert.False(new WaitingListChanged(GameNightId.New(), PersonId.New(), WaitingListChange.Left, WaitingListReason.GotPlace, null, Channel.System).Audited);
    }

    /// <summary>An organiser who stops waiting themself stopped: nobody took them off.</summary>
    [Fact]
    public async Task An_organiser_leaving_the_list_themself_stopped_waiting()
    {
        var (night, _, _, _) = FullNight();
        var organiser = Person.CreateAccount("Org", "org@example.test", new SignInIdentity("test", "Org"), _clock.GetUtcNow()).Value!;
        _people.Add(organiser);
        _membership.Roles[organiser.Id] = GameKnights.Membership.Contracts.RoleDto.Organiser;
        night.WaitForPlace(organiser.Id, Channel.SignedIn, _clock.GetUtcNow());

        Assert.True((await new RegisterUseCase(_nights, _people, _membership, _clock, new Phases(open: true)).WithdrawAsync(night.Id, organiser.Id, organiser.Id, Channel.SignedIn, Ct)).IsSuccess);

        var left = Assert.Single(_nights.Events.Events.OfType<WaitingListChanged>());
        Assert.Equal((WaitingListReason.Stopped, Channel.SignedIn), (left.Reason, left.Channel));
    }

    /// <summary>Someone waiting who gets a place leaves one record, their sign-up: moved up by the app, or signed up by an organiser.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Someone_waiting_who_gets_a_place_is_audited_once_as_registered(bool byOrganiser)
    {
        var (night, coming, first, _) = FullNight();
        var organiser = PersonId.New();
        _membership.Roles[organiser] = GameKnights.Membership.Contracts.RoleDto.Organiser;
        var register = new RegisterUseCase(_nights, _people, _membership, _clock, new Phases(open: true));

        Assert.True(byOrganiser
            ? (await register.RegisterAsync(night.Id, first, organiser, Channel.SignedIn, Ct)).IsSuccess
            : (await register.WithdrawAsync(night.Id, coming, null, Channel.OpenLink, Ct)).IsSuccess);

        var theirs = Assert.Single(_nights.Events.Events.OfType<IAuditableEvent>(), e => e.Audited && e.Subject.EndsWith(first.ToString(), StringComparison.Ordinal));
        Assert.Equal(("Registered", byOrganiser ? organiser : null, byOrganiser ? Channel.Proxy : Channel.System), (theirs.Action, theirs.Actor, theirs.Channel));
    }

    /// <summary>An organiser signing up someone who is waiting gives them a place: said the way every place given is, by whoever did it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_organiser_signing_up_someone_waiting_says_they_got_a_place(bool asHost)
    {
        var (night, _, first, second) = FullNight();
        var organiser = PersonId.New();
        _membership.Roles[organiser] = GameKnights.Membership.Contracts.RoleDto.Organiser;
        var register = new RegisterUseCase(_nights, _people, _membership, _clock, new Phases(open: false));

        Assert.True((asHost
            ? await register.SignUpHostAsync(night.Id, first, Channel.Proxy, byOrganiser: true, Ct)
            : await register.RegisterAsync(night.Id, first, organiser, Channel.SignedIn, Ct)).IsSuccess);

        var left = Assert.Single(_nights.Events.Events.OfType<WaitingListChanged>());
        Assert.Equal((night.Id, first, WaitingListChange.Left, (WaitingListReason?)WaitingListReason.GotPlace, Channel.Proxy), (left.GameNightId, left.PersonId, left.Change, left.Reason, left.Channel));
        Assert.Equal([second], night.WaitingList.Select(r => r.PersonId).ToArray());

        // Someone who was not waiting is only signed up.
        Assert.True((await register.RegisterAsync(night.Id, NameOnly("Eve"), organiser, Channel.SignedIn, Ct)).IsSuccess);
        Assert.Single(_nights.Events.Events.OfType<WaitingListChanged>());
    }

    /// <summary>Two sign-ups of one person become one when they are merged, so a place frees up: the first person waiting gets it, once, while the host call or voting is open.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_merge_that_frees_a_place_gives_it_to_the_first_person_waiting_while_a_phase_is_open(bool open)
    {
        var (name, account, first, second) = (NameOnly("Ann"), NameOnly("Ann A"), NameOnly("Ben"), NameOnly("Cat"));
        var night = GameNight.Schedule(new DateOnly(2026, 12, 31), new TimeOnly(18, 30), new TimeOnly(22, 30), "Hall", null, 2);
        night.Register(name, Channel.OpenLink, _clock.GetUtcNow(), false);
        night.Register(account, Channel.SignedIn, _clock.GetUtcNow(), false);
        night.WaitForPlace(first, Channel.OpenLink, _clock.GetUtcNow());
        night.WaitForPlace(second, Channel.OpenLink, _clock.GetUtcNow());
        _nights.Add(night);
        var handler = new RepointMergedRegistrations(_nights, new GameKnights.Tests.Unit.People.MergeRecordList<GameNight>(), _clock, new Phases(open));
        var merged = new GameKnights.People.Contracts.PeopleMerged(name, account, null, Channel.SignedIn);

        await handler.HandleAsync(merged, Ct);
        await handler.HandleAsync(merged, Ct); // delivered again: nobody gets a second place

        Assert.Equal(open, night.IsRegistered(first));
        Assert.Equal(open ? [second] : new[] { first, second }, night.WaitingList.Select(r => r.PersonId).ToArray());
        Assert.Equal(open ? [first] : [], _nights.Events.Events.OfType<RegistrationChanged>().Select(e => e.PersonId).ToArray());
        Assert.Equal(open ? [(first, (WaitingListReason?)WaitingListReason.GotPlace, Channel.System)] : [],
            _nights.Events.Events.OfType<WaitingListChanged>().Select(e => (e.PersonId, e.Reason, e.Channel)).ToArray());
    }

    /// <summary>A raised or removed limit gives the free places in order while the host call or voting is open; while neither is, they are kept.</summary>
    [Theory]
    [InlineData(2, true)]
    [InlineData(2, false)]
    [InlineData(0, true)]
    [InlineData(0, false)]
    public async Task A_raised_or_removed_limit_gives_places_only_while_a_phase_is_open(int limit, bool open)
    {
        var (night, coming, first, second) = FullNight();
        var organiser = PersonId.New();
        _membership.Roles[organiser] = GameKnights.Membership.Contracts.RoleDto.Organiser;
        var schedule = new ScheduleNights(_nights, _membership, new OpenNextNights(_nights, _membership, _clock), _clock, phases: new Phases(open));

        var changed = await schedule.ChangeAsync(night.Id, new NightChange(Capacity: limit), organiser, Ct);

        Assert.True(changed.IsSuccess, changed.Refusal?.Message);
        PersonId[] given = !open ? [] : limit == 0 ? [first, second] : [first];
        Assert.Equal([coming, .. given], night.Active.Select(r => r.PersonId).ToArray());
        Assert.Equal(new[] { first, second }.Except(given), night.WaitingInOrder.Select(r => r.PersonId));
        Assert.Equal(given, _nights.Events.Events.OfType<WaitingListChanged>().Where(e => e.Reason == WaitingListReason.GotPlace).Select(e => e.PersonId));
    }

    /// <summary>A name merged into an account, what happens on the night in between, then the claim undone.</summary>
    private async Task MergeThenUndoAsync(PersonId name, PersonId account, bool open, Action between)
    {
        var records = new GameKnights.Tests.Unit.People.MergeRecordList<GameNight>();
        await new RepointMergedRegistrations(_nights, records, _clock, new Phases(open)).HandleAsync(new GameKnights.People.Contracts.PeopleMerged(name, account, null, Channel.SignedIn), Ct);
        _clock.Advance(TimeSpan.FromMinutes(5));
        between();
        _clock.Advance(TimeSpan.FromMinutes(5));
        await new UndoMergedRegistrations(_nights, records, _clock, new Phases(open)).HandleAsync(new GameKnights.People.Contracts.NameClaimUndone(account, name, PersonId.New()), Ct);
    }

    /// <summary>A place given to the merged person after the merge stays theirs when the claim is undone: whoever was waiting for it keeps it.</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Undoing_a_claim_never_takes_back_a_place_given_since(bool nameWaited, bool accountWaited)
    {
        var (coming, name, account, last) = (NameOnly("Ann"), NameOnly("Ben"), NameOnly("Ben B"), NameOnly("Cat"));
        var night = GameNight.Schedule(new DateOnly(2026, 12, 31), new TimeOnly(18, 30), new TimeOnly(22, 30), "Hall", null, 1);
        night.Register(coming, Channel.OpenLink, _clock.GetUtcNow(), false);
        foreach (var person in new[] { nameWaited ? name : (PersonId?)null, accountWaited ? account : null, last }.OfType<PersonId>())
        {
            night.WaitForPlace(person, Channel.OpenLink, _clock.GetUtcNow());
        }

        _nights.Add(night);

        await MergeThenUndoAsync(name, account, open: true, () =>
        {
            night.Withdraw(coming, _clock.GetUtcNow());
            Assert.Equal([account], night.GiveFreePlaces(_clock.GetUtcNow()));
        });

        Assert.Equal([accountWaited ? account : name], night.Active.Select(r => r.PersonId).ToArray());
        Assert.Equal(nameWaited && accountWaited ? [name, last] : new[] { last }, night.WaitingInOrder.Select(r => r.PersonId).ToArray());
    }

    /// <summary>Both sign-ups come back and the person given the place between them keeps it: the night stands over its limit, as when an organiser lowers it.</summary>
    [Fact]
    public async Task Undoing_a_claim_returns_both_sign_ups_over_the_limit_when_somebody_has_been_given_the_place()
    {
        var (name, account, first, second) = (NameOnly("Ann"), NameOnly("Ann A"), NameOnly("Ben"), NameOnly("Cat"));
        var night = GameNight.Schedule(new DateOnly(2026, 12, 31), new TimeOnly(18, 30), new TimeOnly(22, 30), "Hall", null, 2);
        night.Register(name, Channel.OpenLink, _clock.GetUtcNow(), false);
        night.Register(account, Channel.SignedIn, _clock.GetUtcNow(), false);
        night.WaitForPlace(first, Channel.OpenLink, _clock.GetUtcNow());
        night.WaitForPlace(second, Channel.OpenLink, _clock.GetUtcNow());
        _nights.Add(night);

        await MergeThenUndoAsync(name, account, open: true, () => Assert.True(night.IsRegistered(first)));

        Assert.Equal(new[] { name, account, first }.OrderBy(p => p.Value), night.Active.Select(r => r.PersonId).OrderBy(p => p.Value));
        Assert.Equal([second], night.WaitingList.Select(r => r.PersonId).ToArray());
    }

    /// <summary>A place left free when a claim is undone goes to the first people waiting, in order, only while a phase is open.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_place_free_when_a_claim_is_undone_is_given_in_order_while_a_phase_is_open(bool open)
    {
        var (coming, name, account) = (NameOnly("Ann"), NameOnly("Ben"), NameOnly("Ben B"));
        var night = GameNight.Schedule(new DateOnly(2026, 12, 31), new TimeOnly(18, 30), new TimeOnly(22, 30), "Hall", null, 1);
        night.Register(coming, Channel.OpenLink, _clock.GetUtcNow(), false);
        night.WaitForPlace(name, Channel.OpenLink, _clock.GetUtcNow());
        night.WaitForPlace(account, Channel.SignedIn, _clock.GetUtcNow());
        _nights.Add(night);

        await MergeThenUndoAsync(name, account, open, () =>
        {
            night.Withdraw(account, _clock.GetUtcNow());
            night.Withdraw(coming, _clock.GetUtcNow());
        });

        Assert.Equal(open ? [name] : [], night.Active.Select(r => r.PersonId).ToArray());
        Assert.Equal(open ? [account] : new[] { name, account }, night.WaitingInOrder.Select(r => r.PersonId).ToArray());
        Assert.Equal(open ? [(name, (WaitingListReason?)WaitingListReason.GotPlace)] : [], _nights.Events.Events.OfType<WaitingListChanged>().Select(e => (e.PersonId, e.Reason)).ToArray());
    }

    /// <summary>Someone who joined the list after the merge can hold the number an entry had: put back, each has a place of their own and the one who asked first goes first.</summary>
    [Fact]
    public async Task Undoing_a_claim_never_leaves_two_people_sharing_a_place_on_the_list()
    {
        var (night, _, first, second) = FullNight();
        var (account, late) = (NameOnly("Cat C"), NameOnly("Dan"));

        await MergeThenUndoAsync(second, account, open: false, () =>
        {
            night.Withdraw(account, _clock.GetUtcNow());
            Assert.True(night.WaitForPlace(late, Channel.OpenLink, _clock.GetUtcNow()).IsSuccess);
        });

        Assert.Equal([(first, 1), (second, 2), (late, 3)], night.WaitingInOrder.Select(r => (r.PersonId, r.Sequence)).ToArray());
    }

    /// <summary>FR-008: on a cancelled night nobody moves up, whatever is open and whatever frees a place.</summary>
    [Theory]
    [InlineData("a phase opens")]
    [InlineData("a withdrawal")]
    [InlineData("a merge")]
    public async Task On_a_cancelled_night_nobody_moves_up(string what)
    {
        var (night, coming, first, second) = FullNight();
        var other = NameOnly("Ann A");
        night.Register(other, Channel.Proxy, _clock.GetUtcNow(), byOrganiser: true);
        night.Edit(null, null, null, null, what == "a phase opens" ? 3 : 2);
        night.Cancel();
        var phases = new Phases(open: true);
        switch (what)
        {
            case "a phase opens":
                await new GivePlacesWhenAPhaseOpens(_nights, phases, _clock).HandleAsync(new PhaseOpenedOrReopened(night.Id), Ct);
                break;
            case "a withdrawal":
                await new RegisterUseCase(_nights, _people, _membership, _clock, phases).WithdrawAsync(night.Id, coming, null, Channel.OpenLink, Ct);
                break;
            default:
                await new RepointMergedRegistrations(_nights, new GameKnights.Tests.Unit.People.MergeRecordList<GameNight>(), _clock, phases)
                    .HandleAsync(new GameKnights.People.Contracts.PeopleMerged(coming, other, null, Channel.SignedIn), Ct);
                break;
        }

        Assert.False(night.IsFull);
        Assert.Equal([first, second], night.WaitingList.Select(r => r.PersonId).ToArray());
    }

    private sealed class Phases(bool open) : INightPhaseState
    {
        public Task<bool> IsAnyPhaseOpenAsync(GameNightId nightId, CancellationToken ct) => Task.FromResult(open);
    }
}
