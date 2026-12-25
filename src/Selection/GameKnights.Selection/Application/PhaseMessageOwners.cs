using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Selection.Application;

/// <summary>
/// The member messages the stage strategies declare, each for the phase it runs. One message kind has one owner: two
/// strategies declaring the same kind is refused when the app starts, before any message could go twice or not at all.
/// </summary>
public sealed class PhaseMessageOwners
{
    private readonly NightPhaseList _phaseList;
    private readonly OptionRegistry<IHostSelectionPolicy> _hostSelection;
    private readonly OptionRegistry<IGameOfferingPolicy> _gameOffering;
    private readonly OptionRegistry<IParticipantChoicePolicy> _participantChoice;

    public PhaseMessageOwners(
        NightPhaseList phaseList,
        OptionRegistry<IHostSelectionPolicy> hostSelection,
        OptionRegistry<IGameOfferingPolicy> gameOffering,
        OptionRegistry<IParticipantChoicePolicy> participantChoice)
    {
        _phaseList = phaseList;
        _hostSelection = hostSelection;
        _gameOffering = gameOffering;
        _participantChoice = participantChoice;

        DeclaredKinds = Declared().Select(d => (d.Option, d.Message.Kind)).ToList();
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (option, message) in Declared())
        {
            if (!owners.TryAdd(message.Kind, option))
            {
                throw new InvalidOperationException(
                    $"The message {message.Kind} is declared by both {owners[message.Kind]} and {option}; one message kind has one owner.");
            }
        }
    }

    /// <summary>The night's phase lists, as this reads them.</summary>
    public NightPhaseList PhaseList => _phaseList;

    /// <summary>Every message kind every registered strategy declares, with the strategy declaring it.</summary>
    public IReadOnlyList<(string Option, string Kind)> DeclaredKinds { get; }

    /// <summary>The messages of the mode's strategies, each with the id of the phase whose stage declares it, in list order.</summary>
    public IReadOnlyList<(string Phase, PhaseMessage Message)> For(SelectionClubSettings club)
    {
        var stages = _phaseList.ModeForNight.ModeFor(club.Mode).Stages(club);
        return _phaseList.Of(club)
            .SelectMany(p => Of(p.RunBy, stages).Select(m => (p.Id, m)))
            .OrderBy(x => x.m.Order)
            .ToList();
    }

    private IReadOnlyList<PhaseMessage> Of(SelectionStage stage, SelectionStages stages) => stage switch
    {
        SelectionStage.HostSelection => _hostSelection.Get(stages.HostSelection).Messages,
        SelectionStage.GameOffering => _gameOffering.Get(stages.GameOffering).Messages,
        _ => _participantChoice.Get(stages.ParticipantChoice).Messages,
    };

    private IEnumerable<(string Option, PhaseMessage Message)> Declared() =>
        _hostSelection.All.SelectMany(o => ((IHostSelectionPolicy)o).Messages.Select(m => (o.Name, m)))
            .Concat(_gameOffering.All.SelectMany(o => ((IGameOfferingPolicy)o).Messages.Select(m => (o.Name, m))))
            .Concat(_participantChoice.All.SelectMany(o => ((IParticipantChoicePolicy)o).Messages.Select(m => (o.Name, m))));
}
