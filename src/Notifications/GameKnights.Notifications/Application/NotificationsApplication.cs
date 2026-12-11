using System.Globalization;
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
    public async Task SendAsync(
        Guid eventId, MessageKind kind, GameNightId nightId, IEnumerable<PersonId> candidates, DateTimeOffset? deadline, CancellationToken ct, DateOnly? movedFrom = null,
        Func<PersonId, string?>? extraFor = null)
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
        var link = kind switch
        {
            MessageKind.NominationsOpen => links.HostCall(),
            MessageKind.VotingOpen or MessageKind.VotingClosesSoon or MessageKind.VotingClosesSoon2 or MessageKind.VotingClosesSoon3 or MessageKind.NightCancelled or MessageKind.NightMoved => await links.ClubLinkAsync(nightId, ct),
            _ => await links.TablesLinkAsync(nightId, ct),
        };
        var text = MessageText.For(kind, settings.Name, night.Date, night.StartTime, night.Venue, Local(deadline, settings.TimeZone), link, links.Channels(), movedFrom);

        foreach (var person in to)
        {
            if (await repo.WasSentAsync(eventId, person, ct) || await people.GetNotificationsEmailAsync(person, ct) is not { } email)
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
        var result = new List<PersonId>();
        foreach (var a in await people.GetAccountsAsync(ct))
        {
            if (await membership.GetRoleAsync(a.Id, ct) is not null)
            {
                result.Add(a.Id);
            }
        }

        return result;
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
            MessageKind.NominationsOpen => ($"Nominations are open for {day}",
                $"Hosting a game at {club} on {day}? Nominate what you'll bring" + (by is null ? "." : $" by {by}."), "Nominate games"),
            MessageKind.VotingOpen => ($"Voting is open for {day}",
                $"Rank the games you'd like to play at {club} on {day}" + (by is null ? "." : $". Voting closes {by}."), "Vote now"),
            MessageKind.VotingClosesSoon or MessageKind.VotingClosesSoon2 or MessageKind.VotingClosesSoon3 => ($"Voting closes {by ?? "soon"}",
                $"Voting for {club} on {day} closes {by ?? "soon"}. If you haven't ranked your games yet, there's still time.", "Vote now"),
            MessageKind.TablesPublished => ($"Tables are up for {day}",
                $"The tables for {club} on {day} are published. See which game you're playing and who with.", "See the tables"),
            MessageKind.NightCancelled => ($"Cancelled: game night on {day}",
                $"The {club} game night on {day} is cancelled. You were registered, so we're letting you know.", "See the next game night"),
            MessageKind.NightMoved => ($"Moved: game night now on {day}",
                $"The {club} game night on {was} has moved to {day}. Your registration moves with it.", "See the game night"),
            _ => ($"Your seat changed for {day}",
                $"Your table for {club} on {day} has changed. See where you're sitting now.", "See the tables"),
        };

        var body = $"{lead}\n\n{action}: {link}\n\n{day}, {start.ToString("HH:mm", En)}, {venue}\n\n" +
                   $"You get this because you're a member of {club}. Turn these emails off: {channels}";
        return (subject, body);
    }

    public static string Label(MessageKind kind) => kind switch
    {
        MessageKind.NominationsOpen => "Nominations open",
        MessageKind.VotingOpen => "Voting open",
        MessageKind.VotingClosesSoon => "Voting closes soon · 1st reminder",
        MessageKind.VotingClosesSoon2 => "Voting closes soon · 2nd reminder",
        MessageKind.VotingClosesSoon3 => "Voting closes soon · 3rd reminder",
        MessageKind.TablesPublished => "Tables published",
        MessageKind.NightCancelled => "Game night cancelled",
        MessageKind.NightMoved => "Game night moved",
        MessageKind.RoleChanged => "Your role in the club",
        MessageKind.NameClaimed => "A member claimed a name",
        _ => "Your seat changed",
    };
}

/// <summary>Everyone registered for a night hears when it is cancelled (FR-010, T072).</summary>
public sealed class TellRegisteredNightCancelled(SendMessages send, IGameNightQueries nights) : IDomainEventHandler<GameNightCancelled>
{
    public async Task HandleAsync(GameNightCancelled e, CancellationToken cancellationToken)
    {
        var registered = (await nights.GetRegistrationsAsync(e.GameNightId, cancellationToken)).Select(r => r.PersonId);
        await send.SendAsync(e.EventId, MessageKind.NightCancelled, e.GameNightId, await send.AccountsAmongAsync(registered, cancellationToken), null, cancellationToken);
    }
}

/// <summary>Everyone registered for a night hears when it moves to another date (FR-010, T072).</summary>
public sealed class TellRegisteredNightMoved(SendMessages send, IGameNightQueries nights) : IDomainEventHandler<GameNightMoved>
{
    public async Task HandleAsync(GameNightMoved e, CancellationToken cancellationToken)
    {
        var registered = (await nights.GetRegistrationsAsync(e.GameNightId, cancellationToken)).Select(r => r.PersonId);
        await send.SendAsync(e.EventId, MessageKind.NightMoved, e.GameNightId, await send.AccountsAmongAsync(registered, cancellationToken), null, cancellationToken, e.From);
    }
}

/// <summary>"Nominations open" and "voting open" to every account-holding member.</summary>
public sealed class TellMembersPhaseOpened(SendMessages send) : IDomainEventHandler<PhaseOpened>
{
    public async Task HandleAsync(PhaseOpened e, CancellationToken cancellationToken)
    {
        if (MessageRules.ForPhase(e.Kind == PhaseKindDto.Voting ? PhaseKind.Voting : PhaseKind.HostCall, closingSoon: false) is { } kind)
        {
            await send.SendAsync(e.EventId, kind, e.GameNightId, await send.AccountMembersAsync(cancellationToken), e.ClosesAt, cancellationToken);
        }
    }
}

/// <summary>"Voting closes soon" to every account-holding member.</summary>
public sealed class TellMembersPhaseClosingSoon(SendMessages send) : IDomainEventHandler<PhaseClosingSoon>
{
    public async Task HandleAsync(PhaseClosingSoon e, CancellationToken cancellationToken)
    {
        if (MessageRules.ForPhase(e.Kind == PhaseKindDto.Voting ? PhaseKind.Voting : PhaseKind.HostCall, closingSoon: true, e.Reminder) is { } kind)
        {
            await send.SendAsync(e.EventId, kind, e.GameNightId, await send.AccountMembersAsync(cancellationToken), e.ClosesAt, cancellationToken);
        }
    }
}

/// <summary>
/// "Tables published" to everyone seated the first time; "your seat changed" to people moved later. Each
/// message carries the tutorial link of the person's game when its host gave one (FR-012a, T170).
/// </summary>
public sealed class TellSeatedTablesPublished(SendMessages send, ISeatingQueries seating, ISelectionQueries selection) : IDomainEventHandler<TablesPublished>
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

public sealed class ChannelPreferences(INotificationsRepository repo, IMembershipQueries? membership = null) : IChannelPreferences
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

    private async Task<List<ChannelSettingDto>> ViewAsync(ChannelPreference p, CancellationToken ct)
    {
        // The club's "closes soon" reminders for voting, furthest from the close first: the 1st, 2nd and 3rd rows' times.
        var reminders = membership is null ? [] :
            (PhaseRules.Parse((await membership.GetClubSettingsAsync(ct)).PhaseSchedule)
                .FirstOrDefault(r => r.Phase.Equals("Voting", StringComparison.OrdinalIgnoreCase))?.RemindMinutesBefore ?? []).OrderDescending().ToList();
        return Enum.GetValues<MessageKind>()
            .Select(k => new ChannelSettingDto(k.ToString(), MessageText.Label(k), p.Wants(k), p.WantsBrowser(k), When(k, reminders))).ToList();
    }

    private static string? When(MessageKind kind, List<int> reminders)
    {
        var n = kind switch { MessageKind.VotingClosesSoon => 1, MessageKind.VotingClosesSoon2 => 2, MessageKind.VotingClosesSoon3 => 3, _ => 0 };
        return n == 0 ? null : reminders.Count >= n ? $"{Before(reminders[n - 1])} before the close" : "The club doesn't send this reminder";
    }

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
