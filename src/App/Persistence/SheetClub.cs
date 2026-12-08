using BoardGameClub.App.Auth;
using BoardGameClub.App.Dispatch;
using BoardGameClub.GameNights.Contracts;
using BoardGameClub.Games.Contracts;
using BoardGameClub.Membership.Contracts;
using BoardGameClub.People.Contracts;
using BoardGameClub.Selection.Contracts;
using BoardGameClub.SharedKernel;
using BoardGameClub.SharedKernel.Events;

namespace BoardGameClub.App.Persistence;

/// <summary>
/// Seeds a development club from a week of the South Side Board Games sign-up sheet: twelve hosts
/// and their games, everyone registered, the host call closed and voting open. MrHinsh organises.
/// Every host is a dev account, so the dev sign-in page lists them all. Uses the real use cases.
/// </summary>
public static class SheetClub
{
    // Host, then their games in order (Game 1 is preferred). BGG ids from RecordedBggStub.
    // Host 9's "a fan-made scenario" is a fan-made scenario with no BGG entry, so it is left out.
    private static readonly (string Host, int[] Games)[] Hosts =
    [
        ("Host 1", [258779, 465849, 167791]),
        ("Host 2", [469383, 349750]),
        ("Host 3", [451994, 295947, 384213]),
        ("Host 4", [209010, 199478, 70919]),
        ("Host 5", [371330, 246684]),
        ("Host 6", [362020, 192153, 410991]),
        ("Host 7", [143693]),
        ("MrHinsh", [391137, 382518, 123096]),
        ("Host 8", [368432, 110327, 30645]),
        ("Host 9", [353942]),
        ("Host 10", [391856, 276086, 348554]),
        ("Host 11", [292894, 402663, 417197]),
    ];

    public static async Task<SampleClub.Seeded?> SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var membership = sp.GetRequiredService<IMembershipQueries>();
        var nights = sp.GetRequiredService<IGameNightQueries>();
        var accounts = sp.GetRequiredService<DevAccounts>();
        if ((await membership.GetClubSettingsAsync(ct)).SetUpComplete)
        {
            return null;
        }

        var signIn = sp.GetRequiredService<ISignIn>();
        var dispatcher = sp.GetRequiredService<OutboxDispatcher>();

        async Task<PersonId> Account(string name)
        {
            var email = $"{name.Replace(" ", ".").ToLowerInvariant()}@example.test";
            var p = await signIn.SignInAsync(SignInEndpoints.DevelopmentProvider, email, email, name, ct);
            accounts.All.Add(p.Value!.Id);
            return p.Value.Id;
        }

        const string venue = "Example venue";
        var organiser = await Account("MrHinsh");
        await sp.GetRequiredService<ISetUpTheClub>().SetUpAsync(organiser, new ClubSettingsChange(
            Name: "South Side Board Games", Venue: venue, MeetingDay: DayOfWeek.Monday,
            StartTime: new TimeOnly(18, 30), ClosingTime: new TimeOnly(22, 30), TimeZone: "Europe/London", Tables: 14), ct);

        var people = new Dictionary<string, PersonId> { ["MrHinsh"] = organiser };
        foreach (var (host, _) in Hosts.Where(h => h.Host != "MrHinsh"))
        {
            var id = await Account(host);
            await sp.GetRequiredService<IJoinTheClub>().JoinAsync(id, ct);
            people[host] = id;
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime).AddDays(1);
        while (date.DayOfWeek != DayOfWeek.Monday)
        {
            date = date.AddDays(1);
        }

        var night = (await sp.GetRequiredService<IScheduleGameNight>().ScheduleAsync(
            new ScheduleGameNight(date, new TimeOnly(18, 30), new TimeOnly(22, 30), venue, 14, null), organiser, ct)).Value!;
        await dispatcher.DispatchPendingAsync(ct);

        var find = sp.GetRequiredService<IFindAGame>();
        var nominate = sp.GetRequiredService<INominate>();
        foreach (var (host, games) in Hosts)
        {
            for (var i = 0; i < games.Length; i++)
            {
                var game = await find.GetOrFetchAsync(games[i], ct);
                await nominate.NominateAsync(new NominateRequest(night.Id, game.Value!.Id, i == 0, null, null), people[host], ct);
            }
        }

        var phases = sp.GetRequiredService<IControlPhases>();
        await phases.CloseAsync(night.Id, PhaseKindDto.HostCall, organiser, ct);
        await phases.ReopenAsync(night.Id, PhaseKindDto.Voting, DateTimeOffset.UtcNow.AddDays(2), organiser, ct);

        var register = sp.GetRequiredService<IRegister>();
        foreach (var p in people.Values)
        {
            await register.RegisterAsync(night.Id, p, organiser, Channel.Proxy, ct);
        }

        // Host 1's picks as on the sheet; also happy with Terraforming Mars, Greenwood and Rebirth.
        var offered = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night.Id, ct)).Select(o => o.GameId).ToList();
        var byName = await sp.GetRequiredService<IGameQueries>().GetManyAsync(offered, ct);
        GameId G(string name) => byName.Values.First(g => g.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase)).Id;
        await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night.Id, people["Host 1"],
            [G("Santa's Workshop"), G("Planet Unknown"), G("Codenames")],
            [G("Terraforming Mars"), G("Greenwood"), G("Rebirth")], [], organiser, Channel.Proxy, ct);

        await dispatcher.DispatchPendingAsync(ct);
        var link = await nights.GetOpenLinkTokenAsync(night.Id, ct);
        return new SampleClub.Seeded(night.Id, link, organiser, organiser, [.. people.Values], []);
    }
}
