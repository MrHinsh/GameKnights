using System.Globalization;
using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Contracts;
using GameKnights.Notifications.Domain;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Notifications.Application;

/// <summary>
/// Queues one kind of message to account holders for one game night: skips anyone who turned it off,
/// has no email, or was already sent it for this event (the outbox delivers at least once).
/// </summary>
public sealed class SendMessages(
    INotificationsRepository repo,
    IMessageLinks links,
    IPeopleQueries people,
    IGameNightQueries nights,
    IMembershipQueries membership,
    TimeProvider clock,
    IPushSubscriptions? subscriptions = null)
{
    /// <summary>A phase message, worded and linked as the strategy that owns it declares (#114).</summary>
    public Task SendAsync(Guid eventId, PhaseMessage declared, GameNightId nightId, IEnumerable<PersonId> candidates, DateTimeOffset? deadline, CancellationToken ct) =>
        SendAsync(eventId, Enum.Parse<MessageKind>(declared.Kind), nightId, candidates, deadline, ct, declared: declared);

    public async Task SendAsync(
        Guid eventId, MessageKind kind, GameNightId nightId, IEnumerable<PersonId> candidates, DateTimeOffset? deadline, CancellationToken ct, DateOnly? movedFrom = null,
        Func<PersonId, string?>? extraFor = null, PhaseMessage? declared = null)
    {
        var night = await nights.GetAsync(nightId, ct);
        if (night is null)
        {
            return;
        }

        var list = candidates.Distinct().ToList();
        var preferences = await repo.GetPreferencesAsync(list, ct);
        var to = MessageRules.Recipients(kind, list, preferences);
        var browser = subscriptions is null ? [] : MessageRules.BrowserRecipients(kind, list, preferences);
        if (to.Count == 0 && browser.Count == 0)
        {
            return;
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var link = declared?.Link switch
        {
            PhaseMessageLink.Nominate => links.HostCall(),
            PhaseMessageLink.NightPage => await links.ClubLinkAsync(nightId, ct),
            // Opens the Night page for this visit, whatever view the person keeps: its "Can't come?" withdraws from there (#113).
            _ when kind is MessageKind.PlaceOnNight => await links.ClubLinkAsync(nightId, ct) + "?view=guided",
            _ => kind is MessageKind.NightCancelled or MessageKind.NightMoved ? await links.ClubLinkAsync(nightId, ct) : await links.TablesLinkAsync(nightId, ct),
        };
        var by = Local(deadline, settings.TimeZone);
        var text = declared is not null
            ? MessageText.ForPhase(declared, settings.Name, night.Date, night.StartTime, night.Venue, by, link, links.Channels())
            : MessageText.For(kind, settings.Name, night.Date, night.StartTime, night.Venue, by, link, links.Channels(), movedFrom);

        var emails = to.Count == 0 ? new Dictionary<PersonId, string>() : await people.GetNotificationsEmailsAsync(to, ct);
        foreach (var person in to)
        {
            if (!emails.TryGetValue(person, out var email) || await repo.WasSentAsync(eventId, person, ct))
            {
                continue;
            }

            var body = extraFor?.Invoke(person) is { } extra ? text.Body.Insert(text.Body.IndexOf("\n\n", StringComparison.Ordinal) + 2, extra + "\n\n") : text.Body;
            repo.Add(Message.Queue(eventId, person, kind, nightId, email, text.Subject, body, link, clock.GetUtcNow()));
            await repo.SaveAsync(ct);
        }

        // Browser notifications (board 19): the subject and first paragraph, one to each browser the person turned on.
        var lead = text.Body.Split("\n\n")[0];
        foreach (var person in browser)
        {
            foreach (var s in await subscriptions!.GetForAsync(person, ct))
            {
                if (await subscriptions.WasPushedAsync(eventId, person, s.Id, ct))
                {
                    continue;
                }

                repo.Add(Message.QueueBrowser(eventId, person, kind, nightId, s.Id, text.Subject, lead, link, clock.GetUtcNow()));
                await repo.SaveAsync(ct);
            }
        }
    }

    private static DateTime? Local(DateTimeOffset? at, string zone) =>
        at is { } a ? TimeZoneInfo.ConvertTime(a, TimeZoneInfo.FindSystemTimeZoneById(zone)).DateTime : null;

    /// <summary>Active members with an account: the people phase messages go to.</summary>
    public async Task<IReadOnlyList<PersonId>> AccountMembersAsync(CancellationToken ct)
    {
        var accounts = await people.GetAccountsAsync(ct);
        var members = await membership.GetRolesAsync([.. accounts.Select(a => a.Id)], ct);
        return [.. accounts.Select(a => a.Id).Where(members.ContainsKey)];
    }

    /// <summary>The account holders among the given people.</summary>
    public async Task<IReadOnlyList<PersonId>> AccountsAmongAsync(IEnumerable<PersonId> ids, CancellationToken ct) =>
        (await people.GetManyAsync(ids, ct)).Values.Where(p => p.Kind == PersonKindDto.Account).Select(p => p.Id).ToList();
}

/// <summary>Sends queued messages; one failure doesn't stop the rest.</summary>
public sealed class DeliverMessages(
    INotificationsRepository repo, INotificationChannel channel, TimeProvider clock, IPushSubscriptions? subscriptions = null, IBrowserPushSender? push = null)
{
    public async Task<int> DeliverAsync(int max, CancellationToken ct)
    {
        var pending = await repo.GetPendingAsync(max, ct);
        foreach (var m in pending)
        {
            try
            {
                if (m.Channel == MessageChannel.Browser)
                {
                    if (!await PushAsync(m, ct))
                    {
                        m.MarkFailed();
                        await repo.SaveAsync(ct);
                        continue;
                    }
                }
                else
                {
                    await channel.SendAsync(new OutgoingNotification(m.PersonId, m.Address, m.Subject, m.Body, m.Link), ct);
                }

                m.MarkSent(clock.GetUtcNow());
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                m.MarkFailed();
            }

            await repo.SaveAsync(ct);
        }

        return pending.Count;
    }

    // A browser that unsubscribed or was reset answers "gone": its subscription is removed and the message fails.
    private async Task<bool> PushAsync(Message m, CancellationToken ct)
    {
        if (subscriptions is null || push is null || !Guid.TryParse(m.Address, out var id) || await subscriptions.GetAsync(id, ct) is not { } s)
        {
            return false;
        }

        var outcome = await push.SendAsync(new PushMessage(s.Endpoint, s.P256dh, s.Auth, m.Subject, m.Body, m.Link), ct);
        if (outcome == PushOutcome.Gone)
        {
            subscriptions.Remove(s);
            await subscriptions.SaveAsync(ct);
            return false;
        }

        return true;
    }
}

/// <summary>Subject and body for each message kind; every message links straight to its screen.</summary>
public static class MessageText
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-GB");

    public static (string Subject, string Body) For(
        MessageKind kind, string club, DateOnly date, TimeOnly start, string venue, DateTime? deadline, string link, string channels, DateOnly? movedFrom = null)
    {
        var day = date.ToString("dddd d MMMM", En);
        var was = (movedFrom ?? date).ToString("dddd d MMMM", En);
        var by = deadline is { } d ? d.ToString("dddd HH:mm", En) : null;
        var (subject, lead, action) = kind switch
        {
            MessageKind.TablesPublished => ($"Tables are up for {day}",
                $"The tables for {club} on {day} are published. See which game you're playing and who with.", "See the tables"),
            MessageKind.NightCancelled => ($"Cancelled: game night on {day}",
                $"The {club} game night on {day} is cancelled. You were registered, so we're letting you know.", "See the next game night"),
            MessageKind.PlaceOnNight => ($"You have a place on {day}",
                $"You were on the Reserves List for {club} on {day}, and a place came free: you're coming now. If you can't make it, withdraw so the next reserve gets it.", "See the game night"),
            MessageKind.NightMoved => ($"Moved: game night now on {day}",
                $"The {club} game night on {was} has moved to {day}. Your registration moves with it.", "See the game night"),
            _ => ($"Your seat changed for {day}",
                $"Your table for {club} on {day} has changed. See where you're sitting now.", "See the tables"),
        };

        return (subject, Body(lead, action, link, day, start, venue, club, channels));
    }

    /// <summary>
    /// A phase message as its strategy words it: <c>{club}</c>, <c>{day}</c> and <c>{by}</c> (the close, or "soon"), and
    /// text between <c>{?by}</c> and <c>{/by}</c> only when the phase has a close.
    /// </summary>
    public static (string Subject, string Body) ForPhase(
        PhaseMessage declared, string club, DateOnly date, TimeOnly start, string venue, DateTime? deadline, string link, string channels)
    {
        var day = date.ToString("dddd d MMMM", En);
        var by = deadline is { } d ? d.ToString("dddd HH:mm", En) : null;
        string Fill(string template) =>
            Regex.Replace(template, @"\{\?by\}(.*?)\{/by\}", m => by is null ? "" : m.Groups[1].Value, RegexOptions.Singleline)
                .Replace("{club}", club, StringComparison.Ordinal)
                .Replace("{day}", day, StringComparison.Ordinal)
                .Replace("{by}", by ?? "soon", StringComparison.Ordinal);
        return (Fill(declared.Subject), Body(Fill(declared.Lead), declared.Button, link, day, start, venue, club, channels));
    }

    private static string Body(string lead, string action, string link, string day, TimeOnly start, string venue, string club, string channels) =>
        $"{lead}\n\n{action}: {link}\n\n{day}, {start.ToString("HH:mm", En)}, {venue}\n\n" +
        $"You get this because you're a member of {club}. Turn these emails off: {channels}";

    /// <summary>The My messages label of a message Notifications owns; a phase message's label is its strategy's.</summary>
    public static string Label(MessageKind kind) => kind switch
    {
        MessageKind.TablesPublished => "Tables published",
        MessageKind.NightCancelled => "Game night cancelled",
        MessageKind.NightMoved => "Game night moved",
        MessageKind.RoleChanged => "Your role in the club",
        MessageKind.NameClaimed => "A member claimed a name",
        MessageKind.PlaceOnNight => "You have a place",
        _ => "Your seat changed",
    };
}

/// <summary>Everyone registered for a night hears when it is cancelled (FR-010, T072).</summary>
public sealed class TellRegisteredNightCancelled(SendMessages send, IGameNightQueries nights) : IDomainEventHandler<GameNightCancelled>, IMessagesPeople
{
    public async Task HandleAsync(GameNightCancelled e, CancellationToken cancellationToken)
    {
        var registered = (await nights.GetRegistrationsAsync(e.GameNightId, cancellationToken)).Select(r => r.PersonId);
        await send.SendAsync(e.EventId, MessageKind.NightCancelled, e.GameNightId, await send.AccountsAmongAsync(registered, cancellationToken), null, cancellationToken);
    }
}

/// <summary>Someone waiting who is given a place hears at once, by email and in the browser as they chose on Notifications (#113, User Story 4).</summary>
public sealed class TellPlaceOnNight(SendMessages send) : IDomainEventHandler<WaitingListChanged>, IMessagesPeople
{
    public Task HandleAsync(WaitingListChanged e, CancellationToken cancellationToken) =>
        e.Reason != WaitingListReason.GotPlace ? Task.CompletedTask : send.SendAsync(e.EventId, MessageKind.PlaceOnNight, e.GameNightId, [e.PersonId], null, cancellationToken);
}

/// <summary>Everyone registered for a night hears when it moves to another date (FR-010, T072).</summary>
public sealed class TellRegisteredNightMoved(SendMessages send, IGameNightQueries nights) : IDomainEventHandler<GameNightMoved>, IMessagesPeople
{
    public async Task HandleAsync(GameNightMoved e, CancellationToken cancellationToken)
    {
        var registered = (await nights.GetRegistrationsAsync(e.GameNightId, cancellationToken)).Select(r => r.PersonId);
        await send.SendAsync(e.EventId, MessageKind.NightMoved, e.GameNightId, await send.AccountsAmongAsync(registered, cancellationToken), null, cancellationToken, e.From);
    }
}

/// <summary>
/// The message the night's strategy declares for its phase opening, to every account-holding member; a phase with no
/// declared message sends nothing. Notifications keeps no phase list of its own (#114).
/// </summary>
public sealed class TellMembersPhaseOpened(SendMessages send, ISelectionQueries selection) : IDomainEventHandler<PhaseOpened>, IMessagesPeople
{
    public async Task HandleAsync(PhaseOpened e, CancellationToken cancellationToken)
    {
        var declared = (await selection.GetPhaseMessagesAsync(e.GameNightId, cancellationToken))
            .Where(d => d.Phase == e.Kind && d.Message.When.Reminder is null).Select(d => d.Message).FirstOrDefault();
        if (declared is not null)
        {
            await send.SendAsync(e.EventId, declared, e.GameNightId, await send.AccountMembersAsync(cancellationToken), e.ClosesAt, cancellationToken);
        }
    }
}

/// <summary>
/// The "closes soon" message the night's strategy declares for its phase, to every account-holding member: the declared
/// reminder with the highest number not past the one reached (a first reminder at the least).
/// </summary>
public sealed class TellMembersPhaseClosingSoon(SendMessages send, ISelectionQueries selection) : IDomainEventHandler<PhaseClosingSoon>, IMessagesPeople
{
    public async Task HandleAsync(PhaseClosingSoon e, CancellationToken cancellationToken)
    {
        var reached = Math.Max(1, e.Reminder);
        var declared = (await selection.GetPhaseMessagesAsync(e.GameNightId, cancellationToken))
            .Where(d => d.Phase == e.Kind && d.Message.When.Reminder is { } n && n <= reached)
            .Select(d => d.Message).OrderByDescending(m => m.When.Reminder).FirstOrDefault();
        if (declared is not null)
        {
            await send.SendAsync(e.EventId, declared, e.GameNightId, await send.AccountMembersAsync(cancellationToken), e.ClosesAt, cancellationToken);
        }
    }
}

/// <summary>
/// "Tables published" to everyone seated the first time; "your seat changed" to people moved later. Each
/// message carries the tutorial link of the person's game when its host gave one (FR-012a, T170).
/// </summary>
public sealed class TellSeatedTablesPublished(SendMessages send, ISeatingQueries seating, ISelectionQueries selection) : IDomainEventHandler<TablesPublished>, IMessagesPeople
{
    public async Task HandleAsync(TablesPublished e, CancellationToken cancellationToken)
    {
        var tables = await seating.GetPublishedAsync(e.GameNightId, cancellationToken) ?? [];
        var offered = await selection.GetOfferedGamesAsync(e.GameNightId, cancellationToken);
        var tutorials = new Dictionary<PersonId, string>();
        foreach (var t in tables)
        {
            var link = offered.Where(o => o.GameId == t.GameId).SelectMany(o => o.Hosts).FirstOrDefault(h => h.Host == t.Host)?.TutorialLink;
            if (link is null)
            {
                continue;
            }

            foreach (var p in t.Seats.Append(t.Host))
            {
                tutorials[p] = link;
            }
        }

        await send.SendAsync(e.EventId, MessageRules.ForPublish(e.First), e.GameNightId, await send.AccountsAmongAsync(e.Changed, cancellationToken), null, cancellationToken,
            extraFor: p => tutorials.TryGetValue(p, out var l) ? $"Tutorial for your game: {l}" : null);
    }
}

public sealed class ChannelPreferences(INotificationsRepository repo, IGameNightQueries? nights = null, ISelectionQueries? selection = null) : IChannelPreferences
{
    public async Task<IReadOnlyList<ChannelSettingDto>> GetAsync(PersonId person, CancellationToken ct) =>
        await ViewAsync(await repo.GetPreferenceAsync(person, ct) ?? ChannelPreference.Default(person), ct);

    public async Task<Result<IReadOnlyList<ChannelSettingDto>>> SetAsync(PersonId person, string kind, bool on, CancellationToken ct)
    {
        if (!Enum.TryParse<MessageKind>(kind, out var k) || !Enum.IsDefined(k))
        {
            return Refuse.Invalid("message-kind", "There is no such message.");
        }

        var prefs = await repo.GetPreferenceAsync(person, ct);
        if (prefs is null)
        {
            prefs = ChannelPreference.Default(person);
            repo.Add(prefs);
        }

        prefs.Set(k, on);
        await repo.SaveAsync(ct);
        return Result<IReadOnlyList<ChannelSettingDto>>.Ok(await ViewAsync(prefs, ct));
    }

    public async Task<Result<IReadOnlyList<ChannelSettingDto>>> SetBrowserAsync(PersonId person, string kind, bool on, CancellationToken ct)
    {
        if (!Enum.TryParse<MessageKind>(kind, out var k) || !Enum.IsDefined(k))
        {
            return Refuse.Invalid("message-kind", "There is no such message.");
        }

        var prefs = await repo.GetPreferenceAsync(person, ct);
        if (prefs is null)
        {
            prefs = ChannelPreference.Default(person);
            repo.Add(prefs);
        }

        prefs.SetBrowser(k, on);
        await repo.SaveAsync(ct);
        return Result<IReadOnlyList<ChannelSettingDto>>.Ok(await ViewAsync(prefs, ct));
    }

    /// <summary>
    /// The messages Notifications owns itself, declared as the strategies declare theirs: in their place on the list
    /// after the phase messages, each with when it is sent and what it is for.
    /// </summary>
    private static readonly (MessageKind Kind, string When, string Help)[] Own =
    [
        (MessageKind.PlaceOnNight, "When it happens", "When you're on the Reserves List and a place comes free."),
        (MessageKind.TablesPublished, "When an organiser publishes", "Which table you're at, with a link to the tables"),
        (MessageKind.SeatChanged, "When it happens", "If an organiser moves you after the tables are out"),
        (MessageKind.NightCancelled, "When it happens", "If a night you're coming to is cancelled"),
        (MessageKind.NightMoved, "When it happens", "If a night you're coming to moves to another date"),
        (MessageKind.RoleChanged, "When it happens", "If you become an organiser or step down"),
        (MessageKind.NameClaimed, "When it happens", "Organisers: when a member says which name on the list is theirs"),
    ];

    /// <summary>
    /// The list: the phase messages the club's strategies declare, in their order, then the messages Notifications owns
    /// (#114). A reminder's time is the club's, from the schedule row of the phase it belongs to.
    /// </summary>
    private async Task<List<ChannelSettingDto>> ViewAsync(ChannelPreference p, CancellationToken ct)
    {
        var declared = selection is null ? [] : await selection.GetPhaseMessagesAsync(null, ct);
        var schedule = nights is null ? [] : PhaseRules.Parse(await nights.GetClubPhaseScheduleAsync(ct));
        var list = new List<ChannelSettingDto>();
        foreach (var (phase, m) in declared)
        {
            if (!Enum.TryParse<MessageKind>(m.Kind, out var k))
            {
                continue;
            }

            // The phase's "closes soon" reminders, furthest from the close first: the 1st, 2nd and 3rd rows' times.
            var reminders = (schedule.FirstOrDefault(r => r.Phase.Equals(phase, StringComparison.OrdinalIgnoreCase))?.RemindMinutesBefore ?? []).OrderDescending().ToList();
            list.Add(new ChannelSettingDto(m.Kind, m.Label, p.Wants(k), p.WantsBrowser(k), When(m.When.Reminder, reminders), m.Help is "" ? null : m.Help));
        }

        list.AddRange(Own.Select(o => new ChannelSettingDto(o.Kind.ToString(), MessageText.Label(o.Kind), p.Wants(o.Kind), p.WantsBrowser(o.Kind), o.When, o.Help)));
        return list;
    }

    /// <summary>An "opened" message goes when its phase opens; a reminder at the club's time for it.</summary>
    private static string When(int? reminder, List<int> reminders) =>
        reminder is not { } n ? "When it opens" : reminders.Count >= n ? $"{Before(reminders[n - 1])} before the close" : "The club doesn't send this reminder";

    private static string Before(int minutes) =>
        minutes % 60 == 0 ? (minutes / 60 == 1 ? "1 hour" : $"{minutes / 60} hours") : minutes < 60 ? $"{minutes} minutes" : $"{minutes / 60} h {minutes % 60} min";
}

/// <summary>A member's browsers that take notifications (board 19): the key a browser subscribes with, and its subscriptions.</summary>
public sealed class BrowserPush(IPushSubscriptions subscriptions, IBrowserPushSender push, TimeProvider clock) : IBrowserPush
{
    public async Task<BrowserPushDto> GetAsync(PersonId person, CancellationToken ct) =>
        new(push.PublicKey, (await subscriptions.GetForAsync(person, ct)).Count);

    public async Task<Result<BrowserPushDto>> SubscribeAsync(PersonId person, string endpoint, string p256dh, string auth, CancellationToken ct)
    {
        if (await subscriptions.GetByEndpointAsync(endpoint, ct) is { } known)
        {
            known.Renew(person, p256dh, auth);
        }
        else
        {
            var created = PushSubscription.Create(person, endpoint, p256dh, auth, clock.GetUtcNow());
            if (!created.IsSuccess)
            {
                return created.Refusal!;
            }

            subscriptions.Add(created.Value!);
        }

        await subscriptions.SaveAsync(ct);
        return Result<BrowserPushDto>.Ok(await GetAsync(person, ct));
    }

    public async Task<Result<BrowserPushDto>> UnsubscribeAsync(PersonId person, string endpoint, CancellationToken ct)
    {
        if (await subscriptions.GetByEndpointAsync(endpoint, ct) is { } s && s.PersonId == person)
        {
            subscriptions.Remove(s);
            await subscriptions.SaveAsync(ct);
        }

        return Result<BrowserPushDto>.Ok(await GetAsync(person, ct));
    }
}
