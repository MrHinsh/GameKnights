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
/// a night's own list, and each rule's settings and data, each under its key. (The newcomer marks were kept here until 2026-12-11; they are Membership's now.)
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

/// <summary>
/// A proposal's rule data (#55, FR-005), inside Seating: what a proposal keeps when it is built, and the night's rules
/// read with it. The placement rules contract is unchanged.
/// </summary>
public interface IProposalRuleData
{
    Task<ProposalRuleData> RuleDataAsync(GameNightId night, CancellationToken ct);

    Task<IPlacementRules> ForNightAsync(GameNightId night, IReadOnlyList<VoterBallot> ballots, ProposalRuleData? stored, CancellationToken ct);
}

public interface IPlacementSettingsRepository
{
    Task<IReadOnlyDictionary<string, string>> GetAllAsync(CancellationToken ct);
    Task SetAsync(string key, string? value, CancellationToken ct);
    IOutbox Outbox { get; }

    /// <summary>
    /// Loads, checks and saves as one change, in its turn: requests that arrive together are each decided on what the one
    /// before saved. The change loads what it needs itself.
    /// </summary>
    Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct);

    Task SaveAsync(CancellationToken ct);

    /// <summary>
    /// Stores <paramref name="value"/> under <paramref name="key"/> and saves at once, unless the key is already held;
    /// answers the value kept. A store that can race overrides this to keep the first insert (#117).
    /// </summary>
    async Task<string> AddOnceAsync(string key, string value, CancellationToken ct)
    {
        if ((await GetAllAsync(ct)).GetValueOrDefault(key) is { } held)
        {
            return held;
        }

        await SetAsync(key, value, ct);
        await SaveAsync(ct);
        return value;
    }
}

/// <summary>
/// The organiser chooses the placement rules (FR-043): which are on and in what order, for the club and
/// for one night, each rule's settings and Keep-apart pairs. Organisers only; every change audited.
/// </summary>
public sealed class ManagePlacementRules(
    IPlacementSettingsRepository repo,
    IMembershipQueries membership,
    IGameNightQueries nights,
    ISelectionQueries selection,
    OfferedGameWeights gameWeights,
    OptionRegistry<IPlacementRule> registry,
    TimeProvider clock) : IManagePlacementRules, IProposalRuleData
{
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
        var read = ReadSettings(option, settings);
        if (!read.IsSuccess)
        {
            return read.Refusal!;
        }

        var text = JsonSerializer.Serialize(read.Value, option.SettingsType, Json);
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
            : await ListAsync(await repo.GetAllAsync(ct), all => PolicyLevels.Night(all, night), ct, all => PolicyLevels.Series(all, PolicyLevels.SeriesOfNight(all, night)));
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
            var stored = await repo.GetAllAsync(ct);
            choices = InParentOrder(choices, PolicyLevels.Series(stored, PolicyLevels.SeriesOfNight(stored, night)));
            await repo.SetAsync(PolicyLevels.NightKey(night), JsonSerializer.Serialize(choices, Json), ct);
        }

        Audit(night.ToString(), choices is null ? "back to its series' or the club's policies" : Describe(choices), organiser);
        await repo.SaveAsync(ct);
        return await ListAsync(await repo.GetAllAsync(ct), all => PolicyLevels.Night(all, night), ct, all => PolicyLevels.Series(all, PolicyLevels.SeriesOfNight(all, night)));
    }

    public async Task<Result<IReadOnlyList<PlacementRuleDto>>> GetSeriesAsync(Guid series, PersonId organiser, CancellationToken ct) =>
        await IsOrganiserAsync(organiser, ct)
            ? await ListAsync(await repo.GetAllAsync(ct), all => PolicyLevels.Series(all, series), ct, PolicyLevels.Club)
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

        if (choices is not null)
        {
            choices = InParentOrder(choices, PolicyLevels.Club(await repo.GetAllAsync(ct)));
        }

        await repo.SetAsync(PolicyLevels.SeriesKey(series), choices is null ? null : JsonSerializer.Serialize(choices, Json), ct);
        Audit($"series/{series}", choices is null ? "back to the club's policies" : Describe(choices), organiser);
        await repo.SaveAsync(ct);
        return await ListAsync(await repo.GetAllAsync(ct), all => PolicyLevels.Series(all, series), ct, PolicyLevels.Club);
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

    public async Task<IReadOnlyList<PersonId>> GetNewcomersAsync(GameNightId? night, CancellationToken ct) =>
        (await ComputeNewcomersAsync(night, ct)).ToList();

    /// <summary>A proposal's newcomers: the set it stored when built (#55), else worked out now.</summary>
    public async Task<IReadOnlyList<PersonId>> NewcomersForAsync(GameNightId? night, ProposalRuleData? stored, CancellationToken ct) =>
        stored?.Newcomers ?? (await ComputeNewcomersAsync(night, ct)).ToList();

    /// <summary>The rule data a proposal keeps when it is built (#55, FR-005): the Keep-apart pairs and the newcomers as they are now.</summary>
    public async Task<ProposalRuleData> RuleDataAsync(GameNightId night, CancellationToken ct) =>
        new(Pairs(await repo.GetAllAsync(ct)), (await ComputeNewcomersAsync(night, ct)).ToList());

    /// <summary>
    /// Marked new (Membership's marks), plus (for a night) those registered within their first NewcomerNights
    /// nights who aren't organisers, less those marked not new (FR-022b). Worked out now, from the data as it is.
    /// </summary>
    public async Task<HashSet<PersonId>> ComputeNewcomersAsync(GameNightId? night, CancellationToken ct)
    {
        var marks = await membership.GetNewcomerMarksAsync(ct);
        var result = marks.Where(m => m.Value).Select(m => m.Key).ToHashSet();
        if (night is not { } n || await nights.GetAsync(n, ct) is not { } details)
        {
            return result;
        }

        var limit = TableBuildingData.Club(await repo.GetAllAsync(ct)).NewcomerNights;
        if (limit > 0)
        {
            var registered = (await nights.GetRegistrationsAsync(n, ct)).Select(r => r.PersonId).ToList();
            var counts = await nights.CountNightsRegisteredAsync(registered, details.Date, ct);
            // Organisers are never flagged automatically (decided 2026-12-10); one can still be marked by hand.
            var organisers = (await membership.GetOrganisersAsync(ct)).ToHashSet();
            result.UnionWith(registered.Where(p => counts.GetValueOrDefault(p) <= limit && !organisers.Contains(p)));
        }

        result.ExceptWith(marks.Where(m => !m.Value).Select(m => m.Key));
        return result;
    }

    public async Task<IReadOnlyList<GameId>> GamesWithNoWeightAsync(GameNightId night, CancellationToken ct)
    {
        if (!Choices(PolicyLevels.Night(await repo.GetAllAsync(ct), night)).Any(c => c.On && registry.Get(c.Name).Needs.HasFlag(PlacementRuleNeeds.Weights)))
        {
            return [];
        }

        var offered = await selection.GetOfferedGamesAsync(night, ct);
        var weights = await gameWeights.GetAsync(offered.Select(o => o.GameId), ct);
        return offered.Select(o => o.GameId).Where(g => weights.TryGetValue(g, out var weight) && weight <= 0).ToList();
    }

    public async Task<bool> TableTeachByDefaultAsync(GameNightId night, CancellationToken ct) =>
        Choices(PolicyLevels.Night(await repo.GetAllAsync(ct), night)).Any(c => c.On && registry.Get(c.Name).Feature == PolicyFeature.Teaching);

    public Task<IPlacementRules> ForNightAsync(GameNightId night, IReadOnlyList<VoterBallot> ballots, CancellationToken ct) =>
        ForNightAsync(night, ballots, null, ct);

    /// <summary>
    /// A night's rules with a proposal's stored rule data (#55): its Keep-apart pairs and newcomers as they were when
    /// it was built; null reads them as they are now.
    /// </summary>
    public async Task<IPlacementRules> ForNightAsync(GameNightId night, IReadOnlyList<VoterBallot> ballots, ProposalRuleData? stored, CancellationToken ct)
    {
        var all = await repo.GetAllAsync(ct);
        if (stored is not null)
        {
            all = new Dictionary<string, string>(all) { [DataKey(KeepApart)] = PairsJson(stored.KeepApart) };
        }

        var nightChoices = Choices(PolicyLevels.Night(all, night));
        var on = nightChoices.Where(c => c.On && registry.All.Any(r => r.Name == c.Name)).Select(c => registry.Get(c.Name)).ToList();
        var offered = await selection.GetOfferedGamesAsync(night, ct);
        // A host's table-teach switch (FR-046a, T221) overrides the club's teaching policies for their table only.
        var tableTeach = offered.SelectMany(o => o.Hosts.Where(h => h.TableTeach is not null).Select(h => (o.GameId, h.Host, On: h.TableTeach!.Value))).ToList();
        if (tableTeach.Any(t => t.On))
        {
            on.AddRange(registry.All.Where(r => r.Feature == PolicyFeature.Teaching && on.All(x => x.Name != r.Name)));
        }

        if (on.Count == 0)
        {
            return NoPlacementRules.Instance;
        }

        bool Needed(PlacementRuleNeeds need) => on.Any(r => r.Needs.HasFlag(need));
        var weights = Needed(PlacementRuleNeeds.Weights) ? await gameWeights.GetAsync(offered.Select(o => o.GameId), ct) : new Dictionary<GameId, decimal>();
        IReadOnlyList<PersonId> newcomers = Needed(PlacementRuleNeeds.Newcomers) ? await NewcomersForAsync(night, stored, ct) : [];
        var teaching = offered.SelectMany(o => o.Hosts.Select(h => (o.GameId, h.Host, h.Teaching))).ToList();
        var snapshot = new PlacementSnapshot(
            newcomers.ToHashSet(),
            ballots.GroupBy(b => b.Voter).ToDictionary(g => g.Key, g => g.First()),
            on.ToDictionary(r => r.Name, r => nightChoices.First(c => c.Name == r.Name).Settings ?? all.GetValueOrDefault(SettingsKey(r.Name))),
            on.ToDictionary(r => r.Name, r => all.GetValueOrDefault(DataKey(r.Name))));
        var clubOn = nightChoices.Where(c => c.On).Select(c => c.Name).ToHashSet();
        return new NightRules(registry, on.Select(r => r.Name).ToList(), snapshot, weights, teaching, tableTeach, clubOn);
    }

    /// <summary>A night's rules in the organiser's order, evaluated on a seat.</summary>
    private sealed class NightRules(
        OptionRegistry<IPlacementRule> registry, IReadOnlyList<string> names, PlacementSnapshot snapshot, IReadOnlyDictionary<GameId, decimal> weights,
        IReadOnlyList<(GameId Game, PersonId Host, TeachingChoice Teaching)> teaching,
        IReadOnlyList<(GameId Game, PersonId Host, bool On)> tableTeach, IReadOnlySet<string> clubOn) : IPlacementRules
    {
        private readonly List<IPlacementRule> rules = names.Select(registry.Get).ToList();

        private bool? Switch(GameId game, PersonId host) =>
            tableTeach.Where(t => t.Game == game && t.Host == host).Select(t => (bool?)t.On).FirstOrDefault();

        // At a table whose host set table teach, the teaching policies follow the switch; elsewhere the club's policy.
        private List<IPlacementRule> RulesFor(GameId game, PersonId host) => Switch(game, host) is { } on
            ? rules.Where(r => r.Feature != PolicyFeature.Teaching || on).ToList()
            : rules.Where(r => r.Feature != PolicyFeature.Teaching || clubOn.Contains(r.Name)).ToList();

        private PlacementTable Table(GameId game, PersonId host, IReadOnlyList<PersonId> seated) => new(
            game, host, weights.GetValueOrDefault(game),
            Switch(game, host) == true || teaching.Any(t => t.Game == game && t.Host == host && t.Teaching == TeachingChoice.WillingToTeach),
            seated);

        public IReadOnlyList<PlacementResult> Check(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated)
        {
            var table = Table(game, host, seated);
            return RulesFor(game, host)
                .Select(r => (Rule: r, Check: r.Check(person, table, snapshot)))
                .Where(x => x.Check.Verdict != PlacementVerdict.Allow)
                .Select(x => new PlacementResult(x.Rule.Name, x.Rule.Kind, x.Check.Verdict, x.Check.Reason, x.Check.NeutralReason))
                .ToList();
        }

        public int Preference(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated)
        {
            var table = Table(game, host, seated);
            var soft = RulesFor(game, host).Where(r => r.Kind == PlacementRuleKind.Soft).ToList();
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
    private Task<Result<IReadOnlyList<PlacementRuleDto>>> ListAsync(
        IReadOnlyDictionary<string, string> all, Func<IReadOnlyDictionary<string, string>, string?> level, CancellationToken ct,
        Func<IReadOnlyDictionary<string, string>, string?>? parent = null)
    {
        var configured = Configured(all);
        var parents = parent is null ? null : Choices(parent(all));
        string ClubSettings(IPlacementRule r) => all.GetValueOrDefault(SettingsKey(r.Name))
            ?? JsonSerializer.Serialize(Activator.CreateInstance(r.SettingsType), r.SettingsType, Json);
        var listed = Choices(level(all)).Select((c, i) =>
        {
            var r = registry.Get(c.Name);
            var p = parents?.FirstOrDefault(x => x.Name == c.Name);
            return new PlacementRuleDto(r.Name, r.Description.Name, r.Kind, r.Description.HowItWorks, r.Help, true, c.On, i + 1, c.Settings ?? ClubSettings(r), r.Feature,
                parents is null ? null : p?.On ?? false, parents is null ? null : p?.Settings ?? ClubSettings(r));
        });
        return Task.FromResult(Result<IReadOnlyList<PlacementRuleDto>>.Ok(listed.Where(p => p.On || configured.Contains(p.Feature)).ToList()));
    }

    /// <summary>
    /// The features set up for the club: Keep-apart pairs and teaching always (pairs are added on the
    /// Policies page; every host chooses how they teach), newcomers when the club counts newcomer nights or
    /// someone is marked new.
    /// </summary>
    private static HashSet<PolicyFeature> Configured(IReadOnlyDictionary<string, string> all)
    {
        var features = new HashSet<PolicyFeature> { PolicyFeature.KeepApart, PolicyFeature.Teaching };
        if (TableBuildingData.Club(all).NewcomerNights > 0)
        {
            features.Add(PolicyFeature.Newcomers);
        }

        return features;
    }

    private static Result<object> ReadSettings(IPlacementRule rule, string settings)
    {
        try
        {
            if (JsonSerializer.Deserialize(string.IsNullOrWhiteSpace(settings) ? "{}" : settings, rule.SettingsType, Json) is { } parsed)
            {
                return rule.WhySettingsRefused(parsed) is { } why ? Refuse.Invalid("settings-invalid", why) : Result<object>.Ok(parsed);
            }
        }
        catch (JsonException)
        {
            // Said below, as for settings that are nothing at all.
        }

        return Refuse.Invalid("settings-invalid", $"Those aren't settings {rule.Description.Name} understands.");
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

        if (choices.Select(c => c.Name).Distinct().Count() != choices.Count)
        {
            return Refuse.Invalid("rule-twice", "Each rule appears once in the list.");
        }

        return choices.Where(c => c.Settings is not null).Select(c => ReadSettings(registry.Get(c.Name), c.Settings!)).FirstOrDefault(r => !r.IsSuccess)?.Refusal;
    }

    /// <summary>A series or night keeps the club's order (T222): the choices sorted as the parent lists them.</summary>
    private List<PlacementRuleChoice> InParentOrder(IReadOnlyList<PlacementRuleChoice> choices, string? parent)
    {
        var order = Choices(parent).Select(c => c.Name).ToList();
        return choices.OrderBy(c => order.IndexOf(c.Name) is var i && i < 0 ? int.MaxValue : i).ToList();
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
        repo.SetAsync(DataKey(KeepApart), PairsJson(pairs), ct);

    private static string PairsJson(IEnumerable<KeepApartPairDto> pairs) =>
        JsonSerializer.Serialize(new PairsData { Pairs = pairs.Select(p => new PairRow(p.Id, p.PersonA.Value, p.PersonB.Value)).ToList() }, Json);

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
/// When a night opens it records the series it belongs to and freezes its policies: its series' (or the
/// club's) list as it is then, with each policy's settings, becomes the night's own unless it already has
/// one (NM-16, T222, decided 2026-12-10).
/// </summary>
public sealed class RecordNightSeries(IPlacementSettingsRepository repo) : IDomainEventHandler<GameNightOpened>
{
    public async Task HandleAsync(GameNightOpened domainEvent, CancellationToken cancellationToken)
    {
        var all = await repo.GetAllAsync(cancellationToken);
        var night = domainEvent.GameNightId;
        var writes = PolicyLevels.OnOpening(all, night, domainEvent.SeriesId).ToList();
        writes.AddRange(NightPolicyFreezing.Writes(all, night, domainEvent.SeriesId));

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

/// <summary>
/// When people are merged or deleted, their Keep-apart pairs follow or go (Membership moves the newcomer mark), and so
/// does the rule data each kept proposal was built with (#55, FR-006).
/// </summary>
/// <remarks>
/// The merge record keeps each changed value as it was, a proposal's rule data under plan:{night}:proposals, so
/// <see cref="UndoMergedPlacementData"/> puts it back (FR-006a).
/// </remarks>
public sealed class RepointPlacementData(IPlacementSettingsRepository repo, IMergeRecords<RepointPlacementData> records, TimeProvider clock, ISeatingRepository plans)
    : IDomainEventHandler<GameKnights.People.Contracts.PeopleMerged>
{
    public async Task HandleAsync(GameKnights.People.Contracts.PeopleMerged domainEvent, CancellationToken cancellationToken)
    {
        var all = await repo.GetAllAsync(cancellationToken);
        var (from, to) = (domainEvent.From.Value.ToString(), domainEvent.To.Value.ToString());
        var kept = new Dictionary<string, string>();
        foreach (var key in new[] { "rule:KeepApart:data" })
        {
            if (all.TryGetValue(key, out var text) && text.Contains(from, StringComparison.OrdinalIgnoreCase))
            {
                kept[key] = text;
                await repo.SetAsync(key, text.Replace(from, to, StringComparison.OrdinalIgnoreCase), cancellationToken);
            }
        }

        foreach (var plan in await plans.GetAllAsync(cancellationToken))
        {
            if (plan.RepointRuleData(domainEvent.From, domainEvent.To) is { Count: > 0 } was)
            {
                kept[KeptRuleData.Key(plan.GameNightId)] = KeptRuleData.ToJson(was);
            }
        }

        records.Add(domainEvent.From, domainEvent.To, JsonSerializer.Serialize(kept, MergeJson.Options), clock.GetUtcNow());
        // One commit: the settings, the plans and the merge record share the one SeatingDbContext.
        await repo.SaveAsync(cancellationToken);
    }
}

/// <summary>An organiser undid a claim: Keep-apart pairs, and each proposal's rule data, go back as the merge record kept them.</summary>
public sealed class UndoMergedPlacementData(IPlacementSettingsRepository repo, IMergeRecords<RepointPlacementData> records, TimeProvider clock, ISeatingRepository plans)
    : IDomainEventHandler<GameKnights.People.Contracts.NameClaimUndone>
{
    public async Task HandleAsync(GameKnights.People.Contracts.NameClaimUndone domainEvent, CancellationToken cancellationToken)
    {
        if (await records.FindAsync(domainEvent.NameOnly, domainEvent.Account, cancellationToken) is not { } record)
        {
            return;
        }

        foreach (var (key, text) in JsonSerializer.Deserialize<Dictionary<string, string>>(record.Payload, MergeJson.Options) ?? [])
        {
            if (KeptRuleData.Night(key) is { } night)
            {
                if (await plans.GetAsync(night, cancellationToken) is { } plan)
                {
                    foreach (var (proposal, ruleData) in KeptRuleData.FromJson(text))
                    {
                        plan.RestoreRuleData(proposal, ruleData);
                    }
                }
            }
            else
            {
                await repo.SetAsync(key, text, cancellationToken);
            }
        }

        record.UndoneAt = clock.GetUtcNow();
        // One commit: the settings, the plans and the merge record share the one SeatingDbContext.
        await repo.SaveAsync(cancellationToken);
    }
}

/// <summary>A night's proposals' rule data as a merge record keeps it, under plan:{night}:proposals (#55; research.md R7).</summary>
internal static class KeptRuleData
{
    private const string Prefix = "plan:", Suffix = ":proposals";

    public static string Key(GameNightId night) => $"{Prefix}{night.Value}{Suffix}";

    public static GameNightId? Night(string key) =>
        key.StartsWith(Prefix, StringComparison.Ordinal) && key.EndsWith(Suffix, StringComparison.Ordinal)
        && Guid.TryParse(key.AsSpan(Prefix.Length, key.Length - Prefix.Length - Suffix.Length), out var id) ? new GameNightId(id) : null;

    public static string ToJson(IEnumerable<(Guid Proposal, ProposalRuleData RuleData)> kept) =>
        JsonSerializer.Serialize(kept.Select(k => new Row(k.Proposal,
            k.RuleData.KeepApart.Select(p => new PairRow(p.Id, p.PersonA.Value, p.PersonB.Value)).ToList(),
            k.RuleData.Newcomers.Select(p => p.Value).ToList())).ToList(), MergeJson.Options);

    public static IEnumerable<(Guid Proposal, ProposalRuleData RuleData)> FromJson(string json) =>
        (JsonSerializer.Deserialize<List<Row>>(json, MergeJson.Options) ?? []).Select(r => (r.Proposal, new ProposalRuleData(
            r.KeepApart.Select(p => new KeepApartPairDto(p.Id, new PersonId(p.PersonA), new PersonId(p.PersonB))).ToList(),
            r.Newcomers.Select(p => new PersonId(p)).ToList())));

    private sealed record Row(Guid Proposal, List<PairRow> KeepApart, List<Guid> Newcomers);

    private sealed record PairRow(Guid Id, Guid PersonA, Guid PersonB);
}

/// <summary>
/// The stored form of freezing a night's policies (#55): reads the night's series' (else the club's) list as text,
/// lets <see cref="PolicyLevels.FreezeNight"/> freeze it, and answers the write, or none when the night has its own list.
/// </summary>
internal static class NightPolicyFreezing
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static IReadOnlyList<(string Key, string? Value)> Writes(IReadOnlyDictionary<string, string> stored, GameNightId night, Guid? series)
    {
        if (PolicyLevels.NightDiffers(stored, night))
        {
            return [];
        }

        var text = PolicyLevels.Series(stored, series ?? PolicyLevels.SeriesOfNight(stored, night));
        var parent = string.IsNullOrWhiteSpace(text) ? [] : JsonSerializer.Deserialize<List<PlacementRuleChoice>>(text, Json) ?? [];
        var frozen = PolicyLevels.FreezeNight(parent, name => stored.GetValueOrDefault($"rule:{name}:settings"));
        return [(PolicyLevels.NightKey(night), JsonSerializer.Serialize(frozen, Json))];
    }
}