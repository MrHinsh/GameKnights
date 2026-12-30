using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Data;
using GameKnights.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.GameNights;

/// <summary>#55 WP1 (FR-004): every open night, whatever its date, for the upgrade; no closed or cancelled night.</summary>
public sealed class OpenNightsQueryTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<GameNightId> OpenAsync(int inDays)
    {
        using var scope = app.Services.CreateScope();
        var opened = await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(inDays), new TimeOnly(19, 0), null, $"Open {inDays}", null, null), app.Alex, Ct);
        Assert.True(opened.IsSuccess, opened.Refusal?.Message);
        return opened.Value!.Id;
    }

    [Fact]
    public async Task Every_open_night_whatever_its_date_and_no_closed_or_cancelled_night()
    {
        var past = await OpenAsync(70);
        var closed = await OpenAsync(71);
        var cancelled = await OpenAsync(72);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameNightsDbContext>();
            var p = await db.GameNights.SingleAsync(n => n.Id == past, Ct);
            db.Entry(p).Property(n => n.Date).CurrentValue = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-5);
            (await db.GameNights.SingleAsync(n => n.Id == closed, Ct)).Close();
            (await db.GameNights.SingleAsync(n => n.Id == cancelled, Ct)).Cancel();
            await db.SaveChangesAsync(Ct);
        }

        using var read = app.Services.CreateScope();
        var queries = read.ServiceProvider.GetRequiredService<IGameNightQueries>();
        var open = (await queries.GetOpenAsync(Ct)).Select(n => n.Id).ToList();

        Assert.Contains(past, open);
        Assert.Contains(app.Night, open);
        Assert.Contains(app.NextNight, open);
        Assert.DoesNotContain(closed, open);
        Assert.DoesNotContain(cancelled, open);
        var upcoming = await queries.GetUpcomingAsync(Ct);
        Assert.DoesNotContain(past, upcoming.Select(n => n.Id));

        // One night by itself is upcoming exactly when the list has it, and the current one is the list's first.
        foreach (var id in (GameNightId[])[past, closed, cancelled, app.Night, app.NextNight, GameNightId.New()])
        {
            Assert.Equal(upcoming.SingleOrDefault(n => n.Id == id), await queries.GetUpcomingNightAsync(id, Ct));
        }

        Assert.Equal(upcoming[0], await queries.GetCurrentAsync(Ct));
        Assert.Equal(app.Night, (await queries.GetAsync(app.Night, Ct))!.Id);
        // A night's own details are read without the night's people, so nothing of any night is loaded whole.
        Assert.Empty(read.ServiceProvider.GetRequiredService<GameNightsDbContext>().ChangeTracker.Entries());
    }

    [Fact]
    public async Task Of_two_nights_on_a_date_the_one_that_starts_first_comes_first()
    {
        using var scope = app.Services.CreateScope();
        var schedule = scope.ServiceProvider.GetRequiredService<IScheduleNights>();
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(75);
        foreach (var hour in (int[])[20, 13])
        {
            Assert.True((await schedule.CreateOneOffAsync(new OneOffNightRequest(day, new TimeOnly(hour, 0), null, $"At {hour}", null, null), app.Alex, Ct)).IsSuccess);
        }

        using var read = app.Services.CreateScope();
        var repo = read.ServiceProvider.GetRequiredService<GameKnights.GameNights.Application.IGameNightRepository>();
        Assert.Equal("At 13", (await repo.GetCurrentAsync(day, Ct))!.Name);
        Assert.Equal(["At 13", "At 20"], (await repo.GetOpenAsync(day, Ct)).Where(n => n.Date == day).Select(n => n.Name));
    }
}
