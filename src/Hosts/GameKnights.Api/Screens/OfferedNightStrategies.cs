using GameKnights.GameNights.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Api.Screens;

/// <summary>
/// The selection modes and table building strategies a night can be given (T070, T100), answered from
/// Selection's and Seating's registries so GameNights never names an option itself. A night's answer is completed
/// with its mode from Selection and its strategy from Seating when GameNights stores none (#117, FR-007).
/// </summary>
public sealed class OfferedNightStrategies(
    OptionRegistry<ISelectionMode> modes, OptionRegistry<ITableBuildingStrategy> strategies, ISelectionQueries selection, ISeatingQueries seating)
    : IOfferedNightStrategies
{
    public string? SelectionMode(string name) =>
        modes.All.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase))?.Name;

    public string? TableBuilding(string name) =>
        strategies.All.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))?.Name;

    public async Task<IReadOnlyList<string>?> PhasesOfAsync(string? selectionMode, CancellationToken ct)
    {
        var name = string.IsNullOrWhiteSpace(selectionMode) ? await selection.GetClubSelectionModeAsync(ct) : selectionMode.Trim();
        var mode = modes.All.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
        return mode?.Phases(new SelectionClubSettings { Mode = mode.Name }).Select(p => p.Id).ToList();
    }

    /// <summary>The night's own mode when it is offered, else the one Selection says it runs, so every answer names one mode.</summary>
    public async Task<GameNightDto> AnswerAsync(GameNightDto night, CancellationToken ct) => night with
    {
        SelectionMode = (night.SelectionMode is { } own ? SelectionMode(own) : null) ?? (await selection.GetNightSettingsAsync(night.Id, ct)).Mode,
        TableBuilding = night.TableBuilding ?? await seating.GetNightTableBuildingAsync(night.Id, ct),
    };
}
