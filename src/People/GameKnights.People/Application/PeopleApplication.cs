using System.Text.Json;
using GameKnights.People.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.People.Application;

/// <summary>Driven port: People's persistence. Save commits the module's outbox too.</summary>
public interface IPeopleRepository
{
    Task<Person?> GetAsync(PersonId id, CancellationToken ct);
    Task<Person?> FindByNormalizedNameAsync(string normalizedName, CancellationToken ct);
    Task<Person?> FindByIdentityAsync(string provider, string subject, CancellationToken ct);
    Task<Person?> FindByEmailAsync(string email, CancellationToken ct);
    Task<IReadOnlyList<Person>> GetManyAsync(IReadOnlyCollection<PersonId> ids, CancellationToken ct);
    Task<IReadOnlyList<Person>> GetNameOnlyAsync(CancellationToken ct);
    Task<IReadOnlyList<Person>> GetAccountsAsync(CancellationToken ct);
    /// <summary>How many accounts, and name-only members not merged into one, there are.</summary>
    Task<int> CountPeopleAsync(CancellationToken ct);
    void Add(Person person);
    Task<TestAccountLink?> GetTestLinkAsync(PersonId person, CancellationToken ct);
    /// <summary>The unlinked test account link waiting for this (normalised) email.</summary>
    Task<TestAccountLink?> FindWaitingTestLinkAsync(string email, CancellationToken ct);
    void AddTestLink(TestAccountLink link);
    /// <summary>True when any other person (a name-only member, by an organiser's or the member's own merge) was merged into this one.</summary>
    Task<bool> HasMergedIntoAsync(PersonId account, CancellationToken ct);
    IOutbox Outbox { get; }
    Task SaveAsync(CancellationToken ct);

    /// <summary>Saves a new or changed name; false when someone else took that name at the same moment, and nothing is saved.</summary>
    Task<bool> SaveNameAsync(CancellationToken ct);
}

internal static class NameTaken
{
    public static readonly Refusal Refusal = Refuse.Conflict("name-taken",
        "Someone in the club already uses that name. Add an initial or a nickname, for example \"Sam B\".");
}

internal static class Map
{
    public static PersonSummary ToSummary(this Person p) =>
        new(p.Id, p.DisplayName, p.Kind == PersonKind.Account ? PersonKindDto.Account : PersonKindDto.NameOnly);
}

public sealed class AddNameOnlyMember(IPeopleRepository people, TimeProvider clock) : IAddNameOnlyMember
{
    public async Task<Result<PersonSummary>> AddAsync(string name, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var invalid = DisplayNames.Validate(name);
        if (invalid is not null)
        {
            return invalid;
        }

        if (await people.FindByNormalizedNameAsync(DisplayNames.Normalize(name), ct) is not null)
        {
            return NameTaken.Refusal;
        }

        var created = Person.CreateNameOnly(name, clock.GetUtcNow());
        var person = created.Value!;
        people.Add(person);
        people.Outbox.Add(new NameOnlyMemberAdded(person.Id, person.DisplayName, actor, channel) { OccurredAt = clock.GetUtcNow() });
        return await people.SaveNameAsync(ct) ? Result<PersonSummary>.Ok(person.ToSummary()) : NameTaken.Refusal;
    }
}

public sealed class SignIn(IPeopleRepository people, TimeProvider clock) : ISignIn
{
    public async Task<Result<PersonSummary>> SignInAsync(string provider, string subject, SignInEmail email, string name, CancellationToken ct)
    {
        var existing = await people.FindByIdentityAsync(provider, subject, ct);
        if (existing is not null)
        {
            return Result<PersonSummary>.Ok(existing.ToSummary());
        }

        var identity = new SignInIdentity(provider, subject);

        // Test seeding: a scenario person set aside for this email becomes this account, only when the email is verified.
        if (email.IsVerified && TestAccountLink.NormalizeEmail(email.Address) is { } verified && await people.FindWaitingTestLinkAsync(verified, ct) is { } link
            && await people.GetAsync(link.PersonId, ct) is { MergedInto: null } scenario)
        {
            scenario.BecomeAccount(email.Address, identity);
            link.LinkTo(provider, subject);
            people.Outbox.Add(new TestAccountLinked(scenario.Id, link.RoleList) { OccurredAt = clock.GetUtcNow() });
            await people.SaveAsync(ct);
            return Result<PersonSummary>.Ok(scenario.ToSummary());
        }

        // An account is its provider and subject only (FR-027b, T256): a new sign-in never joins another account by
        // email, verified or not, so nobody's account, history or roles can be taken over by an email match. Joining
        // two accounts is the manual merge.
        var local = email.Address.Split('@')[0];
        var display = string.IsNullOrWhiteSpace(name) ? local : name;
        if (await people.FindByNormalizedNameAsync(DisplayNames.Normalize(display), ct) is not null)
        {
            display = $"{display} ({local})";
        }

        var created = Person.CreateAccount(display, email, identity, clock.GetUtcNow());
        if (!created.IsSuccess)
        {
            return created.Refusal!;
        }

        people.Add(created.Value!);
        people.Outbox.Add(new AccountCreated(created.Value!.Id, created.Value.DisplayName) { OccurredAt = clock.GetUtcNow() });
        await people.SaveAsync(ct);
        return Result<PersonSummary>.Ok(created.Value.ToSummary());
    }
}

/// <summary>Test seeding only: sets scenario people aside for testers (see <see cref="TestAccountLink"/>).</summary>
public sealed class TestAccountLinks(IPeopleRepository people, TimeProvider clock) : ITestAccountLinks
{
    public async Task<Result<PersonSummary>> PreLinkAsync(
        PersonId person, string? email, string? provider, string? subject, IReadOnlyList<string> roles, CancellationToken ct)
    {
        var scenario = await people.GetAsync(person, ct);
        if (scenario is null || scenario.MergedInto is not null)
        {
            return Refuse.NotFound("person-not-found", "That person is not in the scenario.");
        }

        if (await people.GetTestLinkAsync(person, ct) is not null)
        {
            return Result<PersonSummary>.Ok(scenario.ToSummary());
        }

        if (string.IsNullOrWhiteSpace(subject) && string.IsNullOrWhiteSpace(email))
        {
            return Refuse.Invalid("link-needs-sub-or-email", "A test account needs a sign-in subject or an email.");
        }

        var link = TestAccountLink.For(person, email, roles);
        people.AddTestLink(link);
        if (!string.IsNullOrWhiteSpace(subject))
        {
            if (await people.FindByIdentityAsync(provider!, subject, ct) is { } other && other.Id != person)
            {
                return Refuse.Conflict("subject-taken", "That sign-in already belongs to someone else.");
            }

            scenario.BecomeAccount(email, new SignInIdentity(provider!, subject));
            link.LinkTo(provider!, subject);
            people.Outbox.Add(new TestAccountLinked(scenario.Id, link.RoleList) { OccurredAt = clock.GetUtcNow() });
        }

        await people.SaveAsync(ct);
        return Result<PersonSummary>.Ok(scenario.ToSummary());
    }

    public async Task<Result<PersonSummary>> SetBggUsernameAsync(PersonId person, string bggUsername, CancellationToken ct)
    {
        var scenario = await people.GetAsync(person, ct);
        if (scenario is null || scenario.MergedInto is not null)
        {
            return Refuse.NotFound("person-not-found", "That person is not in the scenario.");
        }

        var from = scenario.BggUsername;
        if (scenario.SetBggUsername(bggUsername) is { } refused)
        {
            return refused;
        }

        if (scenario.BggUsername != from)
        {
            people.Outbox.Add(new BggUsernameChanged(scenario.Id, from, scenario.BggUsername, null, Channel.Proxy) { OccurredAt = clock.GetUtcNow() });
            await people.SaveAsync(ct);
        }

        return Result<PersonSummary>.Ok(scenario.ToSummary());
    }
}

/// <summary>Test sites only: see <see cref="IApplyTestSiteData"/>. Adds only; never overwrites what a person set.</summary>
public sealed class ApplyTestSiteData(IPeopleRepository people, ITestAccountLinks links, TimeProvider clock) : IApplyTestSiteData
{
    public async Task<TestSiteDataApplied> ApplyAsync(string? testAccountsJson, string? bggUsernamesJson, string provider, CancellationToken ct)
    {
        var warnings = new List<string>();
        var prelinked = 0;
        var usernamesSet = 0;

        foreach (var (name, entry) in Entries(testAccountsJson))
        {
            var person = await FindAsync(name, ct);
            if (person is null)
            {
                warnings.Add($"Test account \"{name}\" skipped: no such person in the club.");
                continue;
            }

            if (await people.GetTestLinkAsync(person.Id, ct) is not null)
            {
                continue;
            }

            if (person.Kind == PersonKind.Account)
            {
                warnings.Add($"Test account \"{name}\" skipped: that person already has an account.");
                continue;
            }

            string? Text(string key) => entry.TryGetProperty(key, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : null;
            var roles = new List<string>();
            foreach (var key in new[] { "role", "roles" })
            {
                if (entry.TryGetProperty(key, out var r))
                {
                    if (r.ValueKind == System.Text.Json.JsonValueKind.String)
                    {
                        roles.Add(r.GetString()!);
                    }
                    else if (r.ValueKind == System.Text.Json.JsonValueKind.Array)
                    {
                        roles.AddRange(r.EnumerateArray().Where(x => x.ValueKind == System.Text.Json.JsonValueKind.String).Select(x => x.GetString()!));
                    }
                }
            }

            var linked = await links.PreLinkAsync(person.Id, Text("email"), provider, Text("sub"), roles, ct);
            if (linked.IsSuccess)
            {
                prelinked++;
            }
            else
            {
                warnings.Add($"Test account \"{name}\" skipped: {linked.Refusal!.Message}");
            }
        }

        foreach (var (name, value) in Entries(bggUsernamesJson))
        {
            var username = value.ValueKind == System.Text.Json.JsonValueKind.String ? value.GetString()?.Trim() : null;
            if (string.IsNullOrWhiteSpace(username))
            {
                continue;
            }

            var person = await FindAsync(name, ct);
            if (person is null)
            {
                warnings.Add($"BGG username for \"{name}\" skipped: no such person in the club.");
                continue;
            }

            if (person.BggUsername is not null)
            {
                continue;
            }

            if (person.SetBggUsername(username) is { } refused)
            {
                warnings.Add($"BGG username for \"{name}\" skipped: {refused.Message}");
                continue;
            }

            people.Outbox.Add(new BggUsernameChanged(person.Id, null, person.BggUsername, null, Channel.Proxy) { OccurredAt = clock.GetUtcNow() });
            await people.SaveAsync(ct);
            usernamesSet++;
        }

        return new TestSiteDataApplied(prelinked, usernamesSet, warnings);
    }

    private async Task<Person?> FindAsync(string name, CancellationToken ct) =>
        await people.FindByNormalizedNameAsync(DisplayNames.Normalize(name), ct) is { MergedInto: null } p ? p : null;

    private static List<(string Name, System.Text.Json.JsonElement Value)> Entries(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        using var doc = System.Text.Json.JsonDocument.Parse(json);
        return doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object
            ? [.. doc.RootElement.EnumerateObject().Where(e => e.Name.Trim().Length > 0).Select(e => (e.Name.Trim(), e.Value.Clone()))]
            : [];
    }
}

public sealed class ImportBggUsernames(IPeopleRepository people, TimeProvider clock) : IImportBggUsernames
{
    public async Task<bool> HasBggUsernameAsync(PersonId person, CancellationToken ct) =>
        (await people.GetAsync(person, ct))?.BggUsername is not null;

    public async Task<Result<bool>> ImportAsync(PersonId person, string bggUsername, PersonId organiser, bool dryRun, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(bggUsername))
        {
            return Result<bool>.Ok(false);
        }

        if (Person.ValidateBggUsername(bggUsername) is { } invalid)
        {
            return invalid;
        }

        if (dryRun)
        {
            return Result<bool>.Ok(!await HasBggUsernameAsync(person, ct));
        }

        var member = await people.GetAsync(person, ct);
        if (member is null || member.MergedInto is not null)
        {
            return Refuse.NotFound("person-not-found", "That person is not in the club.");
        }

        if (member.BggUsername is not null)
        {
            return Result<bool>.Ok(false);
        }

        member.SetBggUsername(bggUsername);

        people.Outbox.Add(new BggUsernameChanged(member.Id, null, member.BggUsername, organiser, Channel.Import) { OccurredAt = clock.GetUtcNow() });
        await people.SaveAsync(ct);
        return Result<bool>.Ok(true);
    }
}

public sealed class MergePeople(IPeopleRepository people, IMergeRecords<Person> records, TimeProvider clock) : IMergePeople
{
    public async Task<Result<PersonSummary>> MergeAsync(PersonId nameOnly, PersonId account, PersonId organiser, CancellationToken ct)
    {
        var from = await people.GetAsync(nameOnly, ct);
        var to = await people.GetAsync(account, ct);
        if (from is null || to is null)
        {
            return Refuse.NotFound("person-not-found", "One of those members no longer exists.");
        }

        var presentation = MergedAccount.Before(from, to);
        var refused = Person.Merge(from, to);
        if (refused is not null)
        {
            return refused;
        }

        MergedAccount.Record(records, from, to, presentation, clock.GetUtcNow());
        people.Outbox.Add(new PeopleMerged(from.Id, to.Id, organiser, Channel.SignedIn) { OccurredAt = clock.GetUtcNow() });
        await people.SaveAsync(ct);
        return Result<PersonSummary>.Ok(to.ToSummary());
    }
}

public sealed class RenameMember(IPeopleRepository people, TimeProvider clock) : IRenameMember
{
    public async Task<Result<PersonSummary>> RenameAsync(PersonId person, string name, PersonId organiser, CancellationToken ct)
    {
        var invalid = DisplayNames.Validate(name);
        if (invalid is not null)
        {
            return invalid;
        }

        var member = await people.GetAsync(person, ct);
        if (member is null || member.MergedInto is not null)
        {
            return Refuse.NotFound("person-not-found", "That member no longer exists.");
        }

        var from = member.DisplayName;
        if (DisplayNames.Clean(name) == from)
        {
            return Result<PersonSummary>.Ok(member.ToSummary());
        }

        if (await people.FindByNormalizedNameAsync(DisplayNames.Normalize(name), ct) is { } other && other.Id != member.Id)
        {
            return NameTaken.Refusal;
        }

        member.Rename(name);
        people.Outbox.Add(new MemberRenamed(member.Id, from, member.DisplayName, organiser, Channel.Proxy) { OccurredAt = clock.GetUtcNow() });
        return await people.SaveNameAsync(ct) ? Result<PersonSummary>.Ok(member.ToSummary()) : NameTaken.Refusal;
    }
}

/// <summary>A person's own night presentation (#113): kept on the person, merged people answer for the one they joined.</summary>
public sealed class NightPresentations(IPeopleRepository people) : INightPresentations
{
    public async Task<NightPresentation?> GetAsync(PersonId person, CancellationToken ct) =>
        await people.GetAsync(person, ct) is { MergedInto: null } p ? p.NightPresentation : null;

    public async Task<Result<NightPresentation?>> SetAsync(PersonId person, NightPresentation? presentation, CancellationToken ct)
    {
        if (await people.GetAsync(person, ct) is not { MergedInto: null } me)
        {
            return Refuse.NotFound("person-not-found", "Give your name through the club link, or sign in, first.");
        }

        if (me.SetNightPresentation(presentation) is { } refused)
        {
            return refused;
        }

        await people.SaveAsync(ct);
        return Result<NightPresentation?>.Ok(me.NightPresentation);
    }
}

/// <summary>A signed-in member's own account (board 22): their name and optional BGG username, audited as themselves.</summary>
public sealed class MyAccount(IPeopleRepository people, TimeProvider clock) : IMyAccount
{
    public async Task<MyAccountDto?> GetAsync(PersonId person, CancellationToken ct) =>
        await people.GetAsync(person, ct) is { MergedInto: null, Kind: PersonKind.Account } p ? View(p) : null;

    /// <summary>A null BGA username keeps the one stored (clients from before T242 don't send it); empty clears it.</summary>
    public async Task<Result<MyAccountDto>> SaveAsync(PersonId person, string name, string? bggUsername, CancellationToken ct, string? bgaUsername = null)
    {
        var invalid = DisplayNames.Validate(name);
        if (invalid is not null)
        {
            return invalid;
        }

        var me = await people.GetAsync(person, ct);
        if (me is null || me.MergedInto is not null || me.Kind != PersonKind.Account)
        {
            return Refuse.NotFound("person-not-found", "Sign in with your account first.");
        }

        var from = me.DisplayName;
        if (DisplayNames.Clean(name) != from)
        {
            if (await people.FindByNormalizedNameAsync(DisplayNames.Normalize(name), ct) is { } other && other.Id != me.Id)
            {
                return NameTaken.Refusal;
            }

            me.Rename(name);
            people.Outbox.Add(new MemberRenamed(me.Id, from, me.DisplayName, me.Id, Channel.SignedIn) { OccurredAt = clock.GetUtcNow() });
        }

        var bggFrom = me.BggUsername;
        if (me.SetBggUsername(bggUsername) is { } refused)
        {
            return refused;
        }

        if (me.BggUsername != bggFrom)
        {
            people.Outbox.Add(new BggUsernameChanged(me.Id, bggFrom, me.BggUsername, me.Id, Channel.SignedIn) { OccurredAt = clock.GetUtcNow() });
        }

        var bgaFrom = me.BgaUsername;
        if (bgaUsername is not null && me.SetBgaUsername(bgaUsername) is { } bgaRefused)
        {
            return bgaRefused;
        }

        if (me.BgaUsername != bgaFrom)
        {
            people.Outbox.Add(new BgaUsernameChanged(me.Id, bgaFrom, me.BgaUsername, me.Id, Channel.SignedIn) { OccurredAt = clock.GetUtcNow() });
        }

        return await people.SaveNameAsync(ct) ? Result<MyAccountDto>.Ok(View(me)) : NameTaken.Refusal;
    }

    public async Task<Result<MyAccountDto>> SetNotificationsEmailAsync(PersonId person, string? email, CancellationToken ct)
    {
        var me = await people.GetAsync(person, ct);
        if (me is null || me.MergedInto is not null || me.Kind != PersonKind.Account)
        {
            return Refuse.NotFound("person-not-found", "Sign in with your account first.");
        }

        var from = me.NotificationsEmail;
        if (me.SetNotificationsEmail(email) is { } refused)
        {
            return refused;
        }

        if (me.NotificationsEmail != from)
        {
            people.Outbox.Add(new NotificationsEmailChanged(me.Id, from is not null, me.NotificationsEmail is not null, me.Id, Channel.SignedIn) { OccurredAt = clock.GetUtcNow() });
            await people.SaveAsync(ct);
        }

        return Result<MyAccountDto>.Ok(View(me));
    }

    private static MyAccountDto View(Person p)
    {
        var (provider, display) = p.SignInShown();
        return new(p.Id, p.DisplayName, p.Email, p.BggUsername, p.BgaUsername, provider, display, p.NotificationsEmail, p.NotificationsEmailConfirmed, p.NightPresentation);
    }
}

public sealed class PeopleQueries(IPeopleRepository people) : IPeopleQueries
{
    /// <summary>The person; a merged name-only member resolves to the account they were merged into.</summary>
    public async Task<PersonSummary?> GetAsync(PersonId id, CancellationToken ct)
    {
        var p = await people.GetAsync(id, ct);
        return p?.MergedInto is { } into ? (await people.GetAsync(into, ct))?.ToSummary() : p?.ToSummary();
    }

    public async Task<IReadOnlyList<PersonSummary>> GetAccountsAsync(CancellationToken ct) =>
        (await people.GetAccountsAsync(ct)).OrderBy(p => p.DisplayName).Select(p => p.ToSummary()).ToList();

    public Task<int> CountPeopleAsync(CancellationToken ct) => people.CountPeopleAsync(ct);

    public async Task<IReadOnlyDictionary<PersonId, PersonSummary>> GetManyAsync(IEnumerable<PersonId> ids, CancellationToken ct)
    {
        var list = await people.GetManyAsync(ids.Distinct().ToList(), ct);
        return list.ToDictionary(p => p.Id, p => p.ToSummary());
    }

    public async Task<IReadOnlyList<PersonSummary>> GetNameOnlyMembersAsync(CancellationToken ct) =>
        (await people.GetNameOnlyAsync(ct)).Where(p => p.MergedInto is null).OrderBy(p => p.DisplayName).Select(p => p.ToSummary()).ToList();

    public async Task<string?> GetEmailAsync(PersonId id, CancellationToken ct) => (await GetEmailsAsync([id], ct)).GetValueOrDefault(id);

    public async Task<IReadOnlyDictionary<PersonId, string>> GetEmailsAsync(IEnumerable<PersonId> ids, CancellationToken ct) =>
        (await people.GetManyAsync(ids.Distinct().ToList(), ct)).Where(p => p.Email is not null).ToDictionary(p => p.Id, p => p.Email!);

    public async Task<string?> GetNotificationsEmailAsync(PersonId id, CancellationToken ct) => (await GetNotificationsEmailsAsync([id], ct)).GetValueOrDefault(id);

    public async Task<IReadOnlyDictionary<PersonId, string>> GetNotificationsEmailsAsync(IEnumerable<PersonId> ids, CancellationToken ct) =>
        (await people.GetManyAsync(ids.Distinct().ToList(), ct)).Where(p => p.NotificationsEmail is not null).ToDictionary(p => p.Id, p => p.NotificationsEmail!);

    public async Task<PersonSummary?> GetBySignInAsync(string provider, string subject, CancellationToken ct) =>
        (await people.FindByIdentityAsync(provider, subject, ct))?.ToSummary();

    public async Task<IReadOnlyList<MergedName>> GetMergedNamesAsync(CancellationToken ct) =>
        (await people.GetNameOnlyAsync(ct)).Where(p => p.MergedInto is not null).Select(p => new MergedName(p.DisplayName, p.MergedInto!.Value)).ToList();
}

/// <summary>
/// The claim step (FR-006a, T234): a signed-in member says which name-only member they are, or that they are
/// new. The merge raises <see cref="PeopleMerged"/> with the member as actor, so every module moves (and
/// records) their data, and <see cref="NameClaimed"/> for the audit and the organisers.
/// </summary>
public sealed class ClaimName(IPeopleRepository people, IMergeRecords<Person> records, TimeProvider clock) : IClaimName, IUndoMerge, IClaimNotices
{
    /// <summary>
    /// The step is only for a new account not yet tied to any club person (FR-006a): an account that was a club
    /// person already (a test account link turns a scenario or imported person into an account, keeping its id
    /// and history) or that a name-only member was merged into counts as answered. Worked out when read, so
    /// accounts already in a live database need no data change.
    /// </summary>
    public async Task<bool> NeedsStepAsync(PersonId account, CancellationToken ct) =>
        await people.GetAsync(account, ct) is { Kind: PersonKind.Account, MergedInto: null, ClaimStepDoneAt: null }
        && !await IsAlreadyAClubPersonAsync(account, ct);

    public async Task<IReadOnlyList<PersonSummary>> FindNamesAsync(PersonId account, string? query, CancellationToken ct)
    {
        var names = (await people.GetNameOnlyAsync(ct)).Where(p => p.MergedInto is null && p.Id != account).ToList();
        var found = string.IsNullOrWhiteSpace(query)
            ? ClaimNameMatching.Suggest(names, p => p.DisplayName, (await people.GetAsync(account, ct))?.DisplayName)
            : ClaimNameMatching.Search(names, p => p.DisplayName, query);
        return found.Select(p => p.ToSummary()).ToList();
    }

    private async Task<bool> IsAlreadyAClubPersonAsync(PersonId account, CancellationToken ct) =>
        await people.GetTestLinkAsync(account, ct) is not null || await people.HasMergedIntoAsync(account, ct);

    public async Task<Result<PersonSummary>> ClaimAsync(PersonId account, PersonId? nameOnly, CancellationToken ct)
    {
        if (await people.GetAsync(account, ct) is not { } me)
        {
            return Refuse.NotFound("person-not-found", "Sign in again; your account wasn't found.");
        }

        if (me is { Kind: PersonKind.Account, ClaimStepDoneAt: null } && await IsAlreadyAClubPersonAsync(account, ct))
        {
            return Refuse.Conflict("already-claimed", "Your account is already linked to your club name. Ask an organiser to merge any other name of yours.");
        }

        Person? claimed = null;
        if (nameOnly is { } id && (claimed = await people.GetAsync(id, ct)) is null)
        {
            return Refuse.NotFound("person-not-found", "That name is no longer on the list.");
        }

        var now = clock.GetUtcNow();
        var presentation = claimed is null ? null : MergedAccount.Before(claimed, me);
        var refused = me.AnswerClaimStep(claimed, now);
        if (refused is not null)
        {
            return refused;
        }

        if (claimed is not null)
        {
            MergedAccount.Record(records, claimed, me, presentation, now);
            people.Outbox.Add(new PeopleMerged(claimed.Id, me.Id, me.Id, Channel.SignedIn) { OccurredAt = now });
            people.Outbox.Add(new NameClaimed(me.Id, claimed.Id, claimed.DisplayName) { OccurredAt = now });
        }

        await people.SaveAsync(ct);
        return Result<PersonSummary>.Ok(me.ToSummary());
    }

    public async Task<Result<PersonSummary>> UndoAsync(PersonId account, PersonId organiser, CancellationToken ct)
    {
        if (await people.GetAsync(account, ct) is not { ClaimedPersonId: { } claimedId } me
            || await people.GetAsync(claimedId, ct) is not { } claimed)
        {
            return Refuse.NotFound("no-claim", "That member hasn't claimed a name, or the claim was already undone.");
        }

        var refused = me.UndoClaim(claimed);
        if (refused is not null)
        {
            return refused;
        }

        // #113: the night presentation the account took from the name-only member goes back, unless it was changed since.
        if (await records.FindAsync(claimed.Id, me.Id, ct) is { } record)
        {
            MergedAccount.Undo(record, me);
            record.UndoneAt = clock.GetUtcNow();
        }

        people.Outbox.Add(new NameClaimUndone(me.Id, claimed.Id, organiser) { OccurredAt = clock.GetUtcNow() });
        await people.SaveAsync(ct);
        return Result<PersonSummary>.Ok(claimed.ToSummary());
    }

    public async Task<IReadOnlyList<ClaimNoticeDto>> ListAsync(CancellationToken ct, bool includeDismissed = false)
    {
        var accounts = (await people.GetAccountsAsync(ct)).Where(a => a.ClaimedPersonId is not null && (includeDismissed || !a.ClaimNoticeDismissed)).ToList();
        var names = (await people.GetManyAsync(accounts.Select(a => a.ClaimedPersonId!.Value).ToList(), ct)).ToDictionary(p => p.Id);
        return accounts
            .Where(a => names.ContainsKey(a.ClaimedPersonId!.Value))
            .Select(a => new ClaimNoticeDto(a.Id, a.DisplayName, a.ClaimedPersonId!.Value, names[a.ClaimedPersonId!.Value].DisplayName, a.ClaimStepDoneAt ?? a.CreatedAt))
            .OrderBy(n => n.At)
            .ToList();
    }

    public async Task<Result<bool>> DismissAsync(PersonId account, CancellationToken ct)
    {
        if (await people.GetAsync(account, ct) is not { ClaimedPersonId: not null } me)
        {
            return Refuse.NotFound("no-claim", "There's no claim by that member to dismiss.");
        }

        me.DismissClaimNotice();
        await people.SaveAsync(ct);
        return Result<bool>.Ok(true);
    }
}

/// <summary>
/// What a merge changed on the account itself (#113): the night presentation it took from the name-only member when it
/// had none (Person.Merge). Kept in a merge record so an undo puts it back.
/// </summary>
internal static class MergedAccount
{
    /// <summary>The presentation the account will take in the merge, or null when it keeps its own (or neither has one).</summary>
    public static NightPresentation? Before(Person nameOnly, Person account) =>
        account.NightPresentation is null ? nameOnly.NightPresentation : null;

    public static void Record(IMergeRecords<Person> records, Person nameOnly, Person account, NightPresentation? taken, DateTimeOffset at) =>
        records.Add(nameOnly.Id, account.Id, JsonSerializer.Serialize(new AccountTook(taken), MergeJson.Options), at);

    public static void Undo(MergeRecord record, Person account)
    {
        if (JsonSerializer.Deserialize<AccountTook>(record.Payload, MergeJson.Options)?.NightPresentation is { } taken && account.NightPresentation == taken)
        {
            account.SetNightPresentation(null);
        }
    }
}

/// <summary>A merge record's payload for the account: the night presentation it took, if any.</summary>
public sealed record AccountTook(NightPresentation? NightPresentation);