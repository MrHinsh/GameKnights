using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// FR-025: publishing warns about seats that break a hard policy, with the unseated and short tables, and
/// never blocks. Runs on its own sample club, as it publishes the night's tables.
/// </summary>
public class PublishReviewTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Fact]
    public async Task Publishing_lists_each_seat_that_breaks_a_hard_policy_and_still_publishes()
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
        var night = app.CurrentNight;
        var arrange = sp.GetRequiredService<IArrangeSeating>();
        var built = await arrange.BuildAsync(night, "ByHand", null, organiser, ct);
        Assert.True(built.IsSuccess, built.Refusal?.Message);
        var voters = (await arrange.GetVotersAsync(night, organiser, ct)).Value!;
        var offer = voters.Offers[0];
        Assert.True((await arrange.SetGamesThatRunAsync(night, [offer.OfferId], organiser, ct)).IsSuccess);

        // Two people the organiser keeps apart, seated together by hand: the organiser may override (FR-045a).
        var pair = (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, ct))
            .Select(r => r.PersonId).Where(p => p != offer.Host).Take(2).ToList();
        var policies = sp.GetRequiredService<IManagePlacementRules>();
        Assert.True((await policies.SetNightAsync(night, [new PlacementRuleChoice("KeepApart", true)], organiser, ct)).IsSuccess);
        Assert.True((await policies.AddPairAsync(pair[0], pair[1], organiser, ct)).IsSuccess);
        foreach (var p in pair)
        {
            var seated = await arrange.SeatAsync(night, p, 1, organiser, ct);
            Assert.True(seated.IsSuccess, seated.Refusal?.Message);
        }

        // Publish is its own request, as on the screen (the seating service reads the night's policies once per request).
        using var publishing = app.Services.CreateScope();
        var published = await publishing.ServiceProvider.GetRequiredService<IArrangeSeating>().PublishAsync(night, organiser, ct);

        Assert.True(published.IsSuccess, published.Refusal?.Message);
        var breaks = published.Value!.Breaks ?? [];
        Assert.Contains(breaks, b => b.TableNo == 1 && b.Results.Any(r => r is { Rule: "KeepApart", Kind: PlacementRuleKind.Hard, Verdict: PlacementVerdict.Block }));
        Assert.NotNull(await publishing.ServiceProvider.GetRequiredService<ISeatingQueries>().GetPublishedAsync(night, ct));
    }
}
