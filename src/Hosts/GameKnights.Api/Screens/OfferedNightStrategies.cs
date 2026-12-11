using GameKnights.GameNights.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Api.Screens;

/// <summary>
/// The selection modes and table building strategies a night can be given (T070, T100), answered from
/// Selection's and Seating's registries so GameNights never names an option itself.
/// </summary>
public sealed class OfferedNightStrategies(OptionRegistry<ISelectionMode> modes, OptionRegistry<ITableBuildingStrategy> strategies)
    : IOfferedNightStrategies
{
    public string? SelectionMode(string name) =>
        modes.All.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase))?.Name;

    public string? TableBuilding(string name) =>
        strategies.All.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))?.Name;
}
