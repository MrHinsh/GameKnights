using System.Net;
using System.Text;
using GameKnights.Api.Client;

namespace GameKnights.Tests.Unit;

/// <summary>What the pages get when the API can't be reached: a failure they can show, never an exception that ends a live page.</summary>
public class HttpClubApiTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HttpClubApi Api(Func<CancellationToken, Task<HttpResponseMessage>> answer, TimeSpan? timeout = null) =>
        new(new HttpClient(new Answers(answer)) { BaseAddress = new("http://localhost/"), Timeout = timeout ?? TimeSpan.FromSeconds(100) }, new AnonymousApiIdentity(), null!);

    [Fact]
    public async Task A_lost_connection_is_a_failure()
    {
        var api = Api(_ => throw new HttpRequestException("Connection refused (secret-host:443)"));

        var list = await api.GetMyWantToPlayAsync(ct: Ct);
        Assert.Equal(("http-503", "The request failed."), (list.Code, list.Message));
        var csv = await api.ExportTablesCsvAsync(Guid.NewGuid(), Ct);
        Assert.Equal(("http-503", "The request failed."), (csv.Code, csv.Message));
    }

    [Fact]
    public async Task A_request_that_takes_too_long_is_a_failure()
    {
        var api = Api(async ct => { await Task.Delay(Timeout.Infinite, ct); throw new InvalidOperationException(); }, TimeSpan.FromMilliseconds(50));

        Assert.Equal("http-504", (await api.GetMyWantToPlayAsync(ct: Ct)).Code);
        Assert.Equal("http-504", (await api.ExportTablesCsvAsync(Guid.NewGuid(), Ct)).Code);
    }

    [Fact]
    public async Task A_caller_that_cancels_still_cancels()
    {
        using var cancel = new CancellationTokenSource();
        var asking = Api(async ct => { await Task.Delay(Timeout.Infinite, ct); throw new InvalidOperationException(); }).GetMyWantToPlayAsync(ct: cancel.Token);
        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => asking);
    }

    [Fact]
    public async Task An_import_whose_connection_is_lost_is_still_waited_for()
    {
        var asked = 0;
        var api = Api(_ => ++asked < 3
            ? throw new HttpRequestException("Lost")
            : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"state":"failed","error":"No nights."}""", Encoding.UTF8, "application/json") }));

        var result = await api.ImportClubDataAsync("{}", false, Ct);

        Assert.Equal(("import-failed", "No nights.", 3), (result.Code, result.Message, asked));
    }

    private sealed class Answers(Func<CancellationToken, Task<HttpResponseMessage>> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => answer(cancellationToken);
    }
}