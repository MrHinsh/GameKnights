using System.Net.Http.Json;
using GameKnights.Api.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Data;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Data;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #55 WP4 (#115) FR-005, User Story 1: an organiser changes the club's defaults after a night opens, and the night
/// keeps its strategies. For each table building strategy, on a one-off night and on a series night: the night's
/// fixed strategy, the strategy Build tables opens with, its points, its selection mode, its phase list, its MayHost
/// answers and its host-call points are the same after the change as before; and the seeded night, which has ballots,
/// builds the same tables with its own points. A night opened after the change takes the new defaults, and a night
/// opened before snapshots were kept fixes its snapshot once and keeps it. Real stores on SQLite, through the host.
/// </summary>
[Trait("Category", "Integration")]
public class StrategySnapshotTests(StrategySnapshotTests.App app) : IClassFixture<StrategySnapshotTests.App>
{
    /// <summary>
    /// The test host also offers a second selection mode, so a change to the club's default mode really changes it:
    /// KitMode runs phases of its own with a host selection that refuses everyone.
    /// </summary>
    public sealed class App : ClubApp
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            services.AddSingleton<ISelectionMode, KitMode>();
            services.AddSingleton<IHostSelectionPolicy, KitHostSelection>();
        }
    }

    /// <summary>The settings of the test host's own mode and host selection: none.</summary>
    public sealed record KitSettings;

    /// <summary>A second selection mode: "KitPhase", run by <see cref="KitHostSelection"/>, then "KitVote".</summary>
    public sealed class KitMode : ISelectionMode
    {
        public string Name => "KitMode";
        public OptionDescription Description { get; } = new("Kit mode", "Only the snapshot tests register it.", ["Host call", "Voting"]);
        public Type SettingsType => typeof(KitSettings);
        public bool PicksFillInOrder => false;
        public SelectionStages Stages(SelectionClubSettings club) => new("KitHostSelection", "HostPicks", "RankedChoice");
        public IReadOnlyList<ModePhase> Phases(SelectionClubSettings club) => [new("KitPhase", SelectionStage.HostSelection, PhasePurpose.HostCall), new("KitVote", SelectionStage.ParticipantChoice, PhasePurpose.Voting)];
    }

    /// <summary>A host selection that refuses everyone, so MayHost under KitMode differs from Democracy's.</summary>
    public sealed class KitHostSelection : IHostSelectionPolicy
    {
        public string Name => "KitHostSelection";
        public OptionDescription Description { get; } = new("Kit host selection", "Only the snapshot tests register it.", []);
        public Type SettingsType => typeof(KitSettings);
        public Refusal? MayHost(HostCandidate candidate, SelectionClubSettings club) => Refuse.Forbidden("kit-only", "Kit only.");
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private PersonId Organiser => app.Accounts["Alex Organiser"];

    private static readonly BordaWeights OpenedPoints = new(3, 2, 1, 0.5m);
    private static readonly BordaWeights ChangedPoints = new(4, 2, 1, 0.5m);
    private static readonly bool[] Both = [false, true];

    /// <summary>What a night runs with, as Selection and Seating answer it; lists are joined so the record compares by value.</summary>
    private sealed record NightStrategies(
        string TableBuilding, string BuildTablesOpensWith, PointsPerRank Points, PointsPerRank? NightPoints, string Mode,
        string Phases, string MayHost, PointsPerRank HostCallPoints);

    /// <summary>What Build tables builds on a night with ballots: the points it builds with, each offer's points and the tables.</summary>
    private sealed record Built(PointsPerRank Points, string OfferPoints, string Tables);

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("ByHand", false, 40, DayOfWeek.Monday)]
    [InlineData("ByHand", true, 41, DayOfWeek.Monday)]
    [InlineData("Borda", false, 42, DayOfWeek.Tuesday)]
    [InlineData("Borda", true, 43, DayOfWeek.Tuesday)]
    [InlineData("Stv", false, 44, DayOfWeek.Wednesday)]
    [InlineData("Stv", true, 45, DayOfWeek.Wednesday)]
    public async Task A_change_to_the_club_defaults_after_a_night_opens_changes_none_of_its_strategies(string strategy, bool series, int inDays, DayOfWeek day)
    {
        using var organiser = await app.SignedInAsync("Alex Organiser");
        var opened = await SetDefaultsAsync(organiser, "Democracy", strategy, OpenedPoints);

        var night = series ? await OpenSeriesNightAsync(organiser, strategy, day) : await OpenOneOffNightAsync(organiser, inDays);
        await app.DeliverAsync();
        var before = await StrategiesAsync(night);
        Assert.Equal((strategy, strategy, Points(OpenedPoints), "Democracy"), (before.TableBuilding, before.BuildTablesOpensWith, before.Points, before.Mode));
        Assert.Equal(Points(OpenedPoints), before.HostCallPoints);
        Assert.NotEmpty(before.Phases);
        var builtBefore = await BuildAsync(app.Night, strategy);
        var seededBefore = await StrategiesAsync(app.Night);
        var hostCallBefore = await HostCallScreenPointsAsync(app.Night);
        Assert.NotEmpty(hostCallBefore);
        Assert.Contains(hostCallBefore, h => h.Points > 0);

        // The club's defaults change after the night opened: another strategy, points 4/2/1/0.5 and, where one is offered, another mode.
        var (otherStrategy, otherMode) = Others(strategy, before.Mode);
        Assert.NotEqual(before.Mode, otherMode);
        await SetDefaultsAsync(organiser, otherMode, otherStrategy, ChangedPoints, opened);
        using (var club = app.Services.CreateScope())
        {
            // The club's default mode really changed, so the night's phases and MayHost answers below are its own.
            Assert.Equal(otherMode, await club.ServiceProvider.GetRequiredService<ISelectionQueries>().GetClubSelectionModeAsync(Ct));
        }
        await app.DeliverAsync();

        Assert.Equal(before, await StrategiesAsync(night));
        Assert.Equal(seededBefore, await StrategiesAsync(app.Night));

        // The host call shows each host's games with the night's points, not the club's new ones.
        Assert.Equal(hostCallBefore, await HostCallScreenPointsAsync(app.Night));

        // Build tables builds on the night just opened with each strategy, from the night's own snapshot.
        await BuildEveryStrategyFromItsSnapshotAsync(night, Points(OpenedPoints));

        // Build tables builds with the night's points, not the club's new ones, and builds the same tables.
        var builtAfter = await BuildAsync(app.Night, strategy);
        Assert.Equal(builtBefore, builtAfter);
        Assert.Equal(seededBefore.Points, builtAfter.Points);
        Assert.NotEqual(Points(ChangedPoints), builtAfter.Points);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task A_night_not_yet_opened_opens_with_the_new_defaults()
    {
        using var organiser = await app.SignedInAsync("Alex Organiser");
        var opened = await SetDefaultsAsync(organiser, "Democracy", "Borda", OpenedPoints);
        var first = await OpenOneOffNightAsync(organiser, 60);
        await app.DeliverAsync();

        await SetDefaultsAsync(organiser, "Democracy", "Stv", ChangedPoints, opened);
        await app.DeliverAsync();
        var next = await OpenOneOffNightAsync(organiser, 61);
        await app.DeliverAsync();

        var (was, now) = (await StrategiesAsync(first), await StrategiesAsync(next));
        Assert.Equal(("Borda", "Borda", Points(OpenedPoints)), (was.TableBuilding, was.BuildTablesOpensWith, was.Points));
        Assert.Equal(("Stv", "Stv", Points(ChangedPoints), "Democracy"), (now.TableBuilding, now.BuildTablesOpensWith, now.Points, now.Mode));
        Assert.Equal(Points(ChangedPoints), now.HostCallPoints);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task A_night_opened_before_snapshots_were_kept_fixes_its_snapshot_once_and_keeps_it_after_the_defaults_change()
    {
        using var organiser = await app.SignedInAsync("Alex Organiser");
        var opened = await SetDefaultsAsync(organiser, "Democracy", "Borda", OpenedPoints);
        var night = await OpenOneOffNightAsync(organiser, 70);
        await app.DeliverAsync();

        // As if the night opened before snapshots were kept: neither Selection nor Seating holds anything for it.
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            await sp.GetRequiredService<SelectionDbContext>().NightSettings.Where(s => s.GameNightId == night).ExecuteDeleteAsync(Ct);
            var keys = new[] { $"night:{night.Value}:table-building", $"night:{night.Value}:points" };
            await sp.GetRequiredService<SeatingDbContext>().PlacementSettings.Where(s => keys.Contains(s.Key)).ExecuteDeleteAsync(Ct);
        }

        Assert.False(await HeldAsync(night));

        // The first read fixes the snapshot from the defaults in force, and stores it.
        var first = await StrategiesAsync(night);
        Assert.Equal(("Borda", Points(OpenedPoints), "Democracy"), (first.TableBuilding, first.Points, first.Mode));
        Assert.True(await HeldAsync(night));

        await SetDefaultsAsync(organiser, "Democracy", "Stv", ChangedPoints, opened);
        await app.DeliverAsync();

        Assert.Equal(first, await StrategiesAsync(night));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task The_picks_page_mode_of_an_opened_night_with_no_snapshot_fixes_it_and_keeps_it_after_the_default_mode_changes()
    {
        using var organiser = await app.SignedInAsync("Alex Organiser");
        var opened = await SetDefaultsAsync(organiser, "Democracy", "Borda", OpenedPoints);
        var night = await OpenOneOffNightAsync(organiser, 80);
        await app.DeliverAsync();
        using (var scope = app.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<SelectionDbContext>().NightSettings.Where(s => s.GameNightId == night).ExecuteDeleteAsync(Ct);
        }

        string first;
        using (var scope = app.Services.CreateScope())
        {
            first = await ModeNameAsync(scope.ServiceProvider, night);
        }

        var (_, otherMode) = Others("Borda", first);
        Assert.NotEqual(first, otherMode);
        await SetDefaultsAsync(organiser, otherMode, "Borda", OpenedPoints, opened);
        await app.DeliverAsync();

        using (var scope = app.Services.CreateScope())
        {
            Assert.Equal(first, await ModeNameAsync(scope.ServiceProvider, night));
        }
    }

    /// <summary>
    /// #115 FR-003: the phases of a night opened before snapshots keep their purposes after the club's default mode changes, as
    /// the change first fixes every open night. Reading the phases stores nothing: GameNights reads them inside its own turn.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task The_phases_of_an_opened_night_with_no_snapshot_keep_their_purposes_after_the_default_mode_changes()
    {
        using var organiser = await app.SignedInAsync("Alex Organiser");
        var opened = await SetDefaultsAsync(organiser, "Democracy", "Borda", OpenedPoints);
        var night = await OpenOneOffNightAsync(organiser, 90);
        await app.DeliverAsync();
        await ForgetSnapshotAsync(night);

        var before = await PhasesAsync(night);
        Assert.Equal([PhasePurpose.HostCall, PhasePurpose.Voting], before.Select(p => p.Purpose!.Value));
        using (var scope = app.Services.CreateScope())
        {
            Assert.Null(await scope.ServiceProvider.GetRequiredService<ISelectionRepository>().GetNightSettingsAsync(night, Ct));
        }

        await SetDefaultsAsync(organiser, "KitMode", "Borda", OpenedPoints, opened);

        Assert.Equal(before, await PhasesAsync(night));
    }

    /// <summary>
    /// Changing the club's default mode first fixes every open night that has no snapshot, read or not: here the opening
    /// event has not reached Selection when the default changes.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task An_open_night_nobody_has_read_keeps_the_mode_it_opened_with_when_the_default_mode_changes()
    {
        using var organiser = await app.SignedInAsync("Alex Organiser");
        await SetDefaultsAsync(organiser, "Democracy", "Borda", OpenedPoints);
        var night = await OpenOneOffNightAsync(organiser, 95);
        await ForgetSnapshotAsync(night); // opening it answers with its mode, which already fixes the snapshot

        // Through Selection alone: the club defaults screen also saves Seating's.
        using (var changing = app.Services.CreateScope())
        {
            Assert.True((await changing.ServiceProvider.GetRequiredService<ISetClubSelectionDefaults>().SetAsync("KitMode", Organiser, Ct)).IsSuccess);
        }
        await app.DeliverAsync();

        Assert.Equal([PhasePurpose.HostCall, PhasePurpose.Voting], (await PhasesAsync(night)).Select(p => p.Purpose!.Value));
        using var scope = app.Services.CreateScope();
        Assert.Equal("Democracy", await ModeNameAsync(scope.ServiceProvider, night));
    }

    /// <summary>
    /// #115: saving Seating's defaults asks Selection in one read which open nights have all their own points per rank. That read stores
    /// nothing in Selection; a night with no settings there gets the club's points, and one with all its own keeps them.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task Changing_the_points_fixes_open_nights_without_saving_Selections_settings()
    {
        using var organiser = await app.SignedInAsync("Alex Organiser");
        await SetDefaultsAsync(organiser, "Democracy", "Borda", OpenedPoints);
        var (none, holding, partly) = (await OpenOneOffNightAsync(organiser, 96), await OpenOneOffNightAsync(organiser, 97), await OpenOneOffNightAsync(organiser, 98));
        await app.DeliverAsync();
        using (var forget = app.Services.CreateScope())
        {
            var keys = new[] { none, holding, partly }.Select(n => $"night:{n.Value}:points").ToList();
            await forget.ServiceProvider.GetRequiredService<SeatingDbContext>().PlacementSettings.Where(s => keys.Contains(s.Key)).ExecuteDeleteAsync(Ct);
        }

        foreach (var night in new[] { none, holding, partly })
        {
            await ForgetSnapshotAsync(night);
        }

        using (var store = app.Services.CreateScope())
        {
            var repo = store.ServiceProvider.GetRequiredService<ISelectionRepository>();
            await repo.AddNightSettingsOnceAsync(GameKnights.Selection.Domain.Settings.NightSettings.Take(holding, new SelectionClubSettings("Democracy", 3, 3, 9, 8, 7, 6), DateTimeOffset.UtcNow), Ct);
            await repo.AddNightSettingsOnceAsync(GameKnights.Selection.Domain.Settings.NightSettings.Take(partly, new SelectionClubSettings("Democracy", 3, 3, 9, 8, 7), DateTimeOffset.UtcNow), Ct);
        }

        using (var changing = app.Services.CreateScope())
        {
            var saved = await changing.ServiceProvider.GetRequiredService<ISetClubTableBuildingDefaults>()
                .SetAsync(new ClubTableBuildingDefaults("Borda", Points(ChangedPoints), 3), Organiser, Ct);
            Assert.True(saved.IsSuccess, saved.Refusal?.Message);
        }

        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        Assert.Null(await sp.GetRequiredService<ISelectionRepository>().GetNightSettingsAsync(none, Ct));
        var stored = await sp.GetRequiredService<SeatingDbContext>().PlacementSettings.Where(s => s.Key.EndsWith(":points")).ToDictionaryAsync(s => s.Key, s => s.Value, Ct);
        Assert.Equal("3.0;2.0;1.0;0.5", stored[$"night:{none.Value}:points"]);
        Assert.Equal("3.0;2.0;1.0;0.5", stored[$"night:{partly.Value}:points"]);
        Assert.False(stored.ContainsKey($"night:{holding.Value}:points"));
        Assert.Equal(new PointsPerRank(9, 8, 7, 6), await sp.GetRequiredService<ISeatingQueries>().GetNightOpeningPointsAsync(holding, Ct));
    }

    /// <summary>
    /// #115: no night opens between the reading of the open nights and the saving of a new club default. One that is opening
    /// waits and takes the new default, whichever module's default is changing.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Category", "Integration")]
    public async Task A_night_opening_while_a_club_default_changes_waits_and_takes_the_new_one(bool tableBuilding)
    {
        using var organiser = await app.SignedInAsync("Alex Organiser");
        await SetDefaultsAsync(organiser, "Democracy", "Borda", OpenedPoints);
        await app.DeliverAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(tableBuilding ? 131 : 130);
        Task<GameNightId>? opening = null;
        var openedMeanwhile = false;

        async Task<GameNightId> OpenAsync()
        {
            using var other = app.Services.CreateScope();
            var opened = await other.ServiceProvider.GetRequiredService<IScheduleNights>().CreateOneOffAsync(new OneOffNightRequest(date, new TimeOnly(19, 0), null, "Opening meanwhile", null, null), Organiser, CancellationToken.None);
            return opened.Value!.Id;
        }

        using (var changing = app.Services.CreateScope())
        {
            var sp = changing.ServiceProvider;
            var nights = OpensAfterReading.Wrap(sp.GetRequiredService<IGameNightQueries>(), async () =>
            {
                // Another request: nothing of the change's own turn goes with it.
                using (ExecutionContext.SuppressFlow())
                {
                    opening = Task.Run(OpenAsync, CancellationToken.None);
                }

                openedMeanwhile = await Task.WhenAny(opening, Task.Delay(TimeSpan.FromSeconds(2), Ct)) == opening;
            });
            if (tableBuilding)
            {
                var set = (ISetClubTableBuildingDefaults)ActivatorUtilities.CreateInstance(sp, sp.GetRequiredService<ISetClubTableBuildingDefaults>().GetType(), nights);
                Assert.True((await set.SetAsync(new ClubTableBuildingDefaults("ByHand", Points(OpenedPoints), 3), Organiser, Ct)).IsSuccess);
            }
            else
            {
                var snapshots = ActivatorUtilities.CreateInstance<NightSettingsSnapshot>(sp, nights);
                var set = (ISetClubSelectionDefaults)ActivatorUtilities.CreateInstance(sp, sp.GetRequiredService<ISetClubSelectionDefaults>().GetType(), snapshots);
                Assert.True((await set.SetAsync("KitMode", Organiser, Ct)).IsSuccess);
            }
        }

        var night = await opening!;
        Assert.False(openedMeanwhile, "The night opened between the reading of the open nights and the saving of the new default.");
        await app.DeliverAsync();
        using var scope = app.Services.CreateScope();
        if (tableBuilding)
        {
            var key = $"night:{night.Value}:table-building";
            Assert.Equal("ByHand", (await scope.ServiceProvider.GetRequiredService<SeatingDbContext>().PlacementSettings.SingleAsync(s => s.Key == key, Ct)).Value);
        }
        else
        {
            Assert.Equal("KitMode", await ModeNameAsync(scope.ServiceProvider, night));
        }
    }

    /// <summary>#115: a night's settings already stored are kept when they are added again in a turn, and the rest of the turn still saves.</summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task Settings_added_again_in_a_turn_keep_the_first_and_the_turn_still_saves()
    {
        var (first, second) = (GameNightId.New(), GameNightId.New());
        static GameKnights.Selection.Domain.Settings.NightSettings Of(GameNightId night, string mode) =>
            GameKnights.Selection.Domain.Settings.NightSettings.Take(night, new SelectionClubSettings(mode, 3, 3), DateTimeOffset.UtcNow);
        using (var before = app.Services.CreateScope())
        {
            await before.ServiceProvider.GetRequiredService<ISelectionRepository>().AddNightSettingsOnceAsync(Of(first, "Democracy"), Ct);
        }

        using (var turn = app.Services.CreateScope())
        {
            var repo = turn.ServiceProvider.GetRequiredService<ISelectionRepository>();
            Assert.Equal("Democracy", await repo.InTurnAsync(async () =>
            {
                var kept = await repo.AddNightSettingsOnceAsync(Of(first, "KitMode"), Ct);
                await repo.AddNightSettingsOnceAsync(Of(second, "KitMode"), Ct);
                return kept.ToSettings().Mode;
            }, Ct));
        }

        using var scope = app.Services.CreateScope();
        var stored = scope.ServiceProvider.GetRequiredService<ISelectionRepository>();
        Assert.Equal("Democracy", (await stored.GetNightSettingsAsync(first, Ct))!.ToSettings().Mode);
        Assert.Equal("KitMode", (await stored.GetNightSettingsAsync(second, Ct))!.ToSettings().Mode);
    }

    /// <summary>GameNights' answers, with something done straight after the open nights are read.</summary>
    public class OpensAfterReading : System.Reflection.DispatchProxy
    {
        private IGameNightQueries _inner = null!;
        private Func<Task> _then = null!;

        public static IGameNightQueries Wrap(IGameNightQueries inner, Func<Task> then)
        {
            var proxy = Create<IGameNightQueries, OpensAfterReading>();
            ((OpensAfterReading)(object)proxy)._inner = inner;
            ((OpensAfterReading)(object)proxy)._then = then;
            return proxy;
        }

        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args) =>
            targetMethod!.Name == nameof(IGameNightQueries.GetOpenOrRestorableAsync) ? ReadThenAsync() : targetMethod.Invoke(_inner, args);

        private async Task<IReadOnlyList<(GameNightId Id, string? SelectionMode, string? TableBuilding)>> ReadThenAsync()
        {
            var open = await _inner.GetOpenOrRestorableAsync(CancellationToken.None);
            await _then();
            return open;
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task The_app_does_not_start_without_a_selection_mode()
    {
        await using var without = new AppWithNoMode();
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(async () => await without.InitializeAsync());
        Assert.Contains("No selection mode is registered", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The app with every selection mode taken out. The next thing the app makes as it starts would need a mode too, so here it
    /// refuses in other words: only the start-up check can give the message above.
    /// </summary>
    private sealed class AppWithNoMode : ClubApp
    {
        protected override void ConfigureServices(IServiceCollection services) => services.RemoveAll<ISelectionMode>()
            .Replace(ServiceDescriptor.Scoped<PhaseMessageOwners>(_ => throw new InvalidOperationException("Made before the start-up check.")));
    }

    /// <summary>The mode the night runs, as a screen finds it: from the night's settings.</summary>
    private static async Task<string> ModeNameAsync(IServiceProvider sp, GameNightId night)
    {
        var selection = sp.GetRequiredService<ISelectionQueries>();
        return selection.SelectionModeOf(await selection.GetNightSettingsAsync(night, Ct)).Name;
    }

    private async Task ForgetSnapshotAsync(GameNightId night)
    {
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SelectionDbContext>().NightSettings.Where(s => s.GameNightId == night).ExecuteDeleteAsync(Ct);
    }

    private async Task<IReadOnlyList<PhaseDto>> PhasesAsync(GameNightId night)
    {
        using var scope = app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISelectionQueries>().GetPhasesAsync(night, Ct);
    }

    /// <summary>
    /// #115 FR-008: GameNights says whether a night has opened. The opening event reaches Selection later, so a night read
    /// before then has no phases stored, and still fixes and keeps the mode it opened with.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task An_opened_night_keeps_its_mode_even_when_it_is_read_before_Selection_hears_it_opened()
    {
        using var organiser = await app.SignedInAsync("Alex Organiser");
        var opened = await SetDefaultsAsync(organiser, "Democracy", "Borda", OpenedPoints);
        var night = await OpenOneOffNightAsync(organiser, 85);
        await ForgetSnapshotAsync(night); // opening it answers with its mode, which already fixes the snapshot

        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            Assert.Empty(await sp.GetRequiredService<ISelectionRepository>().GetPhasesAsync(night, Ct));
            Assert.Equal("Democracy", await ModeNameAsync(sp, night));
            Assert.NotNull(await sp.GetRequiredService<ISelectionRepository>().GetNightSettingsAsync(night, Ct));
        }

        await SetDefaultsAsync(organiser, "KitMode", "Borda", OpenedPoints, opened);
        await app.DeliverAsync();

        using (var scope = app.Services.CreateScope())
        {
            Assert.Equal("Democracy", await ModeNameAsync(scope.ServiceProvider, night));
        }
    }

    /// <summary>A night GameNights does not know has not opened: its mode is the club's now, and nothing is stored for it.</summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task A_night_that_has_not_opened_previews_the_clubs_mode_and_stores_nothing()
    {
        using var organiser = await app.SignedInAsync("Alex Organiser");
        await SetDefaultsAsync(organiser, "Democracy", "Borda", OpenedPoints);
        var night = GameNightId.New();

        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        Assert.Equal("Democracy", await ModeNameAsync(sp, night));
        Assert.Equal("Democracy", (await sp.GetRequiredService<ISelectionQueries>().GetNightSettingsAsync(night, Ct)).Mode);
        Assert.Null(await sp.GetRequiredService<ISelectionRepository>().GetNightSettingsAsync(night, Ct));
    }

    /// <summary>Whether Selection's snapshot and Seating's fixed strategy and points are all stored for the night.</summary>
    private async Task<bool> HeldAsync(GameNightId night)
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var selection = await sp.GetRequiredService<ISelectionRepository>().GetNightSettingsAsync(night, Ct) is not null;
        var keys = new[] { $"night:{night.Value}:table-building", $"night:{night.Value}:points" };
        var seating = await sp.GetRequiredService<SeatingDbContext>().PlacementSettings.CountAsync(s => keys.Contains(s.Key), Ct) == 2;
        return selection && seating;
    }

    private static PointsPerRank Points(BordaWeights w) => new(w.First, w.Second, w.Third, w.Ok);

    private static async Task<ClubDefaultsView> SetDefaultsAsync(HttpClient organiser, string mode, string strategy, BordaWeights points, ClubDefaultsView? start = null)
    {
        start ??= (await organiser.GetFromJsonAsync<ClubDefaultsView>("/api/club/defaults", Ct))!;
        var set = start with { SelectionMode = mode, TableBuilding = strategy, Points = points };
        var saved = await organiser.PutAsJsonAsync("/api/club/defaults", set, Ct);
        Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync(Ct));
        return set;
    }

    private (string Strategy, string Mode) Others(string strategy, string mode)
    {
        var strategies = app.Services.GetRequiredService<OptionRegistry<ITableBuildingStrategy>>().All.Select(s => s.Name);
        var modes = app.Services.GetRequiredService<OptionRegistry<ISelectionMode>>().All.Select(m => m.Name).ToList();
        return (strategies.First(s => s != strategy), modes.FirstOrDefault(m => m != mode) ?? mode);
    }

    private static async Task<GameNightId> OpenOneOffNightAsync(HttpClient organiser, int inDays)
    {
        var made = await organiser.PostAsJsonAsync("/api/game-nights", new OneOffNightRequest(
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(inDays), new TimeOnly(19, 0), null, $"Snapshot one-off {inDays}", null, null), Ct);
        Assert.True(made.IsSuccessStatusCode, await made.Content.ReadAsStringAsync(Ct));
        return (await made.Content.ReadFromJsonAsync<GameNightDto>(Ct))!.Id;
    }

    private async Task<GameNightId> OpenSeriesNightAsync(HttpClient organiser, string strategy, DayOfWeek day)
    {
        var first = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        while (first.DayOfWeek != day) { first = first.AddDays(1); }
        var made = await organiser.PostAsJsonAsync("/api/series", new SeriesRequest(
            $"Snapshot series {strategy}", day, 1, new TimeOnly(19, 0), new TimeOnly(22, 0), null, null, first, null, null,
            SelectionMode: "Democracy", TableBuilding: strategy), Ct);
        Assert.True(made.IsSuccessStatusCode, await made.Content.ReadAsStringAsync(Ct));
        var id = (await made.Content.ReadFromJsonAsync<GameNightSeriesDto>(Ct))!.Id;
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IOpenNextNights>().OpenDueAsync(Ct);
        var upcoming = await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct);
        return upcoming.Single(n => n.SeriesId == id).Id;
    }

    /// <summary>Runs <paramref name="strategy"/> on the night as Build tables does and answers what it built with.</summary>
    private async Task<Built> BuildAsync(GameNightId night, string strategy)
    {
        using var scope = app.Services.CreateScope();
        var arrange = scope.ServiceProvider.GetRequiredService<IArrangeSeating>();
        var proposed = await arrange.ProposeAsync(night, strategy, null, Organiser, Ct);
        Assert.True(proposed.IsSuccess, proposed.Refusal?.Message);
        var proposal = proposed.Value!.Proposals!.Where(p => p.Strategy == strategy).OrderBy(p => p.At).Last();
        var voters = (await arrange.GetVotersAsync(night, Organiser, Ct)).Value!;
        Assert.NotEmpty(voters.Ballots);

        // Each offer's points are the points it builds with, applied to the ballots.
        foreach (var offer in voters.Offers)
        {
            var p = voters.Points;
            Assert.Equal(p.First * offer.First.Count + p.Second * offer.Second.Count + p.Third * offer.Third.Count + p.Ok * offer.Ok.Count, offer.Points);
        }

        return new Built(
            voters.Points,
            string.Join(";", voters.Offers.Select(o => $"{o.OfferId}={o.Points}")),
            string.Join(";", proposal.Tables.Select(t => $"{t.TableNo}:{t.GameId.Value}:{t.Host.Value}:{string.Join(",", t.Seats.Select(s => s.Value))}")));
    }

    /// <summary>Each host's games and points as the host call shows them to that host (User Story 1: the host-call points).</summary>
    private async Task<List<(string Host, string Game, decimal Points)>> HostCallScreenPointsAsync(GameNightId night)
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var hosts = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct)).SelectMany(o => o.Hosts.Select(h => h.Host)).Distinct().ToList();
        var screen = sp.GetRequiredService<HostCallScreen>();
        var shown = new List<(string Host, string Game, decimal Points)>();
        foreach (var host in hosts)
        {
            var view = await screen.GetForAsync(night, new HostCallRequest(host, host, Channel.SignedIn, IncludePoints: true), Ct);
            Assert.True(view.Ok, view.Message);
            shown.AddRange(view.Value!.Mine.Select(m => (host.Value.ToString(), m.Game.Name, m.Points!.Value)));
        }

        return [.. shown.OrderBy(s => s.Item1, StringComparer.Ordinal).ThenBy(s => s.Game, StringComparer.Ordinal)];
    }

    /// <summary>Runs ByHand, Borda and Stv on the night as Build tables does; each builds with the night's own points.</summary>
    private async Task BuildEveryStrategyFromItsSnapshotAsync(GameNightId night, PointsPerRank points)
    {
        foreach (var strategy in new[] { "ByHand", "Borda", "Stv" })
        {
            using var scope = app.Services.CreateScope();
            var arrange = scope.ServiceProvider.GetRequiredService<IArrangeSeating>();
            var proposed = await arrange.ProposeAsync(night, strategy, null, Organiser, Ct);
            Assert.True(proposed.IsSuccess, $"{strategy}: {proposed.Refusal?.Message}");
            Assert.Contains(proposed.Value!.Proposals ?? [], p => p.Strategy == strategy);
            var voters = (await arrange.GetVotersAsync(night, Organiser, Ct)).Value!;
            Assert.Equal(points, voters.Points);
        }
    }

    private async Task<NightStrategies> StrategiesAsync(GameNightId night)
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var arrange = sp.GetRequiredService<IArrangeSeating>();
        var voters = await arrange.GetVotersAsync(night, Organiser, Ct);
        Assert.True(voters.IsSuccess, voters.Refusal?.Message);
        var draft = await arrange.GetDraftAsync(night, Organiser, Ct);
        Assert.True(draft.IsSuccess, draft.Refusal?.Message);
        var selection = sp.GetRequiredService<ISelectionQueries>();
        var seating = sp.GetRequiredService<ISeatingQueries>();
        var phases = await selection.GetPhaseListAsync(night, Ct);
        var chosen = await sp.GetRequiredService<SelectionOptions>().ChosenAsync(night, Ct);
        var mayHost = from member in Both
                      from organiser in Both
                      from open in Both
                      select chosen.HostSelection.MayHost(new HostCandidate(member, organiser, open), chosen.Club)?.Code ?? "yes";
        return new NightStrategies(
            await seating.GetNightTableBuildingAsync(night, Ct),
            voters.Value!.DefaultStrategy,
            voters.Value.Points,
            draft.Value!.NightPoints,
            (await selection.GetNightSettingsAsync(night, Ct)).Mode,
            string.Join(";", phases.Select(p => $"{p.Id}:{p.RunBy}")),
            $"{chosen.HostSelection.Name}:{string.Join(",", mayHost)}",
            await seating.GetNightPointsAsync(night, Ct) ?? await seating.GetNightOpeningPointsAsync(night, Ct));
    }
}
