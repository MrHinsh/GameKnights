namespace GameKnights.Api.Client.Screens;

/// <summary>A system admin on the System admins page (board 30): their name, email, and whether it is you.</summary>
public sealed record SystemAdminView(Guid PersonId, string Name, string? Email, bool You);

/// <summary>A member with an account who could be made a system admin.</summary>
public sealed record SystemAdminCandidateView(Guid PersonId, string Name);

/// <summary>The System admins page (FR-054a, T227): who they are, and who could be added.</summary>
public sealed record SystemAdminsView(IReadOnlyList<SystemAdminView> Admins, IReadOnlyList<SystemAdminCandidateView> Candidates);
