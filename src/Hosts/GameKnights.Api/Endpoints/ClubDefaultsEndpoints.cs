using GameKnights.Api.Screens;
using GameKnights.Membership.Contracts;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md, Club defaults (FR-008, design board 11): the starting values for every new night; organisers only.</summary>
public static class ClubDefaultsEndpoints
{
    public static IEndpointRouteBuilder MapClubDefaultsEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api").WithTags("Organisers").DisableAntiforgery();
        g.MapGet("/club/defaults", async (ClubDefaultsScreen s, CancellationToken ct) => Http.From(await s.GetAsync(ct)));
        g.MapPut("/club/defaults", async (ClubDefaultsView body, ClubDefaultsScreen s, CancellationToken ct) => Http.From(await s.SaveAsync(body, ct)));
        return app;
    }
}
