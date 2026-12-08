using System.Text.Json;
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
/// Seeds a development club from a private file of real club data: the club, its hosts and their
/// games, everyone registered, the host call closed and voting open. The file never goes in the
/// repository; its path is Seed:SheetFile, by default %APPDATA%/BoardGameClub/sheet-club.json.
/// Every host is a dev account, so the dev sign-in page lists them all. Uses the real use cases.
/// </summary>
public static class SheetClub
{
    private sealed record Data(ClubData Club, string Organiser, HostData[] Hosts, BallotData? Ballot);

    private sealed record ClubData(string Name, string Venue, DayOfWeek MeetingDay, TimeOnly Start, TimeOnly Close, string TimeZone, int Tables);

    private sealed record HostData(string Name, int[] Games);

    private sealed record BallotData(string Voter, string[] Top, string[] Happy);

    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    public static string DefaultFile =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BoardGameClub", "sheet-club.json");

    public static async Task<SampleClub.Seeded?> SeedAsync(IServiceProvider services, string file, CancellationToken ct = default)
    {
        if (!File.Exists(file))
        {
            throw new FileNotFoundException($"Seed:Club is Sheet, but the private club data file is missing: {file}", file);
        }

        var data = JsonSerializer.Deserialize<Data>(await File.ReadAllTextAsync(file, ct), Json)!;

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

        var club = data.Club;
        var organiser = await Account(data.Organiser);
        await sp.GetRequiredService<ISetUpTheClub>().SetUpAsync(organiser, new ClubSettingsChange(
            Name: club.Name, Venue: club.Venue, MeetingDay: club.MeetingDay,
            StartTime: club.Start, ClosingTime: club.Close, TimeZone: club.TimeZone, Tables: club.Tables), ct);

        var people = new Dictionary<string, PersonId> { [data.Organiser] = organiser };
        foreach (var host in data.Hosts.Where(h => h.Name != data.Organiser))
        {
            var id = await Account(host.Name);
            await sp.GetRequiredService<IJoinTheClub>().JoinAsync(id, ct);
            people[host.Name] = id;
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById(club.TimeZone);
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime).AddDays(1);
        while (date.DayOfWeek != club.MeetingDay)
        {
            date = date.AddDays(1);
        }

        var night = (await sp.GetRequiredService<IScheduleGameNight>().ScheduleAsync(
            new ScheduleGameNight(date, club.Start, club.Close, club.Venue, club.Tables, null), organiser, ct)).Value!;
        await dispatcher.DispatchPendingAsync(ct);

        var find = sp.GetRequiredService<IFindAGame>();
        var nominate = sp.GetRequiredService<INominate>();
        foreach (var host in data.Hosts)
        {
            for (var i = 0; i < host.Games.Length; i++)
            {
                var game = await find.GetOrFetchAsync(host.Games[i], ct);
                await nominate.NominateAsync(new NominateRequest(night.Id, game.Value!.Id, i == 0, null, null), people[host.Name], ct);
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

        if (data.Ballot is { } ballot)
        {
            var offered = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night.Id, ct)).Select(o => o.GameId).ToList();
            var byName = await sp.GetRequiredService<IGameQueries>().GetManyAsync(offered, ct);
            GameId G(string name) => byName.Values.First(g => g.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase)).Id;
            await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night.Id, people[ballot.Voter],
                [.. ballot.Top.Select(G)], [.. ballot.Happy.Select(G)], [], organiser, Channel.Proxy, ct);
        }

        await dispatcher.DispatchPendingAsync(ct);
        var link = await nights.GetOpenLinkTokenAsync(night.Id, ct);
        return new SampleClub.Seeded(night.Id, link, organiser, organiser, [.. people.Values], []);
    }
}
