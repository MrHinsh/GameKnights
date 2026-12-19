namespace GameKnights.Api.Client.Screens;

/// <summary>
/// What to look for in the audit trail (FR-031). Every filter is optional: a night (its id), a person (who
/// did it or whom it was about), a kind (an action name from <see cref="AuditView.Kinds"/>) and a date
/// range in the club's local dates, both ends included. Search matches who, the kind and what changed; Filter is a kind,
/// as the page's chips. Pages count from 1, are 25 or 50 rows (FR-101-6) and, with none asked for, the first 50; a page
/// past the end gives the last. Expand shows the details of restricted
/// entries (Keep-apart pairs, T263), which the list otherwise gives a plain label.
/// </summary>
public sealed record AuditQuery(
    Guid? NightId = null,
    Guid? PersonId = null,
    string? Kind = null,
    DateOnly? From = null,
    DateOnly? To = null,
    int? Page = null,
    int? PageSize = null,
    bool Expand = false,
    string? Search = null,
    string? Filter = null);

/// <summary>One page of the audit trail, newest first, and the choices for the filters.</summary>
public sealed record AuditView(
    IReadOnlyList<AuditRowView> Entries,
    int Total,
    int Page,
    int PageSize,
    IReadOnlyList<string> Kinds,
    IReadOnlyList<AuditChoiceView> Nights,
    IReadOnlyList<AuditChoiceView> People);

/// <summary>
/// Who did what, when and through which channel. Actor is a name, "Someone on the club link" or "The app";
/// Channel is SignedIn, OpenLink, Proxy or System; Subject names the night, person or game where it can. Origin (T263)
/// says where the change came from: "A screen", "The API", "An AI assistant", "The app", or "Not recorded" for entries
/// older than origins. A restricted entry (a Keep-apart pair) has its details only when expanded.
/// </summary>
public sealed record AuditRowView(
    DateTimeOffset At,
    string When,
    Guid? ActorId,
    string Actor,
    string Channel,
    string Kind,
    string Subject,
    string? Before,
    string? After,
    string Origin = "",
    bool Restricted = false);

public sealed record AuditChoiceView(Guid Id, string Name);
