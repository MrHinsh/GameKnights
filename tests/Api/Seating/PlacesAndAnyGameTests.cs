using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.Seating;

/// <summary>
/// Acceptance 7a (#113, FR-018, FR-021): a night whose ballots have gaps, and people on any game, counted by place, built by
/// Borda and by STV, and exported with each pick in its own column.
/// </summary>
public sealed class PlacesAndAnyGameTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private async Task<(GameNightId Night, PersonId Person)> ComingAsync(GameNightId night, string name)
    {
        var person = await UseAsync(async sp => (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"{name} {Guid.NewGuid():N}"[..14], null, Channel.OpenLink, Ct)).Value!.Id);
        await app.Organiser.Put($"/api/game-nights/{night.Value}/registrations/{person.Value}", new { registered = true }).Ok();
        return (night, person);
    }

    [Theory]
    [InlineData("Borda", 500)]
    [InlineData("Stv", 501)]
    [Covers("POST", "/api/game-nights/{id:guid}/seating/build")]
    public async Task A_night_with_gaps_and_people_on_any_game_is_built_by_place(string strategy, int daysAhead)
    {
        var night = await UseAsync(async sp => (await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(daysAhead), new TimeOnly(19, 0), null, "Places", null, null), app.Alex, Ct)).Value!.Id);
        await app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        var url = $"/api/game-nights/{night.Value}";

        // Two hosts: Dana's game seats two besides her and needs three; Ellis's needs four besides them.
        async Task<Guid> OfferAsync(PersonId host, string name, int min, int max, decimal weight) =>
            (await app.Organiser.Post($"{url}/nominations/for/{host.Value}", new { notOnBgg = new { name, minPlayers = min, maxPlayers = max, playingTimeMinutes = 60, weight }, preferred = true }).Ok<HostCallView>()).Mine[0].Game.Id;
        var small = await OfferAsync(app.Dana, $"Small {strategy}", 3, 3, 1.5m);
        var large = await OfferAsync(app.Ellis, $"Large {strategy}", 5, 6, 3.4m);

        var third = (await ComingAsync(night, "Third")).Person;
        var first = (await ComingAsync(night, "First")).Person;
        var second = (await ComingAsync(night, "Second")).Person;
        var picker = (await ComingAsync(night, "Picker")).Person;
        var idle = (await ComingAsync(night, "Idle")).Person;
        var any = new List<PersonId>();
        for (var i = 0; i < 3; i++)
        {
            any.Add((await ComingAsync(night, $"Any{i}")).Person);
        }

        Task CastAsync(PersonId who, BallotInput ballot) => app.Organiser.Put($"{url}/ballots/{who.Value}", ballot).Ok();
        await CastAsync(third, new BallotInput([Guid.Empty, Guid.Empty, small], [], []));
        await CastAsync(first, new BallotInput([small], [], []));
        await CastAsync(second, new BallotInput([Guid.Empty, small], [], []));
        await CastAsync(picker, new BallotInput([large], [], []));
        await CastAsync(idle, new BallotInput([], [], [large]));
        // Any0 said heavy and Any1 light, but no light table will have room: the large one is the closest there is (FR-027).
        await CastAsync(any[0], new BallotInput([], [], [], AnyGame: true, PreferredComplexity: "Heavy"));
        await CastAsync(any[1], new BallotInput([], [], [small], AnyGame: true, PreferredComplexity: "Light"));
        await CastAsync(any[2], new BallotInput([], [], [], AnyGame: true));

        // Points by place: 3 + 2 + 1 and the host's own 3; any game adds none.
        var voters = await app.Organiser.Get($"{url}/seating/voters").Ok<BuildTablesView>();
        var counted = voters.Games.Single(g => g.GameName == $"Small {strategy}");
        Assert.Equal(9m, counted.Points);
        Assert.Single(counted.Third);
        Assert.Equal(6m, voters.Games.Single(g => g.GameName == $"Large {strategy}").Points);
        // Unseated so far: the lone 3rd's pick is their 3rd, and nobody on any game is said not to have voted.
        var before = await app.Organiser.Get($"{url}/seating/draft").Ok<SeatingView>();
        Assert.StartsWith("3rd Small", before.Build.Unseated.Single(u => u.Person.Id == third.Value).Picks, StringComparison.Ordinal);
        Assert.Equal([2], before.Build.Unseated.Single(u => u.Person.Id == third.Value).Ranked!.Select(p => p.Place).ToArray());
        Assert.Equal([("Any heavy game", true, "Heavy"), ("Any light game", true, "Light"), ("Any game", true, null)],
            any.Select(a => before.Build.Unseated.Single(u => u.Person.Id == a.Value)).Select(u => (u.Picks, u.AnyGame, u.PreferredComplexity)));
        Assert.Equal([small], before.Build.Unseated.Single(u => u.Person.Id == any[1].Value).No!.ToArray());
        // "No picks" is only for someone who chose nothing: a "Not for me" mark alone is no pick.
        Assert.Equal(("No picks", false), before.Build.Unseated.Single(u => u.Person.Id == idle.Value) is var none ? (none.Picks, none.AnyGame) : default);
        Assert.Equal([large], before.Build.Unseated.Single(u => u.Person.Id == idle.Value).No!.ToArray());

        var built = await app.Organiser.Post($"{url}/seating/build", new { strategy }).Ok<SeatingView>();

        // The 1st and 2nd choices take the small table's two seats ahead of the lone 3rd, who signed up first; the large one,
        // short of players, is filled by the three on any game.
        Guid[] At(string game) => [.. built.Tables.Single(t => t.GameName == game).Seats.Select(s => s.Id).Order()];
        Assert.Equal(new[] { app.Dana.Value, first.Value, second.Value }.Order(), At($"Small {strategy}"));
        Assert.Equal(new[] { app.Ellis.Value, picker.Value, any[0].Value, any[1].Value, any[2].Value }.Order(), At($"Large {strategy}"));
        Assert.Equal(new[] { third.Value, idle.Value }.Order(), built.Unseated.Select(p => p.Id).Order());
        // First choices met: the two hosts and the two who picked a 1st, all at their own; the lone 3rd has no 1st choice to meet.
        Assert.Equal((4, 4), (built.Board!.FirstChoices, built.Board.WithFirstChoice));

        // Seated on any game, they say so; seated by hand at a game they marked "Not for me", they say that instead.
        var bigOne = built.Tables.Single(t => t.GameName == $"Large {strategy}");
        var smallOne = built.Tables.Single(t => t.GameName == $"Small {strategy}");
        Assert.Equal((large, small), (bigOne.GameId, smallOne.GameId));
        string NoteOf(SeatingTableView t, PersonId p) => t.Notes![t.Seats.ToList().FindIndex(x => x.Id == p.Value)];
        Assert.Equal((3.4m, 1.5m), (bigOne.Weight, smallOne.Weight));
        Assert.Equal(["any heavy game", "any light game", "any game"], any.Select(a => NoteOf(bigOne, a)));
        Assert.Equal(["Heavy", "Light", null], any.Select(a => bigOne.Seats.Single(x => x.Id == a.Value).PreferredComplexity));
        Assert.Equal(["Heavy", "Light", null], any.Select(a => bigOne.Wants!.Single(w => w.Person.Id == a.Value).PreferredComplexity));
        Assert.All(any, a => Assert.True(bigOne.Seats.Single(x => x.Id == a.Value).AnyGame));
        Assert.Equal([small], bigOne.Seats.Single(x => x.Id == any[1].Value).No.ToArray());
        Assert.False(bigOne.Seats.Single(x => x.Id == picker.Value).AnyGame);

        // Who wants each game: the voters by place, then the people on any game, with no place, but not where they marked it "Not for me".
        Assert.Equal([(0, false), (0, false), (1, false), (2, false), (null, true), (null, true)], smallOne.Wants!.Select(w => (w.Place, w.AnyGame)).ToArray());
        Assert.Equal(new[] { any[0].Value, any[2].Value }.Order(), smallOne.Wants!.Where(w => w.AnyGame).Select(w => w.Person.Id).Order());
        Assert.Equal([small], bigOne.Wants!.Single(w => w.Person.Id == any[1].Value).No!.ToArray());

        await app.Organiser.Put($"{url}/seating/draft", new { personId = second.Value, tableNo = (int?)null }).Ok();
        var moved = await app.Organiser.Put($"{url}/seating/draft", new { personId = any[1].Value, tableNo = smallOne.TableNo }).Ok<SeatingView>();
        Assert.Equal("Not for me", NoteOf(moved.Tables.Single(t => t.GameId == small), any[1]));

        // The export: each pick in its own place's column, and any game said.
        using var csv = await app.Organiser.Get($"{url}/exports/registrations.csv");
        var lines = (await csv.Content.ReadAsStringAsync(Ct)).Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        Assert.EndsWith("1st,2nd,3rd,OK,Not for me,Any game", lines[0], StringComparison.Ordinal);
        Assert.EndsWith($",,,Small {strategy},,,", lines.Single(l => l.StartsWith("Third", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.EndsWith(",,,,,,Any Game (Heavy)", lines.Single(l => l.StartsWith("Any0", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.EndsWith(",,,,,,Yes", lines.Single(l => l.StartsWith("Any2", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.EndsWith($",Small {strategy},Any Game (Light)", lines.Single(l => l.StartsWith("Any1", StringComparison.Ordinal)), StringComparison.Ordinal);
    }
}
