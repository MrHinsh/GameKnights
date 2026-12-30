using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// Whether the caller is of the club: someone with a role in it, a name-only member this browser remembers, or anyone
/// holding the club's current link. An account that has not joined does not count; using the link joins it first (JoinByClubLink).
/// </summary>
public sealed class ClubAccess(ICurrentMember current, IMembershipQueries membership, NightViewer viewer, IClubLink clubLink) : ICollectionAccess
{
    public async Task<Refusal?> CheckAsync(string? link, CancellationToken ct)
    {
        var signedIn = await current.GetPersonIdAsync();
        if (signedIn is { } me ? await membership.GetRoleAsync(me, ct) is not null : await viewer.CallerAsync(ct) is not null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(link))
        {
            return await clubLink.IsCurrentAsync(link, ct)
                ? null
                : Refuse.NotFound("link-invalid", "This link isn't valid any more. Ask an organiser for the club's latest link.");
        }

        return signedIn is null
            ? Refuse.Forbidden(NightViewer.SignInOrNameRequired, "This is for the club's members. Use the club link an organiser shared, or sign in.")
            : Refuse.Forbidden("members-only", "You're signed in but not a club member yet. To join, open the club link an organiser shared.");
    }
}