namespace BoardGameClub.SharedKernel;

/// <summary>A member of the club, with an account or name-only.</summary>
public readonly record struct PersonId(Guid Value)
{
    public static PersonId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

/// <summary>A game, with the BGG id kept as a reference in the Games module.</summary>
public readonly record struct GameId(Guid Value)
{
    public static GameId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

/// <summary>One dated occurrence of a game night.</summary>
public readonly record struct GameNightId(Guid Value)
{
    public static GameNightId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}
