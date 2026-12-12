using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.People.Domain;

public enum PersonKind
{
    NameOnly,
    Account,
}

/// <summary>A sign-in identity from an outside provider (Auth0, or the development sign-in locally).</summary>
public sealed record SignInIdentity(string Provider, string Subject);

/// <summary>
/// A person known to the club. A name-only member is a name and nothing else (principle IV);
/// an account holder adds a verified email. No passwords are ever stored.
/// </summary>
public sealed class Person
{
    public const int MaxNameLength = 40;

    private readonly List<SignInIdentity> _identities = [];

    private Person() { }

    public PersonId Id { get; private set; }
    public string DisplayName { get; private set; } = "";
    /// <summary>Trimmed, lower-case form used to keep display names unique.</summary>
    public string NormalizedName { get; private set; } = "";
    public PersonKind Kind { get; private set; }
    public string? Email { get; private set; }
    public IReadOnlyList<SignInIdentity> Identities => _identities;
    public DateTimeOffset CreatedAt { get; private set; }
    /// <summary>Set when this record was merged into another; the person then no longer exists here.</summary>
    public PersonId? MergedInto { get; private set; }

    public static Result<Person> CreateNameOnly(string name, DateTimeOffset now)
    {
        var check = DisplayNames.Validate(name);
        if (check is not null)
        {
            return check;
        }

        var display = DisplayNames.Clean(name);
        return Result<Person>.Ok(new Person
        {
            Id = PersonId.New(),
            DisplayName = display,
            NormalizedName = DisplayNames.Normalize(display),
            Kind = PersonKind.NameOnly,
            CreatedAt = now,
        });
    }

    /// <summary>A new account with an email already known to be verified (tests and seeding).</summary>
    public static Result<Person> CreateAccount(string name, string verifiedEmail, SignInIdentity identity, DateTimeOffset now) =>
        CreateAccount(name, SignInEmail.Verified(verifiedEmail), identity, now);

    /// <summary>
    /// A new account. Only a verified email is kept on it, so an address nobody proved they own can never
    /// later be matched to join another sign-in to this account.
    /// </summary>
    public static Result<Person> CreateAccount(string name, SignInEmail signInEmail, SignInIdentity identity, DateTimeOffset now)
    {
        var check = DisplayNames.Validate(name);
        if (check is not null)
        {
            return check;
        }

        var email = signInEmail.Address;
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@', StringComparison.Ordinal))
        {
            return Refuse.Invalid("email-invalid", "A verified email address is needed for an account.");
        }

        var display = DisplayNames.Clean(name);
        var person = new Person
        {
            Id = PersonId.New(),
            DisplayName = display,
            NormalizedName = DisplayNames.Normalize(display),
            Kind = PersonKind.Account,
            Email = signInEmail.IsVerified ? email.Trim() : null,
            CreatedAt = now,
        };
        // FR-027b: where emails go starts as the verified email from first sign-in, if any.
        person.NotificationsEmail = person.Email;
        person.NotificationsEmailConfirmed = person.Email is not null;
        person._identities.Add(identity);
        return Result<Person>.Ok(person);
    }

    /// <summary>Merge a name-only member into an account (organiser action); the account keeps its id.</summary>
    public static Refusal? Merge(Person nameOnly, Person account)
    {
        if (nameOnly.MergedInto is not null)
        {
            return Refuse.Conflict("already-merged", $"{nameOnly.DisplayName} has already been merged into an account.");
        }

        if (nameOnly.Kind != PersonKind.NameOnly || account.Kind != PersonKind.Account || account.MergedInto is not null)
        {
            return Refuse.Invalid("merge-kinds", "Merge a name-only member into an account.");
        }

        nameOnly.MergedInto = account.Id;
        return null;
    }

    /// <summary>When an account answered "Are you one of these people?" (FR-006a, T234); the step never shows again.</summary>
    public DateTimeOffset? ClaimStepDoneAt { get; private set; }

    /// <summary>The name-only member this account claimed as itself, until an organiser undoes the claim.</summary>
    public PersonId? ClaimedPersonId { get; private set; }

    /// <summary>True once an organiser dismissed the dashboard line about this account's claim.</summary>
    public bool ClaimNoticeDismissed { get; private set; }

    /// <summary>
    /// The account's one answer to the claim step: <paramref name="nameOnly"/> merges into it, or null for
    /// "None of these, I'm new". A second answer is refused.
    /// </summary>
    public Refusal? AnswerClaimStep(Person? nameOnly, DateTimeOffset now)
    {
        if (Kind != PersonKind.Account || MergedInto is not null)
        {
            return Refuse.Invalid("claim-account-only", "Only a signed-in member can say which name is theirs.");
        }

        if (ClaimStepDoneAt is not null)
        {
            return Refuse.Conflict("already-claimed", "You've already answered. Ask an organiser if the wrong name was picked.");
        }

        if (nameOnly is not null)
        {
            if (nameOnly.Kind != PersonKind.NameOnly)
            {
                return Refuse.Invalid("claim-name-only", "Pick a name from the list; accounts aren't on it.");
            }

            var refused = Merge(nameOnly, this);
            if (refused is not null)
            {
                return refused;
            }

            ClaimedPersonId = nameOnly.Id;
        }

        ClaimStepDoneAt = now;
        return null;
    }

    /// <summary>An organiser undoes this account's claim (FR-006a): the name-only member exists again.</summary>
    public Refusal? UndoClaim(Person nameOnly)
    {
        if (ClaimedPersonId != nameOnly.Id || nameOnly.MergedInto != Id)
        {
            return Refuse.Conflict("no-claim", "That member hasn't claimed a name, or the claim was already undone.");
        }

        nameOnly.MergedInto = null;
        ClaimedPersonId = null;
        ClaimNoticeDismissed = true;
        return null;
    }

    /// <summary>An organiser has seen the dashboard line about this claim.</summary>
    public void DismissClaimNotice() => ClaimNoticeDismissed = true;

    /// <summary>
    /// Identities merge by verified email (spec: "Signing in a new way with the same verified email joins the
    /// existing account"): the new sign-in joins this account only when its provider verified the email and
    /// it is this account's own. Anything else is refused, and the caller makes a separate account.
    /// </summary>
    public Refusal? JoinByEmail(SignInIdentity identity, SignInEmail email)
    {
        if (!email.IsVerified)
        {
            return Refuse.Invalid("email-not-verified", "An email the sign-in provider hasn't verified never joins an existing account.");
        }

        if (Kind != PersonKind.Account || MergedInto is not null || Email is null
            || !string.Equals(Email, email.Address.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return Refuse.Invalid("email-not-this-account", "That email isn't this account's.");
        }

        AddIdentity(identity);
        return null;
    }

    public void AddIdentity(SignInIdentity identity)
    {
        if (!_identities.Contains(identity))
        {
            _identities.Add(identity);
        }
    }

    /// <summary>A name-only member becomes an account holder with this identity (a test account link); the id stays.</summary>
    public void BecomeAccount(string? email, SignInIdentity identity)
    {
        Kind = PersonKind.Account;
        if (!string.IsNullOrWhiteSpace(email))
        {
            Email = email.Trim();
            if (NotificationsEmail is null)
            {
                NotificationsEmail = Email;
                NotificationsEmailConfirmed = true;
            }
        }

        AddIdentity(identity);
    }

    /// <summary>
    /// Where the club's emails go (FR-027b, T251), separate from the sign-in; null means no emails. It starts
    /// as the verified sign-in email and the member may change or clear it.
    /// </summary>
    public string? NotificationsEmail { get; private set; }

    /// <summary>
    /// Whether the address was confirmed: true for the verified sign-in email it started as; an address the
    /// member typed is stored as entered, unconfirmed (no confirmation link yet, NM-39 open).
    /// </summary>
    public bool NotificationsEmailConfirmed { get; private set; }

    /// <summary>Set, change or clear (empty) the notifications email; a malformed address is refused.</summary>
    public Refusal? SetNotificationsEmail(string? address)
    {
        var clean = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        if (clean is not null && NotificationsEmails.Validate(clean) is { } invalid)
        {
            return invalid;
        }

        if (string.Equals(clean, NotificationsEmail, StringComparison.Ordinal))
        {
            return null;
        }

        NotificationsEmail = clean;
        NotificationsEmailConfirmed = clean is not null && string.Equals(clean, Email, StringComparison.OrdinalIgnoreCase);
        return null;
    }

    /// <summary>
    /// How the sign-in is shown on My account, read only: the provider's name (from the Auth0 subject's
    /// connection, such as "google-oauth2|…") and the sign-in email, or the name when there is none.
    /// </summary>
    public (string Provider, string Display) SignInShown() =>
        (SignInProviders.Name(_identities.FirstOrDefault()), Email ?? DisplayName);

    public void Rename(string name)
    {
        DisplayName = DisplayNames.Clean(name);
        NormalizedName = DisplayNames.Normalize(DisplayName);
    }

    public const int MaxBggUsernameLength = 50;

    /// <summary>The member's optional BoardGameGeek username (board 22, T237); null when not set.</summary>
    public string? BggUsername { get; private set; }

    /// <summary>Set or clear (empty) the BoardGameGeek username.</summary>
    public Refusal? SetBggUsername(string? username)
    {
        if (ValidateBggUsername(username) is { } refused)
        {
            return refused;
        }

        BggUsername = string.IsNullOrWhiteSpace(username) ? null : username.Trim();
        return null;
    }

    /// <summary>Why a BoardGameGeek username can't be used, or null when it can (empty clears it).</summary>
    public static Refusal? ValidateBggUsername(string? username)
    {
        var clean = string.IsNullOrWhiteSpace(username) ? null : username.Trim();
        if (clean is { Length: > MaxBggUsernameLength })
        {
            return Refuse.Invalid("bgg-username-too-long", $"A BoardGameGeek username can be at most {MaxBggUsernameLength} characters.");
        }

        if (clean is not null && clean.Any(c => !(char.IsLetterOrDigit(c) || c is '_' or '-' or '.' or ' ')))
        {
            return Refuse.Invalid("bgg-username-invalid", "A BoardGameGeek username has only letters, digits, spaces, dots, dashes and underscores.");
        }

        return null;
    }

    public const int MaxBgaUsernameLength = 50;

    /// <summary>The member's optional Board Game Arena username, for planning online games (board 22, T242); null when not set.</summary>
    public string? BgaUsername { get; private set; }

    /// <summary>Set or clear (empty) the Board Game Arena username.</summary>
    public Refusal? SetBgaUsername(string? username)
    {
        var clean = string.IsNullOrWhiteSpace(username) ? null : username.Trim();
        if (clean is { Length: > MaxBgaUsernameLength })
        {
            return Refuse.Invalid("bga-username-too-long", $"A Board Game Arena username can be at most {MaxBgaUsernameLength} characters.");
        }

        if (clean is not null && clean.Any(c => !(char.IsLetterOrDigit(c) || c is '_' or '-' or '.' or ' ')))
        {
            return Refuse.Invalid("bga-username-invalid", "A Board Game Arena username has only letters, digits, spaces, dots, dashes and underscores.");
        }

        BgaUsername = clean;
        return null;
    }
}

/// <summary>The notifications email's format (FR-027b): one @, a name before it and a dotted domain after, no spaces.</summary>
public static class NotificationsEmails
{
    public const int MaxLength = 254;

    public static Refusal? Validate(string address)
    {
        var at = address.IndexOf('@', StringComparison.Ordinal);
        var domain = at < 0 ? "" : address[(at + 1)..];
        var valid = address.Length <= MaxLength
            && at > 0
            && address.LastIndexOf('@') == at
            && !address.Any(char.IsWhiteSpace)
            && domain.Contains('.', StringComparison.Ordinal)
            && !domain.StartsWith('.') && !domain.EndsWith('.')
            && !domain.Contains("..", StringComparison.Ordinal);
        return valid ? null : Refuse.Invalid("email-invalid", "Enter an email address like name@example.com.");
    }
}

/// <summary>The sign-in provider's name as a member knows it, from the identity Auth0 (or the development sign-in) gave.</summary>
public static class SignInProviders
{
    public static string Name(SignInIdentity? identity)
    {
        if (identity is null)
        {
            return "your sign-in";
        }

        if (identity.Provider == "development")
        {
            return "the development sign-in";
        }

        var connection = identity.Subject.Split('|')[0].ToLowerInvariant();
        return connection switch
        {
            "google-oauth2" => "Google",
            "windowslive" or "microsoft" or "waad" => "Microsoft",
            "github" => "GitHub",
            "apple" => "Apple",
            "facebook" => "Facebook",
            "email" or "sms" => "an email code",
            "auth0" => "email and password",
            _ => "your sign-in",
        };
    }
}

/// <summary>The display-name rules: 1–40 characters after trimming, unique ignoring case.</summary>
public static class DisplayNames
{
    public static string Clean(string name) => string.Join(' ', (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));

    public static string Normalize(string name) => Clean(name).ToLowerInvariant();

    public static Refusal? Validate(string name)
    {
        var clean = Clean(name);
        if (clean.Length == 0)
        {
            return Refuse.Invalid("name-required", "Please enter your name.");
        }

        if (clean.Length > Person.MaxNameLength)
        {
            return Refuse.Invalid("name-too-long", $"Names can be at most {Person.MaxNameLength} characters.");
        }

        return null;
    }
}
