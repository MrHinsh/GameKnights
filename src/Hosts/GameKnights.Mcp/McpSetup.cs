using GameKnights.Api.Client;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.AspNetCore.Authentication;
using ModelContextProtocol.Authentication;

namespace GameKnights.Mcp;

/// <summary>
/// The MCP server: the AI front end at /mcp (Streamable HTTP), for account holders only (docs/archive/design.md,
/// MCP for account holders). It serves every .Mcp project's tools, resources and prompts; tools reach the
/// app through GameKnights.Api.Client, as the screens do, carrying the caller's account to the API.
/// </summary>
public static class McpSetup
{
    public const string Path = "/mcp";

    /// <summary>Who may use /mcp: a person with an account, proven by an access token (never the club link).</summary>
    public const string Policy = "mcp-account-holders";

    /// <summary>
    /// The scheme /mcp authenticates with: it forwards to the bearer scheme the deployment signs in with
    /// (tokenScheme: Auth0's access tokens, or the development token locally) and challenges with the MCP
    /// scheme, which answers 401 with the protected resource metadata (MCP authorization spec).
    /// </summary>
    public const string Scheme = "mcp-token";

    /// <param name="tokenScheme">The bearer scheme that turns an access token into the club's claims.</param>
    /// <param name="authorizationServer">The OAuth authorization server clients get tokens from (the Auth0 tenant), if any.</param>
    public static IServiceCollection AddGameKnightsMcp(this IServiceCollection services, AuthenticationBuilder authentication, string tokenScheme, Uri? authorizationServer,
        Func<IServiceProvider, CancellationToken, Task<string>>? clubName = null)
    {
        ClubNameSource = clubName;
        authentication
            .AddPolicyScheme(Scheme, "MCP access token", o =>
            {
                o.ForwardAuthenticate = tokenScheme;
                o.ForwardChallenge = McpAuthenticationDefaults.AuthenticationScheme;
                o.ForwardForbid = McpAuthenticationDefaults.AuthenticationScheme;
            })
            .AddMcp(o => o.Events.OnResourceMetadataRequest = async context =>
            {
                var request = context.HttpContext.Request;
                context.ResourceMetadata = new ProtectedResourceMetadata
                {
                    Resource = $"{request.Scheme}://{request.Host}{request.PathBase}{Path}",
                    AuthorizationServers = authorizationServer is null ? [] : [authorizationServer.ToString()],
                    ScopesSupported = ["openid", "profile", "email", "offline_access"], // offline_access: ChatGPT asks for it to get refresh tokens
                    // Assistants show this name when they connect: the club's own, as its settings give it.
                    ResourceName = await ClubNameAsync(context.HttpContext),
                };
            });

        services.AddAuthorizationBuilder().AddPolicy(Policy, p => p
            .AddAuthenticationSchemes(Scheme)
            .RequireAuthenticatedUser()
            .RequireClaim(AccountClaim));

        var mcp = services.AddMcpServer(o => o.ServerInfo = new() { Name = "Game Knights", Version = GameKnights.SharedKernel.AppVersion.Current.Informational })
            // Stateless: each call is its own HTTP request, so the caller's token is checked on every call.
            .WithHttpTransport(o => o.Stateless = true);
        foreach (var assembly in McpAssemblies.All)
        {
            mcp.WithToolsFromAssembly(assembly).WithResourcesFromAssembly(assembly).WithPromptsFromAssembly(assembly);
        }

        services.AddScoped<ForwardAccessToken>();
        return services;
    }

    // Where the club's name comes from: given by the host, which reads the club's settings directly (not through
    // the API client, which needs a signed-in page and fails on a plain discovery request).
    private static Func<IServiceProvider, CancellationToken, Task<string>>? ClubNameSource;

    /// <summary>The club's name for assistants to show; "Game Knights club" only if the settings can't be read.</summary>
    private static async Task<string> ClubNameAsync(HttpContext http)
    {
        try
        {
            var name = ClubNameSource is null ? null : await ClubNameSource(http.RequestServices, http.RequestAborted);
            return string.IsNullOrWhiteSpace(name) ? "Game Knights club" : name;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Never fail the discovery document over a name: without it no assistant can sign in.
            // (Seen live: the API client reached for a Blazor sign-in state that a plain request doesn't have.)
            return "Game Knights club";
        }
    }

    /// <summary>The club's person id claim: only a person the club knows may use the MCP server.</summary>
    public const string AccountClaim = "person_id";

    public static IEndpointConventionBuilder MapGameKnightsMcp(this IEndpointRouteBuilder app) =>
        app.MapMcp(Path).RequireAuthorization(Policy).DisableAntiforgery();

    /// <summary>True when the request being served is an MCP call: its API calls carry the token's account.</summary>
    public static bool IsMcpRequest(HttpContext? http) => http?.Request.Path.StartsWithSegments(Path) == true;

    /// <summary>The API identity for the request: the MCP caller's account on /mcp, otherwise the screens' own.</summary>
    public static IApiIdentity IdentityFor<TScreens>(IServiceProvider services)
        where TScreens : IApiIdentity =>
        IsMcpRequest(services.GetRequiredService<IHttpContextAccessor>().HttpContext)
            ? services.GetRequiredService<ForwardAccessToken>()
            : services.GetRequiredService<TScreens>();
}
