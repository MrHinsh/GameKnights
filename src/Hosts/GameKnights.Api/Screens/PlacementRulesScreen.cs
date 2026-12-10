using GameKnights.Api.Auth;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// The Placement rules page (FR-043 to FR-046a): the club's rules and one night's, each rule's settings,
/// Keep-apart pairs and newcomer marks. Organisers only; Seating checks the role and audits every change.
/// </summary>
public sealed class PlacementRulesScreen(IManagePlacementRules rules, IPeopleQueries people, CurrentMember current)
{
    public Task<ApiResult<PlacementRulesView>> GetAsync(Guid? night, CancellationToken ct) =>
        Run(night, (me, c) => night is { } n ? rules.GetNightAsync(new GameNightId(n), me, c) : rules.GetAsync(me, c), ct);

    public Task<ApiResult<PlacementRulesView>> ChooseAsync(Guid? night, PlacementRulesInput input, CancellationToken ct) =>
        Run(night, (me, c) => night is { } n ? rules.SetNightAsync(new GameNightId(n), input.Rules, me, c) : rules.ChooseAsync(input.Rules, me, c), ct);

    /// <summary>The night goes back to the club's rules.</summary>
    public Task<ApiResult<PlacementRulesView>> ClearNightAsync(Guid night, CancellationToken ct) =>
        Run(night, (me, c) => rules.SetNightAsync(new GameNightId(night), null, me, c), ct);

    public Task<ApiResult<PlacementRulesView>> SetSettingsAsync(string rule, string settings, CancellationToken ct) =>
        Run(null, (me, c) => rules.SetSettingsAsync(rule, settings, me, c), ct);

    public Task<ApiResult<PlacementRulesView>> AddPairAsync(KeepApartPairInput input, CancellationToken ct) =>
        Run(null, async (me, c) => Wrap(await rules.AddPairAsync(new PersonId(input.PersonA), new PersonId(input.PersonB), me, c)), ct);

    public Task<ApiResult<PlacementRulesView>> RemovePairAsync(Guid pairId, CancellationToken ct) =>
        Run(null, async (me, c) => Wrap(await rules.RemovePairAsync(pairId, me, c)), ct);

    public Task<ApiResult<PlacementRulesView>> SetNewcomerAsync(Guid personId, bool isNew, CancellationToken ct) =>
        Run(null, async (me, c) => Wrap(await rules.SetNewcomerAsync(new PersonId(personId), isNew, me, c)), ct);

    private static Result<IReadOnlyList<PlacementRuleDto>> Wrap<T>(Result<T> r) =>
        r.IsSuccess ? Result<IReadOnlyList<PlacementRuleDto>>.Ok([]) : r.Refusal!;

    private async Task<ApiResult<PlacementRulesView>> Run(
        Guid? night, Func<PersonId, CancellationToken, Task<Result<IReadOnlyList<PlacementRuleDto>>>> act, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<PlacementRulesView>.Fail("organisers-only", "Sign in as an organiser to change policies.");
        }

        var done = await act(me, ct);
        if (!done.IsSuccess)
        {
            return OpenLinkScreen.Fail<PlacementRulesView>(done.Refusal!);
        }

        var list = night is { } n ? await rules.GetNightAsync(new GameNightId(n), me, ct) : await rules.GetAsync(me, ct);
        var pairs = await rules.GetPairsAsync(me, ct);
        if (!list.IsSuccess || !pairs.IsSuccess)
        {
            return OpenLinkScreen.Fail<PlacementRulesView>((list.Refusal ?? pairs.Refusal)!);
        }

        var newcomers = await rules.GetNewcomersAsync(null, ct);
        var everyone = (await people.GetAccountsAsync(ct)).Concat(await people.GetNameOnlyMembersAsync(ct))
            .GroupBy(p => p.Id).Select(g => g.First()).ToList();
        var names = everyone.ToDictionary(p => p.Id);
        var missing = await people.GetManyAsync(pairs.Value!.SelectMany(p => new[] { p.PersonA, p.PersonB }).Concat(newcomers).Where(p => !names.ContainsKey(p)), ct);
        foreach (var (id, p) in missing)
        {
            names[id] = p;
        }

        PersonView Person(PersonId p) => names.TryGetValue(p, out var x) ? OpenLinkScreen.ToView(x) : new PersonView(p.Value, "Unknown", false);

        return ApiResult<PlacementRulesView>.Success(new PlacementRulesView(
            list.Value!.Select(r => new PlacementRuleView(r.Name, r.DisplayName, r.Kind.ToString(), r.HowItWorks, r.Help, r.Built, r.On, r.Order, r.Settings, FeatureName(r.Feature))).ToList(),
            pairs.Value!.Select(p => new KeepApartPairView(p.Id, Person(p.PersonA), Person(p.PersonB))).ToList(),
            newcomers.Select(Person).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            everyone.Select(OpenLinkScreen.ToView).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            night));
    }

    /// <summary>The heading each policy is grouped under on the Policies page (NM-16).</summary>
    public static string FeatureName(PolicyFeature feature) => feature switch
    {
        PolicyFeature.Newcomers => "Newcomers",
        PolicyFeature.Teaching => "Teaching",
        _ => "Keep-apart pairs",
    };
}
