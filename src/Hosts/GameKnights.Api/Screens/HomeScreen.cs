using GameKnights.Api.Auth;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Modes.Democracy;

namespace GameKnights.Api.Screens;

/// <summary>
/// Home, in one answer: exactly what the page shows the caller, each fact from the module that owns it. Someone not signed in
/// gets the public welcome; a member their own part, with an organiser's and a system admin's beside it where they are one;
/// someone signed in who is not a member gets no club data.
/// </summary>
public sealed class HomeScreen(
    CurrentMember current,
    IPeopleQueries people,
    IMyAccount account,
    IMembershipQueries membership,
    IClubCurrentNight currentNight,
    IGameNightQueries nights,
    ISelectionQueries selection,
    ISeatingQueries seating,
    SeatingScreen seatingScreen,
    IManagePlacementRules placementRules,
    IEmailSetup email,
    BackupsScreen backups)
{
    public async Task<ApiResult<HomeView>> GetAsync(CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<HomeView>.Success(new HomeView(
                Welcome: await WelcomeContent.WelcomeAsync(await membership.GetClubSettingsAsync(ct), includeCurrentNight: true, currentNight, ct)));
        }

        if (await membership.GetRoleAsync(me, ct) is not { } role || await people.GetAsync(me, ct) is not { Kind: PersonKindDto.Account })
        {
            return ApiResult<HomeView>.Success(new HomeView());
        }

        var upcoming = await nights.GetUpcomingAsync(ct);
        var night = upcoming.Count > 0 ? upcoming[0] : null;
        var forSystemAdmin = await membership.IsSystemAdminAsync(me, ct) ? await SystemAdminAsync(ct) : null;
        return ApiResult<HomeView>.Success(new HomeView(
            ForMember: await MemberAsync(me, role == RoleDto.Organiser, upcoming, night, ct),
            ForOrganiser: role == RoleDto.Organiser ? await OrganiserAsync(night, ct) : null,
            ForSystemAdmin: forSystemAdmin));
    }

    private async Task<MemberHomeView> MemberAsync(PersonId me, bool isOrganiser, IReadOnlyList<GameNightDto> upcoming, GameNightDto? night, CancellationToken ct)
    {
        var phases = await selection.GetPhasesAsync(upcoming.Select(n => n.Id).ToList(), ct);
        var last = await nights.GetLastNightAsync(ct);
        return new MemberHomeView(
            me.Value,
            upcoming.Count(n => IsOpen(phases[n.Id], Democracy.Voting) || IsOpen(phases[n.Id], Democracy.HostCall)),
            night is null ? null : await CurrentNightAsync(me, isOrganiser, night, phases[night.Id], ct),
            last is null ? null : new LastNightView(last.Date, await seating.CountPublishedTablesAsync(last.Id, ct) ?? 0),
            (await account.GetAsync(me, ct))?.BggUsername);
    }

    private async Task<HomeCurrentNightView> CurrentNightAsync(PersonId me, bool isOrganiser, GameNightDto night, IReadOnlyList<PhaseDto> phases, CancellationToken ct)
    {
        // Null until the tables are published; the person's own table is then found in what was read here.
        var published = await seating.GetPublishedAsync(night.Id, ct) is not null;
        // An organiser's part needs everyone coming, so theirs are read once and counted; anyone else has two light reads.
        var coming = isOrganiser ? await nights.GetRegistrationsAsync(night.Id, ct) : null;
        var view = new HomeCurrentNightView(
            night.Id.Value, night.Date, coming?.Count ?? await nights.CountRegistrationsAsync(night.Id, ct), night.Capacity,
            phases.Select(p => new PhaseView(p.Kind, p.OpensAt, p.ClosesAt, p.State.ToString())).ToList(), published);
        if (IsOpen(phases, Democracy.Voting))
        {
            // Only someone who is coming has picks on the night.
            var isComing = coming?.Any(r => r.PersonId == me) ?? await nights.IsRegisteredAsync(night.Id, me, ct);
            var ballot = isComing ? await selection.GetBallotAsync(night.Id, me, ct) : null;
            view = view with
            {
                PickCount = ballot?.Ranks.Count ?? 0,
                MaxRanks = (await selection.GetNightSettingsAsync(night.Id, ct)).MaxRanks,
                AnyGame = ballot?.AnyGame ?? false,
            };
        }

        if (IsOpen(phases, Democracy.HostCall))
        {
            view = view with { NominationCount = (await selection.GetOfferedGamesAsync(night.Id, ct)).SelectMany(o => o.Hosts).Count(h => h.Host == me) };
        }

        return published && await seating.GetTableOfAsync(night.Id, me, ct) is { } table
            ? view with { Table = new HomeTableView(table.TableNo, await seatingScreen.GameNameAsync(night.Id, table, ct)) }
            : view;
    }

    private async Task<OrganiserHomeView> OrganiserAsync(GameNightDto? night, CancellationToken ct) => new(
        night is null ? null : (await selection.GetPeopleWhoHaveChosenAsync(night.Id, ct)).Count,
        await people.CountPeopleAsync(ct),
        // By the rule the Members page marks people new with.
        (await placementRules.GetNewcomersAsync(night?.Id, ct)).Count);

    private async Task<SystemAdminHomeView?> SystemAdminAsync(CancellationToken ct) =>
        (await backups.GetScheduleAsync(ct)).Value is { } schedule
            ? new SystemAdminHomeView((await email.GetAsync(ct)).On, await membership.CountSystemAdminsAsync(ct), schedule)
            : null;

    private static bool IsOpen(IReadOnlyList<PhaseDto> phases, string kind) => phases.Any(p => p.Kind == kind && p.State == PhaseStateDto.Open);
}
