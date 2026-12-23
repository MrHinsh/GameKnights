using GameKnights.GameNights.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>
/// The waiting list (#113, User Story 4; WaitingListEntry.NightId, WaitingListEntry.PersonId,
/// WaitingListEntry.AskedAt): only a full night with a limit (Capacity) takes people waiting; the first person waiting gets the next
/// place at once; lowering the limit keeps everyone in; an organiser's sign-up is never refused.
/// </summary>
public class WaitingListTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 18, 0, 0, TimeSpan.Zero);
    private static readonly PersonId A = PersonId.New(), B = PersonId.New(), C = PersonId.New(), D = PersonId.New();

    private static GameNight Night(int? capacity, params PersonId[] coming)
    {
        var night = GameNight.Schedule(new DateOnly(2026, 12, 31), new TimeOnly(18, 30), new TimeOnly(22, 30), "Hall", null, capacity);
        foreach (var p in coming)
        {
            Assert.True(night.Register(p, Channel.SignedIn, Now, byOrganiser: false).IsSuccess);
        }

        return night;
    }

    [Fact]
    public void A_full_night_takes_people_waiting_in_order_and_refuses_the_rest()
    {
        var night = Night(2, A, B);
        Assert.Equal("night-full", night.Register(C, Channel.SignedIn, Now, false).Refusal!.Code);

        Assert.True(night.WaitForPlace(C, Channel.SignedIn, Now).IsSuccess);
        Assert.True(night.WaitForPlace(D, Channel.SignedIn, Now).IsSuccess);
        Assert.Equal([C, D], night.WaitingList.Select(r => r.PersonId).ToArray());

        Assert.Equal("already-waiting", night.WaitForPlace(C, Channel.SignedIn, Now).Refusal!.Code);
        Assert.Equal("already-registered", night.WaitForPlace(A, Channel.SignedIn, Now).Refusal!.Code);
    }

    /// <summary>FR-008: after voting closes a freed place is kept for the people waiting until the list is empty.</summary>
    [Fact]
    public void While_anyone_is_on_the_list_a_free_place_is_kept_for_the_people_waiting()
    {
        var night = Night(2, A, B);
        Assert.True(night.WaitForPlace(C, Channel.SignedIn, Now).IsSuccess);
        Assert.Null(night.Withdraw(A, Now)); // voting closed: nobody moved up (no GiveFreePlaces)
        Assert.False(night.IsFull);

        // Someone who isn't on the list is refused the free place, and may join the list instead.
        Assert.Equal("people-waiting", night.Register(D, Channel.SignedIn, Now, byOrganiser: false).Refusal!.Code);
        Assert.True(night.WaitForPlace(D, Channel.SignedIn, Now).IsSuccess);

        // Someone waiting can't sign themself up for it either, and is told why: they are waiting already. Only an organiser
        // signs someone waiting up then.
        Assert.Equal("already-waiting", night.Register(C, Channel.SignedIn, Now, byOrganiser: false).Refusal!.Code);
        Assert.Equal([C, D], night.WaitingList.Select(r => r.PersonId).ToArray());
        Assert.True(night.Register(C, Channel.Proxy, Now, byOrganiser: true).IsSuccess);
        Assert.Equal([D], night.WaitingList.Select(r => r.PersonId).ToArray());
    }

    /// <summary>FR-008: person #2 can't jump #1 by signing themself up for a kept place.</summary>
    [Fact]
    public void The_second_person_waiting_is_refused_a_kept_place_ahead_of_the_first()
    {
        var night = Night(2, A, B);
        Assert.True(night.WaitForPlace(C, Channel.SignedIn, Now).IsSuccess);
        Assert.True(night.WaitForPlace(D, Channel.SignedIn, Now).IsSuccess);
        Assert.Null(night.Withdraw(A, Now)); // voting closed: the place is kept

        Assert.Equal("already-waiting", night.Register(D, Channel.SignedIn, Now, byOrganiser: false).Refusal!.Code);
        Assert.Equal([C, D], night.WaitingList.Select(r => r.PersonId).ToArray());

        // While the host call or voting is open, the first person waiting moves up in order.
        Assert.Equal([C], night.GiveFreePlaces(Now));
        Assert.Equal([D], night.WaitingList.Select(r => r.PersonId).ToArray());
    }

    /// <summary>A place's refusals in order: no room first, then the caller's own wait, then other people's.</summary>
    [Fact]
    public void A_place_is_refused_in_order_full_then_already_waiting_then_people_waiting()
    {
        var night = Night(2, A, B);
        Assert.True(night.WaitForPlace(C, Channel.SignedIn, Now).IsSuccess);

        // Full: that is why, for the person waiting too.
        Assert.Equal("night-full", night.NoPlaceFor(C)!.Code);
        Assert.Equal("night-full", night.NoPlaceFor(D)!.Code);

        Assert.Null(night.Withdraw(A, Now)); // voting closed: the place is kept
        Assert.Equal("already-waiting", night.NoPlaceFor(C)!.Code);
        Assert.Equal("people-waiting", night.NoPlaceFor(D)!.Code);
        Assert.Null(night.NoPlaceFor(B)); // coming already
    }

    [Fact]
    public void An_organiser_signs_up_anyone_ahead_of_the_people_waiting()
    {
        var night = Night(2, A, B);
        Assert.True(night.WaitForPlace(C, Channel.SignedIn, Now).IsSuccess);
        Assert.Null(night.Withdraw(A, Now));

        Assert.True(night.Register(D, Channel.Proxy, Now, byOrganiser: true).IsSuccess);
        Assert.Equal([C], night.WaitingList.Select(r => r.PersonId).ToArray());
    }

    [Fact]
    public void Once_the_list_is_empty_anyone_may_take_a_free_place()
    {
        var night = Night(2, A, B);
        Assert.True(night.WaitForPlace(C, Channel.SignedIn, Now).IsSuccess);
        Assert.Null(night.Withdraw(A, Now));
        Assert.Null(night.Withdraw(C, Now)); // the only one waiting leaves

        Assert.True(night.Register(D, Channel.SignedIn, Now, byOrganiser: false).IsSuccess);
        Assert.Equal("night-has-room", Night(3, A).WaitForPlace(D, Channel.SignedIn, Now).Refusal!.Code);
    }

    [Fact]
    public void A_night_with_room_or_no_limit_or_not_open_takes_nobody_on_the_list()
    {
        Assert.Equal("night-has-room", Night(3, A, B).WaitForPlace(C, Channel.SignedIn, Now).Refusal!.Code);
        Assert.Equal("night-has-room", Night(null, A, B).WaitForPlace(C, Channel.SignedIn, Now).Refusal!.Code);
        var cancelled = Night(2, A, B);
        cancelled.Cancel();
        Assert.Equal("night-not-open", cancelled.WaitForPlace(C, Channel.SignedIn, Now).Refusal!.Code);
    }

    [Fact]
    public void Withdrawing_gives_the_first_person_waiting_the_place_at_once_and_keeps_the_rest_in_order()
    {
        var night = Night(2, A, B);
        night.WaitForPlace(C, Channel.SignedIn, Now);
        night.WaitForPlace(D, Channel.SignedIn, Now);

        Assert.Null(night.Withdraw(A, Now));
        Assert.Equal([C], night.GiveFreePlaces(Now));
        Assert.True(night.IsRegistered(C));
        Assert.Equal([D], night.WaitingList.Select(r => r.PersonId).ToArray());
        Assert.Empty(night.GiveFreePlaces(Now));
    }

    [Fact]
    public void Someone_waiting_who_withdraws_leaves_the_list_and_the_order_of_the_rest_is_kept()
    {
        var night = Night(1, A);
        night.WaitForPlace(B, Channel.SignedIn, Now);
        night.WaitForPlace(C, Channel.SignedIn, Now);
        night.WaitForPlace(D, Channel.SignedIn, Now);

        Assert.Null(night.Withdraw(C, Now));
        Assert.Equal([B, D], night.WaitingList.Select(r => r.PersonId).ToArray());
        Assert.False(night.IsRegistered(C));
        Assert.True(night.LeaveWaitingList(B));
        Assert.False(night.LeaveWaitingList(B));
        Assert.Equal([D], night.WaitingList.Select(r => r.PersonId).ToArray());
    }

    [Fact]
    public void Raising_or_clearing_the_limit_gives_places_and_lowering_it_keeps_everyone()
    {
        var night = Night(1, A);
        night.WaitForPlace(B, Channel.SignedIn, Now);
        night.WaitForPlace(C, Channel.SignedIn, Now);
        night.WaitForPlace(D, Channel.SignedIn, Now);

        night.Edit(null, null, null, null, 2);
        Assert.Equal([B], night.GiveFreePlaces(Now));

        night.Edit(null, null, null, null, 0); // no limit
        Assert.Equal([C, D], night.GiveFreePlaces(Now));
        Assert.Empty(night.WaitingList);

        night.Edit(null, null, null, null, 1);
        Assert.Equal(4, night.Active.Count());
        Assert.Empty(night.GiveFreePlaces(Now));
    }

    [Fact]
    public void An_organiser_signs_anyone_up_past_the_limit_and_off_the_people_waiting()
    {
        var night = Night(1, A);
        night.WaitForPlace(B, Channel.SignedIn, Now);

        Assert.True(night.Register(B, Channel.Proxy, Now, byOrganiser: true).IsSuccess);
        Assert.True(night.Register(C, Channel.Proxy, Now, byOrganiser: true).IsSuccess);
        Assert.Equal(3, night.Active.Count());
        Assert.Empty(night.WaitingList);
    }

    [Fact]
    public void A_merge_moves_waiting_list_entries_to_the_account_and_the_accounts_own_entry_wins()
    {
        var night = Night(1, A);
        night.WaitForPlace(B, Channel.OpenLink, Now);
        night.Repoint(B, C);
        Assert.Equal([C], night.WaitingList.Select(r => r.PersonId).ToArray());

        var both = Night(1, A);
        both.WaitForPlace(B, Channel.OpenLink, Now);
        both.WaitForPlace(C, Channel.SignedIn, Now);
        both.Repoint(B, C);
        Assert.Equal([C], both.WaitingList.Select(r => r.PersonId).ToArray());

        var registered = Night(1, C);
        registered.Edit(null, null, null, null, 1);
        registered.WaitForPlace(B, Channel.OpenLink, Now);
        registered.Repoint(B, C);
        Assert.Empty(registered.WaitingList);
        Assert.True(registered.IsRegistered(C));
    }

    [Fact]
    public void Undoing_a_merge_puts_the_waiting_list_entries_back_in_their_places()
    {
        var night = Night(1, A);
        night.WaitForPlace(B, Channel.OpenLink, Now);
        night.WaitForPlace(D, Channel.SignedIn, Now);
        night.WaitForPlace(C, Channel.SignedIn, Now);
        var kept = night.WaitingListOf(B, C);

        night.Repoint(B, C);
        Assert.Equal([D, C], night.WaitingList.Select(r => r.PersonId).ToArray());

        night.RestoreWaitingList(B, C, kept);
        Assert.Equal([B, D, C], night.WaitingList.Select(r => r.PersonId).ToArray());
        Assert.Equal(Channel.OpenLink, night.WaitingList[0].Channel);
    }

    /// <summary>Someone who joined the list after the merge asked for themself: undoing it keeps their place (nothing anyone did is lost).</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Undoing_a_merge_keeps_the_place_of_an_account_that_joined_the_list_since(bool nameWasWaiting)
    {
        // The name was coming, or waiting and then taken off as the account; the account was neither.
        var night = nameWasWaiting ? Night(1, A) : Night(2, A, B);
        if (nameWasWaiting)
        {
            night.WaitForPlace(B, Channel.OpenLink, Now);
        }

        var (coming, waiting) = (night.SnapshotOf(B, C), night.WaitingListOf(B, C));
        night.Repoint(B, C);
        Assert.Null(night.Withdraw(C, Now.AddMinutes(1)));
        if (!nameWasWaiting)
        {
            night.Register(PersonId.New(), Channel.Proxy, Now.AddMinutes(1), byOrganiser: true);
        }

        night.WaitForPlace(D, Channel.SignedIn, Now.AddMinutes(2));
        night.WaitForPlace(C, Channel.SignedIn, Now.AddMinutes(3));

        night.UndoMerge(B, C, coming, waiting);

        Assert.Equal(nameWasWaiting ? [B, D, C] : [D, C], night.WaitingInOrder.Select(r => r.PersonId).ToArray());
        Assert.Equal(Now.AddMinutes(3), night.WaitingList.Single(r => r.PersonId == C).AskedAt);
        Assert.Equal(!nameWasWaiting, night.IsRegistered(B));
        Assert.Equal(night.WaitingList.Count, night.WaitingList.Select(r => r.Sequence).Distinct().Count());
    }

    /// <summary>What the undo gives back wins over a later entry: nobody is coming and waiting, or waiting twice.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Undoing_a_merge_puts_nobody_on_the_list_twice_or_while_coming(bool accountWasWaiting)
    {
        var night = accountWasWaiting ? Night(1, A) : Night(2, A, C);
        if (accountWasWaiting)
        {
            night.WaitForPlace(C, Channel.SignedIn, Now);
        }

        night.WaitForPlace(B, Channel.OpenLink, Now.AddMinutes(1));
        var (coming, waiting) = (night.SnapshotOf(B, C), night.WaitingListOf(B, C));
        night.Repoint(B, C);
        Assert.Null(night.Withdraw(C, Now.AddMinutes(2)));
        night.Register(PersonId.New(), Channel.Proxy, Now.AddMinutes(2), byOrganiser: true);
        night.WaitForPlace(C, Channel.SignedIn, Now.AddMinutes(3));

        night.UndoMerge(B, C, coming, waiting);

        Assert.Equal(accountWasWaiting ? [C, B] : [B], night.WaitingInOrder.Select(r => r.PersonId).ToArray());
        Assert.Equal(!accountWasWaiting, night.IsRegistered(C));
    }

    /// <summary>A name that is coming, merged into an account that is waiting: they are coming, so they are off the list, and the rest keep their order.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_merge_of_a_coming_name_into_a_waiting_account_leaves_them_coming_and_off_the_list(bool cameOnce)
    {
        var night = Night(1, A);
        if (cameOnce)
        {
            // The account came once and withdrew, before it asked to wait.
            Assert.True(night.Register(C, Channel.Proxy, Now, byOrganiser: true).IsSuccess);
            Assert.Null(night.Withdraw(C, Now));
        }

        night.WaitForPlace(B, Channel.SignedIn, Now);
        night.WaitForPlace(C, Channel.SignedIn, Now);
        night.WaitForPlace(D, Channel.SignedIn, Now);
        var (coming, waiting) = (night.SnapshotOf(A, C), night.WaitingListOf(A, C));

        night.Repoint(A, C);
        Assert.True(night.IsRegistered(C));
        Assert.Single(night.Active);
        Assert.Equal([B, D], night.WaitingList.Select(r => r.PersonId).ToArray());

        night.Restore(A, C, coming);
        night.RestoreWaitingList(A, C, waiting);
        Assert.Equal([A], night.Active.Select(r => r.PersonId).ToArray());
        Assert.Equal([B, C, D], night.WaitingList.Select(r => r.PersonId).ToArray());
    }

    /// <summary>Someone left both coming and waiting by an earlier merge: withdrawing takes them off both, and a free place is never given to them twice.</summary>
    [Fact]
    public void Someone_both_coming_and_waiting_withdraws_from_both_and_is_given_no_second_place()
    {
        GameNight Both()
        {
            var night = Night(1, A);
            night.WaitForPlace(B, Channel.SignedIn, Now);
            night.WaitForPlace(D, Channel.SignedIn, Now);
            // As such a night was stored: B's registration is put back beside their entry on the list.
            night.Restore(B, B, [new RegistrationSnapshot(B.Value, Now, Channel.OpenLink, false, null)]);
            return night;
        }

        var leaving = Both();
        Assert.Null(leaving.Withdraw(B, Now));
        Assert.False(leaving.IsRegistered(B));
        Assert.Equal([D], leaving.WaitingList.Select(r => r.PersonId).ToArray());

        var staying = Both();
        staying.Edit(null, null, null, null, 0);
        Assert.Equal([D], staying.GiveFreePlaces(Now));
        Assert.Empty(staying.WaitingList);
        Assert.Equal(3, staying.Active.Count());
    }
}
