using System.Security.Claims;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Auth;

/// <summary>The signed-in member, if any, from the request's auth cookie. Every caller reaches the API over HTTP.</summary>
public sealed class CurrentMember(IHttpContextAccessor http) : ICurrentMember
{
    public const string PersonIdClaim = "person_id";

    public Task<PersonId?> GetPersonIdAsync() => Task.FromResult(Read(http.HttpContext?.User));

    public static PersonId? Read(ClaimsPrincipal? user) =>
        Guid.TryParse(user?.FindFirst(PersonIdClaim)?.Value, out var id) ? new PersonId(id) : null;
}
