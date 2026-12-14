using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// A test site's testers' links and scenario people's BGG usernames, applied to a club that already has its people:
/// it only adds, so applying again changes nothing, a username someone set is kept, and an unknown name is skipped.
/// </summary>
public class TestSiteDataTests(SqliteApp app) : IClassFixture<SqliteApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<PersonId> AddAsync(string name)
    {
        using var scope = app.Factory.Services.CreateScope();
        var added = await scope.ServiceProvider.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, null, Channel.OpenLink, Ct);
        return added.Value!.Id;
    }

    private async Task<TestSiteDataApplied> ApplyAsync(string? accounts, string? usernames)
    {
        using var scope = app.Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IApplyTestSiteData>().ApplyAsync(accounts, usernames, "auth0", Ct);
    }

    private async Task<bool> HasUsernameAsync(PersonId person)
    {
        using var scope = app.Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IImportBggUsernames>().HasBggUsernameAsync(person, Ct);
    }

    [Fact]
    public async Task Applying_twice_changes_nothing_the_second_time()
    {
        var tag = Guid.NewGuid().ToString("N")[..6];
        var tester = await AddAsync($"Tess {tag}");
        var player = await AddAsync($"Pip {tag}");
        var accounts = $$"""{ "Tess {{tag}}": { "email": "tess.{{tag}}@example.test", "role": "member" } }""";
        var usernames = $$"""{ "Pip {{tag}}": "pip_{{tag}}" }""";

        var first = await ApplyAsync(accounts, usernames);
        var second = await ApplyAsync(accounts, usernames);

        Assert.Equal((1, 1), (first.Prelinked, first.BggUsernamesSet));
        Assert.Equal((0, 0), (second.Prelinked, second.BggUsernamesSet));
        Assert.Empty(second.Warnings);
        Assert.True(await HasUsernameAsync(player));
        Assert.False(await HasUsernameAsync(tester));
    }

    [Fact]
    public async Task A_username_already_set_is_kept()
    {
        var tag = Guid.NewGuid().ToString("N")[..6];
        var person = await AddAsync($"Kit {tag}");
        Assert.Equal(1, (await ApplyAsync(null, $$"""{ "Kit {{tag}}": "own_{{tag}}" }""")).BggUsernamesSet);

        var again = await ApplyAsync(null, $$"""{ "Kit {{tag}}": "other_{{tag}}" }""");

        Assert.Equal(0, again.BggUsernamesSet);
        Assert.Empty(again.Warnings);
        using var scope = app.Factory.Services.CreateScope();
        Assert.Equal($"own_{tag}", (await scope.ServiceProvider.GetRequiredService<GameKnights.People.Data.PeopleDbContext>().People.FindAsync([person], Ct))!.BggUsername);
    }

    [Fact]
    public async Task An_unknown_scenario_name_is_skipped_with_a_warning()
    {
        var tag = Guid.NewGuid().ToString("N")[..6];

        var applied = await ApplyAsync(
            $$"""{ "Nobody {{tag}}": { "email": "nobody.{{tag}}@example.test" } }""",
            $$"""{ "Ghost {{tag}}": "ghost_{{tag}}" }""");

        Assert.Equal((0, 0), (applied.Prelinked, applied.BggUsernamesSet));
        Assert.Equal(2, applied.Warnings.Count);
        Assert.Contains(applied.Warnings, w => w.Contains($"Nobody {tag}", StringComparison.Ordinal));
        Assert.Contains(applied.Warnings, w => w.Contains($"Ghost {tag}", StringComparison.Ordinal));
        Assert.DoesNotContain(applied.Warnings, w => w.Contains("@example.test", StringComparison.Ordinal) || w.Contains("ghost_", StringComparison.Ordinal));
    }
}
