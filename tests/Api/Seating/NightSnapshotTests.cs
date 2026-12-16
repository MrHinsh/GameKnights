using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Workers.Dispatch;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.Seating;

/// <summary>
/// #55 WP1, Story 1 (SC-001): a night builds tables with the strategy and policies it opened with; later changes
/// to the club's default strategy, policy order or settings reach only nights opened after them.
/// </summary>
public sealed class NightSnapshotTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly IReadOnlyList<PlacementRuleChoice> FirstRules = [new("KeepApart", true), new("NewcomersOffHeavyGames", true), new("NeedsATeachAtTeachingTables", false)];
    private static readonly IReadOnlyList<PlacementRuleChoice> LaterRules = [new("NeedsATeachAtTeachingTables", true), new("NewcomersOffHeavyGames", false), new("KeepApart", false)];

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    /// <summary>Deliver what the outbox holds, as the workers would.</summary>
    private async Task DeliverAsync() => await app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);

    private async Task SetClubAsync(string strategy, IReadOnlyList<PlacementRuleChoice> rules, decimal weightLimit)
    {
        await UseAsync(async sp =>
        {
            Assert.True((await sp.GetRequiredService<IChangeClubSettings>().ChangeAsync(new ClubSettingsChange(TableBuilding: strategy), app.Alex, Ct)).IsSuccess);
            var placement = sp.GetRequiredService<IManagePlacementRules>();
            Assert.True((await placement.ChooseAsync(rules, app.Alex, Ct)).IsSuccess);
            var settings = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{{\"weightLimit\":{weightLimit}}}");
            Assert.True((await placement.SetSettingsAsync("NewcomersOffHeavyGames", settings, app.Alex, Ct)).IsSuccess);
            return 0;
        });
        await DeliverAsync();
    }

    private async Task<GameNightId> OpenOneOffAsync(int inDays) =>
        await UseAsync(async sp =>
        {
            var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(inDays);
            var opened = await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
                new OneOffNightRequest(date, new TimeOnly(19, 0), null, $"Snapshot {inDays}", null, null), app.Alex, Ct);
            Assert.True(opened.IsSuccess, opened.Refusal?.Message);
            return opened.Value!.Id;
        });

    private Task<string> StrategyAsync(GameNightId night) =>
        UseAsync(async sp => (await sp.GetRequiredService<IArrangeSeating>().GetVotersAsync(night, app.Alex, Ct)).Value!.DefaultStrategy);

    /// <summary>The night's policies as Build tables applies them: name, on, order and settings.</summary>
    private Task<string> PoliciesAsync(GameNightId night) =>
        UseAsync(async sp => string.Join("; ", (await sp.GetRequiredService<IManagePlacementRules>().GetNightAsync(night, app.Alex, Ct)).Value!
            .OrderBy(r => r.Order).Select(r => $"{r.Name} {r.On} {r.Order} {r.Settings}")));

    private Task<string> BuildAsync(GameNightId night, string strategy) =>
        UseAsync(async sp =>
        {
            var built = await sp.GetRequiredService<IArrangeSeating>().ProposeAsync(night, strategy, null, app.Alex, Ct);
            Assert.True(built.IsSuccess, built.Refusal?.Message);
            return built.Value!.Proposals![^1].Strategy;
        });

    [Fact]
    public async Task A_night_keeps_its_strategy_and_policies_when_the_club_changes_and_a_later_night_takes_the_new_ones()
    {
        await SetClubAsync("Borda", FirstRules, 2.5m);
        var night = await OpenOneOffAsync(40);
        await DeliverAsync();
        Assert.Equal("Borda", await StrategyAsync(night));
        var policies = await PoliciesAsync(night);
        Assert.Contains("KeepApart True 1", policies, StringComparison.Ordinal);
        Assert.Contains("\"weightLimit\":2.5", policies, StringComparison.Ordinal);

        await SetClubAsync("ByHand", LaterRules, 4m);

        Assert.Equal("Borda", await StrategyAsync(night));
        Assert.Equal(policies, await PoliciesAsync(night));
        Assert.Equal("Borda", await BuildAsync(night, await StrategyAsync(night)));

        var later = await OpenOneOffAsync(47);
        await DeliverAsync();
        Assert.Equal("ByHand", await StrategyAsync(later));
        var laterPolicies = await PoliciesAsync(later);
        Assert.Contains("NeedsATeachAtTeachingTables True 1", laterPolicies, StringComparison.Ordinal);
        Assert.Contains("\"weightLimit\":4", laterPolicies, StringComparison.Ordinal);
        Assert.NotEqual(policies, laterPolicies);
    }

    [Fact]
    public async Task Before_its_opening_is_handled_a_night_follows_the_clubs_list_and_once_handled_the_list_is_frozen()
    {
        await SetClubAsync("Borda", FirstRules, 2.5m);
        var night = await OpenOneOffAsync(54);

        // The outbox has not delivered GameNightOpened yet: the strategy is the night's own, the list the club's now.
        Assert.Equal("Borda", await StrategyAsync(night));
        var before = await PoliciesAsync(night);
        Assert.Contains("KeepApart True 1", before, StringComparison.Ordinal);

        await DeliverAsync();
        Assert.Equal(before, await PoliciesAsync(night));

        await SetClubAsync("ByHand", LaterRules, 4m);
        Assert.Equal("Borda", await StrategyAsync(night));
        Assert.Equal(before, await PoliciesAsync(night));
    }
}
