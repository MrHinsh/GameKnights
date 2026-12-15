namespace GameKnights.SharedKernel;

/// <summary>
/// An API operation's outcome as its callers see it: a value, or the problem's code and message
/// (RFC 9457 problem details over HTTP).
/// </summary>
public sealed record ApiResult<T>(T? Value, string? Code = null, string? Message = null)
{
    public bool Ok => Code is null;

    /// <summary>The refusal's kind, when it came from a use case: it sets the HTTP status for codes the API does not list.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public RefusalKind? Kind { get; init; }

    public static ApiResult<T> Success(T value) => new(value);

    /// <summary>This refusal as another operation's result, keeping its code, message and kind.</summary>
    public ApiResult<TOther> As<TOther>() => new(default, Code, Message) { Kind = Kind };

    public static ApiResult<T> Fail(string code, string message) => new(default, code, message);

    /// <summary>A use case's refusal, as the API reports it.</summary>
    public static ApiResult<T> Fail(Refusal refusal) => new(default, refusal.Code, refusal.Message) { Kind = refusal.Kind };
}
