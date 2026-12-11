using GameKnights.Membership.Application;
using GameKnights.Membership.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Membership;

/// <summary>
/// The public welcome page's text and links (FR-001e, T246; boards 23 and 23b): organisers save markdown and
/// links in Club settings; the page shows them, encoded so that nothing typed becomes HTML.
/// </summary>
public class WelcomeContentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly InMemoryPeople people = new();
    private readonly InMemoryMemberships club = new();

    private async Task<PersonId> OrganiserAsync()
    {
        var p = Person.CreateAccount("Alex", "alex@example.com", new SignInIdentity("test", "Alex"), Now).Value!;
        people.Add(p);
        Assert.True((await new SetUpTheClub(club, new FakeTimeProvider(Now)).SetUpAsync(p.Id, new ClubSettingsChange(), Ct)).IsSuccess);
        return p.Id;
    }

    [Fact]
    public async Task The_organiser_saves_the_text_and_links_and_a_later_change_keeps_them()
    {
        var alex = await OrganiserAsync();
        var change = new ChangeClubSettings(club, new FakeTimeProvider(Now));
        WelcomeLink[] links = [new("Ask to join on WhatsApp", "https://chat.whatsapp.com/abc"), new("Email us", "mailto:hello@example.com")];

        await change.ChangeAsync(new ClubSettingsChange(WelcomeMarkdown: "Hello\n\n## How to join\n\n1. Ask", WelcomeLinks: links), alex, Ct);
        var later = await change.ChangeAsync(new ClubSettingsChange(Venue: "The Hall"), alex, Ct);

        Assert.Equal("Hello\n\n## How to join\n\n1. Ask", later.Value!.WelcomeMarkdown);
        Assert.Equal(links, later.Value.WelcomeLinks);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,hi")]
    [InlineData("/relative")]
    [InlineData("")]
    public async Task A_link_that_is_not_a_web_or_mail_address_is_refused(string address)
    {
        var alex = await OrganiserAsync();

        var done = await new ChangeClubSettings(club, new FakeTimeProvider(Now))
            .ChangeAsync(new ClubSettingsChange(WelcomeLinks: [new WelcomeLink("Bad", address)]), alex, Ct);

        Assert.False(done.IsSuccess);
        Assert.Equal("welcome-invalid", done.Refusal!.Code);
    }

    [Fact]
    public async Task The_cost_and_map_link_are_saved_kept_by_a_later_change_and_cleared_when_empty()
    {
        var alex = await OrganiserAsync();
        var change = new ChangeClubSettings(club, new FakeTimeProvider(Now));

        await change.ChangeAsync(new ClubSettingsChange(Cost: " Free ", MapLink: "https://maps.example.com/hall"), alex, Ct);
        var later = await change.ChangeAsync(new ClubSettingsChange(Venue: "The Hall"), alex, Ct);
        Assert.Equal("Free", later.Value!.Cost);
        Assert.Equal("https://maps.example.com/hall", later.Value.MapLink);

        var cleared = await change.ChangeAsync(new ClubSettingsChange(Cost: "", MapLink: ""), alex, Ct);
        Assert.Equal("", cleared.Value!.Cost);
        Assert.Equal("", cleared.Value.MapLink);
    }

    [Theory]
    [InlineData("mailto:hello@example.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("maps.example.com")]
    public async Task A_map_link_that_is_not_a_web_address_is_refused(string address)
    {
        var alex = await OrganiserAsync();

        var done = await new ChangeClubSettings(club, new FakeTimeProvider(Now))
            .ChangeAsync(new ClubSettingsChange(MapLink: address), alex, Ct);

        Assert.False(done.IsSuccess);
        Assert.Equal("welcome-invalid", done.Refusal!.Code);
    }

    [Fact]
    public void The_cost_is_one_short_line()
    {
        Assert.NotNull(WelcomeContent.FactsProblem(new string('x', WelcomeContent.MaxCost + 1), null));
        Assert.NotNull(WelcomeContent.FactsProblem("Free\nor not", null));
        Assert.Null(WelcomeContent.FactsProblem("£3 on the door", "http://maps.example.com"));
    }

    [Fact]
    public void A_link_needs_a_label()
    {
        Assert.NotNull(WelcomeContent.Problem("", [new WelcomeLink(" ", "https://example.com")]));
        Assert.Null(WelcomeContent.Problem("", [new WelcomeLink("Site", "https://example.com")]));
    }

    [Fact]
    public void Html_typed_in_the_text_is_shown_as_typed()
    {
        var html = WelcomeMarkdown.ToHtml("<script>alert(1)</script> <img src=x onerror=alert(1)>");

        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("<img", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Fact]
    public void A_link_in_the_text_is_made_only_to_a_web_or_mail_address()
    {
        Assert.Equal("<p><a href=\"https://example.com/a?b=1&amp;c=2\">site</a></p>", WelcomeMarkdown.ToHtml("[site](https://example.com/a?b=1&c=2)"));
        Assert.Equal("<p>bad</p>", WelcomeMarkdown.ToHtml("[bad](javascript:alert)"));
        Assert.DoesNotContain("onmouseover", WelcomeMarkdown.ToHtml("[x](https://e.com\"onmouseover=\"alert(1))"), StringComparison.Ordinal);
    }

    [Fact]
    public void Lists_bold_and_italic_are_made()
    {
        var html = WelcomeMarkdown.ToHtml("Intro *here*\n\n1. **One** first\n2. Two\n\n- a\n- b");

        Assert.Equal("<p>Intro <em>here</em></p><ol><li><strong>One</strong> first</li><li>Two</li></ol><ul><li>a</li><li>b</li></ul>", html);
    }

    [Fact]
    public void The_text_splits_into_the_opening_line_and_a_card_per_heading()
    {
        var (intro, sections) = WelcomeMarkdown.Split(WelcomeContent.DefaultMarkdown);

        Assert.Contains("No account needed.", intro);
        Assert.Equal(["How to join", "How a night works"], sections.Select(s => s.Heading));
        Assert.StartsWith("<ol><li><strong>Find the link.</strong>", sections[0].Html);
    }

    [Fact]
    public void Links_are_stored_in_order_and_read_back()
    {
        WelcomeLink[] links = [new("A", "https://a.example"), new("B", "mailto:b@example.com")];

        Assert.Equal(links, WelcomeContent.Read(WelcomeContent.Store(links)));
        Assert.Empty(WelcomeContent.Read(""));
    }
}
