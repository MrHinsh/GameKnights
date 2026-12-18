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
            var defaults = await sp.GetRequiredService<ISeatingQueries>().GetClubTableBuildingDefaultsAsync(Ct);
            Assert.True((await sp.GetRequiredService<ISetClubTableBuildingDefaults>().SetAsync(defaults with { TableBuilding = strategy }, app.Alex, Ct)).IsSuccess);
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
    public async Task A_night_opened_before_the_upgrade_keeps_what_it_had_at_upgrade_when_the_club_changes()
    {
        await SetClubAsync("Borda", FirstRules, 2.5m);
        var night = await OpenOneOffAsync(61);
        await DeliverAsync();

        // As a night opened before #55 left it: no strategy of its own and no policy list of its own.
        await UseAsync(async sp =>
        {
            var db = sp.GetRequiredService<GameKnights.GameNights.Data.GameNightsDbContext>();
            var stored = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(db.GameNights, n => n.Id == night, Ct);
            db.Entry(stored).Property(n => n.TableBuilding).CurrentValue = null;
            await db.SaveChangesAsync(Ct);
            var repo = sp.GetRequiredService<GameKnights.Seating.Application.IPlacementSettingsRepository>();
            await repo.SetAsync(GameKnights.Seating.Domain.PolicyLevels.NightKey(night), null, Ct);
            // Nor a strategy fixed by Seating (#117).
            await repo.SetAsync($"night:{night.Value}:table-building", null, Ct);
            await repo.SaveAsync(Ct);
            return 0;
        });

        foreach (var step in new[] { "GameKnights.Seating.Application.FillNightTableBuilding", typeof(GameKnights.Seating.Application.FreezeOpenNightPolicies).FullName })
        {
            await UseAsync(async sp =>
            {
                await sp.GetServices<GameKnights.SharedKernel.Application.IUpgradeStep>().Single(s => s.GetType().FullName == step).RunAsync(Ct);
                return 0;
            });
        }

        var atUpgrade = (Strategy: await StrategyAsync(night), Policies: await PoliciesAsync(night));
        Assert.Equal("Borda", atUpgrade.Strategy);

        await SetClubAsync("ByHand", LaterRules, 4m);

        Assert.Equal(atUpgrade, (await StrategyAsync(night), await PoliciesAsync(night)));
        Assert.Equal("Borda", await BuildAsync(night, await StrategyAsync(night)));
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

    /// <summary>
    /// #117 review: a night keeps the club's strategy and points in force when it opened, even when GameNightOpened is
    /// delivered only after the club changed them (the outbox held it meanwhile).
    /// </summary>
    [Fact]
    public async Task A_night_opened_before_a_club_change_delivered_after_it_keeps_the_defaults_it_opened_with()
        => await OpenedBeforeAChangeAsync(readBeforeDelivery: false);

    /// <summary>#117 review (Fable E): read before its opening event is delivered, the night still keeps the defaults it opened with.</summary>
    [Fact]
    public async Task A_night_read_after_a_club_change_but_before_its_opening_event_keeps_the_defaults_it_opened_with()
        => await OpenedBeforeAChangeAsync(readBeforeDelivery: true);

    private async Task OpenedBeforeAChangeAsync(bool readBeforeDelivery)
    {
        await UseAsync(async sp =>
        {
            var d = await sp.GetRequiredService<ISeatingQueries>().GetClubTableBuildingDefaultsAsync(Ct);
            return (await sp.GetRequiredService<ISetClubTableBuildingDefaults>().SetAsync(d with { TableBuilding = "Borda", Points = new PointsPerRank(8, 4, 2, 1) }, app.Alex, Ct)).Value;
        });
        await DeliverAsync();
        var night = await OpenOneOffAsync(70);
        await Task.Delay(20, Ct);

        // Changed before the night's GameNightOpened is delivered.
        await UseAsync(async sp =>
        {
            var d = await sp.GetRequiredService<ISeatingQueries>().GetClubTableBuildingDefaultsAsync(Ct);
            return (await sp.GetRequiredService<ISetClubTableBuildingDefaults>().SetAsync(d with { TableBuilding = "ByHand", Points = new PointsPerRank(1, 1, 1, 1) }, app.Alex, Ct)).Value;
        });
        if (readBeforeDelivery)
        {
            Assert.Equal("Borda", await UseAsync(sp => sp.GetRequiredService<ISeatingQueries>().GetNightTableBuildingAsync(night, Ct)));
        }

        await DeliverAsync();

        var (strategy, points) = await UseAsync(async sp =>
        {
            var seating = sp.GetRequiredService<ISeatingQueries>();
            return (await seating.GetNightTableBuildingAsync(night, Ct), await seating.GetNightOpeningPointsAsync(night, Ct));
        });
        Assert.Equal(("Borda", new PointsPerRank(8, 4, 2, 1)), (strategy, points));
    }

    /// <summary>
    /// #117 review: the night's first read (as the POST answer does) and GameNightOpened's handler can fix the same night
    /// at once; the first write wins and the other reads it back, never a duplicate-key failure.
    /// </summary>
    [Fact]
    public async Task Fixing_a_nights_strategy_twice_at_once_keeps_one_and_never_fails()
    {
        var nights = new List<GameNightId>();
        for (var i = 0; i < 12; i++)
        {
            nights.Add(await OpenOneOffAsync(80 + i));
        }

        var runs = nights.SelectMany(night => new Func<Task<string>>[]
        {
            () => UseAsync(sp => sp.GetRequiredService<ISeatingQueries>().GetNightTableBuildingAsync(night, Ct)),
            () => UseAsync(async sp =>
            {
                var fix = sp.GetServices<GameKnights.SharedKernel.Events.IDomainEventHandler<GameNightOpened>>()
                    .Single(h => h.GetType().FullName == "GameKnights.Seating.Application.FixNightTableBuilding");
                await fix.HandleAsync(new GameNightOpened(night, new DateOnly(2027, 1, 1), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, null), Ct);
                return await sp.GetRequiredService<ISeatingQueries>().GetNightTableBuildingAsync(night, Ct);
            }),
        }).Select(run => Task.Run(run, Ct)).ToArray();

        var answers = await Task.WhenAll(runs);
        Assert.All(answers.Chunk(2), pair => Assert.Equal(pair[0], pair[1]));
    }

    /// <summary>
    /// #117 review: fixing a night's value on first read never commits a use case's other unsaved changes (Adopt's plan
    /// without its event): the insert-once is saved on its own, and what the use case had not saved stays unsaved.
    /// </summary>
    [Fact]
    public async Task Fixing_a_nights_value_on_first_read_commits_nothing_else_of_the_use_case()
    {
        var night = await OpenOneOffAsync(95);
        const string Pending = "test:unsaved-by-the-use-case";
        await UseAsync(async sp =>
        {
            var repo = sp.GetRequiredService<GameKnights.Seating.Application.IPlacementSettingsRepository>();
            await repo.SetAsync(Pending, "not saved", Ct);
            // A read in the same scope, as Build tables does part-way through Adopt.
            Assert.False(string.IsNullOrEmpty(await sp.GetRequiredService<ISeatingQueries>().GetNightTableBuildingAsync(night, Ct)));
            return 0; // the use case fails here: nothing of it is saved
        });

        var stored = await UseAsync(async sp => await sp.GetRequiredService<GameKnights.Seating.Application.IPlacementSettingsRepository>().GetAllAsync(Ct));
        Assert.False(stored.ContainsKey(Pending));
        Assert.True(stored.ContainsKey($"night:{night.Value}:table-building"));
    }

    /// <summary>
    /// #117 review: a save of the club's defaults that fixes a night, while a read fixes the same night first, keeps the
    /// read's value and still saves the defaults (no duplicate-key failure).
    /// </summary>
    [Fact]
    public async Task A_save_that_meets_a_night_fixed_meanwhile_keeps_it_and_saves_the_rest()
    {
        var night = await OpenOneOffAsync(110);
        using var scope = app.Services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<GameKnights.Seating.Application.IPlacementSettingsRepository>();
        await repo.GetAllAsync(Ct);
        await repo.SetAsync($"night:{night.Value}:table-building", "Stv", Ct);
        await repo.SetAsync("club:newcomer-nights", "7", Ct);

        var first = await UseAsync(sp => sp.GetRequiredService<ISeatingQueries>().GetNightTableBuildingAsync(night, Ct));
        await repo.SaveAsync(Ct);

        var stored = await UseAsync(async sp => await sp.GetRequiredService<GameKnights.Seating.Application.IPlacementSettingsRepository>().GetAllAsync(Ct));
        Assert.Equal((first, "7"), (stored[$"night:{night.Value}:table-building"], stored["club:newcomer-nights"]));
        Assert.NotEqual("Stv", first);
    }

    /// <summary>
    /// #117 review: a series night skipped, then a club default change, then unskipped and read before its opening event
    /// is delivered, keeps the values in force when it opened.
    /// </summary>
    [Fact]
    public async Task A_skipped_night_unskipped_before_its_opening_event_keeps_the_defaults_it_opened_with()
    {
        await UseAsync(async sp =>
        {
            var d = await sp.GetRequiredService<ISeatingQueries>().GetClubTableBuildingDefaultsAsync(Ct);
            return (await sp.GetRequiredService<ISetClubTableBuildingDefaults>().SetAsync(d with { TableBuilding = "Borda", Points = new PointsPerRank(9, 5, 2, 1) }, app.Alex, Ct)).Value;
        });
        await DeliverAsync();

        var first = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(120);
        var (series, night) = await UseAsync(async sp =>
        {
            var schedule = sp.GetRequiredService<IScheduleNights>();
            var made = await schedule.CreateSeriesAsync(new SeriesRequest("Skip test", first.DayOfWeek, 1, new TimeOnly(19, 0), new TimeOnly(23, 0), null, null, first, null, null), app.Alex, Ct);
            Assert.True(made.IsSuccess, made.Refusal?.Message);
            var opened = (await sp.GetRequiredService<IGameNightQueries>().GetOpenAsync(Ct)).Single(n => n.SeriesId == made.Value!.Id);
            Assert.True((await schedule.SkipAsync(made.Value!.Id, opened.Date, null, app.Alex, Ct)).IsSuccess);
            return (made.Value!.Id, opened.Id);
        });

        await UseAsync(async sp =>
        {
            var d = await sp.GetRequiredService<ISeatingQueries>().GetClubTableBuildingDefaultsAsync(Ct);
            return (await sp.GetRequiredService<ISetClubTableBuildingDefaults>().SetAsync(d with { TableBuilding = "ByHand", Points = new PointsPerRank(1, 1, 1, 1) }, app.Alex, Ct)).Value;
        });
        await UseAsync(async sp =>
        {
            var date = (await sp.GetRequiredService<IGameNightQueries>().GetAsync(night, Ct))!.Date;
            return (await sp.GetRequiredService<IScheduleNights>().UnskipAsync(series, date, app.Alex, Ct)).IsSuccess;
        });

        async Task<(string, PointsPerRank)> ReadAsync() => await UseAsync(async sp =>
        {
            var seating = sp.GetRequiredService<ISeatingQueries>();
            return (await seating.GetNightTableBuildingAsync(night, Ct), await seating.GetNightOpeningPointsAsync(night, Ct));
        });

        Assert.Equal(("Borda", new PointsPerRank(9, 5, 2, 1)), await ReadAsync());
        await DeliverAsync();
        Assert.Equal(("Borda", new PointsPerRank(9, 5, 2, 1)), await ReadAsync());
    }

    /// <summary>#117: the nights fixed before a defaults change include every cancelled night not yet past, one-off too.</summary>
    [Fact]
    public async Task A_cancelled_one_off_night_is_listed_as_restorable()
    {
        var night = await OpenOneOffAsync(130);
        var listed = await UseAsync(async sp =>
        {
            Assert.True((await sp.GetRequiredService<IScheduleNights>().CancelAsync(night, app.Alex, Ct)).IsSuccess);
            return await sp.GetRequiredService<IGameNightQueries>().GetOpenOrRestorableAsync(Ct);
        });
        Assert.Contains(listed, n => n.Id == night && n.Status == GameNightStatusDto.Cancelled);
    }
}