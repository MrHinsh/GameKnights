using System.Diagnostics;
using System.Net;
using BoardGameClub.Infrastructure.Bgg;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace BoardGameClub.Tests.Integration;

/// <summary>The BGG XML API2 adapter against recorded responses (research R7). No network.</summary>
public class BggAdapterTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Answers from recorded files; a queue of status codes is answered first, then the file.</summary>
    private sealed class Recorded(params HttpStatusCode[] before) : HttpMessageHandler
    {
        private readonly Queue<HttpStatusCode> _before = new(before);

        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (_before.TryDequeue(out var status))
            {
                return Task.FromResult(new HttpResponseMessage(status));
            }

            var query = request.RequestUri!.Query;
            var file = request.RequestUri.AbsolutePath.EndsWith("/search", StringComparison.Ordinal) ? "search-azul.xml"
                : query.Contains("id=230802", StringComparison.Ordinal) ? "thing-230802.xml"
                : "thing-missing.xml";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Bgg", file))),
            });
        }
    }

    private static BggGameReference Adapter(HttpMessageHandler handler, TimeSpan? interval = null, string? token = "test-token") =>
        new(new HttpClient(handler),
            Options.Create(new BggOptions
            {
                Token = token,
                MinimumInterval = interval ?? TimeSpan.Zero,
                RetryDelay = TimeSpan.FromMilliseconds(10),
            }),
            TimeProvider.System,
            NullLogger<BggGameReference>.Instance);

    [Fact]
    public async Task Search_returns_names_ids_and_years()
    {
        var hits = await Adapter(new Recorded()).SearchAsync("azul", Ct);

        Assert.Equal([(230802, "Azul", (int?)2017), (287954, "Azul: Summer Pavilion", 2019)], hits.Select(h => (h.BggId, h.Name, h.Year)));
    }

    [Fact]
    public async Task A_game_has_players_best_count_time_weight_rating_and_image()
    {
        var azul = await Adapter(new Recorded()).GetAsync(230802, Ct);

        Assert.NotNull(azul);
        Assert.Equal("Azul", azul.Name);
        Assert.Equal((2, 4, (int?)2), (azul.MinPlayers, azul.MaxPlayers, azul.BestPlayers));
        Assert.Equal(45, azul.PlayingTimeMinutes);
        Assert.Equal(1.76m, azul.Weight);
        Assert.Equal(7.75m, azul.BggRating);
        Assert.Equal("https://cf.geekdo-images.com/azul.jpg", azul.ImageUrl);
    }

    [Fact]
    public async Task A_games_expansions_are_its_outbound_expansion_links_only()
    {
        var azul = await Adapter(new Recorded()).GetAsync(230802, Ct);

        Assert.Equal([(304985, "Azul: Crystal Mosaic"), (371337, "Azul: Joker Tiles & Promo")],
            azul!.Expansions!.Select(e => (e.BggId, e.Name)));
    }

    [Fact]
    public async Task An_unknown_id_is_null() =>
        Assert.Null(await Adapter(new Recorded()).GetAsync(1, Ct));

    [Fact]
    public async Task Sends_the_deployments_token()
    {
        var handler = new Recorded();

        await Adapter(handler).GetAsync(230802, Ct);

        Assert.Equal("Bearer test-token", handler.Requests.Single().Headers.Authorization?.ToString());
    }

    [Fact]
    public async Task Queued_and_rate_limited_answers_are_retried()
    {
        var handler = new Recorded(HttpStatusCode.Accepted, HttpStatusCode.TooManyRequests);

        var azul = await Adapter(handler).GetAsync(230802, Ct);

        Assert.Equal("Azul", azul?.Name);
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task A_failing_BGG_surfaces_as_an_http_error_so_callers_can_say_try_again() =>
        await Assert.ThrowsAsync<HttpRequestException>(() => Adapter(new Recorded(HttpStatusCode.ServiceUnavailable)).GetAsync(230802, Ct));

    [Fact]
    public async Task Calls_are_spaced_by_the_minimum_interval()
    {
        var adapter = Adapter(new Recorded(), TimeSpan.FromMilliseconds(300));
        await adapter.GetAsync(230802, Ct);

        var clock = Stopwatch.StartNew();
        await adapter.SearchAsync("azul", Ct);

        Assert.True(clock.Elapsed >= TimeSpan.FromMilliseconds(250), $"Second call came after {clock.Elapsed}.");
    }
}
