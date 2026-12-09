namespace GameKnights.SharedKernel;

/// <summary>
/// An API operation's outcome as its callers see it: a value, or the problem's code and message
/// (RFC 9457 problem details over HTTP).
/// </summary>
public sealed record ApiResult<T>(T? Value, string? Code = null, string? Message = null)
{
    public bool Ok => Code is null;

    public static ApiResult<T> Success(T value) => new(value);

    public static ApiResult<T> Fail(string code, string message) => new(default, code, message);

    /// <summary>A use case's refusal, as the API reports it.</summary>
    public static ApiResult<T> Fail(Refusal refusal) => new(default, refusal.Code, refusal.Message);
}
