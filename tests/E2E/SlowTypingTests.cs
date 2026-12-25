using System.Net;
using System.Net.Sockets;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Typing on a slow connection: what is in the box is what was typed, however late the server's answers come. The browser
/// reaches the app through a relay that holds everything back, both ways.
/// </summary>
[Collection(AppCollection.Name)]
public class SlowTypingTests(RunningApp app)
{
    private const string Typed = "Linnet Fay Moorland";

    /// <summary>Longer than every answer still on its way, and the pause before a search.</summary>
    private const int Settled = 1500;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Join_name_keeps_every_letter(bool phone)
    {
        await using var slow = new SlowConnection(app.BaseUrl);
        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();
        await page.GotoAsync(slow.Url + app.NightPath);
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        await page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" }).ClickAsync();
        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" });

        await KeepsAsync(page, sheet.GetByRole(AriaRole.Combobox));

        await Assertions.Expect(sheet.Locator(".join-list .new")).ToContainTextAsync(Typed);
    }

    [Fact]
    public async Task The_feedback_box_and_the_search_boxes_keep_every_letter()
    {
        await using var slow = new SlowConnection(app.BaseUrl);
        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone: false))).NewPageAsync();

        await page.GotoAsync(slow.Url + "/me");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(page, slow.Url);

        foreach (var (path, search) in new[] { (app.NightPath + "?view=guided", "#gn-search"), ("/past-nights", ".compact-list-search input") })
        {
            await page.GotoAsync(slow.Url + path);
            if (search != "#gn-search")
            {
                await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            }

            // The games' search takes typing only once the page is ready for it.
            await Assertions.Expect(page.Locator(search).First).ToBeEnabledAsync();
            await KeepsAsync(page, page.Locator(search).First);
        }

        await page.GotoAsync(slow.Url + "/collection");
        await Assertions.Expect(page.Locator("#co-name")).ToBeEnabledAsync();
        await KeepsAsync(page, page.Locator("#co-name"));

        await page.GotoAsync(slow.Url + app.NightPath + "?view=guided");
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        var opener = page.Locator("[data-view-line]").GetByRole(AriaRole.Button, new() { Name = "Sheet view" });
        await opener.ClickAsync();
        await KeepsAsync(page, page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Textbox));

        // Closing the sheet puts focus back on what opened it, for someone who was typing before it was ready too.
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
        await Assertions.Expect(opener).ToBeFocusedAsync();
    }

    private static async Task KeepsAsync(IPage page, ILocator box)
    {
        await box.PressSequentiallyAsync(Typed, new() { Delay = 60 });
        await page.WaitForTimeoutAsync(Settled);
        Assert.Equal(Typed, await box.InputValueAsync());
    }

    /// <summary>A relay on this machine to the app that passes each piece on 100 ms late, in order.</summary>
    private sealed class SlowConnection : IAsyncDisposable
    {
        private static readonly TimeSpan Late = TimeSpan.FromMilliseconds(100);
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();
        private readonly int _appPort;
        private readonly Task _accepting;

        public SlowConnection(string appUrl)
        {
            _appPort = new Uri(appUrl).Port;
            _listener.Start();
            Url = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}";
            _accepting = AcceptAsync();
        }

        public string Url { get; }

        private async Task AcceptAsync()
        {
            try
            {
                while (true)
                {
                    _ = RelayAsync(await _listener.AcceptTcpClientAsync(_stop.Token));
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async Task RelayAsync(TcpClient browser)
        {
            using (browser)
            using (var server = new TcpClient())
            {
                try
                {
                    await server.ConnectAsync(IPAddress.Loopback, _appPort, _stop.Token);
                    await Task.WhenAny(PassAsync(browser.GetStream(), server.GetStream()), PassAsync(server.GetStream(), browser.GetStream()));
                }
                catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
                {
                }
            }
        }

        private async Task PassAsync(NetworkStream from, NetworkStream to)
        {
            var pieces = System.Threading.Channels.Channel.CreateUnbounded<(DateTime Due, byte[] Bytes)>();
            var sending = SendAsync();
            var buffer = new byte[64 * 1024];
            try
            {
                int read;
                while ((read = await from.ReadAsync(buffer, _stop.Token)) > 0)
                {
                    pieces.Writer.TryWrite((DateTime.UtcNow + Late, buffer[..read]));
                }
            }
            finally
            {
                pieces.Writer.Complete();
            }

            await sending;

            async Task SendAsync()
            {
                await foreach (var (due, bytes) in pieces.Reader.ReadAllAsync(_stop.Token))
                {
                    if (due - DateTime.UtcNow is { Ticks: > 0 } wait)
                    {
                        await Task.Delay(wait, _stop.Token);
                    }

                    await to.WriteAsync(bytes, _stop.Token);
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            _listener.Stop();
            await _accepting;
            _stop.Dispose();
        }
    }
}
