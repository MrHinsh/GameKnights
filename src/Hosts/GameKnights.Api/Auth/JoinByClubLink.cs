using System.Security.Claims;
using GameKnights.Membership.Contracts;
using Microsoft.AspNetCore.Components.Endpoints;

namespace GameKnights.Api.Auth;

/// <summary>
/// Using the club link makes a person a member (docs/specs/rules.md): someone signed in who is not one yet joins on the
/// request that carries the link, so that request is already answered as a member's. The link is in the address of its pages
/// (/n/{link}) and of its API operations (/api/n/{link}, or ?link=), or remembered by a browser that used it before they
/// signed in. An old link joins nobody, and a member passes without a read. While a backup is restored nothing can be saved:
/// they are answered as they are, and join on the next request that carries the link once it is done.
/// </summary>
public static class JoinByClubLink
{
    /// <summary>After authentication, as it asks who is calling, and before authorization, as the answer may let them in.</summary>
    /// <param name="app">The app's pipeline.</param>
    /// <param name="savesPaused">Whether saving is paused just now (a restore).</param>
    public static IApplicationBuilder UseJoinByClubLink(this IApplicationBuilder app, Func<bool> savesPaused) => app.Use(async (context, next) =>
    {
        if (CurrentMember.Read(context.User) is not { } me || context.User.IsInRole(SignInEndpoints.MemberRole))
        {
            await next(context);
            return;
        }

        if (savesPaused())
        {
            // "Sign in instead" (/join/{link}) only joins them, so it opens the link's page, which joins them once saving is back.
            if (LinkIn(context.Request.Path, "/join") is { } joining)
            {
                context.Response.Redirect("/n/" + Uri.EscapeDataString(joining));
                return;
            }
        }
        else if (LinkOf(context) is { Length: > 0 } link)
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

        // Pages only: the site's own files, and a page's live connection, are not someone opening anything.
        if (!HttpMethods.IsGet(request.Method) || context.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>() is null)
        {
            return null;
        }

        return LinkIn(request.Path) ?? context.RequestServices.GetRequiredService<AttendeeCookie>().Read(context)?.Link;
    }

    /// <summary>The club link in the address of one of its pages or API operations (/n/{link}, and what is under it).</summary>
    internal static string? LinkIn(PathString path, string page = "/n") =>
        path.StartsWithSegments(page, out var rest) ? rest.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() : null;
}
