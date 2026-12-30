using System.Net;
using GameKnights.Api.Client.Screens;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Api.GameNights;

/// <summary>Whether a club link is current, and the viewer's own name through it: never anyone else's (FR-314-2).</summary>
public sealed class MyNameApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string MyName => $"/api/n/{Uri.EscapeDataString(app.ClubLink)}/my-name";

    [Fact]
    [Covers("GET", "/api/n/{link}/my-name")]
    public async Task My_own_name_comes_back_and_nobody_elses()
    {
        var (name, id) = app.NameOnly.First();
        var browser = await app.AttendeeAsAsync(id);

        Assert.Equal(new PersonView(id.Value, name, false), (await browser.Get($"{MyName}?you={id.Value}").Ok<MyNameView>()).Person);
        var dana = (await app.Member.Get($"{MyName}?you={app.Dana.Value}").Ok<MyNameView>()).Person;
        Assert.Equal((app.Dana.Value, true), (dana!.Id, dana.HasAccount));

        // The link is current for all of these, but they are asking about someone else, or about nobody.
        foreach (var (who, you) in new[] { (app.Anonymous, id), (browser, app.Dana), (app.Member, id) })
        {
            Assert.Null((await who.Get($"{MyName}?you={you.Value}").Ok<MyNameView>()).Person);
        }

        Assert.Null((await browser.Get(MyName).Ok<MyNameView>()).Person);
    }

    /// <summary>A name that went to an account gives the account, so the page can follow its person there.</summary>
    [Fact]
    [Covers("GET", "/api/n/{link}/my-name")]
    public async Task A_name_merged_into_an_account_gives_the_account()
    {
        var id = (await app.Anonymous.Post($"/api/n/{Uri.EscapeDataString(app.ClubLink)}/people", new { name = "Marlow Testperson" }).Ok<PersonView>()).Id;
        var browser = await app.AttendeeAsAsync(new PersonId(id));
        await app.Organiser.Post($"/api/people/{id}/merge", new { accountId = app.Ellis.Value }).Ok();

        Assert.Equal(app.Ellis.Value, (await browser.Get($"{MyName}?you={id}").Ok<MyNameView>()).Person?.Id);
    }

    [Fact]
    [Covers("GET", "/api/n/{link}/my-name")]
    public async Task A_link_that_is_not_current_is_refused() =>
        await app.Member.Get($"/api/n/not-the-link/my-name?you={app.Dana.Value}").Refused(HttpStatusCode.NotFound, "link-invalid");
}
