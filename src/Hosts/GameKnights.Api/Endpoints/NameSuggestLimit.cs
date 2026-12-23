using System.Threading.RateLimiting;
using GameKnights.Api.Auth;
using GameKnights.GameNights.Contracts;
using GameKnights.Api.Screens;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;

namespace GameKnights.Api.Endpoints;

/// <summary>
/// The suggest limit (FR-101-4, research R-8): 20 calls a minute per club link and caller, the caller being the
/// signed-in account, else the browser a screen's call was sealed for (<see cref="ForwardedCaller"/>), else the person
/// or browser the attendee cookie remembers, else the IP address; then 429 as problem details with the code
/// <c>suggest-rate-limited</c>.
/// </summary>
public static class NameSuggestLimit
{
    public const string Policy = "name-suggest";
    public const int PerMinute = 20;

    public static IServiceCollection AddNameSuggestLimit(this IServiceCollection services) =>
        services.AddRateLimiter(o =>
        {
            o.AddPolicy(Policy, context => RateLimitPartition.GetFixedWindowLimiter(
                PartitionOf(context),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = PerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            o.OnRejected = async (rejected, ct) =>
            {
                var response = rejected.HttpContext.Response;
                response.StatusCode = StatusCodes.Status429TooManyRequests;
                if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
                {
                    response.Headers.RetryAfter = ((int)Math.Ceiling(retry.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }

                await Results.Problem(
                    title: "Too many tries. Wait a minute, then type your name again.",
                    statusCode: StatusCodes.Status429TooManyRequests,
                    extensions: new Dictionary<string, object?> { ["code"] = NameSuggestScreen.RateLimitedCode }).ExecuteAsync(rejected.HttpContext);
            };
        });

    private static string PartitionOf(HttpContext context)
    {
        var link = context.Request.RouteValues["link"]?.ToString() ?? "";
        var pass = context.RequestServices.GetService<AttendeeCookie>()?.Read(context);
        var caller = CurrentMember.Read(context.User)?.Value.ToString()
            // A screen's call: the browser the web host sealed for it, never the web host itself.
            ?? Forwarded(context)
            ?? (pass?.PersonId is { } person ? $"attendee:{person}" : null)
            ?? (pass?.Browser is { } browser ? $"browser:{browser}" : null)
            ?? $"ip:{context.Connection.RemoteIpAddress}";
        return $"{link}|{caller}";
    }

    /// <summary>The forwarded browser, only when it opens with the app's own keys; anything else is ignored.</summary>
    private static string? Forwarded(HttpContext context)
    {
        var sealedKey = context.Request.Headers[ForwardedCaller.Header].ToString();
        if (string.IsNullOrEmpty(sealedKey) || context.RequestServices.GetService<IDataProtectionProvider>() is not { } protection)
        {
            return null;
        }

        try
        {
            return "forwarded:" + protection.CreateProtector(ForwardedCaller.Purpose).ToTimeLimitedDataProtector().Unprotect(sealedKey);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }
}
