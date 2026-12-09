using BoardGameClub.App.Screens;
using BoardGameClub.SharedKernel;

namespace BoardGameClub.App.Endpoints;

/// <summary>contracts/http-api.md: the organiser dashboard, the WhatsApp reminder and a member's email settings.</summary>
public static class DashboardEndpoints
{
    public sealed record ChannelBody(string Kind, bool On);

    public sealed record ThemeBody(string Theme);

    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").DisableAntiforgery();

        api.MapGet("/dashboard", async (DashboardScreen s, CancellationToken ct) => Http.From(await s.GetAsync(ct)));

        api.MapGet("/game-nights/{id:guid}/reminder/whatsapp", async (Guid id, DashboardScreen s, CancellationToken ct) =>
            Http.From(await s.ReminderTextAsync(new GameNightId(id), ct)));

        api.MapGet("/me/channels", async (ChannelsScreen s, CancellationToken ct) => Http.From(await s.GetAsync(ct)));

        api.MapPut("/me/channels", async (ChannelBody body, ChannelsScreen s, CancellationToken ct) =>
            Http.From(await s.SetAsync(body.Kind, body.On, ct)));

        api.MapGet("/club/look", async (ClubLookScreen s, CancellationToken ct) => Results.Ok(await s.GetAsync(ct)));

        api.MapPut("/club/theme", async (ThemeBody body, ClubLookScreen s, CancellationToken ct) =>
            Http.From(await s.SetThemeAsync(body.Theme, ct)));

        return app;
    }
}
