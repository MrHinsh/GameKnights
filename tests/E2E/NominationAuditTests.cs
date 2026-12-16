using System.Net;
using System.Net.Http.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// SC-006 for the host call (#54): every nomination, change, preferred mark and withdrawal reaches the audit trail
/// with who made it and how, through the club link, signed in and by an organiser for a member. Each change goes
/// through the HTTP API, then is read back from Membership's audit trail.
/// </summary>
public class NominationAuditTests(AuditApp app) : IClassFixture<AuditApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Club(GameNightId Night, string Link, PersonId Alex, PersonId Dana, PersonId Casey, PersonId Jo, PersonId Gus, PersonId Indy, IReadOnlyList<GameId> Games);

    private async Task<Club> OpenHostCallAsync()
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(Ct))!.Id;
        var people = sp.GetRequiredService<IPeopleQueries>();
        var accounts = await people.GetAccountsAsync(Ct);
        var nameOnly = await people.GetNameOnlyMembersAsync(Ct);
        PersonId Account(string n) => accounts.Single(p => p.DisplayName == n).Id;
        PersonId Name(string n) => nameOnly.Single(p => p.DisplayName == n).Id;
        var alex = Account("Alex Organiser");
        // The sample club's host call is closed; the organiser reopens it so members can nominate.
        await sp.GetRequiredService<IControlPhases>().ReopenAsync(night, PhaseKindDto.HostCall, null, alex, Ct);
        var link = (await sp.GetRequiredService<IClubLink>().GetAsync(alex, Ct)).Value!;
        var games = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct)).Select(o => o.GameId).ToList();
        return new Club(night, link, alex, Account("Dana Player"), Account("Casey Host"), Name("Jo"), Name("Gus"), Name("Indy"), games);
    }

    private HttpClient Client() =>
        new(new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false }) { BaseAddress = new Uri(app.BaseUrl) };

    /// <summary>Signed in with the development sign-in's cookie, as the browser is.</summary>
    private async Task<HttpClient> SignedInAsync(PersonId person)
    {
        var http = Client();
        var r = await http.PostAsync($"/dev/sign-in/{person.Value}", null, Ct);
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        return http;
    }

    private async Task<Guid> NominationOfAsync(GameNightId night, PersonId host, GameId game)
    {
        using var scope = app.Services.CreateScope();
        var offered = await scope.ServiceProvider.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct);
        return offered.Single(o => o.GameId == game).Hosts.Single(h => h.Host == host).NominationId;
    }

    private async Task<IReadOnlyList<AuditEntryDto>> TrailAsync(GameNightId night)
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        return (await sp.GetRequiredService<IMembershipQueries>().FindAuditAsync(new AuditFilter(night.ToString(), null, null, null, null, 0, 1000), Ct)).Entries;
    }

    private static async Task Ok(HttpResponseMessage r) =>
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");

    private static int Count(IReadOnlyList<AuditEntryDto> trail, string action, GameNightId night, GameId game, Channel channel, PersonId? actor) =>
        trail.Count(e => e.Action == action && e.Subject == $"{night}/{game}" && e.Channel == channel && e.Actor == actor);

    [Fact]
    public async Task A_name_only_host_through_the_club_link_is_audited_as_club_link_for_every_change()
    {
        var c = await OpenHostCallAsync();
        var game = c.Games[0];
        using var http = Client();
        var host = $"/api/n/{c.Link}/nights/{c.Night}/host-call/{c.Jo}";

        await Ok(await http.PostAsJsonAsync($"{host}/nominations", new { GameId = game.Value, Preferred = false }, Ct));
        var nid = await NominationOfAsync(c.Night, c.Jo, game);
        await Ok(await http.PutAsJsonAsync($"{host}/nominations/{nid}/players", new { MinPlayers = 2, MaxPlayers = 4 }, Ct));
        await Ok(await http.PostAsync($"{host}/nominations/{nid}/preferred", null, Ct));
        await Ok(await http.DeleteAsync($"{host}/nominations/{nid}", Ct));

        var trail = await TrailAsync(c.Night);
        Assert.Equal(1, Count(trail, "Nominated", c.Night, game, Channel.OpenLink, c.Jo));
        Assert.Equal(1, Count(trail, nameof(NominationChanged), c.Night, game, Channel.OpenLink, c.Jo));
        Assert.Equal(1, Count(trail, "NominationPreferred", c.Night, game, Channel.OpenLink, c.Jo));
        Assert.Equal(1, Count(trail, nameof(NominationWithdrawn), c.Night, game, Channel.OpenLink, c.Jo));
    }

    [Fact]
    public async Task A_signed_in_member_is_audited_as_signed_in_and_acting_for_a_name_only_person_as_club_link()
    {
        var c = await OpenHostCallAsync();
        using var dana = await SignedInAsync(c.Dana);

        // Signed in, for themselves.
        var own = c.Games[1];
        await Ok(await dana.PostAsJsonAsync($"/api/game-nights/{c.Night}/nominations", new { GameId = own.Value, Preferred = false }, Ct));
        var ownId = await NominationOfAsync(c.Night, c.Dana, own);
        await Ok(await dana.PostAsync($"/api/game-nights/{c.Night}/nominations/{ownId}/preferred", null, Ct));
        await Ok(await dana.DeleteAsync($"/api/game-nights/{c.Night}/nominations/{ownId}", Ct));

        // Signed in, through the club link for Gus, a name-only person: allowed as today, recorded as club link by Dana.
        var forGus = c.Games[2];
        var gus = $"/api/n/{c.Link}/nights/{c.Night}/host-call/{c.Gus}";
        await Ok(await dana.PostAsJsonAsync($"{gus}/nominations", new { GameId = forGus.Value, Preferred = false }, Ct));
        var gusId = await NominationOfAsync(c.Night, c.Gus, forGus);
        await Ok(await dana.PutAsJsonAsync($"{gus}/nominations/{gusId}/players", new { MinPlayers = 2, MaxPlayers = 3 }, Ct));
        await Ok(await dana.DeleteAsync($"{gus}/nominations/{gusId}", Ct));

        var trail = await TrailAsync(c.Night);
        Assert.Equal(1, Count(trail, "Nominated", c.Night, own, Channel.SignedIn, c.Dana));
        Assert.Equal(1, Count(trail, "NominationPreferred", c.Night, own, Channel.SignedIn, c.Dana));
        Assert.Equal(1, Count(trail, nameof(NominationWithdrawn), c.Night, own, Channel.SignedIn, c.Dana));
        Assert.Equal(1, Count(trail, "Nominated", c.Night, forGus, Channel.OpenLink, c.Dana));
        Assert.Equal(1, Count(trail, nameof(NominationChanged), c.Night, forGus, Channel.OpenLink, c.Dana));
        Assert.Equal(1, Count(trail, nameof(NominationWithdrawn), c.Night, forGus, Channel.OpenLink, c.Dana));
    }

    [Fact]
    public async Task An_organiser_acting_for_a_member_is_audited_once_as_proxy()
    {
        var c = await OpenHostCallAsync();
        var game = c.Games[3];
        using var alex = await SignedInAsync(c.Alex);

        await Ok(await alex.PostAsJsonAsync($"/api/game-nights/{c.Night}/nominations/for/{c.Indy}", new { GameId = game.Value, Preferred = false }, Ct));
        var nid = await NominationOfAsync(c.Night, c.Indy, game);
        await Ok(await alex.DeleteAsync($"/api/game-nights/{c.Night}/nominations/for/{c.Indy}/{nid}", Ct));

        var trail = await TrailAsync(c.Night);
        Assert.Equal(1, Count(trail, nameof(NominatedForMember), c.Night, game, Channel.Proxy, c.Alex));
        Assert.DoesNotContain(trail, e => e.Action == "Nominated" && e.Subject == $"{c.Night}/{game}" && e.After == c.Indy.ToString());
        Assert.Equal(1, Count(trail, nameof(NominationWithdrawn), c.Night, game, Channel.Proxy, c.Alex));
    }

    [Fact]
    public async Task A_member_who_is_not_an_organiser_cannot_act_for_another_member()
    {
        var c = await OpenHostCallAsync();
        using var dana = await SignedInAsync(c.Dana);
        var casey = (await NominationsOfAsync(c.Night, c.Casey))[0];

        var forMember = await dana.PostAsJsonAsync($"/api/game-nights/{c.Night}/nominations/for/{c.Indy}", new { GameId = c.Games[4].Value, Preferred = false }, Ct);
        var withdrawFor = await dana.DeleteAsync($"/api/game-nights/{c.Night}/nominations/for/{c.Casey}/{casey}", Ct);
        var change = await dana.PutAsJsonAsync($"/api/game-nights/{c.Night}/nominations/{casey}/players", new { MinPlayers = 2, MaxPlayers = 3 }, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, forMember.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, withdrawFor.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, change.StatusCode);
    }

    private async Task<IReadOnlyList<Guid>> NominationsOfAsync(GameNightId night, PersonId host)
    {
        using var scope = app.Services.CreateScope();
        var offered = await scope.ServiceProvider.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct);
        return offered.SelectMany(o => o.Hosts).Where(h => h.Host == host).Select(h => h.NominationId).ToList();
    }
}
