using System.Net;
using GameKnights.GameNights.Contracts;
using GameKnights.Notifications.Data;
using GameKnights.Notifications.Domain;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api;

/// <summary>
/// #113, FR-008, User Story 4: free places go to the people waiting, in order, while the host call or voting is open, and at
/// once when either opens, reopens or a skipped date is put back. At any other time, and on a cancelled night, nobody moves up.
/// </summary>
public sealed class FreePlacesApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int _days = 500;

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private Task<int> DeliverAsync() => app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);

    private Task<PersonId> NameAsync() => UseAsync(async sp =>
        (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Fre{Guid.NewGuid():N}"[..12], null, Channel.OpenLink, Ct)).Value!.Id);

    private async Task RegisterAsync(GameNightId night, PersonId person) =>
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().RegisterAsync(night, person, app.Alex, Channel.Proxy, Ct))).IsSuccess);

    private async Task WaitAsync(GameNightId night, PersonId person) =>
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IRegister>().WaitForPlaceAsync(night, person, app.Alex, Channel.Proxy, Ct))).IsSuccess);

    private Task<PersonId[]> ComingAsync(GameNightId night) => UseAsync(async sp =>
        (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, Ct)).Select(r => r.PersonId).ToArray());

    private Task<PersonId[]> WaitingAsync(GameNightId night) => UseAsync(async sp =>
        (await sp.GetRequiredService<IGameNightQueries>().GetWaitingListAsync(night, Ct)).Select(r => r.PersonId).ToArray());

    private async Task<string> StateAsync(GameNightId night, string kind) => await UseAsync(async sp =>
        (await sp.GetRequiredService<ISelectionQueries>().GetPhasesAsync(night, Ct)).Single(p => p.Kind == kind).State.ToString());

    private async Task PhaseAsync(GameNightId night, string kind, string action) =>
        await app.Organiser.Post($"/api/game-nights/{night.Value}/phases/{kind}/{action}", action == "extend" ? new { until = (DateTimeOffset?)DateTimeOffset.UtcNow.AddDays(1) } : new { until = (DateTimeOffset?)null }).Ok();

    /// <summary>A full night of its own with its host call open: these people coming, then two people waiting.</summary>
    private async Task<(GameNightId Night, PersonId First, PersonId Second)> FullNightAsync(params PersonId[] coming)
    {
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(Interlocked.Increment(ref _days)), new TimeOnly(19, 0), null, "Free places", null, coming.Length), app.Alex, Ct)).Value!.Id);
        await DeliverAsync();
        Assert.Equal(("Open", "Pending"), (await StateAsync(night, "HostCall"), await StateAsync(night, "Voting")));
        foreach (var person in coming)
        {
            await RegisterAsync(night, person);
        }

        var (first, second) = (await NameAsync(), await NameAsync());
        await WaitAsync(night, first);
        await WaitAsync(night, second);
        return (night, first, second);
    }

    [Theory]
    [InlineData("a withdrawal")]
    [InlineData("the limit raised")]
    [InlineData("the limit removed")]
    [InlineData("a merge")]
    public async Task While_the_host_call_is_open_the_first_people_waiting_get_the_places_that_come_free(string how)
    {
        var (name, other) = (await NameAsync(), await NameAsync());
        var kim = how == "a merge" ? new PersonId((await app.NewAccountAsync($"kim{Guid.NewGuid():N}@example.test", "Kim Free")).Id) : other;
        var (night, first, second) = await FullNightAsync(name, kim);

        using var changed = how switch
        {
            "a withdrawal" => await app.Organiser.Delete($"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{night.Value}/registrations/{name.Value}"),
            "the limit raised" => await app.Organiser.Put($"/api/game-nights/{night.Value}/settings", new { capacity = 3 }),
            "the limit removed" => await app.Organiser.Put($"/api/game-nights/{night.Value}/settings", new { capacity = 0 }),
            _ => await app.Organiser.Post($"/api/people/{name.Value}/merge", new { accountId = kim.Value }),
        };
        Assert.True(changed.IsSuccessStatusCode, await changed.Content.ReadAsStringAsync(Ct));

        Assert.Contains(first, await ComingAsync(night));
        Assert.Equal(how == "the limit removed" ? [] : new[] { second }, await WaitingAsync(night));
    }

    /// <summary>Two places come free while nothing is open and are kept; a phase opens, and the first two waiting get them in order.</summary>
    [Theory]
    [InlineData("the host call opened by hand")]
    [InlineData("the host call opened on its schedule")]
    [InlineData("the host call closed, which opens voting")]
    [InlineData("the host call reopened")]
    [InlineData("the host call given more time after it closed")]
    [InlineData("voting reopened")]
    [InlineData("voting given more time after it closed")]
    public async Task When_a_phase_opens_the_places_that_were_kept_are_given_at_once_in_order(string how)
    {
        var (a, b) = (await NameAsync(), await NameAsync());
        var (night, first, second) = await FullNightAsync(a, b);
        var third = await NameAsync();
        await WaitAsync(night, third);
        if (how is "the host call opened by hand" or "the host call opened on its schedule" or "the host call closed, which opens voting")
        {
            await app.HostCallOpensAsync(night, DateTimeOffset.UtcNow.AddDays(1));
        }
        else
        {
            await PhaseAsync(night, "HostCall", "close");
            await PhaseAsync(night, "Voting", "close");
        }

        foreach (var leaving in new[] { a, b })
        {
            await app.Organiser.Delete($"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{night.Value}/registrations/{leaving.Value}").Ok();
        }

        Assert.Empty(await ComingAsync(night));
        Assert.Equal([first, second, third], await WaitingAsync(night));

        switch (how)
        {
            case "the host call opened by hand":
                await PhaseAsync(night, "HostCall", "open");
                break;
            case "the host call opened on its schedule":
                await app.HostCallOpensAsync(night, DateTimeOffset.UtcNow.AddMinutes(-1));
                await UseAsync(sp => sp.GetRequiredService<IAdvanceDuePhases>().AdvanceAsync(Ct));
                await DeliverAsync();
                break;
            case "the host call closed, which opens voting":
                await PhaseAsync(night, "HostCall", "close");
                break;
            case "the host call reopened":
                await PhaseAsync(night, "HostCall", "reopen");
                break;
            case "the host call given more time after it closed":
                await PhaseAsync(night, "HostCall", "extend");
                break;
            case "voting reopened":
                await PhaseAsync(night, "Voting", "reopen");
                break;
            default:
                await PhaseAsync(night, "Voting", "extend");
                break;
        }

        Assert.Equal(new[] { first, second }.ToHashSet(), (await ComingAsync(night)).ToHashSet());
        Assert.Equal([third], await WaitingAsync(night));
    }

    [Fact]
    public async Task On_a_cancelled_night_nobody_moves_up_when_a_phase_reopens()
    {
        var leaving = await NameAsync();
        var (night, first, second) = await FullNightAsync(leaving);
        await PhaseAsync(night, "HostCall", "close");
        await PhaseAsync(night, "Voting", "close");
        await app.Organiser.Delete($"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{night.Value}/registrations/{leaving.Value}").Ok();
        Assert.True((await UseAsync(sp => sp.GetRequiredService<IScheduleNights>().CancelAsync(night, app.Alex, Ct))).IsSuccess);

        await PhaseAsync(night, "HostCall", "reopen");

        Assert.Empty(await ComingAsync(night));
        Assert.Equal([first, second], await WaitingAsync(night));
    }

    /// <summary>A date skipped while nothing was open, whose host call has opened since: put back, its free place is given at once.</summary>
    [Fact]
    [Covers("DELETE", "/api/series/{id:guid}/skipped/{date}")]
    public async Task A_skipped_date_put_back_while_games_are_being_offered_gives_its_free_place()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(21);
        var series = await app.Organiser.Post("/api/series", new SeriesRequest(
            "Skipped free place", date.DayOfWeek, 1, new TimeOnly(19, 0), new TimeOnly(23, 0), null, 1, date, null, null)).Ok<GameNightSeriesDto>();
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct)).Single(n => n.Date == date && n.Name == "Skipped free place").Id);
        var (leaving, first, second) = (await NameAsync(), await NameAsync(), await NameAsync());
        await RegisterAsync(night, leaving);
        await WaitAsync(night, first);
        await WaitAsync(night, second);
        await app.HostCallOpensAsync(night, DateTimeOffset.UtcNow.AddDays(1));
        await app.Organiser.Delete($"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{night.Value}/registrations/{leaving.Value}").Ok();
        await app.Organiser.Post($"/api/series/{series.Id}/skipped", new { date }).Ok();
        await PhaseAsync(night, "HostCall", "open");
        Assert.Equal([first, second], await WaitingAsync(night));

        await app.Organiser.Delete($"/api/series/{series.Id}/skipped/{date:yyyy-MM-dd}").Ok();

        Assert.Equal([first], await ComingAsync(night));
        Assert.Equal([second], await WaitingAsync(night));
    }

    /// <summary>While games are being offered, someone waiting who gets a place is told, and can offer a game: through the API and through the assistant.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Covers("POST", "/api/game-nights/{id:guid}/nominations")]
    public async Task Someone_given_a_place_during_the_host_call_is_told_and_offers_a_game(bool assistant)
    {
        var leaving = await NameAsync();
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(Interlocked.Increment(ref _days)), new TimeOnly(19, 0), null, "Offer then", null, 1), app.Alex, Ct)).Value!.Id);
        await DeliverAsync();
        await RegisterAsync(night, leaving);
        var tools = ToolApi.For(app.Member);
        if (assistant)
        {
            await GameKnights.GameNights.Mcp.NightTools.WaitForPlace(tools, night.Value, Ct);
        }
        else
        {
            await app.Member.Put($"/api/nights/{night.Value}/wait", new { }).NoContent();
        }

        var game = $"Given a place {assistant}";
        object Own() => new { notOnBgg = new { name = game, minPlayers = 2, maxPlayers = 4, playingTimeMinutes = 30 }, preferred = false };
        await app.Member.Post($"/api/game-nights/{night.Value}/nominations", Own()).Refused(HttpStatusCode.Conflict, "night-full");

        await app.Organiser.Delete($"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{night.Value}/registrations/{leaving.Value}").Ok();

        Assert.Equal([app.Dana], await ComingAsync(night));
        await DeliverAsync();
        var told = await UseAsync(sp => sp.GetRequiredService<NotificationsDbContext>().Set<Message>().Where(m => m.GameNightId == night && m.Kind == MessageKind.PlaceOnNight).ToListAsync(Ct));
        Assert.All(told, m => Assert.Equal(app.Dana, m.PersonId));
        Assert.Contains("You have a place", Assert.Single(told, m => m.Channel == MessageChannel.Email).Subject, StringComparison.Ordinal);

        if (assistant)
        {
            await GameKnights.Selection.Mcp.GameChoiceTools.NominateGame(tools, night.Value, false, name: game, minPlayers: 2, maxPlayers: 4, playingTimeMinutes: 30, ct: Ct);
        }
        else
        {
            await app.Member.Post($"/api/game-nights/{night.Value}/nominations", Own()).Ok();
        }

        var offered = Assert.Single(await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct)));
        Assert.Equal(app.Dana, Assert.Single(offered.Hosts).Host);
    }
}
