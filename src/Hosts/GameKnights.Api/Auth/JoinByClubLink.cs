using System.Security.Claims;
using GameKnights.Membership.Contracts;
using Microsoft.AspNetCore.StaticAssets;

namespace GameKnights.Api.Auth;

/// <summary>
/// Using the club link makes a person a member (docs/specs/rules.md): someone signed in who is not one yet joins on the
/// request that carries the link, so that request is already answered as a member's. The link is in the address of its pages
/// (/n/{link}) and of its API operations (/api/n/{link}, or ?link=), or remembered by a browser that used it before they
/// signed in. An old link joins nobody, and a member passes without a read.
/// </summary>
public static class JoinByClubLink
{
    /// <summary>After authentication, as it asks who is calling, and before authorization, as the answer may let them in.</summary>
    public static IApplicationBuilder UseJoinByClubLink(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        if (CurrentMember.Read(context.User) is { } me && !context.User.IsInRole(SignInEndpoints.MemberRole) && LinkOf(context) is { Length: > 0 } link)
        {
            var joined = await context.RequestServices.GetRequiredService<IClubLink>().JoinAsync(link, me, context.RequestAborted);
            if (joined.IsSuccess && context.User.Identity is ClaimsIdentity signedIn)
            {
                // Added to the sign-in as it is, so nothing else in it is lost; the cookie follows on the next request (RoleRefresh).
                signedIn.AddClaims(SignInEndpoints.RoleClaims(joined.Value));
            }
        }

        await next(context);
    });

    private static string? LinkOf(HttpContext context)
    {
        var request = context.Request;
        if (request.Path.StartsWithSegments("/api", out var operation))
        {
            return LinkIn(operation) ?? request.Query["link"].FirstOrDefault();
        }

        // Pages only: the site's own files, and what a page fetches for itself, are not someone opening anything.
        if (!HttpMethods.IsGet(request.Method) || request.Path.StartsWithSegments("/_framework") || request.Path.StartsWithSegments("/_content")
            || context.GetEndpoint()?.Metadata.GetMetadata<StaticAssetDescriptor>() is not null)
        {
            return null;
        }

        return LinkIn(request.Path) ?? context.RequestServices.GetRequiredService<AttendeeCookie>().Read(context)?.Link;
    }

    private static string? LinkIn(PathString path) =>
        path.StartsWithSegments("/n", out var rest) ? rest.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() : null;
}
