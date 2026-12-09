namespace GameKnights.Membership.Contracts;

/// <summary>A club member; Role is null for an account holder who hasn't joined.</summary>
public sealed record MemberView(Guid Id, string Name, bool HasAccount, string? Role);

/// <summary>The club's name and theme; Themes lists the ones an organiser can choose.</summary>
public sealed record ClubLookView(string ClubName, string Theme, IReadOnlyList<string> Themes);
