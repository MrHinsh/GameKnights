using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Every build is versioned (GitVersion, stamped by Build.ps1): the footer shows the version small and muted,
/// and every response, /health included, carries it in the X-App-Version header.
/// </summary>
[Collection(AppCollection.Name)]
public partial class AppVersionTests(RunningApp app)
{
    [GeneratedRegex(@"^v\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?( \([0-9a-f]{7}\))?$")]
    private static partial Regex Shown();

    [GeneratedRegex(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?$")]
    private static partial Regex Informational();

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task The_footer_shows_the_version(int width, int height)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        var response = await page.GotoAsync(app.BaseUrl + "/");

        var version = page.Locator(".site-foot .app-version");
        await Assertions.Expect(version).ToBeVisibleAsync();
        Assert.Matches(Shown(), (await version.InnerTextAsync()).Trim());
        Assert.Equal(response!.Headers["x-app-version"], await version.GetAttributeAsync("data-version"));
    }

    [Fact]
    public async Task Health_answers_with_the_version_in_its_header()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        var response = await page.APIRequest.GetAsync(app.BaseUrl + "/health");

        Assert.Equal(200, response.Status);
        Assert.Matches(Informational(), response.Headers["x-app-version"]);
    }
}
