namespace GameKnights.Api.Client;

/// <summary>
/// Puts the caller's identity on each API request. Each front end supplies its own: the screens forward
/// the signed-in member; anonymous callers (the open link) add nothing.
/// </summary>
public interface IApiIdentity
{
    Task ApplyAsync(HttpRequestMessage request, CancellationToken ct);
}

/// <summary>No identity: the request goes as an anonymous caller.</summary>
public sealed class AnonymousApiIdentity : IApiIdentity
{
    public Task ApplyAsync(HttpRequestMessage request, CancellationToken ct) => Task.CompletedTask;
}
