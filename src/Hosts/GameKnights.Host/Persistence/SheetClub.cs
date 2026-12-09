using System.Security.Claims;
using System.Text.Json;
using GameKnights.Api.Auth;
using GameKnights.Api.Screens;
using GameKnights.Api.Client.Screens;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Workers.Dispatch;

namespace GameKnights.Host.Persistence;

/// <summary>
/// Seeds a development club from a club data file (contracts/club-import.md), such as
/// tests/assets/senario-democracy-01.json. It makes one dev account, the organiser, sets up the club and
/// then runs the club import as that organiser, so the seed and a real import take the same path:
/// everyone in the file becomes a name-only member, past nights are history and this week is open.
/// Aspire passes the file's path as Seed:SheetFile.
/// </summary>
public static class SheetClub
{
    /// <summary>The dev account that sets the club up and runs the import; not a name in the file, so the file's people stay name-only.</summary>
    public const string Organiser = "Dev Organiser";

    private static ClubImport.ClubFile Read(string file) =>
        File.Exists(file)
            ? JsonSerializer.Deserialize<ClubImport.ClubFile>(File.ReadAllText(file), ClubImport.FileJson)!
            : throw new FileNotFoundException($"Seed:Club is Sheet, but the club data file is missing: {file}", file);

    /// <summary>The games the file carries, for the recorded BGG stub.</summary>
    public static IReadOnlyList<GameReferenceData> RecordedGames(string? file) =>
        file is null || !File.Exists(file)
            ? []
            : [.. (Read(file).Games ?? []).Select(g => new GameReferenceData(
                g.BggId, g.Name, g.ImageUrl, g.MinPlayers, g.MaxPlayers, g.BestPlayers, g.PlayingTimeMinutes, g.Weight, g.BggRating))];

    public static async Task<SampleClub.Seeded?> SeedAsync(IServiceProvider services, string file, CancellationToken ct = default)
    {
        var data = Read(file);
        var club = data.Club ?? throw new InvalidOperationException($"{file} has no club.");

        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        if ((await sp.GetRequiredService<IMembershipQueries>().GetClubSettingsAsync(ct)).SetUpComplete)
        {
            return null;
        }

        const string email = "dev.organiser@example.test";
        var signedIn = await sp.GetRequiredService<ISignIn>().SignInAsync(DevelopmentSignIn.Provider, email, email, Organiser, ct);
        var organiser = signedIn.Value!.Id;
        sp.GetRequiredService<DevAccounts>().All.Add(organiser);
        await sp.GetRequiredService<ISetUpTheClub>().SetUpAsync(organiser, new ClubSettingsChange(
            Name: club.Name, Venue: club.Venue, MeetingDay: club.MeetingDay, StartTime: club.Start, ClosingTime: club.Close,
            TimeZone: club.TimeZone, Tables: club.Tables), ct);

        // The import acts as the signed-in organiser; the seed runs before any request, so sign them in here.
        sp.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext
        {
            RequestServices = sp,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(CurrentMember.PersonIdClaim, organiser.Value.ToString())], "Seed")),
        };

        // The app's dispatcher has not started yet, and this week's night needs its opening delivered
        // (Selection opens the phases) while the import waits for it: dispatch alongside the import.
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var dispatching = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                using var s = services.CreateScope();
                try
                {
                    await s.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(stop.Token);
                    await Task.Delay(200, stop.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }, CancellationToken.None);

        ApiResult<ImportSummaryView> result;
        try
        {
            result = await sp.GetRequiredService<ClubImport>().ImportAsync(data, dryRun: false, applyClubSettings: true, ct);
        }
        finally
        {
            await stop.CancelAsync();
            await dispatching;
        }

        if (!result.Ok)
        {
            throw new InvalidOperationException($"The club import of {file} failed: {result.Message}");
        }

        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(ct);
        var link = await sp.GetRequiredService<IClubLink>().GetTokenAsync(ct);
        var nameOnly = (await sp.GetRequiredService<IPeopleQueries>().GetNameOnlyMembersAsync(ct)).Select(p => p.Id).ToList();
        var night = result.Value!.CurrentNightId is { } id ? new GameNightId(id) : default;
        return new SampleClub.Seeded(night, link, organiser, organiser, [organiser], nameOnly);
    }
}
