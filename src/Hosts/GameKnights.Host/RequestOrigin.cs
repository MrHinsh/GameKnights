using GameKnights.SharedKernel.Events;

namespace GameKnights.Host;

/// <summary>
/// Where a change comes from (FR-031a, T263). The screens and the MCP server call the API over HTTP through the same
/// client; each says which it is in a header, and the API records it for the request. A call without the header is the
/// API called directly. Only a label for the audit trail: it grants nothing.
/// </summary>
public static class RequestOrigin
{
    public const string Header = "X-GameKnights-Origin";

    /// <summary>Marks the app's own API client: MCP when it serves an MCP request, a screen otherwise.</summary>
    public static HttpClient Mark(HttpClient client, IServiceProvider services)
    {
        var path = services.GetService<IHttpContextAccessor>()?.HttpContext?.Request.Path ?? PathString.Empty;
        client.DefaultRequestHeaders.Add(Header, (path.StartsWithSegments("/mcp") ? Origin.Mcp : Origin.Screen).ToString());
        return client;
    }

    public static IApplicationBuilder UseRequestOrigin(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                OriginContext.Current = context.Request.Headers[Header].ToString() switch
                {
                    nameof(Origin.Screen) => Origin.Screen,
                    nameof(Origin.Mcp) => Origin.Mcp,
                    _ => Origin.Api,
                };

                // An API request reads the same rows once.
                using var reads = context.RequestServices.GetRequiredService<GameKnights.SharedKernel.Data.RequestReads>().Begin();
                await next(context);
                return;
            }

            await next(context);
        });
}
