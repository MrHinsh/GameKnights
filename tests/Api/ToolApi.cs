using GameKnights.Api.Client;

namespace GameKnights.Tests.Api;

/// <summary>The API client as an assistant's tools use it, over a test client that is already signed in.</summary>
internal static class ToolApi
{
    public static IClubApi For(HttpClient client) => new HttpClubApi(client, new SignedInAlready(), null!);

    private sealed class SignedInAlready : IApiIdentity
    {
        public Task ApplyAsync(HttpRequestMessage request, CancellationToken ct) => Task.CompletedTask;
    }
}