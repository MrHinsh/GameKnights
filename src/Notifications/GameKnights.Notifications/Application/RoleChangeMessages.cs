using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Contracts;
using GameKnights.Notifications.Domain;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Notifications.Application;

/// <summary>
/// The person whose role another organiser changed hears about it (FR-042): "You're now an organiser of …"
/// or "You're no longer an organiser of …". Not tied to a game night. Nobody is told about a change they
/// made themselves (stepping down, or setting up the club), and the email follows their email choices.
/// </summary>
public sealed class TellPersonRoleChanged(
    INotificationsRepository repo,
    IPeopleQueries people,
    IMembershipQueries membership,
    IMessageLinks links,
    TimeProvider clock) : IDomainEventHandler<RoleChanged>, IMessagesPeople
{
    public async Task HandleAsync(RoleChanged e, CancellationToken cancellationToken)
    {
        var ct = cancellationToken;
        if (e.Actor is null || e.Actor == e.PersonId || e.From == e.Role || await repo.WasSentAsync(e.EventId, e.PersonId, ct))
        {
            return;
        }

        var prefs = await repo.GetPreferencesAsync([e.PersonId], ct);
        if (MessageRules.Recipients(MessageKind.RoleChanged, [e.PersonId], prefs).Count == 0
            || await people.GetNotificationsEmailAsync(e.PersonId, ct) is not { Length: > 0 } email)
        {
            return;
        }

        var club = (await membership.GetClubSettingsAsync(ct)).Name;
        var actor = e.Actor is { } a ? (await people.GetAsync(a, ct))?.DisplayName : null;
        var (subject, body) = RoleChangeText.For(e.Role == RoleDto.Organiser, club, actor, links.Channels());
        repo.Add(Message.Queue(e.EventId, e.PersonId, MessageKind.RoleChanged, default, email, subject, body, "", clock.GetUtcNow()));
        await repo.SaveAsync(ct);
    }
}

/// <summary>The words of the role-change email.</summary>
public static class RoleChangeText
{
    public static (string Subject, string Body) For(bool nowOrganiser, string club, string? by, string channels)
    {
        var who = string.IsNullOrWhiteSpace(by) ? "Another organiser" : by;
        var (subject, lead) = nowOrganiser
            ? ($"You're now an organiser of {club}",
               $"{who} has made you an organiser of {club}. Sign in to the club's site to see the organiser pages: game nights, tables, members and the club's settings.")
            : ($"You're no longer an organiser of {club}",
               $"{who} has changed your role in {club}: you're now a member, so the organiser pages are no longer yours. Everything else stays the same.");
        return (subject, $"{lead}\n\nYou get this because you're a member of {club}. Turn these emails off: {channels}");
    }
}

/// <summary>
/// Organisers hear when a member claims a name-only member as themselves (FR-006a, T234), so a wrong pick can
/// be undone. The email follows each organiser's email choices; the dashboard line shows either way.
/// </summary>
public sealed class TellOrganisersNameClaimed(
    INotificationsRepository repo,
    IPeopleQueries people,
    IMembershipQueries membership,
    IMessageLinks links,
    TimeProvider clock) : IDomainEventHandler<NameClaimed>, IMessagesPeople
{
    public async Task HandleAsync(NameClaimed e, CancellationToken cancellationToken)
    {
        var ct = cancellationToken;
        var organisers = (await membership.GetOrganisersAsync(ct)).Where(o => o != e.Account).ToList();
        var prefs = await repo.GetPreferencesAsync(organisers, ct);
        var club = (await membership.GetClubSettingsAsync(ct)).Name;
        var member = (await people.GetAsync(e.Account, ct))?.DisplayName ?? "A member";
        var (subject, body) = NameClaimText.For(club, member, e.Name, links.Channels());
        var to = MessageRules.Recipients(MessageKind.NameClaimed, organisers, prefs);
        var emails = await people.GetNotificationsEmailsAsync(to, ct);
        foreach (var organiser in to)
        {
            if (emails.TryGetValue(organiser, out var email) && email.Length > 0 && !await repo.WasSentAsync(e.EventId, organiser, ct))
            {
                repo.Add(Message.Queue(e.EventId, organiser, MessageKind.NameClaimed, default, email, subject, body, "", clock.GetUtcNow()));
            }
        }

        await repo.SaveAsync(ct);
    }
}

/// <summary>The words of the "a member claimed a name" email.</summary>
public static class NameClaimText
{
    public static (string Subject, string Body) For(string club, string member, string name, string channels) =>
        ($"{member} says they're {name}",
         $"{member} signed in to {club} and said they're {name} on the members list, so {name}'s sign-ups, votes and nominations are now theirs. "
         + $"If that's wrong, undo it with \"Undo merge\" on their row in Members; everything goes back as it was.\n\n"
         + $"You get this because you're an organiser of {club}. Turn these emails off: {channels}");
}
