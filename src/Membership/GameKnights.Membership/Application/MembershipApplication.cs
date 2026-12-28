using System.Text.Json;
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
    Task<IReadOnlyList<ClubMembership>> GetMembershipsAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct);
    Task<IReadOnlyList<ClubMembership>> GetActiveOrganisersAsync(CancellationToken ct);
    /// <summary>How many system admins the club has.</summary>
    Task<int> CountSystemAdminsAsync(CancellationToken ct);
    /// <summary>Every membership with a newcomer mark (FR-022b).</summary>
    Task<IReadOnlyList<ClubMembership>> GetNewcomerMarkedAsync(CancellationToken ct);
    void Add(ClubMembership membership);
    void Remove(ClubMembership membership);
    void AddAudit(AuditEntry entry);
    Task<bool> AuditExistsAsync(Guid eventId, CancellationToken ct);
    Task<IReadOnlyList<AuditEntry>> GetAuditAsync(int take, CancellationToken ct);
    /// <summary>The entries that match, newest first, one page of them, and how many match in all.</summary>
    Task<(IReadOnlyList<AuditEntry> Entries, int Total)> FindAuditAsync(AuditFilter filter, CancellationToken ct);
    /// <summary>Every id an actor or subject part names in the entries this filter matches, as the entry holds it.</summary>
    Task<IReadOnlyCollection<string>> FindAuditIdsAsync(AuditFilter filter, CancellationToken ct);
    Task<IReadOnlyList<string>> GetAuditActionsAsync(CancellationToken ct);
    IOutbox Outbox { get; }
    Task SaveAsync(CancellationToken ct);
}

/// <summary>The time zone a club that hasn't set one is read in: UTC, so no club is assumed to be anywhere (T206).</summary>
public static class ClubTimeZone
{
    public const string Unset = "UTC";
}

internal static class MembershipMap
{
    public static ClubSettingsDto ToDto(this ClubSettings s) => new(
        s.Name, s.Venue, s.ClosingTime, string.IsNullOrWhiteSpace(s.TimeZone) ? ClubTimeZone.Unset : s.TimeZone, s.AverageTableSize, s.Tables,
        s.TeachAllowanceMinutes,
        new BordaWeights(s.BordaFirst, s.BordaSecond, s.BordaThird, s.BordaOk),
        s.MaxNominationsPerHost, s.MaxRanks, s.SetUpComplete, s.Theme == ClubTheme.Ssbg ? ClubThemeDto.Ssbg : ClubThemeDto.Neutral,
        s.SelectionMode, s.Capacity, s.PhaseSchedule, s.TableBuilding, s.NewcomerNights, s.MeetingDay, s.StartTime,
        s.WelcomeMarkdown, WelcomeContent.Read(s.WelcomeLinks), s.Cost, s.MapLink, s.NightPresentation, s.OfferNightPresentationChoice);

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

        if (WelcomeContent.Problem(c.WelcomeMarkdown, c.WelcomeLinks) is { } welcome)
        {
            return Refuse.Invalid("welcome-invalid", welcome);
        }

        if (WelcomeContent.FactsProblem(c.Cost, c.MapLink) is { } facts)
        {
            return Refuse.Invalid("welcome-invalid", facts);
        }

        if (c.NightPresentation is { } presentation && !Enum.IsDefined(presentation))
        {
            return Refuse.Invalid("presentation-unknown", "Choose Sheet view or Night page.");
        }

        s.NightPresentation = c.NightPresentation ?? s.NightPresentation;
        s.OfferNightPresentationChoice = c.OfferNightPresentationChoice ?? s.OfferNightPresentationChoice;
        s.Cost = c.Cost?.Trim() ?? s.Cost;
        s.MapLink = c.MapLink?.Trim() ?? s.MapLink;

        s.WelcomeMarkdown = c.WelcomeMarkdown?.Trim() ?? s.WelcomeMarkdown;
        s.WelcomeLinks = c.WelcomeLinks is { } links ? WelcomeContent.Store(links) : s.WelcomeLinks;
        s.Name = c.Name?.Trim() ?? s.Name;
        s.Venue = c.Venue?.Trim() ?? s.Venue;
        s.MeetingDay = c.ClearMeetingDay ? null : c.MeetingDay ?? s.MeetingDay;
        s.StartTime = c.ClearStartTime ? null : c.StartTime ?? s.StartTime;
        s.ClosingTime = c.ClosingTime ?? s.ClosingTime;
        s.TimeZone = c.TimeZone ?? s.TimeZone;
        s.AverageTableSize = c.AverageTableSize ?? s.AverageTableSize;
        // 0 clears the table limit: no limit is the default.
        s.Tables = c.Tables is 0 ? null : c.Tables ?? s.Tables;
        // 0 clears the attendee limit: no limit is the default (FR-011).
        s.Capacity = c.Capacity is 0 ? null : c.Capacity ?? s.Capacity;
        s.PhaseSchedule = c.PhaseSchedule ?? s.PhaseSchedule;
        s.TeachAllowanceMinutes = c.TeachAllowanceMinutes ?? s.TeachAllowanceMinutes;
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

/// <summary>
/// Club import and export are for system admins only (T193, NM-38). The import adds nights, names, games and
/// ballots through the modules' own commands, which take an organiser; for one import run, in its own scope,
/// the system admin who started it acts with an organiser's rights, and nowhere else.
/// </summary>
public sealed class ImportRun(IMembershipRepository repo) : IActAsImporter
{
    public PersonId? Importer { get; private set; }

    public async Task<bool> BeginAsync(PersonId systemAdmin, CancellationToken ct)
    {
        if ((await repo.GetMembershipAsync(systemAdmin, ct))?.IsSystemAdmin != true)
        {
            return false;
        }

        Importer = systemAdmin;
        return true;
    }
}

public sealed class MembershipQueries(IMembershipRepository repo, ImportRun? import = null) : IMembershipQueries
{
    public async Task<ClubSettingsDto> GetClubSettingsAsync(CancellationToken ct) => (await repo.GetSettingsAsync(ct)).ToDto();

    public async Task<RoleDto?> GetRoleAsync(PersonId person, CancellationToken ct) =>
        (await GetRolesAsync([person], ct)).TryGetValue(person, out var r) ? r.Role : null;

    public Task<int> CountSystemAdminsAsync(CancellationToken ct) => repo.CountSystemAdminsAsync(ct);

    public async Task<bool> IsSystemAdminAsync(PersonId person, CancellationToken ct) =>
        (await GetRolesAsync([person], ct)).TryGetValue(person, out var r) && r.IsSystemAdmin;

    public async Task<IReadOnlyDictionary<PersonId, (RoleDto Role, bool IsSystemAdmin)>> GetRolesAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct) =>
        (await repo.GetMembershipsAsync(people, ct)).ToDictionary(
            m => m.PersonId, m => (import?.Importer == m.PersonId ? RoleDto.Organiser : m.Role.ToDto(), m.IsSystemAdmin));

    public async Task<IReadOnlyList<PersonId>> GetOrganisersAsync(CancellationToken ct) =>
        (await repo.GetActiveOrganisersAsync(ct)).Select(m => m.PersonId).ToList();

    public async Task<IReadOnlyList<AuditEntryDto>> GetAuditTrailAsync(int take, CancellationToken ct) =>
        (await repo.GetAuditAsync(take, ct)).Select(ToDto).ToList();

    public async Task<AuditPageDto> FindAuditAsync(AuditFilter filter, CancellationToken ct)
    {
        var (entries, total) = await repo.FindAuditAsync(filter with { Skip = Math.Max(0, filter.Skip), Take = Math.Clamp(filter.Take, 1, 200) }, ct);
        return new AuditPageDto(entries.Select(ToDto).ToList(), total, filter.IncludeActions ? await repo.GetAuditActionsAsync(ct) : null);
    }

    public Task<IReadOnlyCollection<string>> FindAuditIdsAsync(AuditFilter filter, CancellationToken ct) => repo.FindAuditIdsAsync(filter, ct);

    public async Task<IReadOnlyDictionary<PersonId, bool>> GetNewcomerMarksAsync(CancellationToken ct) =>
        (await repo.GetNewcomerMarkedAsync(ct)).ToDictionary(m => m.PersonId, m => m.NewcomerMark!.Value);

    private static AuditEntryDto ToDto(AuditEntry a) => new(a.At, a.Actor, a.Channel, a.Action, a.Subject, a.Before, a.After, a.Origin, a.Visibility);
}

/// <summary>
/// An organiser marks a member new or not new (FR-022b). The mark is over the automatic flag: marked new
/// counts as new whatever their nights, marked not new never does. Organisers only; audited.
/// </summary>
public sealed class MarkNewcomers(IMembershipRepository repo, TimeProvider clock) : IMarkNewcomers
{
    public async Task<Result<IReadOnlyList<PersonId>>> SetAsync(PersonId person, bool isNew, PersonId organiser, CancellationToken ct)
    {
        if ((await repo.GetMembershipAsync(organiser, ct))?.Role != Role.Organiser)
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can mark someone as new.");
        }

        if (await repo.GetMembershipAsync(person, ct) is not { } member)
        {
            return Refuse.NotFound("member-not-found", "That person isn't a member of the club.");
        }

        if (member.NewcomerMark != isNew)
        {
            member.MarkNewcomer(isNew);
            repo.Outbox.Add(new NewcomerMarkChanged(person, isNew, organiser) { OccurredAt = clock.GetUtcNow() });
            await repo.SaveAsync(ct);
        }

        return Result<IReadOnlyList<PersonId>>.Ok((await repo.GetNewcomerMarkedAsync(ct)).Where(m => m.NewcomerMark == true).Select(m => m.PersonId).ToList());
    }
}

public sealed class ChangeClubSettings(IMembershipRepository repo, TimeProvider clock) : IChangeClubSettings
{
    public async Task<Result<ClubSettingsDto>> ChangeAsync(ClubSettingsChange change, PersonId organiser, CancellationToken ct)
    {
        var member = await repo.GetMembershipAsync(organiser, ct);
        // The theme is chosen in the System admin area (FR-051): a system admin may change it, alone.
        var themeOnly = change == new ClubSettingsChange(Theme: change.Theme) && change.Theme is not null;
        if (member is not { Role: Role.Organiser } && !(themeOnly && member is { IsSystemAdmin: true }))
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

        // The first organiser enters the club's name and details in the app afterwards (FR-035, FR-036).
        var refused = settings.Apply(details);
        if (refused is not null)
        {
            return refused;
        }

        settings.SetUpComplete = true;
        var existing = await repo.GetMembershipAsync(firstOrganiser, ct);
        if (existing is null)
        {
            existing = ClubMembership.Join(firstOrganiser, Role.Organiser, clock.GetUtcNow());
            repo.Add(existing);
        }
        else
        {
            existing.ChangeRole(Role.Organiser);
        }

        // Whoever runs first run is the club's system admin (FR-050; NM-1).
        existing.MakeSystemAdmin();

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
            return Result<RoleDto>.Ok(existing.Role.ToDto());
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
        if (actor is not { Role: Role.Organiser })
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
            ? OrganiserRule.CanBecomeOrganiser((await people.GetAsync(person, ct))?.Kind == PersonKindDto.Account)
            : OrganiserRule.CanStopBeingOrganiser((await repo.GetActiveOrganisersAsync(ct)).Count);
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
        if (!domainEvent.Audited || await repo.AuditExistsAsync(domainEvent.EventId, cancellationToken))
        {
            return;
        }

        repo.AddAudit(AuditEntry.From(domainEvent, OriginContext.Current));
        await repo.SaveAsync(cancellationToken);
    }
}

/// <summary>A merged name-only member no longer exists: their membership ends and the account stays a member.</summary>
/// <remarks>The merge record keeps the ended membership, role and joining date included, for an undo (FR-006a).</remarks>
public sealed class EndMergedMembership(IMembershipRepository repo, IMergeRecords<ClubMembership> records, TimeProvider clock) : IDomainEventHandler<PeopleMerged>
{
    public async Task HandleAsync(PeopleMerged domainEvent, CancellationToken cancellationToken)
    {
        MembershipSnapshot? ended = null;
        if (await repo.GetMembershipAsync(domainEvent.From, cancellationToken) is { } old)
        {
            ended = new MembershipSnapshot(old.Role, old.JoinedAt, old.IsSystemAdmin, old.NewcomerMark);
            repo.Remove(old);
        }

        var joined = false;
        var to = await repo.GetMembershipAsync(domainEvent.To, cancellationToken);
        if (to is null)
        {
            to = ClubMembership.Join(domainEvent.To, Role.Member, clock.GetUtcNow());
            repo.Add(to);
            joined = true;
        }

        // The newcomer mark follows the person when the account has none of its own (FR-022b).
        var markMoved = ended?.NewcomerMark is not null && to.NewcomerMark is null;
        if (markMoved)
        {
            to.MarkNewcomer(ended!.NewcomerMark);
        }

        records.Add(domainEvent.From, domainEvent.To, JsonSerializer.Serialize(new MergedMembership(ended, joined, markMoved), MergeJson.Options), clock.GetUtcNow());
        await repo.SaveAsync(cancellationToken);
    }
}

/// <summary>An organiser undid a claim: the name-only member's membership comes back as it was.</summary>
public sealed class UndoMergedMembership(IMembershipRepository repo, IMergeRecords<ClubMembership> records, TimeProvider clock) : IDomainEventHandler<NameClaimUndone>
{
    public async Task HandleAsync(NameClaimUndone domainEvent, CancellationToken cancellationToken)
    {
        if (await records.FindAsync(domainEvent.NameOnly, domainEvent.Account, cancellationToken) is not { } record
            || JsonSerializer.Deserialize<MergedMembership>(record.Payload, MergeJson.Options) is not { } kept)
        {
            return;
        }

        if (kept.Ended is { } m && await repo.GetMembershipAsync(domainEvent.NameOnly, cancellationToken) is null)
        {
            repo.Add(ClubMembership.Restore(domainEvent.NameOnly, m.Role, m.JoinedAt, m.IsSystemAdmin, m.NewcomerMark));
        }

        var account = await repo.GetMembershipAsync(domainEvent.Account, cancellationToken);
        if (kept.AccountJoined && account is not null)
        {
            repo.Remove(account);
        }
        else if (kept.MarkMoved && account is not null)
        {
            account.MarkNewcomer(null);
        }

        record.UndoneAt = clock.GetUtcNow();
        await repo.SaveAsync(cancellationToken);
    }
}

public sealed record MembershipSnapshot(Role Role, DateTimeOffset JoinedAt, bool IsSystemAdmin, bool? NewcomerMark = null);

/// <summary>What a merge did to memberships: the one it ended, whether the account joined by it, and whether the newcomer mark moved to it.</summary>
public sealed record MergedMembership(MembershipSnapshot? Ended, bool AccountJoined, bool MarkMoved = false);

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

/// <summary>
/// Test seeding only: a scenario person linked to a tester's account takes the roles the test-accounts
/// source gives ("organiser", "member", "systemAdmin"); an organiser stays one when not asked to be a member.
/// </summary>
public sealed class ApplyTestAccountRoles(IMembershipRepository repo, TimeProvider clock) : IDomainEventHandler<TestAccountLinked>
{
    public async Task HandleAsync(TestAccountLinked domainEvent, CancellationToken cancellationToken)
    {
        var roles = domainEvent.Roles.Select(r => r.Trim().ToLowerInvariant()).ToHashSet();
        var membership = await repo.GetMembershipAsync(domainEvent.PersonId, cancellationToken);
        if (membership is null)
        {
            membership = ClubMembership.Join(domainEvent.PersonId, Role.Member, clock.GetUtcNow());
            repo.Add(membership);
        }

        if (roles.Contains("organiser") && membership.Role != Role.Organiser)
        {
            membership.ChangeRole(Role.Organiser);
            repo.Outbox.Add(new RoleChanged(domainEvent.PersonId, RoleDto.Organiser, null, RoleDto.Member) { OccurredAt = clock.GetUtcNow() });
        }

        if (roles.Contains("systemadmin"))
        {
            membership.MakeSystemAdmin();
        }

        await repo.SaveAsync(cancellationToken);
    }
}