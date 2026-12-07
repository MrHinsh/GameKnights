using System.Security.Claims;
using BoardGameClub.SharedKernel;
using Microsoft.AspNetCore.Components.Authorization;

namespace BoardGameClub.App.Auth;

/// <summary>The signed-in member, if any, from the auth cookie. Works in endpoints and Blazor.</summary>
public sealed class CurrentMember(IHttpContextAccessor http, AuthenticationStateProvider? auth = null)
{
    public const string PersonIdClaim = "person_id";

    public async Task<PersonId?> GetPersonIdAsync()
    {
        var user = http.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true && auth is not null)
        {
            user = (await auth.GetAuthenticationStateAsync()).User;
        }

        return Read(user);
    }

    public static PersonId? Read(ClaimsPrincipal? user) =>
        Guid.TryParse(user?.FindFirst(PersonIdClaim)?.Value, out var id) ? new PersonId(id) : null;
}
