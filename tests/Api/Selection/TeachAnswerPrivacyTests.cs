using System.Text.Json;
using GameKnights.Selection.Contracts;

namespace GameKnights.Tests.Api.Selection;

/// <summary>
/// An account holder's teach answers are theirs and organisers' only (FR-016d, T170, T077): her picks are open on
/// the club link (FR-032), her answers are not. GET /api/n/{link}/nights/{id}/ballots/{personId} gave them to anyone
/// holding the link.
/// </summary>
public sealed class TeachAnswerPrivacyTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Link => $"/api/n/{app.ClubLink}/nights/{app.Night.Value}";
    [Fact]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/")]
    public async Task Teach_answers_are_never_shown_to_anyone_but_the_voter_and_organisers()
    {
        var catan = await app.GameAsync("CATAN");
        await app.Member.Put($"/api/me/nights/{app.Night.Value}/ballot",
            new BallotInput([catan], [], [], new Dictionary<Guid, string> { [catan] = "NeedsTeach" })).Ok<BallotView>();

        // Her picks are open on the link (FR-032), her teach answers are not (FR-016d, T170).
        var seenByLink = await app.Anonymous.Get($"{Link}/ballots/{app.Dana.Value}").Ok<BallotView>();
        Assert.Equal([catan], seenByLink.Ranks);
        Assert.True(seenByLink.Teach is null || seenByLink.Teach.Count == 0, "Teach answers shown through the link");
        var seenByMember = await app.As(app.Ellis).Get($"{Link}/ballots/{app.Dana.Value}").Ok<BallotView>();
        Assert.True(seenByMember.Teach is null || seenByMember.Teach.Count == 0, "Teach answers shown to another member");

        var own = await app.Member.Get($"{Link}/ballots/{app.Dana.Value}").Ok<BallotView>();
        Assert.Equal("NeedsTeach", own.Teach![catan]);
        var organiser = await app.Organiser.Get($"{Link}/ballots/{app.Dana.Value}").Ok<BallotView>();
        Assert.Equal("NeedsTeach", organiser.Teach![catan]);

        // The night on the link: picks by first name, no teach answers and no points (T077, T146, T170).
        var night = await app.Anonymous.Get($"{Link}/").Ok<JsonElement>();
        var participants = night.GetProperty("participants").GetRawText();
        Assert.DoesNotContain("NeedsTeach", participants, StringComparison.Ordinal);
        Assert.DoesNotContain("\"points\"", night.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("needsTeach", night.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }
}

