using GameKnights.SharedKernel;

namespace GameKnights.GameNights.Contracts;

/// <summary>Slot: signed open-link tokens for a game night.</summary>
public interface IGameNightLinks
{
    string Create(GameNightId night, int version);
    /// <summary>Read a token; null when it was tampered with or is not a game night link.</summary>
    (GameNightId Night, int Version)? Read(string token);
}
