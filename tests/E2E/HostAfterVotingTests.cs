using GameKnights.Membership.Contracts;
using GameKnights.Selection.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// After voting closes a host can no longer change which games are offered, but can still change how
/// a game is taught and its tutorial link, which help the night itself. Runs on its own sample club,
/// as it closes voting.
/// </summary>
public class HostAfterVotingTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Fact]
    public async Task A_host_changes_teaching_and_tutorial_after_voting_closes_but_cannot_withdraw()
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
        var phases = sp.GetRequiredService<IControlPhases>();
        await phases.CloseAsync(app.CurrentNight, PhaseKindDto.HostCall, organiser, ct);
        await phases.CloseAsync(app.CurrentNight, PhaseKindDto.Voting, organiser, ct);

        var offered = await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(app.CurrentNight, ct);
        var organisers = await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct);
        var nomination = offered.SelectMany(g => g.Hosts).First(h => !organisers.Contains(h.Host));
        var nominate = sp.GetRequiredService<INominate>();

        var withdrawn = await nominate.WithdrawAsync(app.CurrentNight, nomination.NominationId, nomination.Host, ct);
        Assert.Equal("voting-closed", withdrawn.Refusal?.Code);

        var taught = await nominate.SetTeachingAsync(app.CurrentNight, nomination.NominationId, TeachingChoice.WatchVideo, nomination.Host, ct);
        Assert.True(taught.IsSuccess, taught.Refusal?.Message);
        var linked = await nominate.SetTutorialLinkAsync(app.CurrentNight, nomination.NominationId, "https://example.test/how-to-play", nomination.Host, ct);
        Assert.True(linked.IsSuccess, linked.Refusal?.Message);
        Assert.Equal("https://example.test/how-to-play", linked.Value!.TutorialLink);
    }
}