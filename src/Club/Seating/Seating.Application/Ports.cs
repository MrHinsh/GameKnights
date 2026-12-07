using BoardGameClub.SharedKernel;

namespace BoardGameClub.Seating.Application;

/// <summary>Driven port: signed, time-limited links to a night's published tables.</summary>
public interface ITableLinks
{
    string Create(GameNightId night, DateTimeOffset expires);
    /// <summary>The night the link is for; null when tampered with or expired.</summary>
    GameNightId? Read(string token);
}
