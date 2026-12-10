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
    /// <summary>The second "closes soon" reminder (board 19); <see cref="VotingClosesSoon"/> is the first.</summary>
    VotingClosesSoon2,
    /// <summary>The third "closes soon" reminder.</summary>
    VotingClosesSoon3,
    /// <summary>Organisers: a member said which name on the list is theirs (FR-006a, T234).</summary>
    NameClaimed,
}

/// <summary>How a message reaches the person: email, or a browser notification (Web Push, board 19).</summary>
public enum MessageChannel
{
    Email,
    Browser,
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
    /// <summary>The kinds the person also wants as a browser notification (board 19); none by default.</summary>
    public List<MessageKind> BrowserOn { get; private set; } = [];

    public static ChannelPreference Default(PersonId person) => new() { PersonId = person };

    public bool Wants(MessageKind kind) => !Off.Contains(kind);

    public bool WantsBrowser(MessageKind kind) => BrowserOn.Contains(kind);

    public void SetBrowser(MessageKind kind, bool on)
    {
        BrowserOn.Remove(kind);
        if (on)
        {
            BrowserOn.Add(kind);
        }
    }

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
    /// <summary>Email (Address is the email) or Browser (Address is the push subscription's id).</summary>
    public MessageChannel Channel { get; private set; }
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

    /// <summary>A browser notification to one of the person's push subscriptions (Address is the subscription's id).</summary>
    public static Message QueueBrowser(Guid eventId, PersonId person, MessageKind kind, GameNightId night, Guid subscription, string title, string body, string link, DateTimeOffset now)
    {
        var m = Queue(eventId, person, kind, night, subscription.ToString(), title, body, link, now);
        m.Channel = MessageChannel.Browser;
        return m;
    }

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
    public static MessageKind? ForPhase(PhaseKind phase, bool closingSoon, int reminder = 1) => (phase, closingSoon) switch
    {
        (PhaseKind.HostCall, false) => MessageKind.NominationsOpen,
        (PhaseKind.Voting, false) => MessageKind.VotingOpen,
        (PhaseKind.Voting, true) => reminder switch { >= 3 => MessageKind.VotingClosesSoon3, 2 => MessageKind.VotingClosesSoon2, _ => MessageKind.VotingClosesSoon },
        _ => null,
    };

    /// <summary>The candidates who want this kind as a browser notification, each once, in order.</summary>
    public static IReadOnlyList<PersonId> BrowserRecipients(MessageKind kind, IEnumerable<PersonId> candidates, IEnumerable<ChannelPreference> preferences)
    {
        var on = preferences.Where(p => p.WantsBrowser(kind)).Select(p => p.PersonId).ToHashSet();
        return candidates.Distinct().Where(on.Contains).ToList();
    }

    /// <summary>The first publish tells everyone seated; later ones tell only people whose seat changed.</summary>
    public static MessageKind ForPublish(bool first) => first ? MessageKind.TablesPublished : MessageKind.SeatChanged;

    /// <summary>The candidates who haven't turned this kind off, each once, in order.</summary>
    public static IReadOnlyList<PersonId> Recipients(MessageKind kind, IEnumerable<PersonId> candidates, IEnumerable<ChannelPreference> preferences)
    {
        var off = preferences.Where(p => !p.Wants(kind)).Select(p => p.PersonId).ToHashSet();
        return candidates.Distinct().Where(p => !off.Contains(p)).ToList();
    }
}
