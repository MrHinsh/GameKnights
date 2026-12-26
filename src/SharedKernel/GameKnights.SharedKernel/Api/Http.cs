using Microsoft.AspNetCore.Http;

namespace GameKnights.SharedKernel.Api;

/// <summary>Turns API results into HTTP responses with RFC 9457 problem details; every capability's API uses it.</summary>
public static class Http
{
    public static IResult From<T>(ApiResult<T> result) =>
        result.Ok
            ? Results.Ok(result.Value)
            : Results.Problem(title: result.Message, statusCode: StatusFor(result.Code!, result.Kind), extensions: new Dictionary<string, object?> { ["code"] = result.Code });

    /// <summary>The listed codes' statuses first; otherwise the refusal's kind (409 Conflict, 404 NotFound, 403 Forbidden, 410 Gone); else 400.</summary>
    public static int StatusFor(string code, RefusalKind? kind = null) => StatusForCode(code) ?? kind switch
    {
        RefusalKind.Conflict => StatusCodes.Status409Conflict,
        RefusalKind.NotFound => StatusCodes.Status404NotFound,
        RefusalKind.Forbidden => StatusCodes.Status403Forbidden,
        RefusalKind.Gone => StatusCodes.Status410Gone,
        _ => StatusCodes.Status400BadRequest,
    };

    private static int? StatusForCode(string code) => code switch
    {
        "night-full" or "name-taken" or "already-registered" or "voting-closed" or "voting-not-open" or "host-call-closed"
            or "nomination-limit" or "already-nominated" or "organisers-last" or "organisers-minimum" or "system-admins-last" or "not-registered" or "tables-published" or "bgg-unavailable"
            or "registration-closed" or "phase-closed" or "phase-not-pending" or "night-not-open" or "backups-unavailable" => StatusCodes.Status409Conflict,
        // Nobody known yet: signing in, or giving a name through the club link, puts it right.
        "sign-in-or-name-required" => StatusCodes.Status401Unauthorized,
        "account-holder" or "not-yours" or "organisers-only" or "not-system-admin" or "members-only" or "open-link-closed" => StatusCodes.Status403Forbidden,
        "link-replaced" or "already-set-up" => StatusCodes.Status410Gone,
        "link-invalid" or "night-not-found" or "person-not-found" or "game-not-found" or "nomination-not-found" or "phase-not-found" or "not-a-member" or "series-not-found" or "no-import" or "backup-not-found" => StatusCodes.Status404NotFound,
        "import-failed" => StatusCodes.Status500InternalServerError,
        _ => null,
    };
}
