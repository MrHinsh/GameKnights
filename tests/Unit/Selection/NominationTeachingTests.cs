using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Nominations;
using GameKnights.Selection.GameOffering.HostPicks;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>FR-012a (tutorial link) and FR-012b (teaching choice) on a nomination.</summary>
public class NominationTeachingTests
{
    private static Nomination Lords() =>
        HostCall.Nominate(new HostPicks(), new SelectionClubSettings(), [], GameNightId.New(), PersonId.New(), GameId.New(), new PlayerRange(2, 5), null, null, true).Value!;

    [Fact]
    public void A_new_nomination_says_Watch_a_video_and_has_no_tutorial_link()
    {
        var n = Lords();

        Assert.Equal(TeachingChoice.WatchVideo, n.Teaching);
        Assert.Null(n.TutorialLink);
        Assert.Equal("Watch a video", n.Teaching.Words());
    }

    [Theory]
    [InlineData(TeachingChoice.WillingToTeach, "Willing to teach")]
    [InlineData(TeachingChoice.MustWatchVideo, "Must watch a video")]
    [InlineData(TeachingChoice.WatchVideo, "Watch a video")]
    public void Every_teaching_choice_is_accepted(TeachingChoice choice, string words)
    {
        var n = Lords();

        Assert.True(HostCall.SetTeaching(n, choice).IsSuccess);
        Assert.Equal(choice, n.Teaching);
        Assert.Equal(words, choice.Words());
    }

    [Fact]
    public void An_unknown_teaching_choice_is_refused()
    {
        Assert.Equal("teaching-unknown", HostCall.SetTeaching(Lords(), (TeachingChoice)9).Refusal!.Code);
    }

    [Fact]
    public void A_tutorial_link_is_a_web_address_and_empty_clears_it()
    {
        var n = Lords();

        Assert.True(HostCall.SetTutorialLink(n, " https://example.org/how-to-play ").IsSuccess);
        Assert.Equal("https://example.org/how-to-play", n.TutorialLink);
        Assert.True(HostCall.SetTutorialLink(n, "").IsSuccess);
        Assert.Null(n.TutorialLink);
    }

    [Theory]
    [InlineData("not a link")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.org/x")]
    public void A_tutorial_link_that_is_not_http_is_refused(string link)
    {
        var n = Lords();

        Assert.Equal("tutorial-link-invalid", HostCall.SetTutorialLink(n, link).Refusal!.Code);
        Assert.Null(n.TutorialLink);
    }
}
