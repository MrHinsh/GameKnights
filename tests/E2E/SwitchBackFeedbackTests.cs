using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Say why you switched back (#113, quickstart S8): switching to Sheet view from the Night page, its Host games part or
/// My picks asks "How can we make the app better?" first; switching to the Night page asks nothing. "Just switch"
/// records nothing; "Send and switch" stores one row, with where it was asked.
/// </summary>
[Collection(AppCollection.Name)]
public class SwitchBackFeedbackTests(RunningApp app)
{
    private const string Question = "How can we make the app better?";

    private async Task<(IPage Page, PersonId Dana)> SignInAsync(bool phone)
    {
        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/me");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        using var scope = app.Services.CreateScope();
        var dana = (await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetAccountsAsync(default)).Single(p => p.DisplayName == "Dana Player").Id;
        return (page, dana);
    }

    private async Task<IReadOnlyList<FeedbackDto>> FeedbackAsync()
    {
        using var scope = app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IFeedbackQueries>().ListAsync(null, null, default);
    }

    private async Task NightPageAgainAsync(PersonId dana)
    {
        using var scope = app.Services.CreateScope();
        Assert.True((await scope.ServiceProvider.GetRequiredService<IDemocracyViews>().SetAsync(dana, DemocracyView.NightPage, default)).IsSuccess);
    }

    private static async Task OpenQuestionAsync(IPage page)
    {
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        await page.Locator("[data-view-line]").GetByRole(AriaRole.Button, new() { Name = "Sheet view" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = Question })).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Just_switch_from_the_Night_page_records_nothing_and_opens_Sheet_view(bool phone)
    {
        var (page, dana) = await SignInAsync(phone);
        var before = (await FeedbackAsync()).Count;
        try
        {
            await page.GotoAsync(app.BaseUrl + app.NightPath);
            await OpenQuestionAsync(page);
            await page.GetByRole(AriaRole.Button, new() { Name = "Just switch" }).ClickAsync();

            await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
            Assert.Equal(before, (await FeedbackAsync()).Count);
        }
        finally
        {
            await NightPageAgainAsync(dana);
        }
    }

    [Fact]
    public async Task Send_and_switch_from_My_picks_stores_one_row_with_where_it_was_asked()
    {
        var (page, dana) = await SignInAsync(phone: false);
        var before = (await FeedbackAsync()).Count;
        try
        {
            await page.GotoAsync(app.BaseUrl + app.NightPath + "/picks/" + dana.Value);
            await OpenQuestionAsync(page);
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = Question });
            await dialog.GetByLabel(Question).FillAsync("The sheet shows everyone at once");
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Send and switch" }).ClickAsync();

            await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
            var all = await FeedbackAsync();
            Assert.Equal(before + 1, all.Count);
            var row = all.First(f => f.Answer == "The sheet shows everyone at once");
            Assert.Equal((Question, "Switching back to Sheet view from My picks", false, dana), (row.Question, row.AskedWhere, row.ContactOk, row.Person.Id));
        }
        finally
        {
            await NightPageAgainAsync(dana);
        }
    }

    [Fact]
    public async Task Send_and_switch_from_Host_games_keeps_a_contact_tick_with_where_it_was_asked()
    {
        var (page, dana) = await SignInAsync(phone: true);
        try
        {
            await page.GotoAsync(app.BaseUrl + app.NightPath + "?host=1");
            await OpenQuestionAsync(page);
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = Question });
            await dialog.GetByLabel("It's okay to contact me for more details on my comments.").CheckAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Send and switch" }).ClickAsync();

            await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
            Assert.Contains(await FeedbackAsync(), f => f.Person.Id == dana && f.ContactOk && f.Answer == ""
                && f.AskedWhere == "Switching back to Sheet view from Host games");
        }
        finally
        {
            await NightPageAgainAsync(dana);
        }
    }

    [Fact]
    public async Task Switching_to_the_Night_page_asks_nothing()
    {
        var (page, dana) = await SignInAsync(phone: false);
        try
        {
            await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=SheetView");
            await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
            await page.Locator("[data-view-line]").GetByRole(AriaRole.Link, new() { Name = "Night page" }).ClickAsync();

            await Assertions.Expect(page.Locator("[data-sheet]")).ToHaveCountAsync(0);
            Assert.Equal(0, await page.GetByRole(AriaRole.Dialog, new() { Name = Question }).CountAsync());
        }
        finally
        {
            await NightPageAgainAsync(dana);
        }
    }

    [Fact]
    public async Task A_visitor_is_asked_too_and_gives_their_name_before_sending()
    {
        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(true))).NewPageAsync();
        var before = (await FeedbackAsync()).Count;
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await OpenQuestionAsync(page);
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = Question });
        await dialog.GetByLabel(Question).FillAsync("Asked as a visitor");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Send and switch" }).ClickAsync();

        var join = page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" });
        await join.GetByLabel("Your name").FillAsync("Quinn Switchback");
        await join.GetByRole(AriaRole.Button, new() { Name = "I'm new" }).ClickAsync();

        await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
        var all = await FeedbackAsync();
        Assert.Equal(before + 1, all.Count);
        var row = all.Single(f => f.Answer == "Asked as a visitor");
        Assert.Equal(("Quinn Switchback", "Switching back to Sheet view from Night page"), (row.Person.DisplayName, row.AskedWhere));
    }

    [Fact]
    public async Task A_visitor_who_just_switches_gives_no_name_and_records_nothing()
    {
        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(false))).NewPageAsync();
        var before = (await FeedbackAsync()).Count;
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await OpenQuestionAsync(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Just switch" }).ClickAsync();

        await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
        Assert.Equal(0, await page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" }).CountAsync());
        Assert.Equal(before, (await FeedbackAsync()).Count);
    }
}