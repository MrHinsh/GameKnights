using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BoardGameClub.SharedKernel.Adapters;

/// <summary>Stores strongly typed ids as plain GUIDs.</summary>
public static class IdConverters
{
    public static readonly ValueConverter<PersonId, Guid> Person = new(v => v.Value, v => new PersonId(v));
    public static readonly ValueConverter<GameId, Guid> Game = new(v => v.Value, v => new GameId(v));
    public static readonly ValueConverter<GameNightId, Guid> GameNight = new(v => v.Value, v => new GameNightId(v));

    /// <summary>Apply the id converters to every PersonId, GameId and GameNightId property.</summary>
    public static void UseIdConverters(this ModelConfigurationBuilder builder)
    {
        builder.Properties<PersonId>().HaveConversion<PersonIdConverter>();
        builder.Properties<GameId>().HaveConversion<GameIdConverter>();
        builder.Properties<GameNightId>().HaveConversion<GameNightIdConverter>();
        // SQLite cannot order or compare DateTimeOffset; store as UTC ticks there.
    }

    private sealed class PersonIdConverter() : ValueConverter<PersonId, Guid>(v => v.Value, v => new PersonId(v));
    private sealed class GameIdConverter() : ValueConverter<GameId, Guid>(v => v.Value, v => new GameId(v));
    private sealed class GameNightIdConverter() : ValueConverter<GameNightId, Guid>(v => v.Value, v => new GameNightId(v));
}
