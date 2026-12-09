using GameKnights.Membership.Contracts;
using GameKnights.Membership.Domain;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Membership.Application;

public interface IMembershipRepository
{
    Task<ClubSettings> GetSettingsAsync(CancellationToken ct);
    Task<ClubMembership?> GetMembershipAsync(PersonId person, CancellationToken ct);
    Task<IReadOnlyList<ClubMembership>> GetActiveOrganisersAsync(CancellationToken ct);
    void Add(ClubMembership membership);
    void Remove(ClubMembership membership);
    void AddAudit(AuditEntry entry);
    Task<bool> AuditExistsAsync(Guid eventId, CancellationToken ct);
    Task<IReadOnlyList<AuditEntry>> GetAuditAsync(int take, CancellationToken ct);
    /// <summary>The entries that match, newest first, one page of them, and how many match in all.</summary>
    Task<(IReadOnlyList<AuditEntry> Entries, int Total)> FindAuditAsync(AuditFilter filter, CancellationToken ct);
    Task<IReadOnlyList<string>> GetAuditActionsAsync(CancellationToken ct);
    IOutbox Outbox { get; }
    Task SaveAsync(CancellationToken ct);
}

internal static class MembershipMap
{
    public static ClubSettingsDto ToDto(this ClubSettings s) => new(
        s.Name, s.Venue, s.MeetingDay, s.StartTime, s.ClosingTime, s.TimeZone, s.AverageTableSize, s.Tables,
        s.TeachAllowanceMinutes, s.ScoringMethod == ScoringMethod.Stv ? ScoringMethodDto.Stv : ScoringMethodDto.Borda,
        new BordaWeights(s.BordaFirst, s.BordaSecond, s.BordaThird, s.BordaOk),
        s.MaxNominationsPerHost, s.MaxRanks, s.SetUpComplete, s.Theme == ClubTheme.Ssbg ? ClubThemeDto.Ssbg : ClubThemeDto.Neutral,
        s.SelectionMode, s.SeatingApproach, s.Allocator, s.Capacity, s.PhaseSchedule, s.TableBuilding, s.NewcomerNights);

    public static RoleDto ToDto(this Role r) => r == Role.Organiser ? RoleDto.Organiser : RoleDto.Member;

    public static Refusal? Apply(this ClubSettings s, ClubSettingsChange c)
    {
        if (c.AverageTableSize is < 2 or > 12 || c.Tables is < 1 or > 100 || c.MaxRanks is < 1 or > 20 || c.MaxNominationsPerHost is < 1 or > 10 || c.Capacity is < 0 || c.NewcomerNights is < 0 or > 52)
        {
            return Refuse.Invalid("settings-out-of-range", "One of the settings is outside its allowed range.");
        }

        if (c.Borda is { } w && new[] { w.First, w.Second, w.Third, w.Ok }.Any(v => v < 0))
        {
            return Refuse.Invalid("points-invalid", "Points can't be negative.");
        }

        if (c.SelectionMode is { Length: 0 or > 64 } || c.TableBuilding is { Length: 0 or > 64 })
        {
            return Refuse.Invalid("option-invalid", "Choose one of the options offered.");
        }

        if (c.TimeZone is not null && !TimeZoneInfo.TryFindSystemTimeZoneById(c.TimeZone, out _))
        {
            return Refuse.Invalid("time-zone", $"Unknown time zone \"{c.TimeZone}\".");
        }

        s.Name = c.Name?.Trim() ?? s.Name;
        s.Venue = c.Venue?.Trim() ?? s.Venue;
        s.MeetingDay = c.MeetingDay ?? s.MeetingDay;
        s.StartTime = c.StartTime ?? s.StartTime;
        s.ClosingTime = c.ClosingTime ?? s.ClosingTime;
        s.TimeZone = c.TimeZone ?? s.TimeZone;
        s.AverageTableSize = c.AverageTableSize ?? s.AverageTableSize;
        s.Tables = c.Tables ?? s.Tables;
        // 0 clears the attendee limit: no limit is the default (FR-011).
        s.Capacity = c.Capacity is 0 ? null : c.Capacity ?? s.Capacity;
        s.PhaseSchedule = c.PhaseSchedule ?? s.PhaseSchedule;
        s.TeachAllowanceMinutes = c.TeachAllowanceMinutes ?? s.TeachAllowanceMinutes;
        if (c.ScoringMethod is { } m)
        {
            s.ScoringMethod = m == ScoringMethodDto.Stv ? ScoringMethod.Stv : ScoringMethod.Borda;
        }

        s.MaxNominationsPerHost = c.MaxNominationsPerHost ?? s.MaxNominationsPerHost;
        s.MaxRanks = c.MaxRanks ?? s.MaxRanks;
        s.SelectionMode = c.SelectionMode ?? s.SelectionMode;
        s.TableBuilding = c.TableBuilding ?? s.TableBuilding;
        s.NewcomerNights = c.NewcomerNights ?? s.NewcomerNights;
        if (c.Borda is { } points)
        {
            (s.BordaFirst, s.BordaSecond, s.BordaThird, s.BordaOk) = (points.First, points.Second, points.Third, points.Ok);
        }
        if (c.Theme is { } theme)
        {
            s.Theme = theme == ClubThemeDto.Ssbg ? ClubTheme.Ssbg : ClubTheme.Neutral;
        }

        return null;
    }
}

public sealed class MembershipQueries(IMembershipRepository repo) : IMembershipQueries
{
    public async Task<ClubSettingsDto> GetClubSettingsAsync(CancellationToken ct) => (await repo.GetSettingsAsync(ct)).ToDto();

    public async Task<RoleDto?> GetRoleAsync(PersonId person, CancellationToken ct)
    {
        var m = await repo.GetMembershipAsync(person, ct);
        return m is { Status: MembershipStatus.Active } ? m.Role.ToDto() : null;
    }

    public async Task<IReadOnlyList<PersonId>> GetOrganisersAsync(CancellationToken ct) =>
        (await repo.GetActiveOrganisersAsync(ct)).Select(m => m.PersonId).ToList();

    public async Task<IReadOnlyList<AuditEntryDto>> GetAuditTrailAsync(int take, CancellationToken ct) =>
        (await repo.GetAuditAsync(take, ct)).Select(ToDto).ToList();

    public async Task<AuditPageDto> FindAuditAsync(AuditFilter filter, CancellationToken ct)
    {
        var (entries, total) = await repo.FindAuditAsync(filter with { Skip = Math.Max(0, filter.Skip), Take = Math.Clamp(filter.Take, 1, 200) }, ct);
        return new AuditPageDto(entries.Select(ToDto).ToList(), total, await repo.GetAuditActionsAsync(ct));
    }

    private static AuditEntryDto ToDto(AuditEntry a) => new(a.At, a.Actor, a.Channel, a.Action, a.Subject, a.Before, a.After);
}

public sealed class ChangeClubSettings(IMembershipRepository repo, TimeProvider clock) : IChangeClubSettings
{
    public async Task<Result<ClubSettingsDto>> ChangeAsync(ClubSettingsChange change, PersonId organiser, CancellationToken ct)
    {
        var member = await repo.GetMembershipAsync(organiser, ct);
        if (member is not { Role: Role.Organiser, Status: MembershipStatus.Active })
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can change club settings.");
        }

        var settings = await repo.GetSettingsAsync(ct);
        var refused = settings.Apply(change);
        if (refused is not null)
        {
            return refused;
        }

        repo.Outbox.Add(new ClubSettingsChanged(organiser, System.Text.Json.JsonSerializer.Serialize(change)) { OccurredAt = clock.GetUtcNow() });
        await repo.SaveAsync(ct);
        return Result<ClubSettingsDto>.Ok(settings.ToDto());
    }
}

public sealed class SetUpTheClub(IMembershipRepository repo, TimeProvider clock) : ISetUpTheClub
{
    public async Task<Result<ClubSettingsDto>> SetUpAsync(PersonId firstOrganiser, ClubSettingsChange details, CancellationToken ct)
    {
        var settings = await repo.GetSettingsAsync(ct);
        if (settings.SetUpComplete)
        {
            return Refuse.Gone("already-set-up", "This club is already set up. Ask an organiser for access.");
        }

        if (string.IsNullOrWhiteSpace(details.Name))
        {
            return Refuse.Invalid("club-name-required", "Give the club a name.");
        }

        var refused = settings.Apply(details);
        if (refused is not null)
        {
            return refused;
        }

        settings.SetUpComplete = true;
        var existing = await repo.GetMembershipAsync(firstOrganiser, ct);
        if (existing is null)
        {
            repo.Add(ClubMembership.Join(firstOrganiser, Role.Organiser, clock.GetUtcNow()));
        }
        else
        {
            existing.ChangeRole(Role.Organiser);
        }

        repo.Outbox.Add(new RoleChanged(firstOrganiser, RoleDto.Organiser, firstOrganiser) { OccurredAt = clock.GetUtcNow() });
        repo.Outbox.Add(new ClubSettingsChanged(firstOrganiser, "First-run setup") { OccurredAt = clock.GetUtcNow() });
        await repo.SaveAsync(ct);
        return Result<ClubSettingsDto>.Ok(settings.ToDto());
    }
}

public sealed class JoinTheClub(IMembershipRepository repo, TimeProvider clock) : IJoinTheClub
{
    public async Task<Result<RoleDto>> JoinAsync(PersonId person, CancellationToken ct)
    {
        var existing = await repo.GetMembershipAsync(person, ct);
        if (existing is not null)
        {
            return existing.Status == MembershipStatus.Suspended
                ? Refuse.Forbidden("suspended", "Your membership is suspended. Please talk to an organiser.")
                : Result<RoleDto>.Ok(existing.Role.ToDto());
        }

        repo.Add(ClubMembership.Join(person, Role.Member, clock.GetUtcNow()));
        repo.Outbox.Add(new MemberJoined(person, RoleDto.Member) { OccurredAt = clock.GetUtcNow() });
        await repo.SaveAsync(ct);
        return Result<RoleDto>.Ok(RoleDto.Member);
    }
}

public sealed class ChangeRole(IMembershipRepository repo, IPeopleQueries people, TimeProvider clock) : IChangeRole
{
    public async Task<Result<RoleDto>> ChangeAsync(PersonId person, RoleDto role, PersonId organiser, CancellationToken ct)
    {
        var actor = await repo.GetMembershipAsync(organiser, ct);
        if (actor is not { Role: Role.Organiser, Status: MembershipStatus.Active })
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can change roles.");
        }

        var target = await repo.GetMembershipAsync(person, ct);
        if (target is null)
        {
            return Refuse.NotFound("not-a-member", "That person is not a member.");
        }

        var to = role == RoleDto.Organiser ? Role.Organiser : Role.Member;
        if (target.Role == to)
        {
            return Result<RoleDto>.Ok(role);
        }

        var refused = to == Role.Organiser
            ? OrganiserRule.CanBecomeOrganiser((await people.GetAsync(person, ct))?.Kind == PersonKindDto.Account, target.Status)
            : target.Status == MembershipStatus.Active
                ? OrganiserRule.CanStopBeingOrganiser((await repo.GetActiveOrganisersAsync(ct)).Count)
                : null;
        if (refused is not null)
        {
            return refused;
        }

        var from = target.Role.ToDto();
        target.ChangeRole(to);
        repo.Outbox.Add(new RoleChanged(person, role, organiser, from) { OccurredAt = clock.GetUtcNow() });
        await repo.SaveAsync(ct);
        return Result<RoleDto>.Ok(role);
    }
}

/// <summary>Writes every auditable domain event from any module to the audit trail.</summary>
public sealed class WriteAuditTrail(IMembershipRepository repo) : IDomainEventHandler<IAuditableEvent>
{
    public async Task HandleAsync(IAuditableEvent domainEvent, CancellationToken cancellationToken)
    {
        if (await repo.AuditExistsAsync(domainEvent.EventId, cancellationToken))
        {
            return;
        }

        repo.AddAudit(AuditEntry.From(domainEvent));
        await repo.SaveAsync(cancellationToken);
    }
}

/// <summary>A merged name-only member no longer exists: their membership ends and the account stays a member.</summary>
public sealed class EndMergedMembership(IMembershipRepository repo, TimeProvider clock) : IDomainEventHandler<PeopleMerged>
{
    public async Task HandleAsync(PeopleMerged domainEvent, CancellationToken cancellationToken)
    {
        if (await repo.GetMembershipAsync(domainEvent.From, cancellationToken) is { } old)
        {
            repo.Remove(old);
        }

        if (await repo.GetMembershipAsync(domainEvent.To, cancellationToken) is null)
        {
            repo.Add(ClubMembership.Join(domainEvent.To, Role.Member, clock.GetUtcNow()));
        }

        await repo.SaveAsync(cancellationToken);
    }
}

/// <summary>A name-only member added through the open link becomes a club member.</summary>
public sealed class RecordNameOnlyMember(IMembershipRepository repo, TimeProvider clock) : IDomainEventHandler<NameOnlyMemberAdded>
{
    public async Task HandleAsync(NameOnlyMemberAdded domainEvent, CancellationToken cancellationToken)
    {
        if (await repo.GetMembershipAsync(domainEvent.PersonId, cancellationToken) is null)
        {
            repo.Add(ClubMembership.Join(domainEvent.PersonId, Role.Member, clock.GetUtcNow()));
            await repo.SaveAsync(cancellationToken);
        }
    }
}
