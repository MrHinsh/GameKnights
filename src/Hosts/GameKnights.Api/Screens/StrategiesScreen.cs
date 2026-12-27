using System.Text.Json;
using GameKnights.Api.Auth;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Api.Screens;

/// <summary>
/// Every stage strategy the club can choose (M49, contracts/http-api.md, Selection mode): the selection
/// modes and the options for each of their stages, read from each slot's registry, so a strategy added
/// as an extension is listed without a change here. Organisers only.
/// </summary>
public sealed class StrategiesScreen(
    IMembershipQueries membership,
    OptionRegistry<ISelectionMode> modes,
    OptionRegistry<IHostSelectionPolicy> hostSelection,
    OptionRegistry<IGameOfferingPolicy> gameOffering,
    OptionRegistry<IParticipantChoicePolicy> participantChoice,
    CurrentMember current)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ApiResult<IReadOnlyList<SelectionStrategyView>>> ListAsync(CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<IReadOnlyList<SelectionStrategyView>>.Fail("sign-in-required", "Sign in as an organiser first.");
        }

        if (await membership.GetRoleAsync(me, ct) != RoleDto.Organiser)
        {
            return ApiResult<IReadOnlyList<SelectionStrategyView>>.Fail("organisers-only", "Only organisers can see the club's strategies.");
        }

        IReadOnlyList<SelectionStrategyView> all =
        [
            .. modes.All.Select(Mode),
            .. hostSelection.All.Select(o => View("HostSelection", o)),
            .. gameOffering.All.Select(o => View("GameOffering", o)),
            .. participantChoice.All.Select(o => View("ParticipantChoice", o)),
        ];
        return ApiResult<IReadOnlyList<SelectionStrategyView>>.Success(all);
    }

    /// <summary>A mode, with its phases and their words both from the one list it declares (<see cref="ISelectionMode.Phases"/>).</summary>
    private static SelectionStrategyView Mode(ISelectionMode mode)
    {
        var phases = mode.Phases(new SelectionClubSettings { Mode = mode.Name });
        return View("Mode", mode) with
        {
            Phases = phases.Select(p => ((PhasePurpose?)p.Purpose).Words(p.Id)).ToList(),
            ModePhases = phases.Select(p => new ModePhaseView(p.Id, p.Purpose)).ToList(),
        };
    }

    private static SelectionStrategyView View(string stage, IOption option) => new(
        stage, option.Name, option.Description.Name, option.Description.HowItWorks, option.Description.Phases,
        Settings(option.SettingsType), true);

    /// <summary>
    /// The settings with their defaults as JSON. A settings record whose constructor has a default for
    /// every value is built with them; otherwise each setting is listed with its type and no default.
    /// </summary>
    private static string Settings(Type type)
    {
        var ctor = type.GetConstructors().OrderBy(c => c.GetParameters().Length).FirstOrDefault();
        if (ctor is not null && ctor.GetParameters().All(p => p.HasDefaultValue))
        {
            var value = ctor.Invoke([.. ctor.GetParameters().Select(p => p.DefaultValue)]);
            return JsonSerializer.Serialize(value, type, Json);
        }

        var shape = type.GetProperties().Where(p => p.CanRead && p.Name != "EqualityContract")
            .ToDictionary(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name), p => p.PropertyType.Name);
        return JsonSerializer.Serialize(shape, Json);
    }
}
