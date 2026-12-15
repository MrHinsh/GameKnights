using GameKnights.Membership.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Events;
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

        var withdrawn = await nominate.WithdrawAsync(app.CurrentNight, nomination.NominationId, nomination.Host, Channel.SignedIn, ct);
        Assert.Equal("voting-closed", withdrawn.Refusal?.Code);

        var taught = await nominate.SetTeachingAsync(app.CurrentNight, nomination.NominationId, TeachingChoice.WatchVideo, nomination.Host, Channel.SignedIn, ct);
        Assert.True(taught.IsSuccess, taught.Refusal?.Message);
        var linked = await nominate.SetTutorialLinkAsync(app.CurrentNight, nomination.NominationId, "https://example.test/how-to-play", nomination.Host, Channel.SignedIn, ct);
        Assert.True(linked.IsSuccess, linked.Refusal?.Message);
        Assert.Equal("https://example.test/how-to-play", linked.Value!.TutorialLink);
    }

    [Fact]
    public async Task After_voting_closes_an_organiser_changes_players_and_expansions_and_the_host_cannot()
    {
        // NM-22: the host is refused (409); an organiser may, as a proxy change in the audit trail.
        var ct = TestContext.Current.CancellationToken;
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var organisers = await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct);
        var phases = sp.GetRequiredService<IControlPhases>();
        await phases.CloseAsync(app.CurrentNight, PhaseKindDto.HostCall, organisers[0], ct);
        await phases.CloseAsync(app.CurrentNight, PhaseKindDto.Voting, organisers[0], ct);

        var offered = await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(app.CurrentNight, ct);
        var nomination = offered.SelectMany(g => g.Hosts).First(h => !organisers.Contains(h.Host));
        var nominate = sp.GetRequiredService<INominate>();

        Assert.Equal("voting-closed", (await nominate.SetPlayersAsync(app.CurrentNight, nomination.NominationId, 2, 3, nomination.Host, Channel.SignedIn, ct)).Refusal?.Code);
        Assert.Equal("voting-closed", (await nominate.AddExpansionAsync(app.CurrentNight, nomination.NominationId, new ExpansionDto(null, "House rules", null), nomination.Host, Channel.SignedIn, ct)).Refusal?.Code);

        var players = await nominate.SetPlayersAsync(app.CurrentNight, nomination.NominationId, 2, 3, organisers[0], Channel.SignedIn, ct);
        Assert.True(players.IsSuccess, players.Refusal?.Message);
        Assert.Equal((2, 3), (players.Value!.MinPlayers, players.Value.MaxPlayers));
        var added = await nominate.AddExpansionAsync(app.CurrentNight, nomination.NominationId, new ExpansionDto(null, "House rules", null), organisers[0], Channel.SignedIn, ct);
        Assert.True(added.IsSuccess, added.Refusal?.Message);
        var removed = await nominate.RemoveExpansionAsync(app.CurrentNight, nomination.NominationId, "House rules", organisers[0], Channel.SignedIn, ct);
        Assert.True(removed.IsSuccess, removed.Refusal?.Message);
    }
}
