using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Domain;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.Application;

/// <summary>
/// One stored value of Seating's placement rule data (FR-043): the organiser's standing list of rules,
/// a night's own list, each rule's settings and data, and the newcomer marks, each under its key.
/// </summary>
public sealed class PlacementSetting
{
    private PlacementSetting() { }

    public PlacementSetting(string key, string value)
    {
        Key = key;
        Value = value;
    }

    public string Key { get; private set; } = "";
    public string Value { get; private set; } = "";

    public void Set(string value) => Value = value;
}

public interface IPlacementSettingsRepository
{
    Task<IReadOnlyDictionary<string, string>> GetAllAsync(CancellationToken ct);
    Task SetAsync(string key, string? value, CancellationToken ct);
    IOutbox Outbox { get; }
    Task SaveAsync(CancellationToken ct);
}

/// <summary>
/// The organiser chooses the placement rules (FR-043): which are on and in what order, for the club and
/// for one night, each rule's settings, Keep-apart pairs and newcomer marks. Organisers only; every change audited.
/// </summary>
public sealed class ManagePlacementRules(
    IPlacementSettingsRepository repo,
    IMembershipQueries membership,
    IGameNightQueries nights,
    ISelectionQueries selection,
    IGameQueries games,
    OptionRegistry<IPlacementRule> registry,
    TimeProvider clock) : IManagePlacementRules
{
    private const string NewcomersKey = "newcomers";
    private const string NotNewKey = "not-newcomers";
    private const string KeepApart = "KeepApart";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Rules specified but not built yet: listed as unavailable (FR-044).</summary>
    private static readonly (string Name, string DisplayName, PlacementRuleKind Kind, string HowItWorks)[] Unbuilt =
    [
        ("Fairness", "Fairness", PlacementRuleKind.Soft, "People who missed their top choices in recent weeks get priority for a contested seat. Not built yet."),
    ];

    private static string SettingsKey(string rule) => $"rule:{rule}:settings";

    private static string DataKey(string rule) => $"rule:{rule}:data";

    public async Task<Result<IReadOnlyList<PlacementRuleDto>>> GetAsync(PersonId organiser, CancellationToken ct) =>
        await IsOrganiserAsync(organiser, ct) ? await ListAsync(await repo.GetAllAsync(ct), PolicyLevels.Club, ct) : NotOrganiser<IReadOnlyList<PlacementRuleDto>>();

    public async Task<Result<IReadOnlyList<PlacementRuleDto>>> ChooseAsync(IReadOnlyList<PlacementRuleChoice> choices, PersonId organiser, CancellationToken ct)
    {
        if (!await IsOrganiserAsync(organiser, ct))
        {
            return NotOrganiser<IReadOnlyList<PlacementRuleDto>>();
        }

        var refused = Check(choices);
        if (refused is not null)
        {
            return refused;
        }

        await repo.SetAsync(PolicyLevels.ClubKey, JsonSerializer.Serialize(choices, Json), ct);
        Audit("club", Describe(choices), organiser);
        await repo.SaveAsync(ct);
        return await ListAsync(await repo.GetAllAsync(ct), PolicyLevels.Club, ct);
    }

    public async Task<Result<IReadOnlyList<PlacementRuleDto>>> SetSettingsAsync(string rule, string settings, PersonId organiser, CancellationToken ct)
    {
        if (!await IsOrganiserAsync(organiser, ct))
        {
            return NotOrganiser<IReadOnlyList<PlacementRuleDto>>();
        }

        if (!registry.All.Any(r => r.Name == rule))
        {
            return Refuse.NotFound("rule-not-found", $"There is no placement rule called {rule}.");
        }

        var option = registry.Get(rule);
        object? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize(string.IsNullOrWhiteSpace(settings) ? "{}" : settings, option.SettingsType, Json);
        }
        catch (JsonException)
        {
            return Refuse.Invalid("settings-invalid", $"Those aren't settings {option.Description.Name} understands.");
        }

        var text = JsonSerializer.Serialize(parsed, option.SettingsType, Json);
        await repo.SetAsync(SettingsKey(rule), text, ct);
        Audit($"club/{rule}", $"settings {text}", organiser);
        await repo.SaveAsync(ct);
        return await ListAsync(await repo.GetAllAsync(ct), PolicyLevels.Club, ct);
    }

    public async Task<Result<IReadOnlyList<PlacementRuleDto>>> GetNightAsync(GameNightId night, PersonId organiser, CancellationToken ct)
    {
        if (!await IsOrganiserAsync(organiser, ct))
        {
            return NotOrganiser<IReadOnlyList<PlacementRuleDto>>();
        }

        return await nights.GetAsync(night, ct) is null
            ? Refuse.NotFound("night-not-found", "That game night doesn't exist.")
            : await ListAsync(await repo.GetAllAsync(ct), all => PolicyLevels.Night(all, night), ct);
    }

    public async Task<Result<IReadOnlyList<PlacementRuleDto>>> SetNightAsync(GameNightId night, IReadOnlyList<PlacementRuleChoice>? choices, PersonId organiser, CancellationToken ct)
    {
        if (!await IsOrganiserAsync(organiser, ct))
        {
            return NotOrganiser<IReadOnlyList<PlacementRuleDto>>();
        }

        if (await nights.GetAsync(night, ct) is null)
        {
            return Refuse.NotFound("night-not-found", "That game night doesn't exist.");
        }

        if (choices is not null && Check(choices) is { } refused)
        {
            return refused;
        }

        if (choices is null)
        {
            foreach (var (key, value) in PolicyLevels.NightBackToParent(await repo.GetAllAsync(ct), night))
            {
                await repo.SetAsync(key, value, ct);
            }
        }
        else
        {
            await repo.SetAsync(PolicyLevels.NightKey(night), JsonSerializer.Serialize(choices, Json), ct);
        }

        Audit(night.ToString(), choices is null ? "back to its series' or the club's policies" : Describe(choices), organiser);
        await repo.SaveAsync(ct);
        return await ListAsync(await repo.GetAllAsync(ct), all => PolicyLevels.Night(all, night), ct);
    }

    public async Task<Result<IReadOnlyList<PlacementRuleDto>>> GetSeriesAsync(Guid series, PersonId organiser, CancellationToken ct) =>
        await IsOrganiserAsync(organiser, ct)
            ? await ListAsync(await repo.GetAllAsync(ct), all => PolicyLevels.Series(all, series), ct)
            : NotOrganiser<IReadOnlyList<PlacementRuleDto>>();

    public async Task<Result<IReadOnlyList<PlacementRuleDto>>> SetSeriesAsync(Guid series, IReadOnlyList<PlacementRuleChoice>? choices, PersonId organiser, CancellationToken ct)
    {
        if (!await IsOrganiserAsync(organiser, ct))
        {
            return NotOrganiser<IReadOnlyList<PlacementRuleDto>>();
        }

        if (choices is not null && Check(choices) is { } refused)
        {
            return refused;
        }

        await repo.SetAsync(PolicyLevels.SeriesKey(series), choices is null ? null : JsonSerializer.Serialize(choices, Json), ct);
        Audit($"series/{series}", choices is null ? "back to the club's policies" : Describe(choices), organiser);
        await repo.SaveAsync(ct);
        return await ListAsync(await repo.GetAllAsync(ct), all => PolicyLevels.Series(all, series), ct);
    }

    public async Task<Result<IReadOnlyList<KeepApartPairDto>>> GetPairsAsync(PersonId organiser, CancellationToken ct) =>
        await IsOrganiserAsync(organiser, ct) ? Result<IReadOnlyList<KeepApartPairDto>>.Ok(Pairs(await repo.GetAllAsync(ct))) : NotOrganiser<IReadOnlyList<KeepApartPairDto>>();

    public async Task<Result<IReadOnlyList<KeepApartPairDto>>> AddPairAsync(PersonId a, PersonId b, PersonId organiser, CancellationToken ct)
    {
        if (!await IsOrganiserAsync(organiser, ct))
        {
            return NotOrganiser<IReadOnlyList<KeepApartPairDto>>();
        }

        if (a == b)
        {
            return Refuse.Conflict("same-person", "A pair needs two different people.");
        }

        var pairs = Pairs(await repo.GetAllAsync(ct)).ToList();
        if (pairs.Any(p => (p.PersonA == a && p.PersonB == b) || (p.PersonA == b && p.PersonB == a)))
        {
            return Refuse.Conflict("pair-exists", "Those two are already kept apart.");
        }

        var pair = new KeepApartPairDto(Guid.NewGuid(), a, b);
        pairs.Add(pair);
        await SavePairsAsync(pairs, ct);
        Audit($"club/{KeepApart}", $"pair added {pair.Id}", organiser);
        await repo.SaveAsync(ct);
        return Result<IReadOnlyList<KeepApartPairDto>>.Ok(pairs);
    }

    public async Task<Result<IReadOnlyList<KeepApartPairDto>>> RemovePairAsync(Guid pairId, PersonId organiser, CancellationToken ct)
    {
        if (!await IsOrganiserAsync(organiser, ct))
        {
            return NotOrganiser<IReadOnlyList<KeepApartPairDto>>();
        }

        var pairs = Pairs(await repo.GetAllAsync(ct)).ToList();
        if (pairs.RemoveAll(p => p.Id == pairId) == 0)
        {
            return Refuse.NotFound("pair-not-found", "That pair isn't kept apart.");
        }

        await SavePairsAsync(pairs, ct);
        Audit($"club/{KeepApart}", $"pair removed {pairId}", organiser);
        await repo.SaveAsync(ct);
        return Result<IReadOnlyList<KeepApartPairDto>>.Ok(pairs);
    }

    public async Task<Result<IReadOnlyList<PersonId>>> SetNewcomerAsync(PersonId person, bool isNew, PersonId organiser, CancellationToken ct)
    {
        if (!await IsOrganiserAsync(organiser, ct))
        {
            return NotOrganiser<IReadOnlyList<PersonId>>();
        }

        var all = await repo.GetAllAsync(ct);
        var marked = Newcomers(all).ToHashSet();
        var notNew = People(all, NotNewKey).ToHashSet();
        // The organiser's mark is over the automatic flag: marking new or not new sets one and clears the other.
        var changed = isNew ? marked.Add(person) | notNew.Remove(person) : marked.Remove(person) | notNew.Add(person);
        if (changed)
        {
            await repo.SetAsync(NewcomersKey, JsonSerializer.Serialize(marked.Select(p => p.Value), Json), ct);
            await repo.SetAsync(NotNewKey, JsonSerializer.Serialize(notNew.Select(p => p.Value), Json), ct);
            repo.Outbox.Add(new NewcomerMarkChanged(person, isNew, organiser) { OccurredAt = clock.GetUtcNow() });
            await repo.SaveAsync(ct);
        }

        return Result<IReadOnlyList<PersonId>>.Ok(marked.ToList());
    }

    public async Task<IReadOnlyList<PersonId>> GetNewcomersAsync(GameNightId? night, CancellationToken ct) =>
        (await NewcomersAsync(await repo.GetAllAsync(ct), night, ct)).ToList();

    /// <summary>Marked new, plus (for a night) those registered within their first NewcomerNights nights, less those marked not new.</summary>
    private async Task<HashSet<PersonId>> NewcomersAsync(IReadOnlyDictionary<string, string> all, GameNightId? night, CancellationToken ct)
    {
        var result = Newcomers(all).ToHashSet();
        if (night is not { } n || await nights.GetAsync(n, ct) is not { } details)
        {
            return result;
        }

        var limit = (await membership.GetClubSettingsAsync(ct)).NewcomerNights;
        if (limit > 0)
        {
            foreach (var r in await nights.GetRegistrationsAsync(n, ct))
            {
                if (await nights.CountNightsRegisteredAsync(r.PersonId, details.Date, ct) <= limit)
                {
                    result.Add(r.PersonId);
                }
            }
        }

        result.ExceptWith(People(all, NotNewKey));
        return result;
    }

    public async Task<IPlacementRules> ForNightAsync(GameNightId night, IReadOnlyList<VoterBallot> ballots, CancellationToken ct)
    {
        var all = await repo.GetAllAsync(ct);
        var on = Choices(PolicyLevels.Night(all, night)).Where(c => c.On && registry.All.Any(r => r.Name == c.Name)).Select(c => registry.Get(c.Name)).ToList();
        if (on.Count == 0)
        {
            return NoPlacementRules.Instance;
        }

        var offered = await selection.GetOfferedGamesAsync(night, ct);
        var weights = (await games.GetManyAsync(offered.Select(o => o.GameId), ct)).ToDictionary(kv => kv.Key, kv => kv.Value.Weight);
        var teaching = offered.SelectMany(o => o.Hosts.Select(h => (o.GameId, h.Host, h.Teaching))).ToList();
        var snapshot = new PlacementSnapshot(
            await NewcomersAsync(all, night, ct),
            ballots.GroupBy(b => b.Voter).ToDictionary(g => g.Key, g => g.First()),
            on.ToDictionary(r => r.Name, r => all.GetValueOrDefault(SettingsKey(r.Name))),
            on.ToDictionary(r => r.Name, r => all.GetValueOrDefault(DataKey(r.Name))));
        return new NightRules(registry, on.Select(r => r.Name).ToList(), snapshot, weights, teaching);
    }

    /// <summary>A night's rules in the organiser's order, evaluated on a seat.</summary>
    private sealed class NightRules(
        OptionRegistry<IPlacementRule> registry, IReadOnlyList<string> names, PlacementSnapshot snapshot, IReadOnlyDictionary<GameId, decimal> weights,
        IReadOnlyList<(GameId Game, PersonId Host, TeachingChoice Teaching)> teaching) : IPlacementRules
    {
        private readonly List<IPlacementRule> rules = names.Select(registry.Get).ToList();

        private PlacementTable Table(GameId game, PersonId host, IReadOnlyList<PersonId> seated) => new(
            game, host, weights.GetValueOrDefault(game),
            teaching.Any(t => t.Game == game && t.Host == host && t.Teaching == TeachingChoice.WillingToTeach),
            seated);

        public IReadOnlyList<PlacementResult> Check(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated)
        {
            var table = Table(game, host, seated);
            return rules
                .Select(r => (Rule: r, Check: r.Check(person, table, snapshot)))
                .Where(x => x.Check.Verdict != PlacementVerdict.Allow)
                .Select(x => new PlacementResult(x.Rule.Name, x.Rule.Kind, x.Check.Verdict, x.Check.Reason, x.Check.NeutralReason))
                .ToList();
        }

        public int Preference(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated)
        {
            var table = Table(game, host, seated);
            var soft = rules.Where(r => r.Kind == PlacementRuleKind.Soft).ToList();
            // Earlier in the organiser's order weighs more: 2^(n-1-i).
            return soft.Select((r, i) => r.Check(person, table, snapshot).Verdict == PlacementVerdict.Prefer ? 1 << (soft.Count - 1 - i) : 0).Sum();
        }
    }

    private List<PlacementRuleChoice> Choices(string? text)
    {
        var stored = string.IsNullOrWhiteSpace(text) ? [] : JsonSerializer.Deserialize<List<PlacementRuleChoice>>(text, Json) ?? [];
        // Rules not in the list yet are off, after the listed ones, by name.
        return [.. stored.Where(c => registry.All.Any(r => r.Name == c.Name)),
            .. registry.All.Where(r => stored.All(c => c.Name != r.Name)).OrderBy(r => r.Name, StringComparer.Ordinal).Select(r => new PlacementRuleChoice(r.Name, false))];
    }

    /// <summary>
    /// The list at one level, in its order. Only policies whose feature is set up are shown (NM-16), and
    /// any policy that is on, so nothing on is ever hidden. Policies not built yet are not shown.
    /// </summary>
    private async Task<Result<IReadOnlyList<PlacementRuleDto>>> ListAsync(
        IReadOnlyDictionary<string, string> all, Func<IReadOnlyDictionary<string, string>, string?> level, CancellationToken ct)
    {
        var configured = await ConfiguredAsync(all, ct);
        var listed = Choices(level(all)).Select((c, i) =>
        {
            var r = registry.Get(c.Name);
            var settings = all.GetValueOrDefault(SettingsKey(r.Name))
                ?? JsonSerializer.Serialize(Activator.CreateInstance(r.SettingsType), r.SettingsType, Json);
            return new PlacementRuleDto(r.Name, r.Description.Name, r.Kind, r.Description.HowItWorks, r.Help, true, c.On, i + 1, settings, r.Feature);
        });
        return Result<IReadOnlyList<PlacementRuleDto>>.Ok(listed.Where(p => p.On || configured.Contains(p.Feature)).ToList());
    }

    /// <summary>
    /// The features set up for the club: Keep-apart pairs and teaching always (pairs are added on the
    /// Policies page; every host chooses how they teach), newcomers when the club counts newcomer nights or
    /// someone is marked new.
    /// </summary>
    private async Task<HashSet<PolicyFeature>> ConfiguredAsync(IReadOnlyDictionary<string, string> all, CancellationToken ct)
    {
        var features = new HashSet<PolicyFeature> { PolicyFeature.KeepApart, PolicyFeature.Teaching };
        if ((await membership.GetClubSettingsAsync(ct)).NewcomerNights > 0 || Newcomers(all).Count > 0)
        {
            features.Add(PolicyFeature.Newcomers);
        }

        return features;
    }

    private Refusal? Check(IReadOnlyList<PlacementRuleChoice> choices)
    {
        var unknown = choices.FirstOrDefault(c => registry.All.All(r => r.Name != c.Name));
        if (unknown is not null)
        {
            return Unbuilt.Any(u => u.Name == unknown.Name)
                ? Refuse.Conflict("rule-not-built", $"{unknown.Name} isn't built yet, so it can't be turned on.")
                : Refuse.NotFound("rule-not-found", $"There is no placement rule called {unknown.Name}.");
        }

        return choices.Select(c => c.Name).Distinct().Count() != choices.Count
            ? Refuse.Invalid("rule-twice", "Each rule appears once in the list.")
            : null;
    }

    private static string Describe(IReadOnlyList<PlacementRuleChoice> choices) =>
        string.Join(", ", choices.Select(c => $"{c.Name} {(c.On ? "on" : "off")}"));

    private static List<KeepApartPairDto> Pairs(IReadOnlyDictionary<string, string> all)
    {
        var text = all.GetValueOrDefault(DataKey(KeepApart));
        var data = string.IsNullOrWhiteSpace(text) ? null : JsonSerializer.Deserialize<PairsData>(text, Json);
        return (data?.Pairs ?? []).Select(p => new KeepApartPairDto(p.Id, new PersonId(p.PersonA), new PersonId(p.PersonB))).ToList();
    }

    private Task SavePairsAsync(IEnumerable<KeepApartPairDto> pairs, CancellationToken ct) =>
        repo.SetAsync(DataKey(KeepApart), JsonSerializer.Serialize(new PairsData { Pairs = pairs.Select(p => new PairRow(p.Id, p.PersonA.Value, p.PersonB.Value)).ToList() }, Json), ct);

    private static List<PersonId> Newcomers(IReadOnlyDictionary<string, string> all) => People(all, NewcomersKey);

    private static List<PersonId> People(IReadOnlyDictionary<string, string> all, string key)
    {
        var text = all.GetValueOrDefault(key);
        return string.IsNullOrWhiteSpace(text) ? [] : (JsonSerializer.Deserialize<List<Guid>>(text, Json) ?? []).Select(g => new PersonId(g)).ToList();
    }

    private void Audit(string scope, string change, PersonId organiser) =>
        repo.Outbox.Add(new PlacementRulesChanged(scope, change, organiser) { OccurredAt = clock.GetUtcNow() });

    private async Task<bool> IsOrganiserAsync(PersonId person, CancellationToken ct) => await membership.GetRoleAsync(person, ct) == RoleDto.Organiser;

    private static Refusal NotOrganiser<T>() => Refuse.Forbidden("organisers-only", "Only organisers can change placement rules.");

    /// <summary>Keep-apart pairs as stored: the same shape the rule reads.</summary>
    private sealed class PairsData
    {
        public List<PairRow> Pairs { get; set; } = [];
    }

    private sealed record PairRow(Guid Id, Guid PersonA, Guid PersonB);

}

/// <summary>
/// When a night opens it takes its series' (or the club's) policies as they are then, so a later change to
/// the club or the series does not reach it (NM-16, T222).
/// </summary>
public sealed class SnapshotNightPolicies(IPlacementSettingsRepository repo) : IDomainEventHandler<GameNightOpened>
{
    public async Task HandleAsync(GameNightOpened domainEvent, CancellationToken cancellationToken)
    {
        var writes = PolicyLevels.OnOpening(await repo.GetAllAsync(cancellationToken), domainEvent.GameNightId, domainEvent.SeriesId);
        foreach (var (key, value) in writes)
        {
            await repo.SetAsync(key, value, cancellationToken);
        }

        if (writes.Count > 0)
        {
            await repo.SaveAsync(cancellationToken);
        }
    }
}

/// <summary>When people are merged or deleted, their Keep-apart pairs and newcomer mark follow or go.</summary>
public sealed class RepointPlacementData(IPlacementSettingsRepository repo) : IDomainEventHandler<GameKnights.People.Contracts.PeopleMerged>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task HandleAsync(GameKnights.People.Contracts.PeopleMerged domainEvent, CancellationToken cancellationToken)
    {
        var all = await repo.GetAllAsync(cancellationToken);
        var (from, to) = (domainEvent.From.Value.ToString(), domainEvent.To.Value.ToString());
        foreach (var key in new[] { "rule:KeepApart:data", "newcomers", "not-newcomers" })
        {
            if (all.TryGetValue(key, out var text) && text.Contains(from, StringComparison.OrdinalIgnoreCase))
            {
                await repo.SetAsync(key, text.Replace(from, to, StringComparison.OrdinalIgnoreCase), cancellationToken);
            }
        }

        await repo.SaveAsync(cancellationToken);
    }
}
