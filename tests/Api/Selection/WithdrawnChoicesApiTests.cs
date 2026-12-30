using System.Net;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Mcp;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Mcp;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.Selection;

/// <summary>
/// FR-022 (#113, acceptance 7a): withdrawing from a night, by any route, removes that person's choices for that night and
/// nothing they are remembered by; a host an organiser took off the night has no choices standing in until they come back.
/// </summary>
public sealed class WithdrawnChoicesApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int _days = 600;

    private string NightPage(GameNightId night) => $"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{night.Value}";

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private async Task PhaseAsync(GameNightId night, string phase, string action) =>
        await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/{phase}/{action}", new { }).Ok();

    private Task<HostCallView> OfferAsync(GameNightId night, PersonId host, string name, bool preferred = false) =>
        app.Organiser.Post($"/api/game-nights/{night.Value}/nominations/for/{host.Value}",
            new { notOnBgg = new { name, minPlayers = 2, maxPlayers = 4, playingTimeMinutes = 60 }, preferred }).Ok<HostCallView>();

    /// <summary>A night with voting open and three games offered by a new name-only host.</summary>
    private async Task<(GameNightId Night, PersonId Host, Guid[] Games)> NightAsync()
    {
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(Interlocked.Increment(ref _days)), new TimeOnly(19, 0), null, "Leaving", null, null), app.Alex, Ct)).Value!.Id);
        await app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        var host = await NamedAsync("Host");
        await OfferAsync(night, host, $"One {night.Value:N}");
        await OfferAsync(night, host, $"Two {night.Value:N}", preferred: true);
        var games = (await OfferAsync(night, host, $"Three {night.Value:N}")).Mine.Select(m => m.Game.Id).ToArray();
        await PhaseAsync(night, "HostCall", "close");
        return (night, host, games);
    }

    private Task<PersonId> NamedAsync(string name) =>
        UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"{name} {Guid.NewGuid():N}"[..14], null, Channel.OpenLink, Ct)).Value!.Id);

    private async Task SetComingAsync(GameNightId night, PersonId person, bool registered) =>
        await app.Organiser.Put($"/api/game-nights/{night.Value}/registrations/{person.Value}", new { registered }).Ok();

    private async Task<int> RankedAsync(GameNightId night, Guid game) =>
        (await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetRankedCountsAsync(night, Ct))).Single(c => c.GameId == game).Count;

    private static void AssertNoChoices(BallotView ballot)
    {
        Assert.Empty(ballot.Ranks);
        Assert.Empty(ballot.Ok);
        Assert.Empty(ballot.No);
        Assert.Empty(ballot.Teach ?? new Dictionary<Guid, string>());
        Assert.False(ballot.AnyGame);
        Assert.False(ballot.IsDefault);
        Assert.Null(ballot.UpdatedAt);
    }

    /// <summary>Ranks, an OK, a "Not for me" and a teach answer go by every route; coming back while voting is open starts again.</summary>
    [Theory]
    [InlineData("api")]
    [InlineData("link")]
    [InlineData("assistant")]
    [InlineData("organiser on the Night page")]
    [InlineData("organiser on the registrations")]
    [Covers("DELETE", "/api/me/nights/{id:guid}/registration")]
    [Covers("DELETE", "/api/n/{link}/nights/{nightId:guid}/registrations/{personId:guid}")]
    [Covers("PUT", "/api/game-nights/{id:guid}/registrations/{personId:guid}")]
    public async Task Withdrawing_by_any_route_removes_the_persons_choices_for_that_night(string route)
    {
        var (night, _, games) = await NightAsync();
        var mine = $"/api/me/nights/{night.Value}";
        await app.Member.Put($"{mine}/registration", new { }).Ok();
        await app.Member.Put($"{mine}/ballot", new BallotInput([Guid.Empty, games[0]], [games[1]], [games[2]], new Dictionary<Guid, string> { [games[0]] = "NeedsTeach" })).Ok();
        Assert.Equal(1, await RankedAsync(night, games[2]));
        Assert.Equal(2, await RankedAsync(night, games[0]));

        await (route switch
        {
            "api" => app.Member.Delete($"{mine}/registration").Ok(),
            "link" => app.Member.Delete($"{NightPage(night)}/registrations/{app.Dana.Value}").Ok(),
            "assistant" => NightTools.WithdrawFromNight(ToolApi.For(app.Member), night.Value, Ct),
            "organiser on the Night page" => app.Organiser.Delete($"{NightPage(night)}/registrations/{app.Dana.Value}").Ok(),
            _ => SetComingAsync(night, app.Dana, false),
        });

        AssertNoChoices(await app.Member.Get($"{mine}/ballot").Ok<BallotView>());
        Assert.Equal(1, await RankedAsync(night, games[0]));

        // Coming back while voting is open: they choose again. What the app remembers for later nights is unchanged, and only offered.
        await app.Member.Put($"{mine}/registration", new { }).Ok();
        var back = await app.Member.Get($"{mine}/ballot?includeRemembered=true").Ok<BallotView>();
        AssertNoChoices(back);
        Assert.Equal([games[1]], back.RememberedOk);
        Assert.Equal([games[2]], back.RememberedNo);
        Assert.Equal(1, await RankedAsync(night, games[0]));
        var card = (await ToolApi.For(app.Member).GetDemocracyNightAsync(night.Value, ct: Ct)).Value!.Participants.Single(p => p.Id == app.Dana.Value);
        Assert.All(card.Ranks, Assert.Null);
        Assert.Empty(card.OkGames);

        await app.Member.Put($"{mine}/ballot", new BallotInput([games[1]], [], [])).Ok();
        Assert.Equal([games[1]], (await app.Member.Get($"{mine}/ballot").Ok<BallotView>()).Ranks);
    }

    /// <summary>Any game goes with its "Not for me" marks; the audit trail says the choices went.</summary>
    [Fact]
    public async Task Withdrawing_removes_any_game_and_the_games_marked_not_for_me()
    {
        var (night, _, games) = await NightAsync();
        var name = await NamedAsync("Any");
        await SetComingAsync(night, name, true);
        var browser = await app.AttendeeAsAsync(name);
        await browser.Put($"{NightPage(night)}/ballots/{name.Value}", new BallotInput([], [], [games[0]], AnyGame: true)).Ok();

        await browser.Delete($"{NightPage(night)}/registrations/{name.Value}").Ok();
        await SetComingAsync(night, name, true);

        AssertNoChoices(await browser.Get($"{NightPage(night)}/ballots/{name.Value}").Ok<BallotView>());
        var audit = (await ToolApi.For(app.Organiser).GetAuditLogAsync(new AuditQuery(NightId: night.Value, PersonId: name.Value, Kind: "VotesChanged"), Ct)).Value!;
        Assert.Equal(["The app", "Someone on the club link"], audit.Entries.Select(e => e.Actor).ToArray());
    }

    [Fact]
    public async Task Someone_who_comes_back_after_voting_closed_has_no_choices()
    {
        var (night, _, games) = await NightAsync();
        var mine = $"/api/me/nights/{night.Value}";
        await app.Member.Put($"{mine}/registration", new { }).Ok();
        await app.Member.Put($"{mine}/ballot", new BallotInput([games[0]], [], [])).Ok();
        await PhaseAsync(night, "Voting", "close");

        await app.Member.Delete($"{mine}/registration").Ok();
        await app.Member.Put($"{mine}/registration", new { }).Ok();

        AssertNoChoices(await app.Member.Get($"{mine}/ballot").Ok<BallotView>());
        await app.Member.Put($"{mine}/ballot", new BallotInput([games[0]], [], [])).Refused(HttpStatusCode.Conflict, "voting-closed");
        var control = await app.Organiser.Get($"/api/night-control?night={night.Value}").Ok();
        // The host's own games count as theirs; the person who came back has none.
        Assert.Contains("1 of 2 have picked", control.GetRawText(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A host an organiser takes off the night: their games stay offered, but stand in for nobody, score nothing and so don't
    /// run; when they come back their games stand in again (FR-020), even where they had chosen for themselves before.
    /// </summary>
    [Theory]
    [InlineData("Borda", false)]
    [InlineData("Stv", false)]
    [InlineData("Borda", true)]
    [Covers("POST", "/api/game-nights/{id:guid}/seating/build")]
    public async Task A_withdrawn_hosts_games_stay_offered_and_stand_in_for_nobody_until_they_come_back(string strategy, bool hadChosen)
    {
        var (night, host, games) = await NightAsync();
        var url = $"/api/game-nights/{night.Value}";
        var picker = await NamedAsync("Picker");
        await SetComingAsync(night, picker, true);
        if (hadChosen)
        {
            await app.Organiser.Put($"{url}/ballots/{host.Value}", new BallotInput([games[2]], [], [])).Ok();
        }

        await SetComingAsync(night, host, false);

        var selection = await UseAsync(async sp => (
            Offered: await sp.GetRequiredService<ISelectionQueries>().GetRankedCountsAsync(night, Ct),
            Chosen: await sp.GetRequiredService<ISelectionQueries>().GetPeopleWhoHaveChosenAsync(night, Ct),
            Ballots: await sp.GetRequiredService<ISelectionQueries>().GetBallotsAsync(night, Ct),
            Theirs: await sp.GetRequiredService<ISelectionQueries>().GetBallotAsync(night, host, Ct)));
        Assert.Equal(3, selection.Offered.Count);
        Assert.All(selection.Offered, o => Assert.Equal(0, o.Count));
        Assert.Empty(selection.Chosen);
        Assert.Empty(selection.Ballots);
        Assert.Null(selection.Theirs);
        var page = await app.Organiser.Get(NightPage(night)).Ok<OpenLinkView>();
        Assert.Equal(3, page.OfferedGames!.Count);
        Assert.All(page.OfferedGames, g => Assert.Empty(g.PickedBy ?? []));
        Assert.Contains("0 of 1 have picked", (await app.Organiser.Get($"/api/night-control?night={night.Value}").Ok()).GetRawText(), StringComparison.Ordinal);

        var voters = await app.Organiser.Get($"{url}/seating/voters").Ok<BuildTablesView>();
        Assert.All(voters.Games, g => Assert.Equal((0m, 0), (g.Points, g.First.Count + g.Second.Count + g.Third.Count + g.Ok.Count)));
        Assert.Empty((await app.Organiser.Post($"{url}/seating/build", new { strategy }).Ok<SeatingView>()).Tables);

        await SetComingAsync(night, host, true);

        var back = await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetBallotAsync(night, host, Ct));
        Assert.True(back!.IsDefault);
        Assert.Equal([games[1], games[0], games[2]], back.Ranks.Select(g => g.Value).ToArray());
        Assert.All((await app.Organiser.Get($"{url}/seating/voters").Ok<BuildTablesView>()).Games, g => Assert.NotEqual(0m, g.Points));
    }

    /// <summary>Tables already published keep everyone's seat: a later withdrawal takes the choices, not the seat.</summary>
    [Fact]
    public async Task Withdrawing_after_the_tables_are_published_leaves_the_published_seats()
    {
        var (night, host, games) = await NightAsync();
        var url = $"/api/game-nights/{night.Value}";
        var picker = await NamedAsync("Seated");
        await SetComingAsync(night, picker, true);
        await app.Organiser.Put($"{url}/ballots/{picker.Value}", new BallotInput([games[0]], [], [])).Ok();
        await app.Organiser.Post($"{url}/seating/build", new { strategy = "Borda" }).Ok();
        await app.Organiser.Post($"{url}/seating/publish", new { }).Ok();
        async Task<string[]> SeatsAsync() => [.. (await UseAsync(sp => sp.GetRequiredService<ISeatingQueries>().GetPublishedAsync(night, Ct)))!
            .Select(t => $"{t.TableNo} {t.GameId.Value} {string.Join(",", t.Seats.Select(s => s.Value))}")];
        var before = await SeatsAsync();
        Assert.Contains(picker.Value.ToString(), string.Join(" ", before), StringComparison.Ordinal);

        await SetComingAsync(night, picker, false);
        await SetComingAsync(night, host, false);

        Assert.Equal(before, await SeatsAsync());
        Assert.Empty(await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetBallotsAsync(night, Ct)));
    }

    /// <summary>In the moment before the withdrawal reaches Selection, the choices already count for nothing.</summary>
    [Fact]
    public async Task The_choices_stop_counting_as_soon_as_the_person_has_withdrawn()
    {
        var (night, _, games) = await NightAsync();
        await SetComingAsync(night, app.Dana, true);
        await app.Organiser.Put($"/api/game-nights/{night.Value}/ballots/{app.Dana.Value}", new BallotInput([games[0]], [], [])).Ok();

        // Straight through the use case: nothing has delivered the outbox yet.
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().WithdrawAsync(night, app.Dana, app.Dana, Channel.SignedIn, Ct))).IsSuccess);

        Assert.Equal(1, await RankedAsync(night, games[0]));
        Assert.Null(await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetBallotAsync(night, app.Dana, Ct)));
    }

    private Task<int> DeliverAsync() => app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);

    /// <summary>Straight through the use cases: nothing has delivered the withdrawal to Selection yet.</summary>
    private async Task WithdrawAsync(GameNightId night, PersonId person) =>
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().WithdrawAsync(night, person, app.Alex, Channel.Proxy, Ct))).IsSuccess);

    private async Task ReturnAsync(GameNightId night, PersonId person) =>
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().RegisterAsync(night, person, app.Alex, Channel.Proxy, Ct))).IsSuccess);

    private Task<BallotDto> PickAsync(GameNightId night, PersonId person, Guid[] picks, Guid[]? ok = null, Guid[]? no = null, bool needsTeach = false) => UseAsync(async sp =>
        (await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night, person, [.. picks.Select(g => new GameId(g))], [.. (ok ?? []).Select(g => new GameId(g))],
            [.. (no ?? []).Select(g => new GameId(g))], person, Channel.SignedIn, Ct, needsTeach ? new Dictionary<GameId, TeachAnswer> { [new GameId(picks[0])] = TeachAnswer.NeedsTeach } : null)).Value!);

    private Task<BallotDto?> BallotAsync(GameNightId night, PersonId person) =>
        UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetBallotAsync(night, person, Ct));

    /// <summary>
    /// FR-022: withdrawn and back before the withdrawal has reached Selection. The old choices are already gone, a tap starts
    /// from nothing, and the withdrawal arriving after it takes nothing of the new ones.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Coming_back_before_the_withdrawal_arrives_starts_again_and_keeps_the_new_choices(bool arrivesBeforeTheTap)
    {
        var (night, _, games) = await NightAsync();
        await SetComingAsync(night, app.Dana, true);
        await PickAsync(night, app.Dana, [games[0]], [games[1]], [games[2]], needsTeach: true);
        await DeliverAsync();

        await WithdrawAsync(night, app.Dana);
        await ReturnAsync(night, app.Dana);

        Assert.Null(await BallotAsync(night, app.Dana));
        Assert.Equal(1, await RankedAsync(night, games[0]));
        var remembered = await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetRememberedMarksAsync(night, app.Dana, Ct));
        Assert.Equal([games[1]], remembered.Ok.Select(g => g.Value).ToArray());

        if (arrivesBeforeTheTap)
        {
            await DeliverAsync();
        }

        // The answer kept when none is sent is the ballot's own: the old one's has gone with it.
        var cast = await PickAsync(night, app.Dana, [games[0], games[1]]);
        Assert.Empty(cast.Teach!);
        await DeliverAsync();

        var kept = await BallotAsync(night, app.Dana);
        Assert.Equal([games[0], games[1]], kept!.Ranks.Select(g => g.Value).ToArray());
        Assert.Empty(kept.Ok);
        Assert.Empty(kept.No);
        Assert.Empty(kept.Teach!);
        var audit = (await ToolApi.For(app.Organiser).GetAuditLogAsync(new AuditQuery(NightId: night.Value, PersonId: app.Dana.Value, Kind: "VotesChanged"), Ct)).Value!;
        Assert.Equal(1, audit.Entries.Count(e => e.Actor == "The app"));
        Assert.Equal(3, audit.Entries.Count);
    }

    /// <summary>The withdrawal is being handled at the moment the person, back again, picks: their new choices stay.</summary>
    [Fact]
    public async Task Choices_made_while_the_withdrawal_is_being_handled_are_kept()
    {
        var (night, _, games) = await NightAsync();
        await SetComingAsync(night, app.Dana, true);
        await PickAsync(night, app.Dana, [games[0]]);
        await DeliverAsync();
        var withdrawn = new RegistrationChanged(night, app.Dana, false, app.Dana, Channel.SignedIn) { OccurredAt = DateTimeOffset.UtcNow };

        await UseAsync(async sp =>
        {
            // The handler's own scope has read the old choices when the new ones are saved.
            Assert.NotNull(await sp.GetRequiredService<ISelectionQueries>().GetBallotAsync(night, app.Dana, Ct));
            await PickAsync(night, app.Dana, [games[2]]);
            await sp.GetServices<IDomainEventHandler<RegistrationChanged>>().OfType<GameKnights.Selection.Application.RemoveChoicesOnWithdrawal>().Single().HandleAsync(withdrawn, Ct);
            return true;
        });

        var kept = await BallotAsync(night, app.Dana);
        Assert.NotNull(kept);
        Assert.Equal([games[2]], kept.Ranks.Select(g => g.Value).ToArray());
    }

    [Fact]
    public async Task A_host_back_before_their_withdrawal_arrives_has_their_own_games_standing_in()
    {
        var (night, host, games) = await NightAsync();
        await app.Organiser.Put($"/api/game-nights/{night.Value}/ballots/{host.Value}", new BallotInput([games[2]], [], [])).Ok();
        await WithdrawAsync(night, host);
        await ReturnAsync(night, host);

        var ballot = await BallotAsync(night, host);
        Assert.True(ballot!.IsDefault);
        Assert.Equal([games[1], games[0], games[2]], ballot.Ranks.Select(g => g.Value).ToArray());
    }

    /// <summary>A name that withdrew and is then claimed: the choices that went with the withdrawal don't become the account's.</summary>
    [Fact]
    public async Task Choices_that_went_with_a_withdrawal_do_not_come_back_through_a_merge()
    {
        var (night, _, games) = await NightAsync();
        var name = await NamedAsync("Gone");
        await SetComingAsync(night, name, true);
        await SetComingAsync(night, app.Dana, true);
        await app.Organiser.Put($"/api/game-nights/{night.Value}/ballots/{name.Value}", new BallotInput([games[0]], [], [])).Ok();
        await WithdrawAsync(night, name);

        await app.Organiser.Post($"/api/people/{name.Value}/merge", new { accountId = app.Dana.Value }).Ok();
        await DeliverAsync();

        Assert.Null(await BallotAsync(night, app.Dana));
        Assert.Null(await BallotAsync(night, name));
    }
}