using GameKnights.Api.Auth;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// The Placement rules page (FR-043 to FR-046a): the club's rules, a series' or one night's, each rule's settings,
/// Keep-apart pairs and newcomer marks (Membership's). The pairs, the people and the newcomers are read only when asked
/// for. Organisers only; Seating and Membership check the role and audit every change.
/// </summary>
public sealed class PlacementRulesScreen(
    IManagePlacementRules rules, IMarkNewcomers newcomers, IPeopleQueries people, IGameNightQueries nights, CurrentMember current)
{
    private static readonly Level Club = new("club", null);

    /// <summary>Whose rules: the club's, or a series' or a night's with its id.</summary>
    private sealed record Level(string Scope, Guid? Id);

    public Task<ApiResult<PlacementRulesView>> GetAsync(Guid? night, PlacementRulesParts parts, CancellationToken ct) =>
        night is { } n ? GetPoliciesAsync("night", n, parts, ct) : GetPoliciesAsync("club", null, parts, ct);

    public Task<ApiResult<PlacementRulesView>> ChooseAsync(Guid? night, PlacementRulesInput input, PlacementRulesParts parts, CancellationToken ct) =>
        night is { } n ? SetPoliciesAsync("night", n, input, parts, ct) : SetPoliciesAsync("club", null, input, parts, ct);

    /// <summary>The night goes back to the club's rules.</summary>
    public Task<ApiResult<PlacementRulesView>> ClearNightAsync(Guid night, PlacementRulesParts parts, CancellationToken ct) =>
        Run(new("night", night), parts, (me, c) => rules.SetNightAsync(new GameNightId(night), null, me, c), ct);

    public Task<ApiResult<PlacementRulesView>> SetSettingsAsync(string rule, string settings, PlacementRulesParts parts, CancellationToken ct) =>
        Run(Club, parts, (me, c) => rules.SetSettingsAsync(rule, settings, me, c), ct);

    public Task<ApiResult<PlacementRulesView>> AddPairAsync(KeepApartPairInput input, PlacementRulesParts parts, CancellationToken ct) =>
        Run(Club, parts, async (me, c) => await ThenTheClubsAsync(await rules.AddPairAsync(new PersonId(input.PersonA), new PersonId(input.PersonB), me, c), me, c), ct);

    public Task<ApiResult<PlacementRulesView>> RemovePairAsync(Guid pairId, PlacementRulesParts parts, CancellationToken ct) =>
        Run(Club, parts, async (me, c) => await ThenTheClubsAsync(await rules.RemovePairAsync(pairId, me, c), me, c), ct);

    public Task<ApiResult<PlacementRulesView>> SetNewcomerAsync(Guid personId, bool isNew, PlacementRulesParts parts, CancellationToken ct) =>
        Run(Club, parts, async (me, c) => await ThenTheClubsAsync(await newcomers.SetAsync(new PersonId(personId), isNew, me, c), me, c), ct);

    /// <summary>The policies at one scope (T222): club, series (with its id) or night (with its id). Only reading says a series' name or a night's date: whoever makes a change has it already.</summary>
    public async Task<ApiResult<PlacementRulesView>> GetPoliciesAsync(string scope, Guid? id, PlacementRulesParts parts, CancellationToken ct)
    {
        switch (scope)
        {
            case "series" when id is { } s:
                var ofSeries = await Run(new(scope, s), parts, (me, c) => rules.GetSeriesAsync(s, me, c), ct);
                return ofSeries is { Ok: true, Value: { } series }
                    ? ApiResult<PlacementRulesView>.Success(series with { SeriesName = await nights.GetSeriesNameAsync(s, ct) }) : ofSeries;
            case "night" when id is { } n:
                var ofNight = await Run(new(scope, n), parts, (me, c) => rules.GetNightAsync(new GameNightId(n), me, c), ct);
                return ofNight is { Ok: true, Value: { } night }
                    ? ApiResult<PlacementRulesView>.Success(night with { NightDate = (await nights.GetAsync(new GameNightId(n), ct))?.Date }) : ofNight;
            case "club":
                return await Run(Club, parts, rules.GetAsync, ct);
            default:
                return await NoSuchScope();
        }
    }

    /// <summary>Turn policies on or off and change their settings at one scope; a series or night keeps the club's order.</summary>
    public Task<ApiResult<PlacementRulesView>> SetPoliciesAsync(string scope, Guid? id, PlacementRulesInput input, PlacementRulesParts parts, CancellationToken ct) => scope switch
    {
        "series" when id is { } s => Run(new(scope, s), parts, (me, c) => rules.SetSeriesAsync(s, input.Rules, me, c), ct),
        "night" when id is { } n => Run(new(scope, n), parts, (me, c) => rules.SetNightAsync(new GameNightId(n), input.Rules, me, c), ct),
        "club" => Run(Club, parts, (me, c) => rules.ChooseAsync(input.Rules, me, c), ct),
        _ => NoSuchScope(),
    };

    private static Task<ApiResult<PlacementRulesView>> NoSuchScope() =>
        Task.FromResult(ApiResult<PlacementRulesView>.Fail("scope-invalid", "The scope is club, series or night, and a series or night needs its id."));

    /// <summary>The club's rules once a change that doesn't answer with them is made.</summary>
    private async Task<Result<IReadOnlyList<PlacementRuleDto>>> ThenTheClubsAsync<T>(Result<T> changed, PersonId me, CancellationToken ct) =>
        changed.IsSuccess ? await rules.GetAsync(me, ct) : changed.Refusal!;

    private async Task<ApiResult<PlacementRulesView>> Run(
        Level at, PlacementRulesParts parts, Func<PersonId, CancellationToken, Task<Result<IReadOnlyList<PlacementRuleDto>>>> act, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<PlacementRulesView>.Fail("organisers-only", "Sign in as an organiser to change policies.");
        }

        var list = await act(me, ct);
        if (!list.IsSuccess)
        {
            return OpenLinkScreen.Fail<PlacementRulesView>(list.Refusal!);
        }

        IReadOnlyList<KeepApartPairDto> pairs = [];
        if (parts.IncludePairs)
        {
            var kept = await rules.GetPairsAsync(me, ct);
            if (!kept.IsSuccess)
            {
                return OpenLinkScreen.Fail<PlacementRulesView>(kept.Refusal!);
            }

            pairs = kept.Value!;
        }

        var marked = parts.IncludeNewcomers ? await rules.GetNewcomersAsync(null, ct) : [];
        var everyone = parts.IncludePeople
            ? (await people.GetAccountsAsync(ct)).Concat(await people.GetNameOnlyMembersAsync(ct)).GroupBy(p => p.Id).Select(g => g.First()).ToList()
            : [];
        var names = everyone.ToDictionary(p => p.Id);
        var missing = pairs.SelectMany(p => new[] { p.PersonA, p.PersonB }).Concat(marked).Where(p => !names.ContainsKey(p)).Distinct().ToList();
        if (missing.Count > 0)
        {
            foreach (var (id, p) in await people.GetManyAsync(missing, ct))
            {
                names[id] = p;
            }
        }

        PersonView Person(PersonId p) => names.TryGetValue(p, out var x) ? OpenLinkScreen.ToView(x) : new PersonView(p.Value, "Unknown", false);

        return ApiResult<PlacementRulesView>.Success(new PlacementRulesView(
            list.Value!.Select(r => new PlacementRuleView(r.Name, r.DisplayName, r.Kind.ToString(), r.HowItWorks, r.Help, r.Built, r.On, r.Order, r.Settings, FeatureName(r.Feature), r.ParentOn, r.ParentSettings)).ToList(),
            parts.IncludePairs ? pairs.Select(p => new KeepApartPairView(p.Id, Person(p.PersonA), Person(p.PersonB))).ToList() : null,
            parts.IncludeNewcomers ? marked.Select(Person).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList() : null,
            parts.IncludePeople ? everyone.Select(OpenLinkScreen.ToView).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList() : null,
            at.Scope == "night" ? at.Id : null, at.Scope, at.Id));
    }

    /// <summary>The heading each policy is grouped under on the Policies page (NM-16).</summary>
    public static string FeatureName(PolicyFeature feature) => feature switch
    {
        PolicyFeature.Newcomers => "Newcomers",
        PolicyFeature.Teaching => "Teaching",
        _ => "Keep-apart pairs",
    };
}
