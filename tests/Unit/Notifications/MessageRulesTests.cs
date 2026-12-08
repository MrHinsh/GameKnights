using BoardGameClub.Notifications.Domain;
using BoardGameClub.SharedKernel;

namespace BoardGameClub.Tests.Unit.Notifications;

/// <summary>
/// FR-028: which message each event sends and to whom, honouring each member's channel preferences
/// (data-model.md ChannelPreference).
/// </summary>
public class MessageRulesTests
{
    private static readonly PersonId Ann = PersonId.New(), Ben = PersonId.New(), Cat = PersonId.New();

    [Theory]
    [InlineData(PhaseKind.HostCall, false, MessageKind.NominationsOpen)]
    [InlineData(PhaseKind.Voting, false, MessageKind.VotingOpen)]
    [InlineData(PhaseKind.Voting, true, MessageKind.VotingClosesSoon)]
    public void Each_phase_message_has_its_kind(PhaseKind phase, bool closingSoon, MessageKind expected)
    {
        Assert.Equal(expected, MessageRules.ForPhase(phase, closingSoon));
    }

    [Fact]
    public void Nominations_closing_soon_sends_nothing()
    {
        Assert.Null(MessageRules.ForPhase(PhaseKind.HostCall, closingSoon: true));
    }

    [Fact]
    public void The_first_publish_tells_people_tables_are_published_and_later_ones_that_their_seat_changed()
    {
        Assert.Equal(MessageKind.TablesPublished, MessageRules.ForPublish(first: true));
        Assert.Equal(MessageKind.SeatChanged, MessageRules.ForPublish(first: false));
    }

    [Fact]
    public void Every_message_is_on_until_a_member_turns_it_off()
    {
        var prefs = ChannelPreference.Default(Ann);

        Assert.All(Enum.GetValues<MessageKind>(), k => Assert.True(prefs.Wants(k)));
    }

    [Fact]
    public void A_member_who_turned_a_message_off_does_not_get_it()
    {
        var annOff = ChannelPreference.Default(Ann);
        annOff.Set(MessageKind.VotingClosesSoon, on: false);

        var to = MessageRules.Recipients(MessageKind.VotingClosesSoon, [Ann, Ben], [annOff]);

        Assert.Equal([Ben], to);
        Assert.Equal([Ann, Ben], MessageRules.Recipients(MessageKind.VotingOpen, [Ann, Ben], [annOff]));
    }

    [Fact]
    public void Turning_a_message_back_on_restores_it()
    {
        var prefs = ChannelPreference.Default(Cat);
        prefs.Set(MessageKind.SeatChanged, on: false);
        prefs.Set(MessageKind.SeatChanged, on: true);

        Assert.True(prefs.Wants(MessageKind.SeatChanged));
    }

    [Fact]
    public void Nobody_is_sent_the_same_message_twice()
    {
        Assert.Equal([Ann, Ben], MessageRules.Recipients(MessageKind.VotingOpen, [Ann, Ben, Ann], []));
    }
}
