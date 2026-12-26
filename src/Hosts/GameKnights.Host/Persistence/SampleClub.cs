using GameKnights.Api.Auth;
using GameKnights.Workers.Dispatch;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Host.Persistence;


/// <summary>
/// Seeds a sample club for local development and tests: two organisers, ten members, one game
/// night with offered games, the host call closed and voting open until the evening before, a second night a week
/// later with its host call open, and a third not open yet. Uses the real use cases.
/// </summary>
public static class SampleClub
{
    public sealed record Seeded(GameNightId NightId, string ClubLink, PersonId OrganiserA, PersonId OrganiserB, IReadOnlyList<PersonId> Accounts, IReadOnlyList<PersonId> NameOnly);

    public static async Task<Seeded?> SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var membership = sp.GetRequiredService<IMembershipQueries>();
        var settings = await membership.GetClubSettingsAsync(ct);
        var nights = sp.GetRequiredService<IGameNightQueries>();
        var accounts = sp.GetRequiredService<DevAccounts>();
        if (settings.SetUpComplete)
        {
            // Already seeded: rebuild the dev account list only.
            var organisers = await membership.GetOrganisersAsync(ct);
            accounts.All.AddRange(organisers.Where(o => !accounts.All.Contains(o)));
            return null;
        }

        var signIn = sp.GetRequiredService<ISignIn>();
        var dispatcher = sp.GetRequiredService<OutboxDispatcher>();

        async Task<PersonId> Account(string name)
        {
            var email = $"{name.Split(' ')[0].ToLowerInvariant()}@example.test";
            var p = await signIn.SignInAsync(DevelopmentSignIn.Provider, email, SignInEmail.Verified(email), name, ct);
            accounts.All.Add(p.Value!.Id);
            return p.Value.Id;
        }

        var a = await Account("Alex Organiser");
        await sp.GetRequiredService<ISetUpTheClub>().SetUpAsync(a, new ClubSettingsChange(
            Name: "Sample Board Game Club", Venue: "The Community Hall, 1 High Street",
            MeetingDay: DayOfWeek.Monday, StartTime: new TimeOnly(19, 0), ClosingTime: new TimeOnly(23, 0), TimeZone: "Europe/London", Tables: 6), ct);

        var b = await Account("Blair Organiser");
        await sp.GetRequiredService<IJoinTheClub>().JoinAsync(b, ct);
        await sp.GetRequiredService<IChangeRole>().ChangeAsync(b, RoleDto.Organiser, a, ct);

        var members = new List<PersonId>();
        foreach (var n in new[] { "Casey Host", "Dana Player", "Ellis Player" })
        {
            var id = await Account(n);
            await sp.GetRequiredService<IJoinTheClub>().JoinAsync(id, ct);
            members.Add(id);
        }

        var addName = sp.GetRequiredService<IAddNameOnlyMember>();
        var nameOnly = new List<PersonId>();
        foreach (var n in new[] { "Frankie", "Gus", "Harper", "Indy", "Jo" })
        {
            nameOnly.Add((await addName.AddAsync(n, a, Channel.Proxy, ct)).Value!.Id);
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        var date = today.AddDays(7);
        while (date.DayOfWeek != DayOfWeek.Monday)
        {
            date = date.AddDays(1);
        }

        var night = (await sp.GetRequiredService<IScheduleGameNight>().ScheduleAsync(
            new ScheduleGameNight(date, new TimeOnly(19, 0), new TimeOnly(23, 0), "The Community Hall, 1 High Street", 6, null), a, ct)).Value!;
        await dispatcher.DispatchPendingAsync(ct);

        var find = sp.GetRequiredService<IFindAGame>();
        var nominate = sp.GetRequiredService<INominate>();
        async Task Offer(PersonId host, int bggId, bool preferred)
        {
            var game = await find.GetOrFetchAsync(bggId, ct);
            await nominate.NominateAsync(new NominateRequest(night.Id, game.Value!.Id, preferred, null, null), host, null, Channel.System, ct);
        }

        await Offer(a, 266192, true);   // Wingspan
        await Offer(a, 230802, false);  // Azul
        await Offer(b, 30549, true);    // Pandemic
        await Offer(b, 178900, false);  // Codenames
        await Offer(members[0], 13, true);      // CATAN
        await Offer(members[0], 148228, false); // Splendor

        var phases = sp.GetRequiredService<IControlPhases>();
        // The night's phases by the purpose its mode gives each, never by a phase id.
        var list = await sp.GetRequiredService<ISelectionQueries>().GetPhaseListAsync(night.Id, ct);
        string Phase(PhasePurpose purpose) => ModePhase.WithPurpose(list, purpose) ?? throw new InvalidOperationException($"The night's mode has no {purpose} phase.");
        await phases.CloseAsync(night.Id, Phase(PhasePurpose.HostCall), a, ct);
        // Voting closes the evening before, at 20:00, so the card reads "… · Voting closes Sun 20:00" (board 17c).
        var eve = date.AddDays(-1).ToDateTime(new TimeOnly(20, 0));
        await phases.ExtendAsync(night.Id, Phase(PhasePurpose.Voting), new DateTimeOffset(eve, zone.GetUtcOffset(eve)), a, ct);

        var register = sp.GetRequiredService<IRegister>();
        foreach (var p in new[] { a, b }.Concat(members).Concat(nameOnly.Take(3)))
        {
            await register.RegisterAsync(night.Id, p, a, Channel.Proxy, ct);
        }

        // Some votes, so scores and the games that run have something to show. Nobody ranks Wingspan yet.
        var rank = sp.GetRequiredService<IRankOfferedGames>();
        var offered = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night.Id, ct)).Select(o => o.GameId).ToList();
        var byName = await sp.GetRequiredService<IGameQueries>().GetManyAsync(offered, ct);
        GameId G(string name) => byName.Values.First(g => g.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase)).Id;
        async Task Vote(PersonId who, params string[] games) =>
            await rank.CastAsync(night.Id, who, games.Select(G).ToList(), [], [], a, Channel.Proxy, ct);

        await Vote(members[1], "CATAN", "Pandemic", "Splendor");   // Dana
        await Vote(members[2], "Pandemic", "CATAN");               // Ellis
        await Vote(nameOnly[0], "Pandemic", "Azul");               // Frankie
        await Vote(nameOnly[2], "CATAN", "Splendor");              // Harper

        // A second night a week later, its host call open, so the link's list has more than one night.
        await sp.GetRequiredService<IScheduleGameNight>().ScheduleAsync(
            new ScheduleGameNight(date.AddDays(7), new TimeOnly(19, 0), new TimeOnly(23, 0), "The Library Room, 2 Church Lane", 6, null), a, ct);

        // A third night whose host call opens on the Monday 21:00 before it, so it is not open yet: the list shows
        // "Opens Mon …, 21:00" with the "Next night" tag and no button (board 17c). The club's schedule, GameNights' own
        // (#117), is set for it only: the club's schedule as it was before is put back afterwards, not blanked.
        var phaseSchedule = sp.GetRequiredService<ISetClubPhaseSchedule>();
        var before = await sp.GetRequiredService<IGameNightQueries>().GetClubPhaseScheduleAsync(ct);
        await phaseSchedule.SetAsync($"{Phase(PhasePurpose.HostCall)}=Mon 21:00/", a, ct);
        await sp.GetRequiredService<IScheduleGameNight>().ScheduleAsync(
            new ScheduleGameNight(date.AddDays(14), new TimeOnly(19, 0), new TimeOnly(23, 0), "The Community Hall, 1 High Street", 6, null), a, ct);
        await phaseSchedule.SetAsync(before, a, ct);

        await dispatcher.DispatchPendingAsync(ct);
        var link = await sp.GetRequiredService<GameKnights.Membership.Contracts.IClubLink>().GetTokenAsync(ct);
        return new Seeded(night.Id, link, a, b, members, nameOnly);
    }
}
