using System.Reflection;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Razor.Pages.OpenLink;
using GameKnights.Selection.Modes.Democracy.Razor;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.HtmlRendering.Infrastructure;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

#pragma warning disable BL0006 // The framework's own renderer is the only one a test can ask to render a live page with no circuit.

namespace GameKnights.Tests.E2E;

/// <summary>
/// A page closed while its night was still being read asks for no live updates when the answer comes: nobody would ever end
/// them, and each update would go on reading the night for a page that is gone (#113).
/// </summary>
public class ClosedWhileReadingTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Theory]
    [InlineData(typeof(SheetView), nameof(IClubApi.GetDemocracyNightAsync))]
    [InlineData(typeof(GameNightPage), nameof(IClubApi.GetNightAsync))]
    public async Task A_page_closed_before_its_night_was_read_leaves_no_live_updates(Type component, string read)
    {
        using var scope = app.Services.CreateScope();
        ((IHostEnvironmentAuthenticationStateProvider)scope.ServiceProvider.GetRequiredService<AuthenticationStateProvider>())
            .SetAuthenticationState(Task.FromResult(new AuthenticationState(new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity()))));
        var api = Watched.Wrap(scope.ServiceProvider.GetRequiredService<IClubApi>(), read);
        await using var services = new ServiceCollection()
            .AddSingleton(api)
            .AddSingleton(TimeProvider.System)
            .AddSingleton<NavigationManager>(new Here(app.BaseUrl + app.NightPath))
            .AddSingleton(scope.ServiceProvider.GetRequiredService<Microsoft.JSInterop.IJSRuntime>())
            .AddSingleton(scope.ServiceProvider.GetRequiredService<AttendeeSession>())
            .AddSingleton(scope.ServiceProvider.GetRequiredService<ScreenAreas>())
            .AddSingleton<IAttendeePassReader>(new NoPass())
            .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance)
            .BuildServiceProvider();
        var watched = (Watched)(object)api;
        var renderer = new PlainRenderer(services);
        await renderer.Dispatcher.InvokeAsync(() => renderer.BeginRenderingComponent(component, ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["Link"] = Uri.UnescapeDataString(app.ClubLinkPath[3..]),
            ["NightId"] = app.CurrentNight.Value,
        })));
        await watched.Asked.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        await renderer.DisposeAsync();
        watched.Deliver();
        await watched.Delivered.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        // What the page does with the answer runs on its own dispatcher.
        await Task.Delay(500, TestContext.Current.CancellationToken);

        Assert.Equal(0, watched.Open);
    }

    /// <summary>Renders a page that asks for a live circuit as it is, with none.</summary>
    private sealed class PlainRenderer(IServiceProvider services) : StaticHtmlRenderer(services, NullLoggerFactory.Instance)
    {
        protected override IComponent ResolveComponentForRenderMode(Type componentType, int? parentComponentId, IComponentActivator componentActivator, IComponentRenderMode renderMode) =>
            componentActivator.CreateInstance(componentType);
    }

    private sealed class Here : NavigationManager
    {
        public Here(string uri) => Initialize(new Uri(uri).GetLeftPart(UriPartial.Authority) + "/", uri);

        protected override void NavigateToCore(string uri, NavigationOptions options) { }
    }

    private sealed class NoPass : IAttendeePassReader
    {
        public AttendeePass? Read() => null;
    }

    /// <summary>The app's own API client, with one read's answer held back and the live updates asked for counted.</summary>
    public class Watched : DispatchProxy
    {
        private readonly TaskCompletionSource _asked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _go = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _delivered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private IClubApi _inner = null!;
        private string _held = "";
        private int _open;

        public Task Asked => _asked.Task;
        public Task Delivered => _delivered.Task;
        public int Open => _open;
        public void Deliver() => _go.TrySetResult();

        public static IClubApi Wrap(IClubApi inner, string held)
        {
            var proxy = Create<IClubApi, Watched>();
            ((Watched)(object)proxy)._inner = inner;
            ((Watched)(object)proxy)._held = held;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod!.Name == nameof(IClubApi.WatchRankedCounts))
            {
                Interlocked.Increment(ref _open);
                return new Ending(() => Interlocked.Decrement(ref _open));
            }

            var answer = targetMethod.Invoke(_inner, args);
            return targetMethod.Name == _held
                ? typeof(Watched).GetMethod(nameof(HoldAsync), BindingFlags.NonPublic | BindingFlags.Instance)!
                    .MakeGenericMethod(targetMethod.ReturnType.GetGenericArguments()[0]).Invoke(this, [answer])
                : answer;
        }

        private async Task<T> HoldAsync<T>(Task<T> answer)
        {
            var worked = await answer;
            Assert.True((bool)typeof(T).GetProperty("Ok")!.GetValue(worked)!, "The night could not be read.");
            _asked.TrySetResult();
            await _go.Task;
            _delivered.TrySetResult();
            return worked;
        }

        private sealed class Ending(Action end) : IDisposable
        {
            public void Dispose() => end();
        }
    }
}
