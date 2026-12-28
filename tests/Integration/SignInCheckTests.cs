using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.People.Data;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GameKnights.Tests.Integration;

/// <summary>The club with every query of People's kept, so a test can ask SQLite how it runs one.</summary>
public sealed class SignInCheckClub : ClubApp
{
    public CommandLog People { get; } = new();

    protected override void ConfigureServices(IServiceCollection services) =>
        services.ConfigureDbContext<PeopleDbContext>(o => o.AddInterceptors(People));
}

/// <summary>
/// #45: who is asking is checked on every signed-in request, so it costs two DB calls (three when the sign-in finds
/// nobody), never the whole list of accounts, and nothing at all for the site's own scripts and styles.
/// </summary>
public sealed partial class SignInCheckTests(SignInCheckClub app) : IClassFixture<SignInCheckClub>
{
    /// <summary>Answers without reading anything itself, so what its response counts is the check alone.</summary>
    private const string NothingRead = "/alive";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [GeneratedRegex(@"desc=""(\d+) commands""")]
    private static partial Regex Commands();

    private static int DbCalls(HttpResponseMessage answer) =>
        int.Parse(Commands().Match(string.Join(",", answer.Headers.GetValues("Server-Timing"))).Groups[1].Value, CultureInfo.InvariantCulture);

    /// <summary>A browser holding a club cookie issued earlier for this person and sign-in.</summary>
    private HttpClient WithCookie(Guid person, string? subject, params string[] roles)
    {
        List<Claim> claims = [new("person_id", person.ToString()), new(ClaimTypes.Name, "Someone"), .. roles.Select(r => new Claim(ClaimTypes.Role, r))];
        if (subject is not null)
        {
            claims.Add(new(SignInIdentityClaims.ProviderClaim, "development"));
            claims.Add(new(SignInIdentityClaims.SubjectClaim, subject));
        }

        var options = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IssuedUtc = DateTimeOffset.UtcNow, ExpiresUtc = DateTimeOffset.UtcNow.AddDays(1) },
            CookieAuthenticationDefaults.AuthenticationScheme);
        var client = app.Factory.CreateDefaultClient(new Uri("http://localhost"));
        client.DefaultRequestHeaders.Add("Cookie", "club=" + options.TicketDataFormat.Protect(ticket));
        return client;
    }

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string path) => client.GetAsync(new Uri(path, UriKind.Relative), Ct);

    /// <summary>The person this cookie now stands for and their roles, read from the cookie the check gives in its place; null when it is left as it was.</summary>
    private ClaimsPrincipal? Renewed(HttpResponseMessage answer)
    {
        var cookie = answer.Headers.TryGetValues("Set-Cookie", out var set) ? set.FirstOrDefault(c => c.StartsWith("club=", StringComparison.Ordinal)) : null;
        var value = cookie?.Split(';')[0]["club=".Length..];
        return string.IsNullOrEmpty(value) ? null : app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme).TicketDataFormat.Unprotect(value)!.Principal;
    }

    [Fact]
    public async Task Someone_signed_in_is_checked_with_two_DB_calls()
    {
        using var client = WithCookie(app.Accounts["Alex Organiser"].Value, "alex@example.test", "Member", "Organiser", "SystemAdmin");

        using var answer = await GetAsync(client, NothingRead);

        Assert.Equal(2, DbCalls(answer));
        Assert.False(answer.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task A_sign_in_that_finds_nobody_is_checked_by_the_persons_id_with_a_third()
    {
        using var client = WithCookie(app.Accounts["Alex Organiser"].Value, "nobody@example.test", "Member", "Organiser", "SystemAdmin");

        using var answer = await GetAsync(client, NothingRead);

        Assert.Equal(3, DbCalls(answer));
        Assert.False(answer.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task The_sites_own_script_asks_nothing_and_keeps_its_headers()
    {
        const string script = "/_content/Web/app.css";
        using var visitor = app.Client();
        using var signedIn = WithCookie(app.Accounts["Alex Organiser"].Value, "alex@example.test", "Member");

        using var expected = await GetAsync(visitor, script);
        using var answer = await GetAsync(signedIn, script);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal(0, DbCalls(answer));
        Assert.NotNull(answer.Headers.ETag);
        string[] changing = ["Date", "Server-Timing"];
        static IEnumerable<string> Lines(HttpResponseMessage m) => m.Headers.Concat(m.Content.Headers).Select(h => $"{h.Key}: {string.Join(",", h.Value)}").Order(StringComparer.Ordinal);
        Assert.Equal(Lines(expected).Where(l => !changing.Any(l.StartsWith)), Lines(answer).Where(l => !changing.Any(l.StartsWith)));
    }

    [Theory]
    [InlineData("/nights.js")]
    [InlineData("/_content/Web/nothing-here.css")]
    [InlineData("/api/me.js")]
    public async Task An_address_that_only_looks_like_a_file_is_still_checked(string path)
    {
        // The cookie says member; the club says organiser, so a check that ran gives the cookie back with it.
        using var client = WithCookie(app.Accounts["Alex Organiser"].Value, "alex@example.test", "Member");

        using var answer = await GetAsync(client, path);

        Assert.Contains("Organiser", Renewed(answer)!.FindAll(ClaimTypes.Role).Select(c => c.Value));
    }

    [Fact]
    public async Task A_role_given_or_taken_away_counts_on_the_next_request()
    {
        var alex = app.Accounts["Alex Organiser"];
        const string member = "Dana Player";
        using var client = await app.SignedInAsync(member);
        const string organisersOnly = "/api/audit";
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync());

        await ChangeAsync(RoleDto.Organiser);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync());

        await ChangeAsync(RoleDto.Member);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync());

        async Task<HttpStatusCode> StatusAsync()
        {
            using var answer = await GetAsync(client, organisersOnly);
            return answer.StatusCode;
        }

        async Task ChangeAsync(RoleDto role)
        {
            using var scope = app.Services.CreateScope();
            var changed = await scope.ServiceProvider.GetRequiredService<IChangeRole>().ChangeAsync(app.Accounts[member], role, alex, Ct);
            Assert.True(changed.IsSuccess, changed.Refusal?.Message);
        }
    }

    [Fact]
    public async Task A_cookie_for_a_name_merged_into_an_account_becomes_the_account()
    {
        var alex = app.Accounts["Alex Organiser"];
        PersonId name;
        using (var scope = app.Services.CreateScope())
        {
            name = (await scope.ServiceProvider.GetRequiredService<IAddNameOnlyMember>().AddAsync("Merged Name", null, SharedKernel.Events.Channel.OpenLink, Ct)).Value!.Id;
            var merged = await scope.ServiceProvider.GetRequiredService<IMergePeople>().MergeAsync(name, alex, alex, Ct);
            Assert.True(merged.IsSuccess, merged.Refusal?.Message);
        }

        using var client = WithCookie(name.Value, null, "Member");
        using var answer = await GetAsync(client, NothingRead);

        Assert.Equal(alex.Value.ToString(), Renewed(answer)!.FindFirstValue("person_id"));
    }

    [Fact]
    public async Task A_cookie_from_a_replaced_database_becomes_the_person_its_sign_in_belongs_to()
    {
        using var client = WithCookie(Guid.NewGuid(), "alex@example.test", "Member");

        using var answer = await GetAsync(client, NothingRead);

        Assert.Equal(app.Accounts["Alex Organiser"].Value.ToString(), Renewed(answer)!.FindFirstValue("person_id"));
    }

    [Fact]
    public async Task A_person_who_no_longer_exists_is_signed_out()
    {
        using var client = WithCookie(Guid.NewGuid(), "gone@example.test", "Member");

        using var answer = await GetAsync(client, NothingRead);

        Assert.Contains(answer.Headers.GetValues("Set-Cookie"), c => c.StartsWith("club=;", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_sign_in_is_found_through_its_index_and_reads_no_table_from_end_to_end()
    {
        using var scope = app.Services.CreateScope();
        app.People.Clear();
        app.People.Recording = true;
        var found = await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetBySignInAsync("development", "alex@example.test", Ct);
        app.People.Recording = false;

        Assert.Equal(app.Accounts["Alex Organiser"], found!.Id);
        var query = Assert.Single(app.People.Queries);
        var plan = await PlanAsync(scope.ServiceProvider.GetRequiredService<PeopleDbContext>(), query);
        Assert.Contains(plan, l => l.Contains("IX_people_SignInIdentity_Provider_Subject", StringComparison.Ordinal));
        // "SCAN s" over the one row the subquery found is not a table; a table's own name never follows SCAN.
        Assert.DoesNotContain(plan, l => l.StartsWith("SCAN p", StringComparison.Ordinal));
    }

    private static async Task<List<string>> PlanAsync(DbContext db, CommandLog.Query query)
    {
        await db.Database.OpenConnectionAsync(Ct);
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "EXPLAIN QUERY PLAN " + query.Sql;
        foreach (var (name, value) in query.Values)
        {
            var p = command.CreateParameter();
            (p.ParameterName, p.Value) = (name, value);
            command.Parameters.Add(p);
        }

        var lines = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(Ct);
        while (await reader.ReadAsync(Ct))
        {
            lines.Add(reader.GetString(3));
        }

        TestContext.Current.TestOutputHelper!.WriteLine(query.Sql + "\n" + string.Join("\n", lines));
        return lines;
    }
}
