using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Say why you switched back (#113): switching to Sheet view from the Night page, its Host games part or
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

    private async Task<IReadOnlyList<AppFeedbackDto>> FeedbackAsync()
    {
        using var scope = app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IAppFeedbackQueries>().ListAsync(null, null, default);
    }

    private async Task NightPageAgainAsync(PersonId dana)
    {
        using var scope = app.Services.CreateScope();
        Assert.True((await scope.ServiceProvider.GetRequiredService<INightPresentations>().SetAsync(dana, NightPresentation.Guided, default)).IsSuccess);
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
            Assert.Equal((Question, AppFeedbackMoments.Ranking, false, dana), (row.Question, row.Moment, row.MayContact, row.Person.Id));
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
            Assert.Contains(await FeedbackAsync(), f => f.Person.Id == dana && f.MayContact && f.Answer == ""
                && f.Moment == AppFeedbackMoments.Nominating);
        }
        finally
        {
            await NightPageAgainAsync(dana);
        }
    }

    /// <summary>User Story 3, scenario 3: text and the contact tick sent together are kept together, in one row.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Text_and_the_contact_tick_sent_together_are_kept_in_one_row(bool phone)
    {
        var (page, dana) = await SignInAsync(phone);
        var answer = "Ask me about it " + Guid.NewGuid().ToString("N");
        try
        {
            await page.GotoAsync(app.BaseUrl + app.NightPath);
            await OpenQuestionAsync(page);
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = Question });
            await dialog.GetByLabel(Question).FillAsync(answer);
            await dialog.GetByLabel("It's okay to contact me for more details on my comments.").CheckAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Send and switch" }).ClickAsync();

            await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
            var row = Assert.Single(await FeedbackAsync(), f => f.Answer == answer);
            Assert.Equal((Question, AppFeedbackMoments.ReadingNight, true, dana), (row.Question, row.Moment, row.MayContact, row.Person.Id));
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
            await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=whole-night");
            await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync(); // a press before the sheet is live is lost
            await page.Locator("[data-view-line]").GetByRole(AriaRole.Button, new() { Name = "Night page" }).ClickAsync();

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
        await JoinStep.NewAsync(join, "Quinn Switchback");

        await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
        var all = await FeedbackAsync();
        Assert.Equal(before + 1, all.Count);
        var row = all.Single(f => f.Answer == "Asked as a visitor");
        Assert.Equal(("Quinn Switchback", AppFeedbackMoments.ReadingNight), (row.Person.DisplayName, row.Moment));

        // Giving a name to send feedback is not signing up for the night.
        using var scope = app.Services.CreateScope();
        Assert.DoesNotContain(await scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IGameNightQueries>().GetRegistrationsAsync(app.CurrentNight, TestContext.Current.CancellationToken),
            r => r.PersonId == row.Person.Id);
    }

    [Fact]
    public async Task On_a_full_night_a_visitor_still_names_themself_sends_and_switches_without_taking_a_place()
    {
        GameNightId night;
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var organiser = (await sp.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>().GetOrganisersAsync(TestContext.Current.CancellationToken))[0];
            var made = await sp.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>().CreateOneOffAsync(
                new GameKnights.GameNights.Contracts.OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow.AddDays(45)), new TimeOnly(19, 0), new TimeOnly(23, 0), "Full feedback night", null, 1),
                organiser, TestContext.Current.CancellationToken);
            Assert.True(made.IsSuccess, made.Refusal?.Message);
            night = made.Value!.Id;
            var sam = await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync("Sam Full" + Guid.NewGuid().ToString("N")[..4], organiser, GameKnights.SharedKernel.Events.Channel.SignedIn, TestContext.Current.CancellationToken);
            Assert.True(sam.IsSuccess, sam.Refusal?.Message);
            Assert.True((await sp.GetRequiredService<GameKnights.GameNights.Contracts.IRegister>().RegisterAsync(night, sam.Value!.Id, organiser, GameKnights.SharedKernel.Events.Channel.SignedIn, TestContext.Current.CancellationToken)).IsSuccess);
        }

        try
        {
            var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(true))).NewPageAsync();
            var before = (await FeedbackAsync()).Count;
            await page.GotoAsync(app.BaseUrl + app.ClubLinkPath + "/nights/" + night.Value);
            await OpenQuestionAsync(page);
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = Question });
            await dialog.GetByLabel(Question).FillAsync("Asked on a full night");
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Send and switch" }).ClickAsync();

            var join = page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" });
            var name = "Rae Full" + Guid.NewGuid().ToString("N")[..4];
            await JoinStep.NewAsync(join, name);

            await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
            var all = await FeedbackAsync();
            Assert.Equal(before + 1, all.Count);
            var row = all.Single(f => f.Answer == "Asked on a full night");
            Assert.Equal(name, row.Person.DisplayName);
            using var scope = app.Services.CreateScope();
            var coming = await scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IGameNightQueries>().GetRegistrationsAsync(night, TestContext.Current.CancellationToken);
            Assert.DoesNotContain(coming, r => r.PersonId == row.Person.Id);
        }
        finally
        {
            using var scope = app.Services.CreateScope();
            var organiser = (await scope.ServiceProvider.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>().GetOrganisersAsync(TestContext.Current.CancellationToken))[0];
            await scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>().CancelAsync(night, organiser, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task On_My_picks_a_visitor_with_no_remembered_name_is_asked_for_one_before_sending()
    {
        // The person in the address is not this browser's: no name is remembered, so sending asks for one first.
        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(false))).NewPageAsync();
        using (var scope = app.Services.CreateScope())
        {
            var someone = (await scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IGameNightQueries>().GetRegistrationsAsync(app.CurrentNight, TestContext.Current.CancellationToken))[0].PersonId;
            await page.GotoAsync(app.BaseUrl + app.NightPath + "/picks/" + someone.Value);
        }

        await OpenQuestionAsync(page);
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = Question });
        await dialog.GetByLabel(Question).FillAsync("Not remembered on My picks");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Send and switch" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" })).ToBeVisibleAsync();
        Assert.DoesNotContain(await FeedbackAsync(), f => f.Answer == "Not remembered on My picks");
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