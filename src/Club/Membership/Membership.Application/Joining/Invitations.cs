using BoardGameClub.Membership.Contracts;
using BoardGameClub.Membership.Domain;
using BoardGameClub.SharedKernel;

namespace BoardGameClub.Membership.Application.Joining;

/// <summary>Driven port: signs and reads the club's invite token.</summary>
public interface IInviteLinks
{
    string Create();
    bool IsValid(string token);
}

/// <summary>
/// The invite link (FR-006): an organiser shares it; a person who opens it and signs in joins the club
/// as a member. Signing in without it creates an account but no membership.
/// </summary>
public sealed class Invitations(IInviteLinks links, IMembershipRepository repo, IJoinTheClub join) : IInvitations
{
    public async Task<Result<string>> GetInviteAsync(PersonId organiser, CancellationToken ct)
    {
        var member = await repo.GetMembershipAsync(organiser, ct);
        return member is { Role: Role.Organiser, Status: MembershipStatus.Active }
            ? Result<string>.Ok(links.Create())
            : Refuse.Forbidden("organisers-only", "Only organisers can share the invite link.");
    }

    public bool IsInvite(string token) => links.IsValid(token);

    public Task<Result<RoleDto>> JoinAsync(string token, PersonId person, CancellationToken ct) =>
        links.IsValid(token)
            ? join.JoinAsync(person, ct)
            : Task.FromResult<Result<RoleDto>>(Refuse.NotFound("invite-invalid", "This invite link isn't valid. Ask an organiser for the latest one."));
}
