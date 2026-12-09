using GameKnights.SharedKernel;

namespace GameKnights.Notifications.Domain;

/// <summary>The messages account holders can get by email (FR-028).</summary>
public enum MessageKind
{
    NominationsOpen,
    VotingOpen,
    VotingClosesSoon,
    TablesPublished,
    SeatChanged,
    NightCancelled,
    NightMoved,
    RoleChanged,
}

/// <summary>The two phases a game night's messages follow.</summary>
public enum PhaseKind
{
    HostCall,
    Voting,
}

/// <summary>A member's email on/off per message kind (data-model.md ChannelPreference). Everything is on by default.</summary>
public sealed class ChannelPreference
{
    private ChannelPreference() { }

    public PersonId PersonId { get; private set; }
    /// <summary>The kinds turned off, stored as a list.</summary>
    public List<MessageKind> Off { get; private set; } = [];

    public static ChannelPreference Default(PersonId person) => new() { PersonId = person };

    public bool Wants(MessageKind kind) => !Off.Contains(kind);

    public void Set(MessageKind kind, bool on)
    {
        Off.Remove(kind);
        if (!on)
        {
            Off.Add(kind);
        }
    }
}

public enum MessageStatus
{
    Pending,
    Sent,
    Failed,
}

/// <summary>
/// One message to one person (data-model.md Message). Queued when the event arrives and sent later by a
/// worker, so a slow or missing mail server never holds up the club's other events. The event id keeps
/// queuing idempotent.
/// </summary>
public sealed class Message
{
    private Message() { }

    public Guid Id { get; private set; }
    public Guid EventId { get; private set; }
    public PersonId PersonId { get; private set; }
    public MessageKind Kind { get; private set; }
    public GameNightId GameNightId { get; private set; }
    public string Address { get; private set; } = "";
    public string Subject { get; private set; } = "";
    public string Body { get; private set; } = "";
    public string Link { get; private set; } = "";
    public DateTimeOffset QueuedAt { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }
    public MessageStatus Status { get; private set; }

    public static Message Queue(Guid eventId, PersonId person, MessageKind kind, GameNightId night, string address, string subject, string body, string link, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        EventId = eventId,
        PersonId = person,
        Kind = kind,
        GameNightId = night,
        Address = address,
        Subject = subject,
        Body = body,
        Link = link,
        QueuedAt = now,
        Status = MessageStatus.Pending,
    };

    public void MarkSent(DateTimeOffset now)
    {
        Status = MessageStatus.Sent;
        SentAt = now;
    }

    /// <summary>Delivery failed; kept so it isn't retried forever.</summary>
    public void MarkFailed() => Status = MessageStatus.Failed;
}
/// <summary>Which message an event sends, and who gets it.</summary>
public static class MessageRules
{
    /// <summary>Opening sends "nominations open" or "voting open"; only voting has a "closes soon".</summary>
    public static MessageKind? ForPhase(PhaseKind phase, bool closingSoon) => (phase, closingSoon) switch
    {
        (PhaseKind.HostCall, false) => MessageKind.NominationsOpen,
        (PhaseKind.Voting, false) => MessageKind.VotingOpen,
        (PhaseKind.Voting, true) => MessageKind.VotingClosesSoon,
        _ => null,
    };

    /// <summary>The first publish tells everyone seated; later ones tell only people whose seat changed.</summary>
    public static MessageKind ForPublish(bool first) => first ? MessageKind.TablesPublished : MessageKind.SeatChanged;

    /// <summary>The candidates who haven't turned this kind off, each once, in order.</summary>
    public static IReadOnlyList<PersonId> Recipients(MessageKind kind, IEnumerable<PersonId> candidates, IEnumerable<ChannelPreference> preferences)
    {
        var off = preferences.Where(p => !p.Wants(kind)).Select(p => p.PersonId).ToHashSet();
        return candidates.Distinct().Where(p => !off.Contains(p)).ToList();
    }
}
