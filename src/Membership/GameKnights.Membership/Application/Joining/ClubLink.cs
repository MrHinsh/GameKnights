using GameKnights.Membership.Contracts;
using GameKnights.Membership.Domain;
using GameKnights.SharedKernel;

namespace GameKnights.Membership.Application.Joining;


/// <summary>
/// The club link (FR-001, FR-006): one link that organisers share and that stays the same until one of
/// them resets it. Anyone with it can do everything that needs no sign-in; a person with an account who
/// uses it, signed in before or after, joins the club as a member. Signing in without it creates an
/// account but no membership.
/// </summary>
public sealed class ClubLink(IClubLinks links, IMembershipRepository repo, IJoinTheClub join, TimeProvider clock) : IClubLink
{
    public async Task<Result<string>> GetAsync(PersonId organiser, CancellationToken ct) =>
        await IsOrganiserAsync(organiser, ct)
            ? Result<string>.Ok(links.Create((await repo.GetSettingsAsync(ct)).ClubLinkVersion))
            : Refuse.Forbidden("organisers-only", "Only organisers can share the club link.");

    public async Task<Result<string>> ResetAsync(PersonId organiser, CancellationToken ct)
    {
        if (!await IsOrganiserAsync(organiser, ct))
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can reset the club link.");
        }

        var settings = await repo.GetSettingsAsync(ct);
        settings.ResetClubLink();
        repo.Outbox.Add(new ClubLinkReset(organiser, settings.ClubLinkVersion) { OccurredAt = clock.GetUtcNow() });
        await repo.SaveAsync(ct);
        return Result<string>.Ok(links.Create(settings.ClubLinkVersion));
    }

    public async Task<bool> IsCurrentAsync(string token, CancellationToken ct) =>
        links.Read(token) is { } version && version == (await repo.GetSettingsAsync(ct)).ClubLinkVersion;

    public async Task<string> GetTokenAsync(CancellationToken ct) => links.Create((await repo.GetSettingsAsync(ct)).ClubLinkVersion);

    public async Task<Result<RoleDto>> JoinAsync(string token, PersonId person, CancellationToken ct) =>
        await IsCurrentAsync(token, ct)
            ? await join.JoinAsync(person, ct)
            : Refuse.NotFound("invite-invalid", "This link isn't valid any more. Ask an organiser for the latest one.");

    private async Task<bool> IsOrganiserAsync(PersonId person, CancellationToken ct) =>
        await repo.GetMembershipAsync(person, ct) is { Role: Role.Organiser };
}
