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
        options.SelectionModes, options.TableBuildingStrategies, s.MeetingDay, s.StartTime, MaxRanks: s.MaxRanks, TimeZone: s.TimeZone);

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
}
