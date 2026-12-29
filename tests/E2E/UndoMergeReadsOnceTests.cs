using System.Reflection;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using GameKnights.Membership.Contracts;
using GameKnights.Membership.Razor.Pages.Organiser;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace GameKnights.Tests.E2E;

/// <summary>Members, "Undo merge" (#113): each module puts its part back moments after the answer, so the list is read once, when they have.</summary>
public class UndoMergeReadsOnceTests
{
    private static readonly MemberView Quentin = new(Guid.NewGuid(), "Quentin", false, null);
    private static readonly MemberView Claimed = new(Guid.NewGuid(), "Quentin Account", true, "Member", ClaimedName: "Quentin");
    private static readonly MembersView Before = new("/n/club", [Claimed], []);
    private static readonly MembersView HalfBack = new("/n/club", [Claimed with { ClaimedName = null }], []);
    private static readonly MembersView Back = new("/n/club", [Claimed with { ClaimedName = null, Role = null }], [Quentin]);

    [Fact]
    public async Task A_name_that_comes_back_late_never_ends_the_page()
    {
        var (page, _) = await UndoAsync(Before, HalfBack, Back);
        await using var closing = page;

        await Task.Delay(1200, TestContext.Current.CancellationToken);

        Assert.Null(page.Ended);
    }

    [Fact]
    public async Task The_list_is_read_once_after_an_undo()
    {
        // The list never changes again, so a page that polled for a change would go on reading.
        var (page, club) = await UndoAsync(Before, Back);
        await using var closing = page;

        await Task.Delay(1200, TestContext.Current.CancellationToken);

        Assert.Equal(2, club.Reads);
        Assert.Null(page.Ended);
    }

    private static async Task<(LiveComponent Page, Club Api)> UndoAsync(params MembersView[] reads)
    {
        var api = DispatchProxy.Create<IClubApi, Club>();
        var club = (Club)(object)api;
        club.Answers = reads;
        var page = new LiveComponent(new ServiceCollection().AddSingleton(api).AddSingleton<NavigationManager>(new Here()).AddSingleton<IJSRuntime, NoScript>()
            .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance).BuildServiceProvider());
        await page.StartAsync<Members>([]);
        await page.ClickAsync("Undo merge");
        await page.ClickAsync("Yes, undo merge", wait: false);
        await page.UntilAsync(() => page.Text().Contains("Quentin is back as they were."));
        Assert.Contains("Quentin is back as they were.", page.Text());
        return (page, club);
    }

    /// <summary>The club's members: one answer for each read, the last for every read after it.</summary>
    public class Club : DispatchProxy
    {
        public MembersView[] Answers { get; set; } = [];
        public int Reads { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod!.Name switch
        {
            nameof(IClubApi.GetMembersAsync) => Task.FromResult(ApiResult<MembersView>.Success(Answers[Math.Min(Reads++, Answers.Length - 1)])),
            nameof(IClubApi.UndoMemberMergeAsync) => Task.FromResult(ApiResult<IReadOnlyList<ClaimNoticeView>>.Success([])),
            _ => throw new NotSupportedException(targetMethod.Name),
        };
    }

    private sealed class Here : NavigationManager
    {
        public Here() => Initialize("http://localhost/", "http://localhost/organiser/members");
    }
}
