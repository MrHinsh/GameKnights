using System.Reflection;
using Microsoft.Playwright;
using Xunit.v3;

[assembly: GameKnights.Tests.E2E.CloseOpenPages]

namespace GameKnights.Tests.E2E;

/// <summary>An app under test with a browser its tests share.</summary>
public interface ISharedBrowser
{
    IBrowser Browser { get; }
}

/// <summary>
/// Closes the pages a test opened when it ends. Tests of one app share its browser and its club: pages left open went on
/// reading the night again at every later test's change, over a hundred at once by the end of a full run, and a page just
/// opened then took seconds to go live. It starts the closing and never waits for it: a test often ends on the thread that
/// reads the browser's answers, and waiting there for the answer to a close would hang the run.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class CloseOpenPagesAttribute : BeforeAfterTestAttribute
{
    private static readonly Type[] Apps = [.. typeof(ISharedBrowser).Assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && t.IsAssignableTo(typeof(ISharedBrowser)))];

    public override void After(MethodInfo methodUnderTest, IXunitTest test)
    {
        foreach (var app in Apps)
        {
            // Read here, not later, so a page the next test opens is never among them.
            if (TestContext.Current.GetFixture(app).AsTask() is { IsCompletedSuccessfully: true, Result: ISharedBrowser { Browser: { } browser } })
            {
                foreach (var context in browser.Contexts.ToList())
                {
                    _ = context.CloseAsync();
                }
            }
        }
    }
}
