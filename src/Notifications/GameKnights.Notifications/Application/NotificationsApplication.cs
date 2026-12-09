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
    TimeProvider clock)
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
        var to = MessageRules.Recipients(kind, list, await repo.GetPreferencesAsync(list, ct));
        if (to.Count == 0)
        {
            return;
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var link = kind switch
        {
            MessageKind.NominationsOpen => links.HostCall(),
            MessageKind.VotingOpen or MessageKind.VotingClosesSoon or MessageKind.NightCancelled or MessageKind.NightMoved => await links.ClubLinkAsync(nightId, ct),
            _ => await links.TablesLinkAsync(nightId, ct),
        };
        var text = MessageText.For(kind, settings.Name, night.Date, night.StartTime, night.Venue, Local(deadline, settings.TimeZone), link, links.Channels(), movedFrom);

        foreach (var person in to)
        {
            if (await repo.WasSentAsync(eventId, person, ct) || await people.GetEmailAsync(person, ct) is not { } email)
            {
                continue;
            }

            var body = extraFor?.Invoke(person) is { } extra ? text.Body.Insert(text.Body.IndexOf("\n\n", StringComparison.Ordinal) + 2, extra + "\n\n") : text.Body;
            repo.Add(Message.Queue(eventId, person, kind, nightId, email, text.Subject, body, link, clock.GetUtcNow()));
            await repo.SaveAsync(ct);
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
public sealed class DeliverMessages(INotificationsRepository repo, INotificationChannel channel, TimeProvider clock)
{
    public async Task<int> DeliverAsync(int max, CancellationToken ct)
    {
        var pending = await repo.GetPendingAsync(max, ct);
        foreach (var m in pending)
        {
            try
            {
                await channel.SendAsync(new OutgoingNotification(m.PersonId, m.Address, m.Subject, m.Body, m.Link), ct);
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
            MessageKind.VotingClosesSoon => ($"Voting closes {by ?? "soon"}",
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
        MessageKind.VotingClosesSoon => "Voting closes soon",
        MessageKind.TablesPublished => "Tables published",
        MessageKind.NightCancelled => "Game night cancelled",
        MessageKind.NightMoved => "Game night moved",
        MessageKind.RoleChanged => "Your role in the club",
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
        if (MessageRules.ForPhase(e.Kind == PhaseKindDto.Voting ? PhaseKind.Voting : PhaseKind.HostCall, closingSoon: true) is { } kind)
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

public sealed class ChannelPreferences(INotificationsRepository repo) : IChannelPreferences
{
    public async Task<IReadOnlyList<ChannelSettingDto>> GetAsync(PersonId person, CancellationToken ct) =>
        View(await repo.GetPreferenceAsync(person, ct) ?? ChannelPreference.Default(person));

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
        return Result<IReadOnlyList<ChannelSettingDto>>.Ok(View(prefs));
    }

    private static List<ChannelSettingDto> View(ChannelPreference p) =>
        Enum.GetValues<MessageKind>().Select(k => new ChannelSettingDto(k.ToString(), MessageText.Label(k), p.Wants(k))).ToList();
}
