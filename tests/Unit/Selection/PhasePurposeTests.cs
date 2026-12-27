using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Settings;
using GameKnights.Selection.Modes.Democracy;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>
/// #115 FR-003: only a mode names its phases. Each phase a mode declares carries its purpose (nominations or the ballot),
/// and shared screens and seeds find a phase by that purpose. The shared default mode can't be changed by anyone.
/// </summary>
[Trait("Category", "Unit")]
public class PhasePurposeTests
{
    [Fact]
    public void Democracy_names_its_phases_and_gives_each_its_purpose()
    {
        var phases = new Democracy().Phases(new SelectionClubSettings());

        Assert.Equal(
            [("HostCall", SelectionStage.HostSelection, PhasePurpose.HostCall), ("Voting", SelectionStage.ParticipantChoice, PhasePurpose.Voting)],
            phases.Select(p => (p.Id, p.RunBy, p.Purpose)));
        Assert.Equal("HostCall", Democracy.HostCall);
        Assert.Equal("Voting", Democracy.Voting);
    }

    [Fact]
    public void A_phase_is_found_by_its_purpose_whatever_the_mode_calls_it()
    {
        IReadOnlyList<ModePhase> phases =
        [
            new("Propose", SelectionStage.HostSelection, PhasePurpose.HostCall),
            new("Vote", SelectionStage.ParticipantChoice, PhasePurpose.Voting),
        ];

        Assert.Equal("Propose", ModePhase.WithPurpose(phases, PhasePurpose.HostCall));
        Assert.Equal("Vote", ModePhase.WithPurpose(phases, PhasePurpose.Voting));
        Assert.Null(ModePhase.WithPurpose([new("Only", SelectionStage.HostSelection, PhasePurpose.HostCall)], PhasePurpose.Voting));
        Assert.Null(ModePhase.WithPurpose([], PhasePurpose.HostCall));
    }

    /// <summary>A phase the night's mode doesn't name has no purpose, and is called by its own stored name, never "Voting".</summary>
    [Theory]
    [InlineData(PhasePurpose.HostCall, "Host call")]
    [InlineData(PhasePurpose.Voting, "Voting")]
    [InlineData(null, "Shortlist")]
    public void A_phase_is_called_by_its_purpose_else_by_its_own_name(PhasePurpose? purpose, string words)
    {
        Assert.Equal(words, purpose.Words("Shortlist"));
        Assert.Equal(words, PhasePurposeWords.Words(purpose?.ToString(), "Shortlist"));
    }

    [Fact]
    public void An_app_with_no_selection_mode_is_refused_by_RequireAtLeastOneSelectionMode()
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
