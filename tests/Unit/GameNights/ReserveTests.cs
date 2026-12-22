using GameKnights.GameNights.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>
/// The Reserves List (#113, User Story 4; data-model.md GameNightReserve.NightId, GameNightReserve.PersonId,
/// GameNightReserve.JoinedAt): only a full night with a limit (Capacity) takes reserves; the first reserve gets the next
/// place at once; lowering the limit keeps everyone in; an organiser's sign-up is never refused.
/// </summary>
public class ReserveTests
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
    public void A_full_night_takes_reserves_in_order_and_refuses_the_rest()
    {
        var night = Night(2, A, B);
        Assert.Equal("night-full", night.Register(C, Channel.SignedIn, Now, false).Refusal!.Code);

        Assert.True(night.JoinReserves(C, Channel.SignedIn, Now).IsSuccess);
        Assert.True(night.JoinReserves(D, Channel.SignedIn, Now).IsSuccess);
        Assert.Equal([C, D], night.Reserves.Select(r => r.PersonId).ToArray());

        Assert.Equal("already-reserve", night.JoinReserves(C, Channel.SignedIn, Now).Refusal!.Code);
        Assert.Equal("already-registered", night.JoinReserves(A, Channel.SignedIn, Now).Refusal!.Code);
    }

    /// <summary>FR-008: after voting closes a freed place is kept for the reserves until the list is empty.</summary>
    [Fact]
    public void While_anyone_is_on_the_list_a_free_place_is_kept_for_the_reserves()
    {
        var night = Night(2, A, B);
        Assert.True(night.JoinReserves(C, Channel.SignedIn, Now).IsSuccess);
        Assert.Null(night.Withdraw(A, Now)); // voting closed: nobody moved up (no PromoteReserves)
        Assert.False(night.IsFull);

        // Someone who isn't a reserve is refused the free place, and may join the list instead.
        Assert.Equal("night-full", night.Register(D, Channel.SignedIn, Now, byOrganiser: false).Refusal!.Code);
        Assert.True(night.JoinReserves(D, Channel.SignedIn, Now).IsSuccess);

        // A reserve can't sign themself up for it either: only an organiser signs a reserve up then.
        Assert.Equal("night-full", night.Register(C, Channel.SignedIn, Now, byOrganiser: false).Refusal!.Code);
        Assert.Equal([C, D], night.Reserves.Select(r => r.PersonId).ToArray());
        Assert.True(night.Register(C, Channel.Proxy, Now, byOrganiser: true).IsSuccess);
        Assert.Equal([D], night.Reserves.Select(r => r.PersonId).ToArray());
    }

    /// <summary>FR-008: reserve #2 can't jump #1 by signing themself up for a kept place.</summary>
    [Fact]
    public void The_second_reserve_is_refused_a_kept_place_ahead_of_the_first()
    {
        var night = Night(2, A, B);
        Assert.True(night.JoinReserves(C, Channel.SignedIn, Now).IsSuccess);
        Assert.True(night.JoinReserves(D, Channel.SignedIn, Now).IsSuccess);
        Assert.Null(night.Withdraw(A, Now)); // voting closed: the place is kept

        Assert.Equal("night-full", night.Register(D, Channel.SignedIn, Now, byOrganiser: false).Refusal!.Code);
        Assert.Equal([C, D], night.Reserves.Select(r => r.PersonId).ToArray());

        // While voting is open, the first reserve moves up in order.
        Assert.Equal([C], night.PromoteReserves(Now));
        Assert.Equal([D], night.Reserves.Select(r => r.PersonId).ToArray());
    }

    [Fact]
    public void An_organiser_signs_up_anyone_ahead_of_the_reserves()
    {
        var night = Night(2, A, B);
        Assert.True(night.JoinReserves(C, Channel.SignedIn, Now).IsSuccess);
        Assert.Null(night.Withdraw(A, Now));

        Assert.True(night.Register(D, Channel.Proxy, Now, byOrganiser: true).IsSuccess);
        Assert.Equal([C], night.Reserves.Select(r => r.PersonId).ToArray());
    }

    [Fact]
    public void Once_the_list_is_empty_anyone_may_take_a_free_place()
    {
        var night = Night(2, A, B);
        Assert.True(night.JoinReserves(C, Channel.SignedIn, Now).IsSuccess);
        Assert.Null(night.Withdraw(A, Now));
        Assert.Null(night.Withdraw(C, Now)); // the only reserve leaves

        Assert.True(night.Register(D, Channel.SignedIn, Now, byOrganiser: false).IsSuccess);
        Assert.Equal("not-full", Night(3, A).JoinReserves(D, Channel.SignedIn, Now).Refusal!.Code);
    }

    [Fact]
    public void A_night_with_room_or_no_limit_or_not_open_takes_no_reserves()
    {
        Assert.Equal("not-full", Night(3, A, B).JoinReserves(C, Channel.SignedIn, Now).Refusal!.Code);
        Assert.Equal("not-full", Night(null, A, B).JoinReserves(C, Channel.SignedIn, Now).Refusal!.Code);
        var cancelled = Night(2, A, B);
        cancelled.Cancel();
        Assert.Equal("night-not-open", cancelled.JoinReserves(C, Channel.SignedIn, Now).Refusal!.Code);
    }

    [Fact]
    public void Withdrawing_gives_the_first_reserve_the_place_at_once_and_keeps_the_rest_in_order()
    {
        var night = Night(2, A, B);
        night.JoinReserves(C, Channel.SignedIn, Now);
        night.JoinReserves(D, Channel.SignedIn, Now);

        Assert.Null(night.Withdraw(A, Now));
        Assert.Equal([C], night.PromoteReserves(Now));
        Assert.True(night.IsRegistered(C));
        Assert.Equal([D], night.Reserves.Select(r => r.PersonId).ToArray());
        Assert.Empty(night.PromoteReserves(Now));
    }

    [Fact]
    public void A_reserve_who_withdraws_leaves_the_list_and_the_order_of_the_rest_is_kept()
    {
        var night = Night(1, A);
        night.JoinReserves(B, Channel.SignedIn, Now);
        night.JoinReserves(C, Channel.SignedIn, Now);
        night.JoinReserves(D, Channel.SignedIn, Now);

        Assert.Null(night.Withdraw(C, Now));
        Assert.Equal([B, D], night.Reserves.Select(r => r.PersonId).ToArray());
        Assert.False(night.IsRegistered(C));
        Assert.True(night.LeaveReserves(B));
        Assert.False(night.LeaveReserves(B));
        Assert.Equal([D], night.Reserves.Select(r => r.PersonId).ToArray());
    }

    [Fact]
    public void Raising_or_clearing_the_limit_promotes_reserves_and_lowering_it_keeps_everyone()
    {
        var night = Night(1, A);
        night.JoinReserves(B, Channel.SignedIn, Now);
        night.JoinReserves(C, Channel.SignedIn, Now);
        night.JoinReserves(D, Channel.SignedIn, Now);

        night.Edit(null, null, null, null, 2);
        Assert.Equal([B], night.PromoteReserves(Now));

        night.Edit(null, null, null, null, 0); // no limit
        Assert.Equal([C, D], night.PromoteReserves(Now));
        Assert.Empty(night.Reserves);

        night.Edit(null, null, null, null, 1);
        Assert.Equal(4, night.Active.Count());
        Assert.Empty(night.PromoteReserves(Now));
    }

    [Fact]
    public void An_organiser_signs_anyone_up_past_the_limit_and_off_the_reserves()
    {
        var night = Night(1, A);
        night.JoinReserves(B, Channel.SignedIn, Now);

        Assert.True(night.Register(B, Channel.Proxy, Now, byOrganiser: true).IsSuccess);
        Assert.True(night.Register(C, Channel.Proxy, Now, byOrganiser: true).IsSuccess);
        Assert.Equal(3, night.Active.Count());
        Assert.Empty(night.Reserves);
    }

    [Fact]
    public void A_merge_moves_reserve_entries_to_the_account_and_the_accounts_own_entry_wins()
    {
        var night = Night(1, A);
        night.JoinReserves(B, Channel.OpenLink, Now);
        night.Repoint(B, C);
        Assert.Equal([C], night.Reserves.Select(r => r.PersonId).ToArray());

        var both = Night(1, A);
        both.JoinReserves(B, Channel.OpenLink, Now);
        both.JoinReserves(C, Channel.SignedIn, Now);
        both.Repoint(B, C);
        Assert.Equal([C], both.Reserves.Select(r => r.PersonId).ToArray());

        var registered = Night(1, C);
        registered.Edit(null, null, null, null, 1);
        registered.JoinReserves(B, Channel.OpenLink, Now);
        registered.Repoint(B, C);
        Assert.Empty(registered.Reserves);
        Assert.True(registered.IsRegistered(C));
    }

    [Fact]
    public void Undoing_a_merge_puts_the_reserve_entries_back_in_their_places()
    {
        var night = Night(1, A);
        night.JoinReserves(B, Channel.OpenLink, Now);
        night.JoinReserves(D, Channel.SignedIn, Now);
        night.JoinReserves(C, Channel.SignedIn, Now);
        var kept = night.ReservesOf(B, C);

        night.Repoint(B, C);
        Assert.Equal([D, C], night.Reserves.Select(r => r.PersonId).ToArray());

        night.RestoreReserves(B, C, kept);
        Assert.Equal([B, D, C], night.Reserves.Select(r => r.PersonId).ToArray());
        Assert.Equal(Channel.OpenLink, night.Reserves[0].Channel);
    }
}