using GameKnights.Library.Contracts;

namespace GameKnights.Tests.Unit.Games;

/// <summary>
/// A member's want-to-play view shows a BGG username, and its profile link, only when it is the member's own.
/// A collection that came with a claimed anonymised name never shows that person's username. Fake usernames only.
/// </summary>
public class WantToPlayUsernameTests
{
    private static MyWantToPlayView View(string? username) => new(username, ["Azul"], "Done", null, null);

    [Fact]
    public void The_members_own_username_and_link_are_shown()
    {
        var shown = View("fake-user-1").ShownTo("FAKE-USER-1");

        Assert.Equal("fake-user-1", shown.BggUsername);
        Assert.NotNull(shown.BggListUrl);
    }

    [Fact]
    public void A_username_that_is_not_the_members_own_is_hidden_with_its_link()
    {
        var shown = View("fake-user-2").ShownTo(null);

        Assert.Null(shown.BggUsername);
        Assert.Null(shown.BggListUrl);
        Assert.Equal(["Azul"], shown.Games);
    }

    [Fact]
    public void Just_after_saving_it_the_members_own_username_is_shown_as_waiting_to_be_read()
    {
        var shown = MyWantToPlayView.From(null, []).ShownTo(" fake-user-5 ");

        Assert.Equal(("fake-user-5", "Queued"), (shown.BggUsername, shown.SyncState));
        Assert.Null(MyWantToPlayView.From(null, []).ShownTo(null).BggUsername);
    }

    [Fact]
    public void Just_after_changing_it_the_new_username_is_waiting_to_be_read_and_the_old_ones_games_are_gone()
    {
        var shown = new MyWantToPlayView("fake-user-3", ["Azul"], "Failed", DateTimeOffset.UnixEpoch, "Why it failed").ShownTo("fake-user-4");

        Assert.Equal(("fake-user-4", "Queued"), (shown.BggUsername, shown.SyncState));
        Assert.Empty(shown.Games!);
        Assert.Null(MyWantToPlayView.From(null, null).ShownTo("fake-user-4").Games); // Not asked for, so still left out.
        Assert.Null(shown.LastSyncedAt);
        Assert.Null(shown.Problem);
    }
}
