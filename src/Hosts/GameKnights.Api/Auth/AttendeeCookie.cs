using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Api.Screens;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.DataProtection;

namespace GameKnights.Api.Auth;

/// <summary>
/// The link is the key (docs/archive/design.md, Club link): a browser that arrives through the club link
/// gets a first-party cookie, protected with Data Protection, that remembers the link and, once they
/// give it, their name-only member id. It lets them back in from the home page for about a year,
/// renewed on each visit. It holds the link itself, so resetting the club link ends it: every use is
/// checked against the link's current version.
/// </summary>
public sealed class AttendeeCookie(IHttpContextAccessor http, IDataProtectionProvider protection) : IAttendeePassReader
{
    public const string Name = "club_link";
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(365);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private IDataProtector Protector => protection.CreateProtector("GameKnights.AttendeeCookie.v1");

    public AttendeePass? Read() => http.HttpContext is { } context ? Read(context) : null;

    public AttendeePass? Read(HttpContext context)
    {
        if (!context.Request.Cookies.TryGetValue(Name, out var value) || string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<AttendeePass>(Protector.Unprotect(value), Json);
        }
        catch (Exception e) when (e is System.Security.Cryptography.CryptographicException or JsonException or FormatException)
        {
            return null;
        }
    }

    public void Write(HttpContext context, AttendeePass pass) =>
        context.Response.Cookies.Append(Name, Protector.Protect(JsonSerializer.Serialize(pass, Json)), new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            Path = "/",
            MaxAge = Lifetime,
        });

    public static void Forget(HttpContext context) => context.Response.Cookies.Delete(Name, new CookieOptions { Path = "/" });
}

/// <summary>Sets, renews and clears the attendee cookie.</summary>
public static class AttendeeCookieEndpoints
{
    /// <summary>
    /// A browser opening a link page (/n/{link}) gets the cookie for that link, keeping the remembered
    /// name when it is the same link; a browser coming back to any page renews it (sliding).
    /// </summary>
    public static IApplicationBuilder UseAttendeeCookie(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        if (HttpMethods.IsGet(context.Request.Method) && !context.Request.Path.StartsWithSegments("/api")
            && !context.Request.Path.StartsWithSegments("/_framework") && !context.Request.Path.StartsWithSegments("/_content"))
        {
            var cookie = context.RequestServices.GetRequiredService<AttendeeCookie>();
            var held = cookie.Read(context);
            var segments = context.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
            if (segments is ["n", var link, ..] && link.Length > 0)
            {
                var screen = context.RequestServices.GetRequiredService<OpenLinkScreen>();
                if (await screen.IsUsableLinkAsync(link, context.RequestAborted))
                {
                    // The club has one link: a token of the current version is the same link, whatever its
                    // signature, so the remembered name stays unless the link was reset since.
                    var same = held is not null && (held.Link == link || await screen.IsUsableLinkAsync(held.Link, context.RequestAborted));
                    cookie.Write(context, new AttendeePass(link, same ? held!.PersonId : null, held?.Browser ?? Guid.NewGuid()));
                }
            }
            else if (held is not null && segments.Length == 0)
            {
                cookie.Write(context, held with { Browser = held.Browser ?? Guid.NewGuid() });
            }
        }

        await next(context);
    });

    public static IEndpointRouteBuilder MapAttendeeCookieEndpoints(this IEndpointRouteBuilder app)
    {
        // Remember who this browser is, after they typed or picked their name through the link.
        app.MapGet("/attend/remember", async (string link, Guid person, string? returnUrl, HttpContext context,
            AttendeeCookie cookie, OpenLinkScreen screen, IPeopleQueries people, CancellationToken ct) =>
        {
            if (await screen.IsUsableLinkAsync(link, ct) && await people.GetAsync(new PersonId(person), ct) is { Kind: PersonKindDto.NameOnly })
            {
                cookie.Write(context, new AttendeePass(link, person, cookie.Read(context)?.Browser ?? Guid.NewGuid()));
            }

            return Results.Redirect(ReturnUrls.LocalOrHome(returnUrl));
        });

        // "Not you? Forget me on this device."
        app.MapGet("/attend/forget", (string? returnUrl, HttpContext context) =>
        {
            AttendeeCookie.Forget(context);
            return Results.Redirect(ReturnUrls.LocalOrHome(returnUrl));
        });

        return app;
    }
}
