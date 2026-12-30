using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// Whether the caller is of the club: someone with a role in it, a name-only member this browser remembers, or anyone not
/// signed in who holds the club's current link. Someone signed in who is not a member is refused, with or without the link.
/// </summary>
public sealed class ClubAccess(ICurrentMember current, IMembershipQueries membership, NightViewer viewer, IClubLink clubLink) : ICollectionAccess
{
    /// <summary>To read what the club shows: a member, whatever link they send; else the current link, for someone not signed in.</summary>
    public async Task<Refusal?> CheckAsync(string? link, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is { } me)
        {
            return await RefuseNonMemberAsync(me, ct);
        }

        return await viewer.CallerAsync(ct) is not null ? null
            : !string.IsNullOrWhiteSpace(link) ? await CheckCurrentAsync(link, ct)
            : Refuse.Forbidden(NightViewer.SignInOrNameRequired, "This is for the club's members. Use the club link an organiser shared, or sign in.");
    }

    /// <summary>To act through the club link: it must be the current one, and someone signed in must be a member.</summary>
    public async Task<Refusal?> CheckLinkAsync(string link, CancellationToken ct) =>
        (await current.GetPersonIdAsync() is { } me ? await RefuseNonMemberAsync(me, ct) : null) ?? await CheckCurrentAsync(link, ct);

    /// <summary>That the link is the club's current one, whoever sends it.</summary>
    public async Task<Refusal?> CheckCurrentAsync(string link, CancellationToken ct) =>
        await clubLink.IsCurrentAsync(link, ct)
            ? null
            : Refuse.NotFound("link-invalid", "This link isn't valid any more. Ask an organiser for the club's latest link.");

    private async Task<Refusal?> RefuseNonMemberAsync(PersonId signedIn, CancellationToken ct) =>
        await membership.GetRoleAsync(signedIn, ct) is not null
            ? null
            : Refuse.Forbidden("members-only", "You're signed in but not a club member yet. Sign out, open the club link an organiser shared, then press Sign in there to join.");
}
