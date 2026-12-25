using System.Reflection;
using GameKnights.Screens;
using GameKnights.Seating.Razor.Pages.Organiser;
using Microsoft.JSInterop;

namespace GameKnights.Tests.E2E;

/// <summary>
/// A browser that goes away in the middle of putting a part's script away cancels the call. That is an ordinary goodbye, so it
/// is not an unhandled error, just as a browser already gone (JSDisconnectedException) is not.
/// </summary>
public class LeavingAPageTests
{
    private sealed class ClosingScript(Exception answer) : IJSObjectReference
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromException<TValue>(answer);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => ValueTask.FromException<TValue>(answer);
        public ValueTask DisposeAsync() => ValueTask.FromException(answer);
    }

    public static TheoryData<Type, string> Parts => new()
    {
        { typeof(BottomSheet), "module" }, { typeof(SaveBar), "module" }, { typeof(BuildTables), "Keys" }, { typeof(Notifications.Razor.Pages.Me.Channels), "Push" },
    };

    [Theory]
    [MemberData(nameof(Parts))]
    public async Task A_browser_that_goes_while_a_part_is_put_away_is_not_an_error(Type part, string script)
    {
        foreach (var goodbye in new Exception[] { new TaskCanceledException(), new JSDisconnectedException("gone") })
        {
            var component = (IAsyncDisposable)Activator.CreateInstance(part)!;
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var held = (MemberInfo?)part.GetField(script, Any) ?? part.GetProperty(script, Any);
            Assert.NotNull(held);
            if (held is FieldInfo field)
            {
                field.SetValue(component, new ClosingScript(goodbye));
            }
            else
            {
                ((PropertyInfo)held).SetValue(component, new ClosingScript(goodbye));
            }

            await component.DisposeAsync();
        }
    }
}
