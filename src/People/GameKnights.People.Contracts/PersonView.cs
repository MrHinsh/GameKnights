namespace GameKnights.People.Contracts;

/// <summary>A person as the API returns them: id, name and whether they have an account.</summary>
public record PersonView(Guid Id, string Name, bool HasAccount);
