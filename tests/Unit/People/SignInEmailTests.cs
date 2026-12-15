using System.Security.Claims;
using System.Text.Json;
using GameKnights.People.Application;
using GameKnights.People.Contracts;
using GameKnights.People.Domain;
using GameKnights.People.SignIn.Auth0;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.People;

/// <summary>CA-C1, FR-027b (T256): an account is its provider and subject; no email, verified or not, joins a member's account.</summary>
public class SignInEmailTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 18, 0, 0, TimeSpan.Zero);

    private static (InMemoryPeople People, SignIn SignIn, Person Member) MemberSam()
    {
        var people = new InMemoryPeople();
        var sam = Person.CreateAccount("Sam", "sam@example.com", new SignInIdentity("auth0", "google-oauth2|sam"), Now).Value!;
        people.Add(sam);
        return (people, new SignIn(people, new FakeTimeProvider(Now)), sam);
    }

    [Fact]
    public async Task An_unverified_email_matching_a_member_does_not_join_their_account()
    {
        var (people, signIn, sam) = MemberSam();

        var result = await signIn.SignInAsync("auth0", "auth0|attacker", SignInEmail.Unverified("sam@example.com"), "Sam", TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.NotEqual(sam.Id, result.Value!.Id);
        Assert.DoesNotContain(new SignInIdentity("auth0", "auth0|attacker"), sam.Identities);
        Assert.Null(people.All.Single(p => p.Id == result.Value.Id).Email);
    }

    [Fact]
    public async Task A_verified_email_matching_a_member_never_joins_their_account()
    {
        // FR-027b (T256): an account is its provider and subject only; a matching email, verified or not, joins nothing.
        var (people, signIn, sam) = MemberSam();

        var result = await signIn.SignInAsync("auth0", "email|sam", SignInEmail.Verified("sam@example.com"), "Sam", TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.NotEqual(sam.Id, result.Value!.Id);
        Assert.DoesNotContain(new SignInIdentity("auth0", "email|sam"), sam.Identities);
        Assert.Single(sam.Identities);
        Assert.Equal(2, people.All.Count);
    }

    [Fact]
    public async Task Signing_in_again_with_the_same_provider_and_subject_is_the_same_account()
    {
        var (people, signIn, sam) = MemberSam();

        var result = await signIn.SignInAsync("auth0", "google-oauth2|sam", SignInEmail.Verified("changed@example.com"), "Sam", TestContext.Current.CancellationToken);

        Assert.Equal(sam.Id, result.Value!.Id);
        Assert.Single(people.All);
    }

    [Fact]
    public async Task An_unverified_account_keeps_no_email_so_a_later_verified_sign_in_never_joins_it()
    {
        var people = new InMemoryPeople();
        var signIn = new SignIn(people, new FakeTimeProvider(Now));
        var squatter = await signIn.SignInAsync("auth0", "auth0|squatter", SignInEmail.Unverified("pat@example.com"), "Pat", TestContext.Current.CancellationToken);

        var pat = await signIn.SignInAsync("auth0", "google-oauth2|pat", SignInEmail.Verified("pat@example.com"), "Pat", TestContext.Current.CancellationToken);

        Assert.NotEqual(squatter.Value!.Id, pat.Value!.Id);
        Assert.Equal("pat@example.com", people.All.Single(p => p.Id == pat.Value.Id).Email);
    }

    private static ClaimsPrincipal Token(params (string Type, string Value)[] claims) =>
        new(new ClaimsIdentity(claims.Select(c => new Claim(c.Type, c.Value))));

    [Fact]
    public void An_access_token_with_email_verified_true_gives_a_verified_email()
    {
        var email = Auth0Email.From(Token(("sub", "auth0|1"), ("email", "sam@example.com"), ("email_verified", "true")));

        Assert.Equal(SignInEmail.Verified("sam@example.com"), email);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    public void An_access_token_without_email_verified_true_gives_an_unverified_email(string? verified)
    {
        var claims = new List<(string, string)> { ("sub", "auth0|1"), ("email", "sam@example.com") };
        if (verified is not null)
        {
            claims.Add(("email_verified", verified));
        }

        var email = Auth0Email.From(Token([.. claims]));

        Assert.Equal(SignInEmail.Unverified("sam@example.com"), email);
    }

    [Fact]
    public void An_access_token_without_an_email_gives_none()
    {
        Assert.Null(Auth0Email.From(Token(("sub", "auth0|1"))));
    }

    [Theory]
    [InlineData("""{"email":"sam@example.com","email_verified":true}""", true)]
    [InlineData("""{"email":"sam@example.com","email_verified":false}""", false)]
    [InlineData("""{"email":"sam@example.com"}""", false)]
    public void Userinfo_gives_the_email_with_its_verified_flag(string json, bool verified)
    {
        using var doc = JsonDocument.Parse(json);

        Assert.Equal(SignInEmail.FromProvider("sam@example.com", verified), Auth0Email.From(doc.RootElement));
    }
}
