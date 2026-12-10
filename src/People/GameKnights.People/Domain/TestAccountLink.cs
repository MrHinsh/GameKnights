using GameKnights.SharedKernel;

namespace GameKnights.People.Domain;

/// <summary>
/// Test seeding only: a scenario person set aside for a tester. It links by the sign-in subject when one is
/// given, or on the first sign-in whose email the provider has verified; once linked, the subject is kept,
/// so the link follows it through an email change. Never made for a real club's people.
/// </summary>
public sealed class TestAccountLink
{
    private TestAccountLink() { }

    public Guid Id { get; private set; }
    public PersonId PersonId { get; private set; }
    /// <summary>Trimmed, lower case; null for a link made by subject alone.</summary>
    public string? Email { get; private set; }
    /// <summary>Comma separated: organiser, member, systemAdmin.</summary>
    public string Roles { get; private set; } = "";
    public string? Provider { get; private set; }
    public string? Subject { get; private set; }

    public bool Linked => Subject is not null;

    public IReadOnlyList<string> RoleList => Roles.Split(',', StringSplitOptions.RemoveEmptyEntries);

    public static TestAccountLink For(PersonId person, string? email, IEnumerable<string> roles) => new()
    {
        Id = Guid.NewGuid(),
        PersonId = person,
        Email = NormalizeEmail(email),
        Roles = string.Join(',', roles.Select(r => r.Trim()).Where(r => r.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)),
    };

    public void LinkTo(string provider, string subject)
    {
        Provider = provider;
        Subject = subject;
    }

    public static string? NormalizeEmail(string? email) => string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
}
