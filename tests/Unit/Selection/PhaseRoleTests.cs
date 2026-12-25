using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Settings;
using GameKnights.Selection.Modes.Democracy;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>
/// #115 FR-003: only a mode names its phases. Each phase a mode declares carries its role (nominations or the ballot),
/// and shared screens and seeds find a phase by that role. The shared default mode can't be changed by anyone.
/// </summary>
[Trait("Category", "Unit")]
public class PhaseRoleTests
{
    [Fact]
    public void Democracy_names_its_phases_and_gives_each_its_role()
    {
        var phases = new Democracy().Phases(new SelectionClubSettings());

        Assert.Equal(
            [("HostCall", SelectionStage.HostSelection, PhaseRole.Nominating), ("Voting", SelectionStage.ParticipantChoice, PhaseRole.Balloting)],
            phases.Select(p => (p.Id, p.RunBy, p.Role)));
        Assert.Equal("HostCall", Democracy.HostCall);
        Assert.Equal("Voting", Democracy.Voting);
    }

    [Fact]
    public void A_phase_is_found_by_its_role_and_the_first_with_it_wins()
    {
        IReadOnlyList<ModePhase> phases =
        [
            new("Propose", SelectionStage.HostSelection, PhaseRole.Nominating),
            new("Shortlist", SelectionStage.GameOffering, PhaseRole.Nominating),
            new("Vote", SelectionStage.ParticipantChoice, PhaseRole.Balloting),
        ];

        Assert.Equal("Propose", ModePhase.WithRole(phases, PhaseRole.Nominating));
        Assert.Equal("Vote", ModePhase.WithRole(phases, PhaseRole.Balloting));
        Assert.Null(ModePhase.WithRole([new("Only", SelectionStage.HostSelection, PhaseRole.Nominating)], PhaseRole.Balloting));
        Assert.Null(ModePhase.WithRole([], PhaseRole.Nominating));
    }

    [Fact]
    public void A_host_with_no_selection_mode_is_refused_by_RequireAtLeastOneSelectionMode()
    {
        var refused = Assert.Throws<InvalidOperationException>(() => SelectionModeForNight.RequireAtLeastOneSelectionMode(new OptionRegistry<ISelectionMode>([])));

        Assert.Contains("No selection mode is registered", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Nothing_can_change_the_shared_unset_default()
    {
        var unset = ClubSelectionDefaults.Unset;
        unset.Set("Changed");

        Assert.Equal("", ClubSelectionDefaults.Unset.Mode);
        Assert.NotSame(ClubSelectionDefaults.Unset, ClubSelectionDefaults.Unset);
    }
}
