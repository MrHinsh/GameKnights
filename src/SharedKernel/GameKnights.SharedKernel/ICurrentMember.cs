namespace GameKnights.SharedKernel;

/// <summary>
/// The member making the API request, if anyone is signed in. GameKnights.Api supplies it from the
/// request's sign-in cookie; a capability's API endpoints read it through this port.
/// </summary>
public interface ICurrentMember
{
    Task<PersonId?> GetPersonIdAsync();
}
