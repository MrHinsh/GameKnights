using System.Threading.RateLimiting;
using GameKnights.Api.Auth;
using GameKnights.Api.Screens;
using Microsoft.AspNetCore.RateLimiting;

namespace GameKnights.Api.Endpoints;

/// <summary>
/// The suggest limit (FR-101-4, research R-8): 20 calls a minute per club link and caller, the caller being the
/// signed-in account, else the person the attendee cookie remembers, else the IP address; then 429 as problem details
/// with the code <c>suggest-rate-limited</c>.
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
        var caller = CurrentMember.Read(context.User)?.Value.ToString()
            ?? (context.RequestServices.GetService<AttendeeCookie>()?.Read(context)?.PersonId is { } person ? $"attendee:{person}" : null)
            ?? $"ip:{context.Connection.RemoteIpAddress}";
        return $"{link}|{caller}";
    }
}
