using System.Diagnostics;
using System.Net;
using GameKnights.Games.Reference.Bgg;
using GameKnights.Games.Reference.Recorded;
using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GameKnights.Tests.Integration;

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

    private static BggGameReference Adapter(HttpMessageHandler handler, TimeSpan? interval = null, string? token = "test-token", TimeSpan? timeout = null, ILogger<BggGameReference>? log = null) =>
        new(new HttpClient(handler) { Timeout = timeout ?? TimeSpan.FromSeconds(30) },
            Options.Create(new BggOptions
            {
                Token = token,
                MinimumInterval = interval ?? TimeSpan.Zero,
                RetryDelay = TimeSpan.FromMilliseconds(10),
            }),
            TimeProvider.System,
            log ?? NullLogger<BggGameReference>.Instance);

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
    public async Task An_error_from_BGG_is_not_asked_again_inside_the_call()
    {
        var bgg = new Failing("an error");

        await Assert.ThrowsAsync<BggUnavailableException>(() => Adapter(bgg).GetAsync(230802, Ct));

        Assert.Equal(1, bgg.Requests);
    }

    /// <summary>A BGG that goes wrong in one way, on every call.</summary>
    private sealed class Failing(string how) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            if (how == "no answer in time")
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return how switch
            {
                "no connection" => throw new HttpRequestException("Connection refused."),
                "an error" => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
                "kept queued" => new HttpResponseMessage(HttpStatusCode.Accepted),
                "a web page" => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html><body>Down for maintenance</body></html>") },
                _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<items><item") },
            };
        }
    }

    public static TheoryData<string> Failures => ["no connection", "no answer in time", "an error", "kept queued", "a web page", "cut off"];

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task However_BGG_fails_to_answer_callers_are_told_it_is_unavailable(string how)
    {
        var bgg = Adapter(new Failing(how), timeout: TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAsync<BggUnavailableException>(() => bgg.SearchAsync("azul", Ct));
        await Assert.ThrowsAsync<BggUnavailableException>(() => bgg.GetAsync(230802, Ct));
        await Assert.ThrowsAsync<BggUnavailableException>(() => bgg.GetManyAsync([230802], Ct));
        await Assert.ThrowsAsync<BggUnavailableException>(() => ((IMemberCollectionImport)bgg).ReadAsync("bella", Ct));
    }

    [Fact]
    public async Task Someone_leaving_is_not_BGG_failing()
    {
        using var leaving = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Adapter(new Failing("no answer in time")).SearchAsync("azul", leaving.Token));
    }

    [Theory]
    [InlineData("no connection")]
    [InlineData("no answer in time")]
    public async Task A_call_that_failed_counts_toward_the_time_between_calls(string how)
    {
        await Assert.ThrowsAsync<BggUnavailableException>(() => Adapter(new Failing(how), timeout: TimeSpan.FromMilliseconds(50)).GetAsync(230802, Ct));

        var clock = Stopwatch.StartNew();
        await Adapter(new Recorded(), TimeSpan.FromMilliseconds(300)).SearchAsync("azul", Ct);

        Assert.True(clock.Elapsed >= TimeSpan.FromMilliseconds(250), $"The next call came after {clock.Elapsed}.");
    }

    private sealed class Lines : ILogger<BggGameReference>
    {
        public List<string> All { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            All.Add(formatter(state, exception) + exception);
    }

    [Fact]
    public async Task Each_call_logs_its_wait_BGGs_time_and_its_retries_and_never_what_was_typed_or_whose_collection()
    {
        var log = new Lines();

        await Adapter(new Recorded(HttpStatusCode.Accepted), log: log).SearchAsync("azul", Ct);
        await Assert.ThrowsAsync<BggUnavailableException>(() => Adapter(new Failing("an error"), log: log).SearchAsync("azul", Ct));
        await Assert.ThrowsAsync<BggUnavailableException>(() => ((IMemberCollectionImport)Adapter(new Failing("an error"), log: log)).ReadAsync("bella", Ct));

        Assert.Equal(3, log.All.Count);
        Assert.Matches(@"waited \d+ ms, BGG took \d+ ms, 1 retries, answered: True", log.All[0]);
        Assert.All(log.All.Skip(1), l => Assert.Contains("answered: False", l, StringComparison.Ordinal));
        Assert.All(log.All, l => Assert.DoesNotMatch("(?i)azul|bella", l));
    }

    /// <summary>Counts what reaches the game reference behind it.</summary>
    private sealed class Counting(IGameReference inner) : IGameReference
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyList<ReferenceSearchHit>> SearchAsync(string query, CancellationToken ct)
        {
            Calls++;
            return inner.SearchAsync(query, ct);
        }

        public Task<GameReferenceData?> GetAsync(int bggId, CancellationToken ct)
        {
            Calls++;
            return inner.GetAsync(bggId, ct);
        }

        public Task<IReadOnlyList<GameReferenceData>> GetManyAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct)
        {
            Calls++;
            return inner.GetManyAsync(bggIds, ct);
        }
    }

    [Theory]
    [InlineData("BGG")]
    [InlineData("Recorded")]
    public async Task Finding_a_game_works_the_same_with_either_option(string option)
    {
        var reference = new Counting(option == "BGG" ? Adapter(new Recorded()) : new RecordedBggStub());
        await using var store = await GameStore.CreateAsync(Ct);
        await using var db = store.NewContext();
        var find = new FindAGame(new GameRepository(db), reference, new MemoryRememberedBggSearches(), TimeProvider.System);

        var first = (await find.SearchAsync("azul", false, false, Ct)).Value!;
        var azul = Assert.Single(first, h => h.BggId == 230802);
        Assert.Equal(("Azul", 45), (azul.Name, azul.Game!.PlayingTimeMinutes));
        Assert.Equal(2, reference.Calls);

        Assert.Equal(first.Select(h => h.Name), (await find.SearchAsync("AZUL", false, false, Ct)).Value!.Select(h => h.Name));
        Assert.Contains("Azul", (await find.SearchAsync("azul", true, false, Ct)).Value!.Select(h => h.Name));
        Assert.Equal(2, reference.Calls);
        Assert.Equal("game-not-found", (await find.SearchAsync("https://boardgamegeek.com/boardgame/1", false, false, Ct)).Refusal!.Code);
    }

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
