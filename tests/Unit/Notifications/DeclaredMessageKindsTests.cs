using GameKnights.Notifications.Application;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.GameOffering.HostPicks;
using GameKnights.Selection.HostSelection.Volunteer;
using GameKnights.Selection.ParticipantChoice.RankedChoice;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Tests.Unit.Notifications;

/// <summary>
/// #114 edge cases: the start-up check stops the app, with a clear message, when a strategy declares a message kind
/// Notifications doesn't know, or two strategies declare the same kind. Today's strategies pass.
/// </summary>
[Trait("Category", "Unit")]
public class DeclaredMessageKindsTests
{
    private static PhaseMessageOwners Owners(params IParticipantChoicePolicy[] choices) => new(
        DemocracyMessages.Owners.PhaseList,
        new OptionRegistry<IHostSelectionPolicy>([new Volunteer()]),
        new OptionRegistry<IGameOfferingPolicy>([new HostPicks()]),
        new OptionRegistry<IParticipantChoicePolicy>(choices));

    [Fact]
    public void Todays_strategies_declare_only_kinds_Notifications_knows()
    {
        MessageKinds.CheckDeclared(Owners(new RankedChoice()).DeclaredKinds);
    }

    [Fact]
    public void A_declared_kind_Notifications_does_not_know_stops_the_app()
    {
        var refused = Assert.Throws<InvalidOperationException>(() => MessageKinds.CheckDeclared(Owners(new Declares("Choice", "VotingCountdown")).DeclaredKinds));

        Assert.Contains("VotingCountdown", refused.Message, StringComparison.Ordinal);
        Assert.Contains("Choice", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_strategies_declaring_one_kind_stop_the_app()
    {
        var refused = Assert.Throws<InvalidOperationException>(() => Owners(new RankedChoice(), new Declares("Other", "VotingOpen")));

        Assert.Contains("VotingOpen", refused.Message, StringComparison.Ordinal);
        Assert.Contains("RankedChoice", refused.Message, StringComparison.Ordinal);
    }

    private sealed class Declares(string name, string kind) : IParticipantChoicePolicy
    {
        public string Name => name;
        public OptionDescription Description { get; } = new("Test", "Test only.", []);
        public Type SettingsType => typeof(object);

        public IReadOnlyList<PhaseMessage> Messages { get; } =
            [new(kind, PhaseMessageTrigger.Opened, "s", "l", "b", PhaseMessageLink.NightPage, "x", "", 9)];

        public Refusal? Validate(
            IReadOnlyList<GameId> ranks, IReadOnlyCollection<GameId> ok, IReadOnlyCollection<GameId> no,
            IReadOnlySet<GameId> offered, SelectionClubSettings club) => null;
    }
}
