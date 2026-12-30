using System.Net;
using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Workers.Dispatch;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.Club;

/// <summary>
/// #117 (SC-002, SC-004; FR-001, FR-003, FR-004, FR-006, FR-007): a club default saved through Club defaults lands in
/// the module that owns it (Seating, Selection, GameNights) and in Membership's copy; a night opens with the owner's
/// values; a refused save writes nothing anywhere; the club defaults, the night answers and the export look as they
/// did when Membership held every value.
/// </summary>
public sealed class ClubDefaultsOwnersTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private const string Schedule = "HostCall=Tue 09:00/Wed 00:00;Voting=/Thu 00:00/720,300,60";

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private Task<(ClubTableBuildingDefaults Seating, string Mode, string Schedule, ClubSettingsDto Membership)> StoredAsync() => UseAsync(async sp => (
        await sp.GetRequiredService<ISeatingQueries>().GetClubTableBuildingDefaultsAsync(Ct),
        await sp.GetRequiredService<ISelectionQueries>().GetClubSelectionModeAsync(Ct),
        await sp.GetRequiredService<IGameNightQueries>().GetClubPhaseScheduleAsync(Ct),
        await sp.GetRequiredService<IMembershipQueries>().GetClubSettingsAsync(Ct)));

    /// <summary>The view as Club defaults built it when Membership held every value (before #117).</summary>
    private static ClubDefaultsView AsBefore(ClubSettingsDto s, ClubDefaultsView options) => new(
        s.Name, s.Venue, s.ClosingTime, s.Tables, s.Capacity, s.PhaseSchedule, s.SelectionMode, s.TableBuilding, s.Borda, s.NewcomerNights,
        options.SelectionModes, options.TableBuildingStrategies, s.MeetingDay, s.StartTime, MaxRanks: s.MaxRanks, TimeZone: s.TimeZone,
        NightPresentation: s.NightPresentation, OfferNightPresentationChoice: s.OfferNightPresentationChoice);

    private static string Text<T>(T value) => JsonSerializer.Serialize(value, GameKnights.Tests.Api.Api.Json);

    [Fact]
    [Covers("GET", "/api/club/defaults")]
    [Covers("PUT", "/api/club/defaults")]
    [Covers("POST", "/api/game-nights")]
    public async Task A_saved_default_lands_in_its_owner_and_a_new_night_opens_with_it()
    {
        var defaults = await app.Organiser.Get("/api/club/defaults").Ok<ClubDefaultsView>();
        var saved = await app.Organiser.Put("/api/club/defaults", defaults with
        {
            TableBuilding = "Borda", Points = new BordaWeights(4, 2, 1, 0.5m), PhaseSchedule = Schedule, NewcomerNights = 2,
        }).Ok<ClubDefaultsView>();

        // Each owner holds its value, and Membership's copy is still written (FR-001, FR-002).
        var stored = await StoredAsync();
        Assert.Equal(new ClubTableBuildingDefaults("Borda", new PointsPerRank(4, 2, 1, 0.5m), 2), stored.Seating);
        Assert.Equal(defaults.SelectionMode, stored.Mode);
        Assert.Equal(Schedule, stored.Schedule);
        Assert.Equal(("Borda", new BordaWeights(4, 2, 1, 0.5m), 2, Schedule, stored.Mode),
            (stored.Membership.TableBuilding, stored.Membership.Borda, stored.Membership.NewcomerNights, stored.Membership.PhaseSchedule, stored.Membership.SelectionMode));

        // The answer and a later GET are exactly what Membership alone gave (SC-004).
        var read = await app.Organiser.Get("/api/club/defaults").Ok<ClubDefaultsView>();
        Assert.Equal(Text(AsBefore(stored.Membership, read)), Text(read));
        Assert.Equal(Text(read), Text(saved));

        // A night opened now answers with the club's mode and strategy, as before (FR-007), and Seating fixes its own.
        var night = await app.Organiser.Post("/api/game-nights", new OneOffNightRequest(
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30), new TimeOnly(19, 0), null, "Owners", null, null)).Ok<GameNightDto>();
        Assert.Equal((stored.Mode, "Borda"), (night.SelectionMode, night.TableBuilding));
        await app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        await AssertNightAsync(night.Id);

        // A later change to the defaults reaches only nights opened after it.
        await app.Organiser.Put("/api/club/defaults", read with { TableBuilding = "ByHand", Points = new BordaWeights(3, 2, 1, 0.5m) }).Ok<ClubDefaultsView>();
        await AssertNightAsync(night.Id);
        var later = await app.Organiser.Post("/api/game-nights", new OneOffNightRequest(
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(31), new TimeOnly(19, 0), null, "Owners later", null, null)).Ok<GameNightDto>();
        Assert.Equal("ByHand", later.TableBuilding);
        Assert.Equal(new PointsPerRank(3, 2, 1, 0.5m), await UseAsync(sp => sp.GetRequiredService<ISeatingQueries>().GetNightOpeningPointsAsync(later.Id, Ct)));
    }

    private async Task AssertNightAsync(GameNightId night) => await UseAsync(async sp =>
    {
        var seating = sp.GetRequiredService<ISeatingQueries>();
        Assert.Equal("Borda", await seating.GetNightTableBuildingAsync(night, Ct));
        Assert.Equal(new PointsPerRank(4, 2, 1, 0.5m), await seating.GetNightOpeningPointsAsync(night, Ct));
        // Selection's snapshot holds no points for a new night (FR-003); GameNights stores no strategy it wasn't given (FR-006).
        Assert.Null((await sp.GetRequiredService<ISelectionQueries>().GetNightSettingsAsync(night, Ct)).BordaFirst);
        Assert.Null((await sp.GetRequiredService<IGameNightQueries>().GetAsync(night, Ct))!.TableBuilding);
        return 0;
    });

    [Fact]
    [Covers("PUT", "/api/club/defaults")]
    public async Task A_refused_save_writes_nothing_anywhere()
    {
        var defaults = await app.Organiser.Get("/api/club/defaults").Ok<ClubDefaultsView>();
        var before = await StoredAsync();

        await app.Organiser.Put("/api/club/defaults", defaults with { TableBuilding = "Borda", Points = new BordaWeights(-1, 2, 1, 0.5m) })
            .Refused(HttpStatusCode.BadRequest, "points-invalid");
        await app.Organiser.Put("/api/club/defaults", defaults with { TableBuilding = "Borda", NewcomerNights = 99 })
            .Refused(HttpStatusCode.BadRequest, "settings-out-of-range");
        await app.Organiser.Put("/api/club/defaults", defaults with { TableBuilding = "Borda", PhaseSchedule = "Voting=/Thu 00:00/60,60" })
            .Refused(HttpStatusCode.BadRequest, "reminders-invalid");
        // The schedule names only the phases the club's selection mode declares.
        await app.Organiser.Put("/api/club/defaults", defaults with { TableBuilding = "Borda", PhaseSchedule = "NoSuchPhase=Tue 09:00/" })
            .Refused(HttpStatusCode.NotFound, "phase-not-found");
        await app.Organiser.Put("/api/club/defaults", defaults with { TableBuilding = "Coin toss" })
            .Refused(HttpStatusCode.BadRequest, "strategy-unavailable");
        // A value only Membership checks is still checked before the owners are written.
        await app.Organiser.Put("/api/club/defaults", defaults with { TableBuilding = "Borda", PhaseSchedule = Schedule, TimeZone = "Middle/Earth" })
            .Refused(HttpStatusCode.BadRequest, "time-zone");
        await app.Member.Put("/api/club/defaults", defaults with { TableBuilding = "Borda" }).Forbidden("organisers-only");

        var after = await StoredAsync();
        Assert.Equal(before.Seating, after.Seating);
        Assert.Equal((before.Mode, before.Schedule), (after.Mode, after.Schedule));
        Assert.Equal(Text(before.Membership), Text(after.Membership));
    }

    [Fact]
    [Covers("GET", "/api/admin/export/club.json")]
    public async Task The_export_writes_the_owners_values_where_Membership_did()
    {
        var defaults = await app.Organiser.Get("/api/club/defaults").Ok<ClubDefaultsView>();
        await app.Organiser.Put("/api/club/defaults", defaults with { Points = new BordaWeights(5, 3, 1.5m, 0.25m) }).Ok<ClubDefaultsView>();
        var stored = await StoredAsync();

        using var response = await app.SystemAdmin.Get("/api/admin/export/club.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var file = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var club = Property(file.RootElement, "club");
        Assert.Equal(stored.Membership.SelectionMode, Property(club, "selectionMode").GetString());
        var borda = Property(club, "borda");
        Assert.Equal([5m, 3m, 1.5m, 0.25m], new[] { "first", "second", "third", "ok" }.Select(p => Property(borda, p).GetDecimal()));

        static JsonElement Property(JsonElement e, string name) =>
            e.EnumerateObject().First(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
    }

    /// <summary>The Club settings screen's client (and the MCP tools' one), signed in as the organiser.</summary>
    private GameKnights.Api.Client.HttpClubApi ScreenClient() =>
        new(app.Organiser, new GameKnights.Api.Client.AnonymousApiIdentity(), app.Services.GetRequiredService<GameKnights.SharedKernel.LiveUpdates.ILiveUpdates>());

    [Fact]
    [Covers("PUT", "/api/club/defaults")]
    public async Task The_screen_and_set_club_defaults_save_to_the_owners_and_refuse_without_writing()
    {
        var screen = ScreenClient();
        var defaults = (await screen.GetClubDefaultsAsync(Ct)).Value!;

        // The Club settings screen saves through the client.
        var saved = await screen.SaveClubDefaultsAsync(defaults with { TableBuilding = "Stv", Points = new BordaWeights(7, 3, 2, 1), PhaseSchedule = Schedule, NewcomerNights = 1 }, Ct);
        Assert.True(saved.Ok, saved.Message);
        var stored = await StoredAsync();
        Assert.Equal(new ClubTableBuildingDefaults("Stv", new PointsPerRank(7, 3, 2, 1), 1), stored.Seating);
        Assert.Equal(Schedule, stored.Schedule);
        Assert.Equal(Text(AsBefore(stored.Membership, saved.Value!)), Text(saved.Value));

        // set_club_defaults saves the same way and answers what get_club_defaults reads.
        var tool = await GameKnights.Membership.Mcp.ClubDefaultsTools.SetClubDefaults(screen, saved.Value! with { TableBuilding = "Borda", Points = new BordaWeights(5, 2, 1, 0.5m), NewcomerNights = 2 }, Ct);
        stored = await StoredAsync();
        Assert.Equal(new ClubTableBuildingDefaults("Borda", new PointsPerRank(5, 2, 1, 0.5m), 2), stored.Seating);
        Assert.Equal(Text(tool), Text(await GameKnights.Membership.Mcp.ClubDefaultsTools.GetClubDefaults(screen, Ct)));
        Assert.Equal(Text(AsBefore(stored.Membership, tool)), Text(tool));

        // Refused through either, nothing is written anywhere.
        var refused = await screen.SaveClubDefaultsAsync(tool with { TableBuilding = "Stv", NewcomerNights = 99 }, Ct);
        Assert.Equal("settings-out-of-range", refused.Code);
        await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() =>
            GameKnights.Membership.Mcp.ClubDefaultsTools.SetClubDefaults(screen, tool with { TableBuilding = "Stv", TimeZone = "Middle/Earth" }, Ct));
        var unknownPhase = await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() =>
            GameKnights.Membership.Mcp.ClubDefaultsTools.SetClubDefaults(screen, tool with { TableBuilding = "Stv", PhaseSchedule = Schedule + ";NoSuchPhase=Tue 09:00/" }, Ct));
        Assert.Contains("NoSuchPhase", unknownPhase.Message, StringComparison.Ordinal);
        // Its owner refuses it too, whoever asks.
        var owner = await UseAsync(sp => sp.GetRequiredService<ISetClubPhaseSchedule>().SetAsync("NoSuchPhase=Tue 09:00/", app.Alex, Ct));
        Assert.Equal("phase-not-found", owner.Refusal?.Code);
        var after = await StoredAsync();
        Assert.Equal((stored.Seating, stored.Mode, stored.Schedule), (after.Seating, after.Mode, after.Schedule));
        Assert.Equal(Text(stored.Membership), Text(after.Membership));
    }

    [Fact]
    [Covers("POST", "/api/game-nights")]
    [Covers("POST", "/api/game-nights/{id:guid}/cancel")]
    [Covers("POST", "/api/game-nights/{id:guid}/move")]
    [Covers("PUT", "/api/game-nights/{id:guid}/settings")]
    public async Task All_four_night_answers_show_the_nights_mode_and_strategy_as_before()
    {
        var defaults = await app.Organiser.Get("/api/club/defaults").Ok<ClubDefaultsView>();
        await app.Organiser.Put("/api/club/defaults", defaults with { TableBuilding = "Stv" }).Ok<ClubDefaultsView>();
        var mode = defaults.SelectionMode;
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(40);

        var club = await app.Organiser.Post("/api/game-nights", new OneOffNightRequest(day, new TimeOnly(19, 0), null, "Answers", null, null)).Ok<GameNightDto>();
        var own = await app.Organiser.Post("/api/game-nights", new OneOffNightRequest(day.AddDays(1), new TimeOnly(19, 0), null, "Answers own", null, null, TableBuilding: "Borda")).Ok<GameNightDto>();
        await app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        // A later club change does not reach either night's answers.
        await app.Organiser.Put("/api/club/defaults", defaults with { TableBuilding = "ByHand" }).Ok<ClubDefaultsView>();

        foreach (var (night, strategy) in new[] { (club, "Stv"), (own, "Borda") })
        {
            Assert.Equal((mode, strategy), (night.SelectionMode, night.TableBuilding));
            var changed = await app.Organiser.Put($"/api/game-nights/{night.Id.Value}/settings", new NightChange(Venue: "Elsewhere")).Ok<GameNightDto>();
            Assert.Equal((mode, strategy), (changed.SelectionMode, changed.TableBuilding));
            var moved = await app.Organiser.Post($"/api/game-nights/{night.Id.Value}/move", new { date = day.AddDays(7) }).Ok<GameNightDto>();
            Assert.Equal((mode, strategy), (moved.SelectionMode, moved.TableBuilding));
            var cancelled = await app.Organiser.Post($"/api/game-nights/{night.Id.Value}/cancel").Ok<GameNightDto>();
            Assert.Equal((mode, strategy), (cancelled.SelectionMode, cancelled.TableBuilding));
        }
    }
}