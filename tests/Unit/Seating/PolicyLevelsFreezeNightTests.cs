using GameKnights.Seating.Application;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Domain;
using GameKnights.GameNights.Contracts;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Seating;

/// <summary>
/// #55 WP1 (research.md R4): one copy of the freezing rule. A night with no list of its own gets its series' (else
/// the club's) list as it is now, each policy with its settings; a night with its own list is left alone.
/// </summary>
public class PolicyLevelsFreezeNightTests
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web);
    private readonly GameNightId _night = GameNightId.New();
    private readonly Guid _series = Guid.NewGuid();

    [Fact]
    public void A_night_in_a_series_freezes_the_series_list_with_each_policys_club_settings_unless_it_has_its_own()
    {
        var stored = new Dictionary<string, string>
        {
            ["rules"] = """[{"name":"KeepApart","on":true}]""",
            [PolicyLevels.SeriesKey(_series)] = """[{"name":"NewcomersOffHeavyGames","on":true},{"name":"KeepApart","on":false,"settings":"{\"x\":1}"}]""",
            ["rule:NewcomersOffHeavyGames:settings"] = """{"weightLimit":2.5}""",
        };

        var writes = Freeze(stored, _night, _series);

        var (key, value) = Assert.Single(writes);
        Assert.Equal(PolicyLevels.NightKey(_night), key);
        var frozen = System.Text.Json.JsonSerializer.Deserialize<List<GameKnights.Seating.Contracts.PlacementRuleChoice>>(value!, Json);
        Assert.Equal(
            [new("NewcomersOffHeavyGames", true, """{"weightLimit":2.5}"""), new("KeepApart", false, """{"x":1}""")],
            frozen);
    }

    [Fact]
    public void A_one_off_night_freezes_the_clubs_list_and_one_with_no_list_anywhere_freezes_an_empty_one()
    {
        var club = new Dictionary<string, string> { ["rules"] = """[{"name":"KeepApart","on":true}]""" };
        Assert.Equal("""[{"name":"KeepApart","on":true,"settings":null}]""", Assert.Single(Freeze(club, _night, null)).Value);
        Assert.Equal("[]", Assert.Single(Freeze(new Dictionary<string, string>(), _night, null)).Value);
    }

    [Fact]
    public void The_series_the_night_opened_in_is_used_when_none_is_given()
    {
        var stored = new Dictionary<string, string>
        {
            ["rules"] = """[{"name":"KeepApart","on":true}]""",
            [PolicyLevels.NightSeriesKey(_night)] = _series.ToString(),
            [PolicyLevels.SeriesKey(_series)] = """[{"name":"KeepApart","on":false}]""",
        };

        Assert.Equal("""[{"name":"KeepApart","on":false,"settings":null}]""", Assert.Single(Freeze(stored, _night, null)).Value);
    }

    [Fact]
    public void A_night_with_its_own_list_is_left_alone()
    {
        var stored = new Dictionary<string, string>
        {
            ["rules"] = """[{"name":"KeepApart","on":true}]""",
            [PolicyLevels.NightKey(_night)] = """[{"name":"KeepApart","on":false}]""",
        };

        Assert.True(PolicyLevels.NightDiffers(stored, _night));
        Assert.Empty(Freeze(stored, _night, _series));
    }
    [Fact]
    public void The_domain_freezes_a_typed_list_filling_each_policys_missing_settings_from_the_club()
    {
        IReadOnlyList<PlacementRuleChoice> parent = [new("KeepApart", true, null), new("NewcomersOffHeavyGames", false, "own")];

        var frozen = PolicyLevels.FreezeNight(parent, name => name == "KeepApart" ? "club" : "unused");

        Assert.Equal([new("KeepApart", true, "club"), new("NewcomersOffHeavyGames", false, "own")], frozen);
    }

    /// <summary>The night's own list as a night opening writes it (RecordNightSeries), or nothing.</summary>
    private static IReadOnlyList<(string Key, string? Value)> Freeze(Dictionary<string, string> stored, GameNightId night, Guid? series)
    {
        var repo = new Recording(stored);
        new RecordNightSeries(repo).HandleAsync(
            new GameNightOpened(night, new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, null, SeriesId: series),
            default).GetAwaiter().GetResult();
        return [.. repo.Writes.Where(w => w.Key == PolicyLevels.NightKey(night))];
    }

    private sealed class Recording(Dictionary<string, string> stored) : IPlacementSettingsRepository
    {
        public List<(string Key, string? Value)> Writes { get; } = [];
        public IOutbox Outbox { get; } = new ListOutbox();
        public Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct) => change();
        public Task<IReadOnlyDictionary<string, string>> GetAllAsync(CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<string, string>>(stored);
        public Task SetAsync(string key, string? value, CancellationToken ct)
        {
            Writes.Add((key, value));
            return Task.CompletedTask;
        }

        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}