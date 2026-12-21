using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Data;
using Microsoft.EntityFrameworkCore;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Settings;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #55 WP4 (#115) FR-004: the strategy kit. Every option the host registers in Selection's and Seating's strategy
/// registries runs through the same checks for its slot: its settings record builds with defaults and survives a round
/// trip; it survives a round trip through the night's snapshot; a table building strategy never seats more than a
/// game's maximum; and a strategy the night did not choose shows nothing on that night. The kit finds strategies
/// through the registries, so a new one is checked without any edit here.
/// </summary>
[Trait("Category", "Integration")]
public class StrategyKitTests(StrategyKitTests.App app) : IClassFixture<StrategyKitTests.App>
{
    public sealed class App : ClubApp;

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
    public void Every_strategys_settings_build_with_defaults_and_selections_survive_a_round_trip()
    {
        Assert.All(Strategies(), s =>
        {
            var ctor = s.Option.SettingsType.GetConstructors().FirstOrDefault(c => c.GetParameters().All(p => p.HasDefaultValue));
            Assert.True(ctor is not null, $"{s.Slot} {s.Option.Name}: {s.Option.SettingsType.Name} has a setting with no default.");
            var defaults = ctor!.Invoke(ctor.GetParameters().Select(p => p.DefaultValue).ToArray());
            if (s.Slot == "TableBuilding")
            {
                // A table building strategy's night values round trip through Seating's night store (the test below).
                return;
            }

            var back = JsonSerializer.Deserialize(JsonSerializer.Serialize(defaults, s.Option.SettingsType), s.Option.SettingsType);
            Assert.True(Equals(defaults, back), $"{s.Slot} {s.Option.Name}: its settings change on a round trip.");
        });
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void Every_selection_mode_survives_a_round_trip_through_the_nights_snapshot_and_names_only_registered_stages()
    {
        var hosts = Registry<OptionRegistry<IHostSelectionPolicy>>().All.Select(o => o.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var offering = Registry<OptionRegistry<IGameOfferingPolicy>>().All.Select(o => o.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var choice = Registry<OptionRegistry<IParticipantChoicePolicy>>().All.Select(o => o.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.All(Registry<OptionRegistry<ISelectionMode>>().All, mode =>
        {
            var club = new SelectionClubSettings(Mode: mode.Name, MaxNominationsPerHost: 2, MaxRanks: 4);
            var back = NightSettings.Take(GameNightId.New(), club, DateTimeOffset.UtcNow).ToSettings();
            Assert.Equal(club, back);
            var stages = mode.Stages(back);
            Assert.Contains(stages.HostSelection, hosts);
            Assert.Contains(stages.GameOffering, offering);
            Assert.Contains(stages.ParticipantChoice, choice);
        });
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Every_table_building_strategy_survives_a_round_trip_through_the_night_and_the_others_show_nothing_there()
    {
        var all = Registry<OptionRegistry<ITableBuildingStrategy>>().All.Select(s => s.Name).ToList();
        var organiser = app.Accounts["Alex Organiser"];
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

            using var read = app.Services.CreateScope();
            var queries = read.ServiceProvider.GetRequiredService<ISeatingQueries>();
            Assert.Equal(strategy, await queries.GetNightTableBuildingAsync(night, Ct));
            var arrange = read.ServiceProvider.GetRequiredService<IArrangeSeating>();
            var voters = (await arrange.GetVotersAsync(night, organiser, Ct)).Value!;
            Assert.Equal(strategy, voters.DefaultStrategy);
            Assert.Equal(await queries.GetNightOpeningPointsAsync(night, Ct), voters.Points);

            // The night runs its strategy; no other strategy has then been proposed or adopted there.
            var proposed = await arrange.ProposeAsync(night, strategy, null, organiser, Ct);
            Assert.True(proposed.IsSuccess, proposed.Refusal?.Message);
            var draft = (await arrange.GetDraftAsync(night, organiser, Ct)).Value!;
            Assert.Contains(draft.Proposals ?? [], p => p.Strategy == strategy);
            foreach (var other in all.Where(o => o != strategy))
            {
                Assert.NotEqual(other, draft.AdoptedStrategy);
                Assert.DoesNotContain(draft.Proposals ?? [], p => p.Strategy == other);
            }
        }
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
        Assert.All(Registry<OptionRegistry<IHostSelectionPolicy>>().All.Where(o => o.Name != stages.HostSelection), o => Assert.NotSame(o, chosen.HostSelection));
        Assert.All(Registry<OptionRegistry<IGameOfferingPolicy>>().All.Where(o => o.Name != stages.GameOffering), o => Assert.NotSame(o, chosen.GameOffering));
        Assert.All(Registry<OptionRegistry<IParticipantChoicePolicy>>().All.Where(o => o.Name != stages.ParticipantChoice), o => Assert.NotSame(o, chosen.ParticipantChoice));
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void No_table_building_strategy_seats_more_than_a_games_maximum(int seed)
    {
        var games = Enumerable.Range(0, 4).Select(_ => GameId.New()).ToArray();
        var hosts = games.Select(_ => PersonId.New()).ToArray();
        var max = new[] { 2, 3, 4, 3 };
        var offers = games.Select((g, i) => new HostOfferDto(Guid.NewGuid(), g, hosts[i], 2, max[i], false)).ToList();
        var voters = Enumerable.Range(0, 18).Select(_ => PersonId.New()).ToList();
        var random = new Random(seed);
        var ballots = voters.Select(v =>
        {
            var order = games.OrderBy(_ => random.Next()).ToList();
            return new VoterBallot(v, order.Take(3).ToList(), order.Skip(3).ToList());
        }).ToList();
        // By hand keeps the draft it is given, so give it one within each game's maximum.
        var draft = offers.Select((o, i) => new TableDto(i + 1, o.GameId, o.Host, o.MinPlayers, o.MaxPlayers, [o.Host, .. voters.Skip(i * 2).Take(o.MaxPlayers - 1)])).ToList();
        var input = new TableBuildingInput(offers, ballots, [.. hosts, .. voters], draft, null, new PointsPerRank(), Seed: seed);

        Assert.All(Registry<OptionRegistry<ITableBuildingStrategy>>().All, strategy =>
        {
            var proposal = strategy.Propose(input);
            Assert.All(proposal.Tables, t =>
            {
                var gameMax = offers.Where(o => o.GameId == t.GameId).Max(o => o.MaxPlayers);
                Assert.True(t.Seats.Count <= gameMax, $"{strategy.Name} seats {t.Seats.Count} at table {t.TableNo}, over its game's maximum of {gameMax}.");
            });
        });
    }
}
