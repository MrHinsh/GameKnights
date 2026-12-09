namespace GameKnights.People.Contracts;

/// <summary>A person as the API returns them: id, name and whether they have an account.</summary>
public sealed record PersonView(Guid Id, string Name, bool HasAccount);
