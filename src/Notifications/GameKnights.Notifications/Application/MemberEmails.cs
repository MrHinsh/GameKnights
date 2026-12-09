using GameKnights.Notifications.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Notifications.Application;

/// <summary>
/// An organiser changes which emails a member gets, for them (FR-027a): the same rule as the member's own
/// choice, recorded in the audit trail with the organiser as actor. Only a change is audited.
/// </summary>
public sealed class SetMemberEmails(IChannelPreferences preferences, INotificationsRepository repo, TimeProvider clock) : ISetMemberEmails
{
    public async Task<Result<IReadOnlyList<ChannelSettingDto>>> SetForAsync(PersonId person, string kind, bool on, PersonId organiser, CancellationToken ct)
    {
        var was = (await preferences.GetAsync(person, ct)).FirstOrDefault(s => s.Kind == kind)?.On;
        if (was == on)
        {
            return Result<IReadOnlyList<ChannelSettingDto>>.Ok(await preferences.GetAsync(person, ct));
        }

        if (was is not null)
        {
            repo.Outbox.Add(new MemberEmailChanged(person, kind, on, organiser, Channel.Proxy) { OccurredAt = clock.GetUtcNow() });
        }

        // Saves the preference and the event together.
        return await preferences.SetAsync(person, kind, on, ct);
    }
}
