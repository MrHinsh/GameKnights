using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.People.Contracts;

public enum PersonKindDto
{
    NameOnly,
    Account,
}

/// <summary>
/// How a Democracy night is presented (#113): the whole night at once, or guided, a step at a time.
/// A person's own choice is <c>Person.NightPresentation</c> (People); the club's, for anyone with no choice of their own,
/// is in the club settings (Membership). Sent, read and stored as "whole-night" and "guided" (<see cref="NightPresentationName"/>).
/// </summary>
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<NightPresentation>))]
public enum NightPresentation
{
    [System.Text.Json.Serialization.JsonStringEnumMemberName("whole-night")]
    WholeNight,
    [System.Text.Json.Serialization.JsonStringEnumMemberName("guided")]
    Guided,
}

/// <summary>The names a <see cref="NightPresentation"/> is sent, read and stored by.</summary>
public static class NightPresentationName
{
    public const string WholeNight = "whole-night";
    public const string Guided = "guided";

    public static string Of(NightPresentation presentation) => presentation == NightPresentation.WholeNight ? WholeNight : Guided;

    /// <summary>The presentation with exactly this name; null for any other.</summary>
    public static NightPresentation? Parse(string? name) => name switch
    {
        WholeNight => NightPresentation.WholeNight,
        Guided => NightPresentation.Guided,
        _ => null,
    };
}

/// <summary>How Democracy nights are presented to me (#113), as <c>PUT /api/me/night-presentation</c> takes it and <c>GET</c> gives it: <c>{ "nightPresentation": "whole-night" | "guided" }</c>.</summary>
public sealed record NightPresentationRequest(NightPresentation NightPresentation);

/// <summary>
/// Feedback about the app (#113, <c>POST /api/app-feedback</c>), in the general form: the question asked, the moment it was
/// asked (what the person was doing, in the system's own words), the answer (plain text, at most 1000 characters) and whether the person may be contacted. The server adds
/// who gave it and when.
/// </summary>
public sealed record AppFeedbackRequest(string Question, string Moment, string Answer, bool MayContact);

/// <summary>The moments the app itself asks for feedback at (#113, FR-015): the system's own words, never a page's name.</summary>
public static class AppFeedbackMoments
{
    public const string ReadingNight = "whole-night-chosen-while-reading-night";
    public const string Nominating = "whole-night-chosen-while-nominating";
    public const string Ranking = "whole-night-chosen-while-ranking";
}

/// <summary>One piece of feedback as system administrators read it (#113, <c>GET /api/app-feedback</c>), newest first.</summary>
public sealed record AppFeedbackDto(string Question, string Moment, string Answer, bool MayContact, PersonSummary Person, DateTimeOffset GivenAt);

public sealed record PersonSummary(PersonId Id, string DisplayName, PersonKindDto Kind);

/// <summary>The name of a name-only member who was merged into an account: the name is still taken, by that account.</summary>
public sealed record MergedName(string DisplayName, PersonId Into);

/// <summary>
/// How people's names compare. <see cref="Normalize"/> is the rule the database's unique name keeps (spaces
/// collapsed, case ignored); <see cref="MatchKey"/> also ignores accents, for matching names from a file to people
/// already in the club. Names equal by <see cref="Normalize"/> always share a match key.
/// </summary>
public static class PersonNames
{
    public static string Clean(string? name) => string.Join(' ', (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));

    public static string Normalize(string? name) => Clean(name).ToLowerInvariant();

    public static string MatchKey(string? name)
    {
        var decomposed = Normalize(name).Normalize(System.Text.NormalizationForm.FormD);
        var kept = decomposed.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark);
        return new string([.. kept]).Normalize(System.Text.NormalizationForm.FormC);
    }
}

/// <summary>Queries other modules may ask People (People is first in the dependency order).</summary>
public interface IPeopleQueries
{
    Task<PersonSummary?> GetAsync(PersonId id, CancellationToken ct);
    Task<IReadOnlyDictionary<PersonId, PersonSummary>> GetManyAsync(IEnumerable<PersonId> ids, CancellationToken ct);
    /// <summary>Name-only members, for the open link's "pick your name" list.</summary>
    Task<IReadOnlyList<PersonSummary>> GetNameOnlyMembersAsync(CancellationToken ct);
    /// <summary>Account holders, for an organiser choosing whom to merge a name-only member into.</summary>
    Task<IReadOnlyList<PersonSummary>> GetAccountsAsync(CancellationToken ct);
    /// <summary>How many people the club has: accounts, and name-only members not merged into one.</summary>
    Task<int> CountPeopleAsync(CancellationToken ct);
    /// <summary>A member's sign-in email (the verified one from Auth0), kept for linking; emails go to <see cref="GetNotificationsEmailAsync"/>.</summary>
    Task<string?> GetEmailAsync(PersonId id, CancellationToken ct);
    /// <summary>The sign-in emails of these people, in one query; someone with none is left out.</summary>
    Task<IReadOnlyDictionary<PersonId, string>> GetEmailsAsync(IEnumerable<PersonId> ids, CancellationToken ct);
    /// <summary>Where a member's emails go (FR-027b, T251); null means send them none. For Notifications only.</summary>
    Task<string?> GetNotificationsEmailAsync(PersonId id, CancellationToken ct);
    /// <summary>Where these people's emails go, in one query; someone who gets none is left out. For Notifications only.</summary>
    Task<IReadOnlyDictionary<PersonId, string>> GetNotificationsEmailsAsync(IEnumerable<PersonId> ids, CancellationToken ct);
    /// <summary>The person a sign-in identity (provider and subject) belongs to, if any.</summary>
    Task<PersonSummary?> GetBySignInAsync(string provider, string subject, CancellationToken ct);
    /// <summary>The names of name-only members merged into accounts, each with its account: those names are still taken.</summary>
    Task<IReadOnlyList<MergedName>> GetMergedNamesAsync(CancellationToken ct);
}

/// <summary>Driving port: add a name-only member (open link, or an organiser).</summary>
public interface IAddNameOnlyMember
{
    Task<Result<PersonSummary>> AddAsync(string name, PersonId? actor, Channel channel, CancellationToken ct);
}

/// <summary>
/// The email a sign-in provider gave, and whether the provider verified it. There is no default: every
/// sign-in adapter says which it is. Only a verified email joins an existing account, claims a test account
/// link (<see cref="ITestAccountLinks"/>) or is kept on a new account.
/// </summary>
public sealed record SignInEmail
{
    private SignInEmail(string address, bool isVerified)
    {
        Address = address;
        IsVerified = isVerified;
    }

    public string Address { get; }
    public bool IsVerified { get; }

    public static SignInEmail Verified(string address) => new(address, true);
    public static SignInEmail Unverified(string address) => new(address, false);
    public static SignInEmail FromProvider(string address, bool verified) => new(address, verified);
}

/// <summary>Driving port: sign in with an outside identity, creating the account on first sign-in.</summary>
public interface ISignIn
{
    /// <summary>
    /// Sign in. A verified <paramref name="email"/> joins the account that already has it (spec: "Signing in a
    /// new way with the same verified email joins the existing account"); an unverified one never does, and
    /// makes a separate account that keeps no email.
    /// </summary>
    Task<Result<PersonSummary>> SignInAsync(string provider, string subject, SignInEmail email, string name, CancellationToken ct);
}

/// <summary>
/// Test seeding only (no screen): a scenario person set aside for a tester, by sign-in subject (linked at once)
/// or by email (linked on the first sign-in with that email verified). The seed calls it only when its
/// test-accounts source is configured.
/// </summary>
public interface ITestAccountLinks
{
    /// <summary>Set aside a name-only person; a person already linked keeps their link.</summary>
    Task<Result<PersonSummary>> PreLinkAsync(PersonId person, string? email, string? provider, string? subject, IReadOnlyList<string> roles, CancellationToken ct);

    /// <summary>
    /// Give a scenario person a BoardGameGeek username, as if they had set it on My account (J30): the same
    /// BggUsernameChanged event, so their collection sync is queued. Any person, name-only included; the same
    /// username again changes nothing.
    /// </summary>
    Task<Result<PersonSummary>> SetBggUsernameAsync(PersonId person, string bggUsername, CancellationToken ct);
}

/// <summary>
/// Test sites only (no screen; FR-038d's test-only exception): the testers' account links and the scenario people's
/// BoardGameGeek usernames applied to a club that already has its people (from the import), at start-up when the
/// site's test settings are configured. It only adds: a person already linked keeps their link, a person who is
/// already an account is left alone, and a username someone set is kept. Running it again changes nothing.
/// </summary>
public interface IApplyTestSiteData
{
    /// <param name="testAccountsJson">{ "scenario person": { "email": "...", "sub": "...", "role": ... } }, or null.</param>
    /// <param name="bggUsernamesJson">{ "scenario person": "BGG username" }, or null.</param>
    /// <param name="provider">The sign-in provider a test account's sub belongs to.</param>
    Task<TestSiteDataApplied> ApplyAsync(string? testAccountsJson, string? bggUsernamesJson, string provider, CancellationToken ct);
}

/// <summary>What one run added; the warnings name scenario people only, never an email, sub or username.</summary>
public sealed record TestSiteDataApplied(int Prelinked, int BggUsernamesSet, IReadOnlyList<string> Warnings);

/// <summary>
/// Driving port (club import): a member's BoardGameGeek username from the club's file, set as on My account (J30):
/// the same BggUsernameChanged event, so their collection sync is queued. The import changes nothing already there,
/// so a member who has a username keeps it.
/// </summary>
public interface IImportBggUsernames
{
    /// <summary>True when the person has a BoardGameGeek username already.</summary>
    Task<bool> HasBggUsernameAsync(PersonId person, CancellationToken ct);

    /// <summary>
    /// Give the person the username unless they have one; true when it was set (or, on a dry run, would be), false
    /// when they keep their own. Refused when BoardGameGeek would not accept it. A dry run changes nothing.
    /// </summary>
    Task<Result<bool>> ImportAsync(PersonId person, string bggUsername, PersonId organiser, bool dryRun, CancellationToken ct);
}

/// <summary>A scenario person became a tester's account; Membership gives the roles ("organiser", "member", "systemAdmin").</summary>
public sealed record TestAccountLinked(PersonId PersonId, IReadOnlyList<string> Roles) : DomainEvent;

/// <summary>Driving port: an organiser merges a name-only member into an account.</summary>
public interface IMergePeople
{
    Task<Result<PersonSummary>> MergeAsync(PersonId nameOnly, PersonId account, PersonId organiser, CancellationToken ct);
}

/// <summary>
/// Driving port (FR-006a, T234): a signed-in member, the first time they open a night, says which name-only
/// member they are, or that they are new. One claim only; either answer ends the step for good.
/// </summary>
public interface IClaimName
{
    /// <summary>Whether the account still has the step: not yet answered.</summary>
    Task<bool> NeedsStepAsync(PersonId account, CancellationToken ct);

    /// <summary>
    /// Name-only members to offer (UX-0003): with no <paramref name="query"/>, up to 5 whose names are closest to
    /// the account's own name; with one, up to 8 that match it. Never the whole list.
    /// </summary>
    Task<IReadOnlyList<PersonSummary>> FindNamesAsync(PersonId account, string? query, CancellationToken ct);

    /// <summary>Merge <paramref name="nameOnly"/> into the account, or with null, "None of these, I'm new".</summary>
    Task<Result<PersonSummary>> ClaimAsync(PersonId account, PersonId? nameOnly, CancellationToken ct);
}

/// <summary>Driving port (FR-006a, T234): an organiser undoes a member's self-merge, putting everything back as it was.</summary>
public interface IUndoMerge
{
    /// <summary><paramref name="account"/> is the member who claimed a name; their claim is undone.</summary>
    Task<Result<PersonSummary>> UndoAsync(PersonId account, PersonId organiser, CancellationToken ct);
}

/// <summary>A member's claim, for the organiser dashboard's line until an organiser dismisses or undoes it.</summary>
public sealed record ClaimNoticeDto(PersonId Account, string AccountName, PersonId NameOnly, string Name, DateTimeOffset At);

/// <summary>Driving port: the claims organisers have not yet dismissed (FR-006a, T234).</summary>
public interface IClaimNotices
{
    /// <summary>Claims not yet undone; with <paramref name="includeDismissed"/>, those taken off the dashboard too.</summary>
    Task<IReadOnlyList<ClaimNoticeDto>> ListAsync(CancellationToken ct, bool includeDismissed = false);

    /// <summary>The line goes from the dashboard; the claim stays.</summary>
    Task<Result<bool>> DismissAsync(PersonId account, CancellationToken ct);
}

/// <summary>A signed-in member claimed a name-only member as themselves (FR-006a); audited with the member as actor.</summary>
public sealed record NameClaimed(PersonId Account, PersonId NameOnly, string Name)
    : DomainEvent, IAuditableEvent
{
    public PersonId? Actor => Account;
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(NameClaimed);
    public string Subject => Account.ToString();
    public string? Before => NameOnly.ToString();
    public string? After => Account.ToString();
}

/// <summary>
/// An organiser undid a member's self-merge (FR-006a): every module puts back what the merge changed, from its
/// merge record. Audited with the organiser as actor.
/// </summary>
public sealed record NameClaimUndone(PersonId Account, PersonId NameOnly, PersonId Organiser)
    : DomainEvent, IAuditableEvent
{
    public PersonId? Actor => Organiser;
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(NameClaimUndone);
    public string Subject => Account.ToString();
    public string? Before => Account.ToString();
    public string? After => NameOnly.ToString();
}

/// <summary>
/// Driving port: an organiser changes a member's display name for them, signed-in members included
/// (FR-027a). Their sign-in and email are not settings and stay theirs.
/// </summary>
public interface IRenameMember
{
    Task<Result<PersonSummary>> RenameAsync(PersonId person, string name, PersonId organiser, CancellationToken ct);
}

/// <summary>A signed-in member's own account (board 22, My account): name, sign-in email and optional BGG username.</summary>
public sealed record MyAccountDto(
    PersonId Id, string DisplayName, string? Email, string? BggUsername, string? BgaUsername = null,
    string SignInProvider = "", string SignInDisplay = "", string? NotificationsEmail = null, bool NotificationsEmailConfirmed = false,
    NightPresentation? NightPresentation = null);

/// <summary>Keep feedback about the app (#113); true when a row was kept (empty text with no tick keeps nothing).</summary>
public interface IGiveAppFeedback
{
    Task<Result<bool>> GiveAsync(PersonId person, AppFeedbackRequest request, CancellationToken ct);
}

/// <summary>The feedback given, newest first (#113); system administrators only, checked by the caller.</summary>
public interface IAppFeedbackQueries
{
    /// <summary>Given at or after <paramref name="from"/> and before <paramref name="to"/>; the caller turns the club's dates into these times.</summary>
    Task<IReadOnlyList<AppFeedbackDto>> ListAsync(DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct);
}

/// <summary>Deletes feedback 365 days after it was given (#113); returns how many rows went.</summary>
public interface IPurgeAppFeedback
{
    Task<int> PurgeAsync(CancellationToken ct);
}

/// <summary>
/// How Democracy nights are presented to a person (#113): accounts and name-only
/// members alike. Null means as the club presents them. Only the person sets their own.
/// </summary>
public interface INightPresentations
{
    Task<NightPresentation?> GetAsync(PersonId person, CancellationToken ct);
    Task<Result<NightPresentation?>> SetAsync(PersonId person, NightPresentation? presentation, CancellationToken ct);
}

/// <summary>
/// Driving port: a signed-in member reads and changes their own account (board 22; M10, M110, T237): their
/// display name (the same rules as everywhere) and an optional BoardGameGeek username. The email is not theirs
/// to change here; it is their sign-in. Each change is audited with the member as actor.
/// </summary>
public interface IMyAccount
{
    Task<MyAccountDto?> GetAsync(PersonId person, CancellationToken ct);
    Task<Result<MyAccountDto>> SaveAsync(PersonId person, string name, string? bggUsername, CancellationToken ct, string? bgaUsername = null);
    /// <summary>Set, change or clear (null or empty) where the member's emails go (FR-027b, T251); the format is checked.</summary>
    Task<Result<MyAccountDto>> SetNotificationsEmailAsync(PersonId person, string? email, CancellationToken ct);
}

/// <summary>
/// A member set, changed or cleared their notifications email (FR-027b, T251); audited without the address,
/// since organisers do not see it (NM-39 (b)).
/// </summary>
public sealed record NotificationsEmailChanged(PersonId PersonId, bool WasSet, bool IsSet, PersonId? Actor, Channel Channel)
    : DomainEvent, IAuditableEvent
{
    public string Action => "MemberSettingsChanged";
    public string Subject => PersonId.ToString();
    public string? Before => $"notifications email: {(WasSet ? "set" : "not set")}";
    public string? After => $"notifications email: {(IsSet ? "set" : "not set")}";
}

/// <summary>A member set, changed or cleared their BoardGameGeek username (T237); audited.</summary>
public sealed record BggUsernameChanged(PersonId PersonId, string? From, string? To, PersonId? Actor, Channel Channel)
    : DomainEvent, IAuditableEvent
{
    public string Action => "MemberSettingsChanged";
    public string Subject => PersonId.ToString();
    public string? Before => $"BGG username: {From ?? "not set"}";
    public string? After => $"BGG username: {To ?? "not set"}";
}

/// <summary>A member set, changed or cleared their Board Game Arena username (T242); audited.</summary>
public sealed record BgaUsernameChanged(PersonId PersonId, string? From, string? To, PersonId? Actor, Channel Channel)
    : DomainEvent, IAuditableEvent
{
    public string Action => "MemberSettingsChanged";
    public string Subject => PersonId.ToString();
    public string? Before => $"BGA username: {From ?? "not set"}";
    public string? After => $"BGA username: {To ?? "not set"}";
}

/// <summary>A member's display name changed for them by an organiser (FR-027a); audited with the organiser as actor.</summary>
public sealed record MemberRenamed(PersonId PersonId, string From, string To, PersonId? Actor, Channel Channel)
    : DomainEvent, IAuditableEvent
{
    public string Action => "MemberSettingsChanged";
    public string Subject => PersonId.ToString();
    public string? Before => $"name: {From}";
    public string? After => $"name: {To}";
}

public sealed record NameOnlyMemberAdded(PersonId PersonId, string DisplayName, PersonId? Actor, Channel Channel)
    : DomainEvent, IAuditableEvent
{
    public string Action => nameof(NameOnlyMemberAdded);
    public string Subject => PersonId.ToString();
    public string? Before => null;
    public string? After => DisplayName;
}

public sealed record AccountCreated(PersonId PersonId, string DisplayName) : DomainEvent;

public sealed record PeopleMerged(PersonId From, PersonId To, PersonId? Actor, Channel Channel)
    : DomainEvent, IAuditableEvent
{
    public string Action => nameof(PeopleMerged);
    public string Subject => To.ToString();
    public string? Before => From.ToString();
    public string? After => To.ToString();
}
