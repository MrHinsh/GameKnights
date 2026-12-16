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
        Assert.DoesNotContain(past, (await queries.GetUpcomingAsync(Ct)).Select(n => n.Id));
    }
}
