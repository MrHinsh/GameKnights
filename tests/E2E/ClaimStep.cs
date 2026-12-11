using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The one-time claim step (FR-006a, UX-0003) is a card over the night page that every new account answers
/// first. Journeys about something else answer it ("None of these, I'm new") so it does not cover the night.
/// </summary>
public static class ClaimStep
{
    /// <summary>Answers the step for the signed-in member of <paramref name="page"/> (a second answer is refused, harmlessly), then reloads.</summary>
    public static async Task AnswerNoneAsync(IPage page, string baseUrl)
    {
        await page.APIRequest.PostAsync(baseUrl + "/api/me/claim-name", new() { DataObject = new { none = true } });
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
    }
}
