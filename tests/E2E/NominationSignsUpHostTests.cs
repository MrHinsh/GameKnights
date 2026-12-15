using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Nominating a game signs the host up (FR-012; NM-9): a name-only host who is not on the night's list
/// nominates a game in the host call and is then on it, as the running app's outbox delivers GamesOffered.
/// Runs on its own sample club.
/// </summary>
public class NominationSignsUpHostTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Fact]
    public async Task A_host_who_nominates_is_on_the_nights_list()
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var host = (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync("Morven", null, Channel.OpenLink, ct)).Value!;
        // The sample night's host call may be closed or not yet open; the organiser reopens it.
        var organiser = (await sp.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>().GetOrganisersAsync(ct))[0];
        var phases = sp.GetRequiredService<IControlPhases>();
        if (!(await phases.OpenAsync(app.CurrentNight, PhaseKindDto.HostCall, organiser, ct)).IsSuccess)
        {
            await phases.ReopenAsync(app.CurrentNight, PhaseKindDto.HostCall, null, organiser, ct);
        }

        var game = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(app.CurrentNight, ct))[0].GameId;

        var nominated = await sp.GetRequiredService<INominate>()
            .NominateAsync(new NominateRequest(app.CurrentNight, game, false, null, null), host.Id, host.Id, Channel.SignedIn, ct);
        Assert.True(nominated.IsSuccess, nominated.Refusal?.Message);

        var nights = sp.GetRequiredService<IGameNightQueries>();
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!(await nights.GetRegistrationsAsync(app.CurrentNight, ct)).Any(r => r.PersonId == host.Id))
        {
            Assert.True(DateTime.UtcNow < deadline, "The host was not signed up after nominating.");
            await Task.Delay(250, ct);
        }
    }
}
