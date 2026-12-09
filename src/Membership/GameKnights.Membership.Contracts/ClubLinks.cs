namespace GameKnights.Membership.Contracts;

/// <summary>Slot: signs and reads the club's link token, which names the link's version.</summary>
public interface IClubLinks
{
    string Create(int version);

    /// <summary>The version a token was signed for; null when it was tampered with or is not the club's link.</summary>
    int? Read(string token);
}
