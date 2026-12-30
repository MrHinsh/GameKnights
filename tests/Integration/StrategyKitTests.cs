using System.Net.Http.Json;
using System.Reflection;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Data;
using Microsoft.EntityFrameworkCore;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Settings;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel.Options;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #55 WP4 (#115) FR-004: the strategy kit. Every option the host registers in Selection's and Seating's strategy
/// registries runs through the same checks for its slot: its settings record builds with defaults; it survives a
/// round trip through the night's snapshot store; a table building strategy never seats more than a game's maximum;
/// and a strategy the night did not choose shows nothing on that night. The kit finds strategies through the
/// registries, so a new one is checked without any edit here. Its host also registers one strategy of its own in
/// each selection slot that no mode chooses, so "a strategy the night did not choose" is never an empty set.
/// </summary>
[Trait("Category", "Integration")]
public class StrategyKitTests(StrategyKitTests.App app) : IClassFixture<StrategyKitTests.App>
{
    public sealed class App : ClubApp
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            services.AddSingleton<IHostSelectionPolicy, KitOnlyHostSelection>();
            services.AddSingleton<IGameOfferingPolicy, KitOnlyGameOffering>();
            services.AddSingleton<IParticipantChoicePolicy, KitOnlyParticipantChoice>();
            services.AddSingleton<ISelectionMode, KitOnlyMode>();
        }
    }

    /// <summary>The settings of the kit's own strategies: none.</summary>
    public sealed record KitOnlySettings;

    /// <summary>A message the kit's strategies declare. Notifications knows only its own kinds, so each takes one no registered strategy declares.</summary>
    private static PhaseMessage KitMessage(string kind) =>
        new(kind, PhaseMessageTrigger.Opened, "Kit only", "Kit only", "Kit only", PhaseMessageLink.NightPage, "Kit only", "Kit only", 99);

    /// <summary>A selection mode no night here chooses: two phases of its own, run by the kit's own strategies.</summary>
    public sealed class KitOnlyMode : ISelectionMode
    {
        public string Name => "KitOnlyMode";
        public OptionDescription Description { get; } = new("Kit only mode", "Only the strategy kit registers it.", ["Host call", "Voting"]);
        public Type SettingsType => typeof(KitOnlySettings);
        public bool PicksFillInOrder => false;
        public SelectionStages Stages(SelectionClubSettings club) => new("KitOnlyHostSelection", "KitOnlyGameOffering", "KitOnlyParticipantChoice");
        public IReadOnlyList<ModePhase> Phases(SelectionClubSettings club) => [new("KitOnlyPhase", SelectionStage.HostSelection, PhasePurpose.HostCall), new("KitOnlyVote", SelectionStage.ParticipantChoice, PhasePurpose.Voting)];
    }

    /// <summary>A host selection no mode chooses; it refuses everyone and sends a message of its own.</summary>
    public sealed class KitOnlyHostSelection : IHostSelectionPolicy
    {
        public string Name => "KitOnlyHostSelection";
        public OptionDescription Description { get; } = new("Kit only host selection", "Only the strategy kit registers it.", []);
        public Type SettingsType => typeof(KitOnlySettings);
        public IReadOnlyList<PhaseMessage> Messages { get; } = [KitMessage("NightMoved")];
        public Refusal? MayHost(HostCandidate candidate, SelectionClubSettings club) => Refuse.Forbidden("kit-only", "Kit only.");
    }

    /// <summary>A game offering no mode chooses; it refuses every offer and sends a message of its own.</summary>
    public sealed class KitOnlyGameOffering : IGameOfferingPolicy
    {
        public string Name => "KitOnlyGameOffering";
        public OptionDescription Description { get; } = new("Kit only game offering", "Only the strategy kit registers it.", []);
        public Type SettingsType => typeof(KitOnlySettings);
        public IReadOnlyList<PhaseMessage> Messages { get; } = [KitMessage("RoleChanged")];
        public Result<NewOffer> Offer(IReadOnlyList<OfferState> hostsActive, GameId game, PlayerRange bgg, int? min, int? max, bool preferred, SelectionClubSettings club) =>
            Refuse.Forbidden("kit-only", "Kit only.");
        public int AllowedMax(OfferState offer, PlayerRange bgg) => 0;
        public Result<PlayerRange> SetPlayers(OfferState offer, PlayerRange bgg, int min, int max) => Refuse.Forbidden("kit-only", "Kit only.");
        public Result<ExpansionDto> AddExpansion(OfferState offer, ExpansionDto expansion) => Refuse.Forbidden("kit-only", "Kit only.");
        public Result<(ExpansionDto Removed, PlayerRange Players)> RemoveExpansion(OfferState offer, PlayerRange bgg, string name) => Refuse.Forbidden("kit-only", "Kit only.");
    }

    /// <summary>A participant choice no mode chooses; it refuses every ballot and sends a message of its own.</summary>
    public sealed class KitOnlyParticipantChoice : IParticipantChoicePolicy
    {
        public string Name => "KitOnlyParticipantChoice";
        public OptionDescription Description { get; } = new("Kit only participant choice", "Only the strategy kit registers it.", []);
        public Type SettingsType => typeof(KitOnlySettings);
        public IReadOnlyList<PhaseMessage> Messages { get; } = [KitMessage("NameClaimed")];
        public Refusal? Validate(IReadOnlyList<GameId> ranks, IReadOnlyCollection<GameId> ok, IReadOnlyCollection<GameId> no, IReadOnlySet<GameId> offered, SelectionClubSettings club) =>
            Refuse.Forbidden("kit-only", "Kit only.");
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private T Registry<T>() where T : notnull => app.Services.GetRequiredService<T>();

    /// <summary>Every strategy in the host's registries, by slot.</summary>
    private IEnumerable<(string Slot, IOption Option)> Strategies() =>
        Registry<OptionRegistry<ISelectionMode>>().All.Select(o => ("Mode", (IOption)o))
            .Concat(Registry<OptionRegistry<IHostSelectionPolicy>>().All.Select(o => ("HostSelection", (IOption)o)))
            .Concat(Registry<OptionRegistry<IGameOfferingPolicy>>().All.Select(o => ("GameOffering", (IOption)o)))
            .Concat(Registry<OptionRegistry<IParticipantChoicePolicy>>().All.Select(o => ("ParticipantChoice", (IOption)o)))
            .Concat(Registry<OptionRegistry<ITableBuildingStrategy>>().All.Select(o => ("TableBuilding", (IOption)o)));

    [Fact]
    [Trait("Category", "Integration")]
    public void The_kit_finds_every_strategy_slot_in_the_registries()
    {
        var slots = Strategies().Select(s => s.Slot).Distinct().ToList();
        Assert.Equal(["Mode", "HostSelection", "GameOffering", "ParticipantChoice", "TableBuilding"], slots);
        Assert.True(Registry<OptionRegistry<ITableBuildingStrategy>>().All.Count >= 3);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void Every_strategys_settings_build_with_defaults()
    {
        Assert.All(Strategies(), s =>
        {
            var ctor = s.Option.SettingsType.GetConstructors().FirstOrDefault(c => c.GetParameters().All(p => p.HasDefaultValue));
            Assert.True(ctor is not null, $"{s.Slot} {s.Option.Name}: {s.Option.SettingsType.Name} has a setting with no default.");
            Assert.NotNull(ctor!.Invoke(ctor.GetParameters().Select(p => p.DefaultValue).ToArray()));
        });
    }

    /// <summary>The fields a night's selection snapshot stores.</summary>
    private static readonly PropertyInfo[] SnapshotFields =
        typeof(SelectionClubSettings).GetProperties().Where(p => p.Name != "EqualityContract").ToArray();

    private static bool IsSnapshotField(string? name) =>
        SnapshotFields.Any(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>An option's settings record with every default.</summary>
    private static object Defaults(Type settings)
    {
        var ctor = settings.GetConstructors().First(c => c.GetParameters().All(p => p.HasDefaultValue));
        return ctor.Invoke(ctor.GetParameters().Select(p => p.DefaultValue).ToArray());
    }

    /// <summary>
    /// An option's settings record built from a snapshot: its own static <c>From</c> where it has one, else its
    /// constructor, each parameter named like a stored field taking that field's value and the rest their defaults.
    /// Null when the record has no stored field to take.
    /// </summary>
    private static object? SettingsFrom(IOption option, SelectionClubSettings snapshot)
    {
        if (option.SettingsType.GetMethod("From", BindingFlags.Public | BindingFlags.Static, [typeof(SelectionClubSettings)]) is { } from)
        {
            return from.Invoke(null, [snapshot])!;
        }

        var ctor = option.SettingsType.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
        var parameters = ctor.GetParameters();
        if (!parameters.Any(p => IsSnapshotField(p.Name)))
        {
            return null;
        }

        return ctor.Invoke(parameters.Select(p =>
            SnapshotFields.FirstOrDefault(f => string.Equals(f.Name, p.Name, StringComparison.OrdinalIgnoreCase)) is { } field ? field.GetValue(snapshot) : p.DefaultValue).ToArray());
    }
    [Fact]
    [Trait("Category", "Integration")]
    public async Task Every_selection_strategys_settings_survive_a_round_trip_through_the_nights_snapshot_store()
    {
        var hosts = Registry<OptionRegistry<IHostSelectionPolicy>>().All.Select(o => o.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var offering = Registry<OptionRegistry<IGameOfferingPolicy>>().All.Select(o => o.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var choice = Registry<OptionRegistry<IParticipantChoicePolicy>>().All.Select(o => o.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var mode in Registry<OptionRegistry<ISelectionMode>>().All)
        {
            // Values other than every default, so a value lost or swapped on the way shows.
            var written = new SelectionClubSettings(Mode: mode.Name, MaxNominationsPerHost: 2, MaxRanks: 4, BordaFirst: 5, BordaSecond: 3, BordaThird: 1.5m, BordaOk: 0.25m);
            var night = GameNightId.New();
            using (var write = app.Services.CreateScope())
            {
                await write.ServiceProvider.GetRequiredService<ISelectionRepository>().AddNightSettingsOnceAsync(NightSettings.Take(night, written, DateTimeOffset.UtcNow), Ct);
            }

            SelectionClubSettings back;
            using (var read = app.Services.CreateScope())
            {
                back = (await read.ServiceProvider.GetRequiredService<ISelectionRepository>().GetNightSettingsAsync(night, Ct))!.ToSettings();
            }

            Assert.Equal(written, back);

            // Every field the snapshot stores, as written and as read back from the store in a fresh scope, for each
            // option that reads the snapshot; each written value differs from its default, so a lost value shows.
            var fields = typeof(SelectionClubSettings).GetProperties().Where(p => p.Name != "EqualityContract").ToList();
            var defaults = new SelectionClubSettings();
            // The mode is each registered mode in turn, the default one among them; every other field is off its default.
            Assert.All(fields.Where(p => p.Name != nameof(SelectionClubSettings.Mode)), p => Assert.NotEqual(p.GetValue(defaults), p.GetValue(written)));
            Assert.All(Strategies().Where(s => s.Slot != "TableBuilding"), s =>
            {
                foreach (var field in fields)
                {
                    Assert.True(Equals(field.GetValue(written), field.GetValue(back)),
                        $"{s.Slot} {s.Option.Name}: the snapshot's {field.Name} changes on a round trip through the store ({mode.Name}).");
                }

                // Its typed settings, built from what was written and from what was read back.
                var fromWritten = SettingsFrom(s.Option, written);
                var fromBack = SettingsFrom(s.Option, back);
                if (fromWritten is null)
                {
                    // It stores nothing: no field of its settings record is one the snapshot holds.
                    Assert.Null(fromBack);
                    var takes = s.Option.SettingsType.GetProperties().Where(p => p.Name != "EqualityContract" && IsSnapshotField(p.Name)).Select(p => p.Name).ToList();
                    Assert.True(takes.Count == 0, $"{s.Slot} {s.Option.Name}: {string.Join(", ", takes)} is stored in the snapshot but its settings are not built from it.");
                }
                else
                {
                    Assert.True(Equals(fromWritten, fromBack), $"{s.Slot} {s.Option.Name}: its settings change on a round trip through the night's snapshot ({mode.Name}).");
                    Assert.True(!Equals(Defaults(s.Option.SettingsType), fromWritten), $"{s.Slot} {s.Option.Name}: its settings take nothing the snapshot stores ({mode.Name}).");
                }

                if (s.Option is ISelectionMode m)
                {
                    Assert.Equal(m.Stages(written), m.Stages(back));
                }
            });

            var stages = mode.Stages(back);
            Assert.Contains(stages.HostSelection, hosts);
            Assert.Contains(stages.GameOffering, offering);
            Assert.Contains(stages.ParticipantChoice, choice);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Every_table_building_strategy_survives_a_round_trip_through_the_night_and_the_others_show_nothing_there()
    {
        var registry = Registry<OptionRegistry<ITableBuildingStrategy>>();
        var all = registry.All.Select(s => s.Name).ToList();
        var organiser = app.Accounts["Alex Organiser"];
        using var screen = await app.SignedInAsync("Alex Organiser");

        // The points every night opened below fixes in Seating's night store: none of them the default.
        var start = (await screen.GetFromJsonAsync<GameKnights.Membership.Contracts.ClubDefaultsView>("/api/club/defaults", Ct))!;
        var stored = new PointsPerRank(5, 3, 1.5m, 0.25m);
        Assert.NotEqual(new PointsPerRank(), stored);
        var saved = await screen.PutAsJsonAsync("/api/club/defaults", start with { Points = new(stored.First, stored.Second, stored.Third, stored.Ok) }, Ct);
        Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync(Ct));
        await app.DeliverAsync();
        var inDays = 80;
        foreach (var strategy in all)
        {
            GameNightId night;
            using (var scope = app.Services.CreateScope())
            {
                var opened = await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
                    new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(inDays++), new TimeOnly(19, 0), null, $"Kit {strategy}", null, null, TableBuilding: strategy),
                    organiser, Ct);
                Assert.True(opened.IsSuccess, opened.Refusal?.Message);
                night = opened.Value!.Id;
            }

            await app.DeliverAsync();

            // The round trip goes through Seating's night store: the stored rows, then a fresh scope reading them back.
            using (var store = app.Services.CreateScope())
            {
                var held = await store.ServiceProvider.GetRequiredService<SeatingDbContext>().PlacementSettings.AsNoTracking()
                    .Where(s => s.Key.StartsWith($"night:{night.Value}:")).ToDictionaryAsync(s => s.Key, s => s.Value, Ct);
                Assert.Equal(strategy, held[$"night:{night.Value}:table-building"]);
                Assert.True(held.ContainsKey($"night:{night.Value}:points"), $"{strategy}: the night's points are not in Seating's night store.");
            }

            using (var read = app.Services.CreateScope())
            {
                var queries = read.ServiceProvider.GetRequiredService<ISeatingQueries>();
                var back = await queries.GetNightTableBuildingAsync(night, Ct);
                Assert.Equal(strategy, back);
                // Its settings record is the one the stored name resolves to.
                Assert.Equal(registry.Get(strategy).SettingsType, registry.Get(back).SettingsType);
                Assert.Equal(Defaults(registry.Get(strategy).SettingsType), Defaults(registry.Get(back).SettingsType));
                var voters = (await read.ServiceProvider.GetRequiredService<IArrangeSeating>().GetVotersAsync(night, organiser, Ct)).Value!;
                Assert.Equal(stored, await queries.GetNightOpeningPointsAsync(night, Ct));
                Assert.Equal(stored, voters.Points);
            }

            // What Build tables shows for the night, after running its strategy there: it opens with that strategy,
            // and nothing on it comes from another.
            var proposed = await screen.PostAsJsonAsync($"/api/game-nights/{night.Value}/seating/proposals", new { Strategy = strategy }, Ct);
            Assert.True(proposed.IsSuccessStatusCode, await proposed.Content.ReadAsStringAsync(Ct));
            var shown = (await screen.GetFromJsonAsync<BuildTablesView>($"/api/game-nights/{night.Value}/seating/voters", Ct))!;
            var display = shown.Strategies.ToDictionary(s => s.Name, s => s.DisplayName);
            Assert.Equal(strategy, shown.DefaultStrategy);
            Assert.NotEmpty(shown.Proposals ?? []);
            Assert.All(shown.Proposals ?? [], p => Assert.Equal(display[strategy], p.Strategy));
            foreach (var other in all.Where(o => o != strategy))
            {
                Assert.NotEqual(other, shown.DefaultStrategy);
                Assert.DoesNotContain(shown.Proposals ?? [], p => p.Strategy == display[other] || p.Strategy == other);
            }
        }
    }

    /// <summary>
    /// The club API as get_my_picks uses it, answering only what that tool reads: the person's ballot (none yet) and
    /// what can be picked, fetched from the host by a signed-in client.
    /// </summary>
    public class PicksApi : System.Reflection.DispatchProxy
    {
        public HttpClient Client { get; set; } = null!;
        public PersonId Person { get; set; }
        /// <summary>What can be picked can't be read.</summary>
        public bool NightRefused { get; set; }
        /// <summary>A ballot was sent to be saved.</summary>
        public bool Saved { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            var night = (Guid)args![0]!;
            return targetMethod!.Name switch
            {
                "GetMyBallotAsync" => Task.FromResult(new ApiResult<BallotView>(new BallotView(Person.Value, [], [], [], null))),
                "SaveMyBallotAsync" => Save(),
                "GetOfferedGamesToPickAsync" => NightRefused ? Task.FromResult(ApiResult<OfferedGamesToPickView>.Fail("not-found", "No such night.")) : ToPickAsync(night),
                _ => throw new NotSupportedException(targetMethod.Name),
            };
        }

        private Task<ApiResult<BallotView>> Save()
        {
            Saved = true;
            return Task.FromResult(new ApiResult<BallotView>(new BallotView(Person.Value, [], [], [], null)));
        }

        private async Task<ApiResult<OfferedGamesToPickView>> ToPickAsync(Guid night) =>
            new((await Client.GetFromJsonAsync<OfferedGamesToPickView>($"/api/me/nights/{night}/offered-games/to-pick"))!);
    }

    /// <summary>When what can be picked can't be read, get_my_picks and set_my_picks are refused with the night's own reason, and nothing is saved.</summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task The_picks_tools_are_refused_and_save_nothing_when_the_night_cannot_be_read()
    {
        var api = System.Reflection.DispatchProxy.Create<GameKnights.Api.Client.IClubApi, PicksApi>();
        ((PicksApi)(object)api).NightRefused = true;

        var read = await Assert.ThrowsAnyAsync<Exception>(() => GameKnights.Selection.Mcp.GameChoiceTools.GetMyPicks(api, Guid.NewGuid(), Ct));
        Assert.Contains("No such night.", read.Message, StringComparison.Ordinal);
        var set = await Assert.ThrowsAnyAsync<Exception>(() => GameKnights.Selection.Mcp.GameChoiceTools.SetMyPicks(api, Guid.NewGuid(), [], null, ct: Ct));
        Assert.Contains("No such night.", set.Message, StringComparison.Ordinal);
        Assert.False(((PicksApi)(object)api).Saved);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Every_selection_mode_tells_My_picks_and_get_my_picks_how_picks_fill()
    {
        var organiser = app.Accounts["Alex Organiser"];
        using var screen = await app.SignedInAsync("Alex Organiser");
        var api = System.Reflection.DispatchProxy.Create<GameKnights.Api.Client.IClubApi, PicksApi>();
        ((PicksApi)(object)api).Client = screen;
        ((PicksApi)(object)api).Person = organiser;
        var seen = new HashSet<bool>();
        var views = new HashSet<bool>();
        var inDays = 100;
        foreach (var mode in Registry<OptionRegistry<ISelectionMode>>().All)
        {
            GameNightId night;
            using (var scope = app.Services.CreateScope())
            {
                var opened = await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
                    new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(inDays++), new TimeOnly(19, 0), null, $"Kit picks {mode.Name}", null, null),
                    organiser, Ct);
                Assert.True(opened.IsSuccess, opened.Refusal?.Message);
                night = opened.Value!.Id;
                // The night's snapshot runs this mode: taken before the night's opening is delivered, which keeps it.
                await scope.ServiceProvider.GetRequiredService<ISelectionRepository>().AddNightSettingsOnceAsync(
                    NightSettings.Take(night, new SelectionClubSettings(Mode: mode.Name), DateTimeOffset.UtcNow), Ct);
            }

            await app.DeliverAsync();

            var page = (await screen.GetFromJsonAsync<OpenLinkView>($"/api/me/nights/{night.Value}", Ct))!;
            Assert.True(mode.PicksFillInOrder == page.PicksFillInOrder, $"{mode.Name}: the picks page says PicksFillInOrder {page.PicksFillInOrder}.");
            var picks = await GameKnights.Selection.Mcp.GameChoiceTools.GetMyPicks(api, night.Value, Ct);
            Assert.True(mode.PicksFillInOrder == picks.PicksFillInOrder, $"{mode.Name}: get_my_picks says PicksFillInOrder {picks.PicksFillInOrder}.");
            seen.Add(mode.PicksFillInOrder);

            // Asked for whole, a night opens so only when its mode brings a view of its own; any other opens on the Night page.
            var bringsView = app.Services.GetRequiredService<GameKnights.Api.Client.Screens.ScreenAreas>().For(GameKnights.Api.Client.Screens.ScreenAreas.NightView, mode.Name) is not null;
            var whole = (await screen.GetFromJsonAsync<OpenLinkView>($"/api/n/{Uri.EscapeDataString(app.Link)}/nights/{night.Value}?openAs=whole-night", Ct))!;
            Assert.Equal((mode.Name, bringsView ? GameKnights.People.Contracts.NightPresentation.WholeNight : GameKnights.People.Contracts.NightPresentation.Guided), (mode.Name, whole.OpensAs));
            views.Add(bringsView);
        }

        // A mode whose picks fill in order and one whose do not (the kit's own) both ran.
        Assert.Equal(2, seen.Count);
        // So did one that brings its own view of the night and one that does not.
        Assert.Equal(2, views.Count);
    }

    /// <summary>#115: Selection's rules and the screens find the host call and voting by purpose, so a mode declares exactly one phase for each.</summary>
    [Fact]
    [Trait("Category", "Integration")]
    public void Every_registered_mode_declares_exactly_one_phase_for_each_purpose() =>
        Assert.All(Registry<OptionRegistry<ISelectionMode>>().All, m => Assert.Equal(
            Enum.GetValues<PhasePurpose>(), m.Phases(new SelectionClubSettings(Mode: m.Name)).Select(p => p.Purpose).Order()));

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("", 120)]
    [InlineData("NoSuchMode", 121)]
    public async Task A_night_whose_mode_is_empty_or_unknown_runs_the_first_registered_mode(string mode, int inDays)
    {
        var organiser = app.Accounts["Alex Organiser"];
        var modes = Registry<OptionRegistry<ISelectionMode>>().All;
        Assert.DoesNotContain(modes, m => m.Name == mode);
        var first = modes.First();
        // The kit's own mode is registered after the host's, and differs from it, so a wrong fallback shows.
        Assert.Contains(modes.Skip(1), m => m.PicksFillInOrder != first.PicksFillInOrder);
        GameNightId night;
        using (var scope = app.Services.CreateScope())
        {
            var opened = await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
                new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(inDays), new TimeOnly(19, 0), null, $"Kit fallback {mode}", null, null),
                organiser, Ct);
            Assert.True(opened.IsSuccess, opened.Refusal?.Message);
            night = opened.Value!.Id;
            await scope.ServiceProvider.GetRequiredService<ISelectionRepository>().AddNightSettingsOnceAsync(
                NightSettings.Take(night, new SelectionClubSettings(Mode: mode), DateTimeOffset.UtcNow), Ct);
        }

        await app.DeliverAsync();

        using (var read = app.Services.CreateScope())
        {
            var listed = (await read.ServiceProvider.GetRequiredService<ISelectionQueries>().GetPhaseListAsync(night, Ct)).Select(p => p.Id);
            Assert.Equal(first.Phases(new SelectionClubSettings()).Select(p => p.Id), listed);

            // MayHost, nominations and ballots all run the first mode's stages, and none of them throws.
            var chosen = await read.ServiceProvider.GetRequiredService<SelectionOptions>().ChosenAsync(night, Ct);
            var expected = first.Stages(new SelectionClubSettings());
            Assert.Equal(expected.HostSelection, chosen.HostSelection.Name);
            Assert.Equal(expected.GameOffering, chosen.GameOffering.Name);
            Assert.Equal(expected.ParticipantChoice, chosen.ParticipantChoice.Name);
            Assert.Null(chosen.HostSelection.MayHost(new HostCandidate(true, true, true), chosen.Club));
        }

        var phaseIds = first.Phases(new SelectionClubSettings()).Select(p => p.Id).ToList();
        GameId game;
        using (var act = app.Services.CreateScope())
        {
            var sp = act.ServiceProvider;
            // A night's first phase may already be open; open it if not.
            await sp.GetRequiredService<IControlPhases>().OpenAsync(night, phaseIds[0], organiser, Ct);
            game = app.Offered[0];
            var nominated = await sp.GetRequiredService<INominate>()
                .NominateAsync(new NominateRequest(night, game, false, null, null), organiser, organiser, Channel.SignedIn, Ct);
            Assert.True(nominated.IsSuccess, nominated.Refusal?.Message);
        }

        await app.DeliverAsync();

        using (var vote = app.Services.CreateScope())
        {
            var sp = vote.ServiceProvider;
            var opened = await sp.GetRequiredService<IControlPhases>().OpenAsync(night, phaseIds[^1], organiser, Ct);
            Assert.True(opened.IsSuccess, opened.Refusal?.Message);
            var cast = await sp.GetRequiredService<IRankOfferedGames>()
                .CastAsync(night, organiser, [game], [], [], organiser, Channel.SignedIn, Ct);
            Assert.True(cast.IsSuccess, cast.Refusal?.Message);
        }

        using var screen = await app.SignedInAsync("Alex Organiser");
        var page = (await screen.GetFromJsonAsync<OpenLinkView>($"/api/me/nights/{night.Value}", Ct))!;
        Assert.Equal(first.PicksFillInOrder, page.PicksFillInOrder);

        // #115: every answer about the night names the mode it runs, and what is stored stays as it was.
        Assert.Equal(first.Name, page.Mode);
        // The app registers Democracy first; its own answer refuses a night of any other mode with 404.
        Assert.Equal("Democracy", first.Name);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await screen.GetAsync($"/api/nights/{night.Value}/democracy", Ct)).StatusCode);
        using var after = app.Services.CreateScope();
        var known = (await after.ServiceProvider.GetRequiredService<IGameNightQueries>().GetAsync(night, Ct))!;
        var offered = after.ServiceProvider.GetRequiredService<IOfferedNightStrategies>();
        Assert.Equal(first.Name, (await offered.AnswerAsync(known, Ct)).SelectionMode);
        Assert.Equal(first.Name, (await offered.AnswerAsync(known with { SelectionMode = "NoSuchMode" }, Ct)).SelectionMode);
        Assert.Equal(mode, (await after.ServiceProvider.GetRequiredService<ISelectionRepository>().GetNightSettingsAsync(night, Ct))!.Mode);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task A_night_whose_fixed_strategy_is_no_longer_offered_opens_Build_tables_with_By_hand()
    {
        var organiser = app.Accounts["Alex Organiser"];
        GameNightId night;
        using (var scope = app.Services.CreateScope())
        {
            var opened = await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
                new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(90), new TimeOnly(19, 0), null, "Kit retired strategy", null, null, TableBuilding: "Borda"),
                organiser, Ct);
            Assert.True(opened.IsSuccess, opened.Refusal?.Message);
            night = opened.Value!.Id;
        }

        await app.DeliverAsync();

        // The night fixed a strategy the club no longer offers: no registered strategy has its name.
        const string retired = "RetiredStrategy";
        Assert.DoesNotContain(Registry<OptionRegistry<ITableBuildingStrategy>>().All, s => s.Name == retired);
        using (var scope = app.Services.CreateScope())
        {
            var key = $"night:{night.Value}:table-building";
            var changed = await scope.ServiceProvider.GetRequiredService<SeatingDbContext>().PlacementSettings
                .Where(s => s.Key == key).ExecuteUpdateAsync(s => s.SetProperty(x => x.Value, retired), Ct);
            Assert.Equal(1, changed);
        }

        using var screen = await app.SignedInAsync("Alex Organiser");
        var shown = (await screen.GetFromJsonAsync<BuildTablesView>($"/api/game-nights/{night.Value}/seating/voters", Ct))!;
        Assert.Equal("ByHand", shown.DefaultStrategy);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task A_selection_strategy_the_night_did_not_choose_shows_nothing_on_that_night()
    {
        using var scope = app.Services.CreateScope();
        var chosen = await scope.ServiceProvider.GetRequiredService<SelectionOptions>().ChosenAsync(app.Night, Ct);
        var stages = Registry<OptionRegistry<ISelectionMode>>().Get(chosen.Club.Mode).Stages(chosen.Club);
        Assert.Equal((stages.HostSelection, stages.GameOffering, stages.ParticipantChoice),
            (chosen.HostSelection.Name, chosen.GameOffering.Name, chosen.ParticipantChoice.Name));

        // What the night shows from its selection strategies: the messages its members get, phase by phase.
        var shown = (await scope.ServiceProvider.GetRequiredService<ISelectionQueries>().GetPhaseMessagesAsync(app.Night, Ct))
            .Select(m => m.Message.Kind).ToList();
        var expected = chosen.HostSelection.Messages.Concat(chosen.GameOffering.Messages).Concat(chosen.ParticipantChoice.Messages).Select(m => m.Kind);
        Assert.Equal(expected.Order(StringComparer.Ordinal), shown.Order(StringComparer.Ordinal));

        var notChosen = Registry<OptionRegistry<IHostSelectionPolicy>>().All.Where(o => o.Name != stages.HostSelection).SelectMany(o => o.Messages.Select(m => (o.Name, m.Kind)))
            .Concat(Registry<OptionRegistry<IGameOfferingPolicy>>().All.Where(o => o.Name != stages.GameOffering).SelectMany(o => o.Messages.Select(m => (o.Name, m.Kind))))
            .Concat(Registry<OptionRegistry<IParticipantChoicePolicy>>().All.Where(o => o.Name != stages.ParticipantChoice).SelectMany(o => o.Messages.Select(m => (o.Name, m.Kind))))
            .ToList();
        Assert.True(notChosen.Count >= 3, "Every selection slot has a strategy the night did not choose (the kit registers one).");
        Assert.All(notChosen, n => Assert.DoesNotContain(n.Kind, shown));

        // A mode the night did not choose shows none of its phases: the night's phase list and phases are its own mode's.
        var selection = scope.ServiceProvider.GetRequiredService<ISelectionQueries>();
        var ownPhases = Registry<OptionRegistry<ISelectionMode>>().Get(chosen.Club.Mode).Phases(chosen.Club).Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var listed = (await selection.GetPhaseListAsync(app.Night, Ct)).Select(p => p.Id).ToList();
        var phases = (await selection.GetPhasesAsync(app.Night, Ct)).Select(p => p.Kind).ToList();
        Assert.Equal(ownPhases.Order(StringComparer.Ordinal), listed.Order(StringComparer.Ordinal));
        var otherModes = Registry<OptionRegistry<ISelectionMode>>().All.Where(m => m.Name != chosen.Club.Mode).ToList();
        Assert.NotEmpty(otherModes);
        Assert.All(otherModes.SelectMany(m => m.Phases(chosen.Club)).Select(p => p.Id).Where(id => !ownPhases.Contains(id)), id =>
        {
            Assert.DoesNotContain(id, listed);
            Assert.DoesNotContain(id, phases);
        });
    }

    /// <summary>
    /// User Story 2 scenario 2: each table building strategy runs through Seating on the host's own night, with the
    /// nominations and ballots the sample club seeds, and no table it proposes seats more than its game's maximum.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task No_table_building_strategy_seats_more_than_a_games_maximum_on_seeded_ballots()
    {
        var organiser = app.Accounts["Alex Organiser"];
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var selection = sp.GetRequiredService<ISelectionQueries>();

        // The night's seeded nominations and ballots: more people coming than any game seats, so over-seating can show.
        var offered = await selection.GetOfferedGamesAsync(app.Night, Ct);
        var ballots = await selection.GetBallotsAsync(app.Night, Ct);
        var coming = (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(app.Night, Ct)).Count;
        Assert.NotEmpty(offered);
        Assert.Contains(ballots, b => b.Ranks.Count > 0);
        var gameMax = offered.ToDictionary(o => o.GameId, o => o.Hosts.Max(h => h.MaxPlayers));
        Assert.True(coming > gameMax.Values.Min(), $"The seeded night has {coming} coming, not more than the smallest game's maximum of {gameMax.Values.Min()}.");

        var arrange = sp.GetRequiredService<IArrangeSeating>();
        var strategies = Registry<OptionRegistry<ITableBuildingStrategy>>().All;
        Assert.True(strategies.Count >= 3);
        foreach (var strategy in strategies)
        {
            var proposed = await arrange.ProposeAsync(app.Night, strategy.Name, null, organiser, Ct);
            Assert.True(proposed.IsSuccess, $"{strategy.Name}: {proposed.Refusal?.Message}");
            var proposal = proposed.Value!.Proposals!.MaxBy(p => p.At)!;
            Assert.All(proposal.Tables, t =>
            {
                var max = gameMax.TryGetValue(t.GameId, out var m) ? m : t.MaxPlayers;
                Assert.True(t.Seats.Count <= max, $"{strategy.Name} seats {t.Seats.Count} at table {t.TableNo}, over its game's maximum of {max}.");
            });
        }
    }
}
