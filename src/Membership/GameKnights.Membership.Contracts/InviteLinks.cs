namespace GameKnights.Membership.Contracts;

/// <summary>Slot: signs and reads the club's invite token.</summary>
public interface IInviteLinks
{
    string Create();
    bool IsValid(string token);
}
