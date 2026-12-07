namespace BoardGameClub.SharedKernel;

/// <summary>Why a use case refused a request, in words an organiser can explain.</summary>
public enum RefusalKind
{
    NotFound,
    Conflict,
    Forbidden,
    Gone,
    Invalid,
}

public sealed record Refusal(RefusalKind Kind, string Code, string Message);

/// <summary>The outcome of a use case: success with a value, or a refusal.</summary>
public sealed class Result<T>
{
    private Result(T? value, Refusal? refusal)
    {
        Value = value;
        Refusal = refusal;
    }

    public T? Value { get; }
    public Refusal? Refusal { get; }
    public bool IsSuccess => Refusal is null;

    public static Result<T> Ok(T value) => new(value, null);
    public static Result<T> Refused(RefusalKind kind, string code, string message) => new(default, new Refusal(kind, code, message));
    public static implicit operator Result<T>(Refusal refusal) => new(default, refusal);
}

public static class Refuse
{
    public static Refusal Conflict(string code, string message) => new(RefusalKind.Conflict, code, message);
    public static Refusal Forbidden(string code, string message) => new(RefusalKind.Forbidden, code, message);
    public static Refusal NotFound(string code, string message) => new(RefusalKind.NotFound, code, message);
    public static Refusal Gone(string code, string message) => new(RefusalKind.Gone, code, message);
    public static Refusal Invalid(string code, string message) => new(RefusalKind.Invalid, code, message);
}
