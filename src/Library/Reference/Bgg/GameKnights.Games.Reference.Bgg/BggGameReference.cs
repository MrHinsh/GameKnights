using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using GameKnights.Library.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GameKnights.Games.Reference.Bgg;

public sealed class BggOptions
{
    public string BaseUrl { get; set; } = "https://boardgamegeek.com/xmlapi2/";
    /// <summary>The deployment's own BGG application token (sent as a bearer token).</summary>
    public string? Token { get; set; }
    /// <summary>At most one request this often (research R7: 5 s).</summary>
    public TimeSpan MinimumInterval { get; set; } = TimeSpan.FromSeconds(5);
    /// <summary>How many times to retry a 202 (queued) or 429 (slow down).</summary>
    public int Retries { get; set; } = 4;
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(5);
}

/// <summary>
/// IGameReference over the BGG XML API2. One request at a time per app, at most one every
/// <see cref="BggOptions.MinimumInterval"/>; 202 and 429 are retried with back-off. When BGG does not
/// answer, however that goes wrong, it is a <see cref="BggUnavailableException"/>, which "Find a game" turns into "try again".
/// </summary>
public sealed partial class BggGameReference(HttpClient http, IOptions<BggOptions> options, TimeProvider clock, ILogger<BggGameReference> log)
    : IGameReference, IMemberCollectionImport
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTimeOffset _lastCall = DateTimeOffset.MinValue;

    public async Task<IReadOnlyList<ReferenceSearchHit>> SearchAsync(string query, CancellationToken ct)
    {
        // Expansions and accessories are asked for too: BGG's type=boardgame search also returns expansions
        // (listed as "boardgame"), and only their own expansion or accessory entries show what they are.
        var xml = await GetXmlAsync($"search?type=boardgame,boardgameexpansion,boardgameaccessory&query={Uri.EscapeDataString(query)}", ct);
        return ParseSearch(xml);
    }

    /// <summary>BGG's item types that are never a game to host (FR-012c): expansions, and accessories such as promo packs.</summary>
    private static bool IsAddOn(string? type) => type is "boardgameexpansion" or "boardgameaccessory";

    public async Task<GameReferenceData?> GetAsync(int bggId, CancellationToken ct)
    {
        var xml = await GetXmlAsync($"thing?stats=1&id={bggId.ToString(CultureInfo.InvariantCulture)}", ct);
        return ParseThing(xml);
    }

    public async Task<IReadOnlyList<GameReferenceData>> GetManyAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct)
    {
        if (bggIds.Count == 0)
        {
            return [];
        }

        // One request for all of them: BGG takes up to 20 comma-separated ids.
        var found = new List<GameReferenceData>();
        foreach (var chunk in bggIds.Distinct().Chunk(20))
        {
            var ids = string.Join(',', chunk.Select(i => i.ToString(CultureInfo.InvariantCulture)));
            found.AddRange(ParseThings(await GetXmlAsync($"thing?stats=1&id={ids}", ct)));
        }

        return found;
    }

    /// <summary>
    /// A member's collection (T236, T240): games owned or on the want-to-play list, expansions left out
    /// (FR-012c). Through the same gate, throttle and 202 retry as every other BGG call.
    /// </summary>
    public async Task<IReadOnlyList<CollectionItem>?> ReadAsync(string bggUsername, CancellationToken ct)
    {
        var xml = await GetXmlAsync($"collection?username={Uri.EscapeDataString(bggUsername.Trim())}&subtype=boardgame&excludesubtype=boardgameexpansion", ct, orErrors: true);
        return ParseCollection(xml);
    }

    /// <summary>The games in a collection response; null when BGG says the username is not known.</summary>
    public static IReadOnlyList<CollectionItem>? ParseCollection(XDocument xml)
    {
        if (xml.Root?.Name.LocalName == "errors")
        {
            return null;
        }

        return xml.Root?.Elements("item")
            .Where(i => (string?)i.Attribute("subtype") != "boardgameexpansion")
            .Select(i =>
            {
                var status = i.Element("status");
                return new CollectionItem(
                    Int(i.Attribute("objectid")?.Value) ?? 0,
                    WebUtility.HtmlDecode(i.Element("name")?.Value.Trim() ?? ""),
                    (string?)status?.Attribute("own") == "1",
                    (string?)status?.Attribute("wanttoplay") == "1");
            })
            .Where(i => i.BggId > 0 && i.Name.Length > 0)
            .ToList() ?? [];
    }

    /// <summary>Every game in a thing response (one per id asked for).</summary>
    public static IReadOnlyList<GameReferenceData> ParseThings(XDocument xml) =>
        xml.Root?.Elements("item").Select(i => ParseThing(new XDocument(new XElement("items", i)))).OfType<GameReferenceData>().ToList() ?? [];

    /// <summary>
    /// Every hit once, marked AddOn when BGG lists the id as an expansion or accessory under any of its entries:
    /// expansions are never games to host; they are added to a base game (board 7, FR-012c).
    /// </summary>
    public static IReadOnlyList<ReferenceSearchHit> ParseSearch(XDocument xml)
    {
        var items = xml.Root?.Elements("item").ToList() ?? [];
        var addOns = items.Where(i => IsAddOn((string?)i.Attribute("type"))).Select(i => Int(i.Attribute("id")?.Value) ?? 0).ToHashSet();
        return items
            .Select(i => new ReferenceSearchHit(
                Int(i.Attribute("id")?.Value) ?? 0,
                (string?)i.Elements("name").FirstOrDefault(n => (string?)n.Attribute("type") == "primary")?.Attribute("value")
                    ?? (string?)i.Element("name")?.Attribute("value") ?? "",
                Int(i.Element("yearpublished")?.Attribute("value")?.Value)))
            .Where(h => h.BggId > 0 && h.Name.Length > 0)
            .GroupBy(h => h.BggId).Select(g => g.First() with { AddOn = addOns.Contains(g.Key) })
            .ToList();
    }

    public static GameReferenceData? ParseThing(XDocument xml)
    {
        var item = xml.Root?.Element("item");
        if (item is null || Int(item.Attribute("id")?.Value) is not { } id)
        {
            return null;
        }

        string? Value(string element) => (string?)item.Element(element)?.Attribute("value");
        var name = (string?)item.Elements("name").FirstOrDefault(n => (string?)n.Attribute("type") == "primary")?.Attribute("value") ?? "";
        var ratings = item.Element("statistics")?.Element("ratings");
        var best = item.Elements("poll-summary").FirstOrDefault(p => (string?)p.Attribute("name") == "suggested_numplayers")?
            .Elements("result").FirstOrDefault(r => (string?)r.Attribute("name") == "bestwith")?.Attribute("value")?.Value;

        return new GameReferenceData(
            id,
            WebUtility.HtmlDecode(name),
            item.Element("image")?.Value.Trim() is { Length: > 0 } image ? image : null,
            Int(Value("minplayers")) ?? 1,
            Int(Value("maxplayers")) ?? 1,
            best is null ? null : Int(FirstNumber().Match(best).Value),
            Int(Value("playingtime")) ?? 0,
            Dec((string?)ratings?.Element("averageweight")?.Attribute("value")),
            Dec((string?)ratings?.Element("average")?.Attribute("value")),
            // Expansions of this game: outbound expansion links (an expansion's own links back are inbound).
            item.Elements("link")
                .Where(l => (string?)l.Attribute("type") == "boardgameexpansion" && (string?)l.Attribute("inbound") != "true")
                .Select(l => new ExpansionLink(Int(l.Attribute("id")?.Value) ?? 0, WebUtility.HtmlDecode((string?)l.Attribute("value") ?? "")))
                .Where(e => e.BggId > 0 && e.Name.Length > 0)
                .ToList(),
            item.Elements("link")
                .Where(l => (string?)l.Attribute("type") == "boardgamemechanic")
                .Select(l => WebUtility.HtmlDecode((string?)l.Attribute("value") ?? ""))
                .Where(m => m.Length > 0)
                .ToList(),
            PlainText(item.Element("description")?.Value),
            IsAddOn((string?)item.Attribute("type")),
            GameTypesOf(ratings));
    }

    /// <summary>BGG's subdomains, named by their family ranks (T248); any other family rank is ignored.</summary>
    private static readonly Dictionary<string, string> Subdomains = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["strategygames"] = GameTypes.Strategy,
        ["thematic"] = GameTypes.Thematic,
        ["wargames"] = GameTypes.Wargames,
        ["familygames"] = GameTypes.Family,
        ["partygames"] = GameTypes.Party,
        ["abstracts"] = GameTypes.Abstract,
        ["cgs"] = GameTypes.Customizable,
        ["childrensgames"] = GameTypes.ChildrensGames,
    };

    /// <summary>
    /// A game's types from the thing's <c>stats=1</c> ranks whose <c>type="family"</c> (FR-013, T248), ranked or
    /// "Not Ranked" alike; none means Unclassified.
    /// </summary>
    public static IReadOnlyList<string> GameTypesOf(XElement? ratings) =>
        GameTypes.Normalise(ratings?.Element("ranks")?.Elements("rank")
            .Where(r => (string?)r.Attribute("type") == "family")
            .Select(r => Subdomains.TryGetValue((string?)r.Attribute("name") ?? "", out var t) ? t : null)
            .OfType<string>());

    /// <summary>BGG's description as plain text: entities decoded, line breaks kept, markup dropped.</summary>
    public static string? PlainText(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var text = WebUtility.HtmlDecode(WebUtility.HtmlDecode(description));
        text = Markup().Replace(text, "");
        return text.Trim() is { Length: > 0 } t ? t : null;
    }

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Markup();

    /// <summary>
    /// One call in its turn at the gate. Its log line says where the time went and never what was typed or who asked: the
    /// path holds both.
    /// </summary>
    private async Task<XDocument> GetXmlAsync(string path, CancellationToken ct, bool orErrors = false)
    {
        var asked = clock.GetTimestamp();
        var (started, retries, answered) = (asked, 0, false);
        await Gate.WaitAsync(ct);
        try
        {
            await WaitSinceLastCallAsync(ct);
            started = clock.GetTimestamp();
            for (; ; retries++)
            {
                using var response = await SendAsync(path, ct);
                if (response.StatusCode is HttpStatusCode.Accepted or HttpStatusCode.TooManyRequests && retries < options.Value.Retries)
                {
                    await Task.Delay(options.Value.RetryDelay * (retries + 1), clock, ct);
                    await WaitSinceLastCallAsync(ct);
                    continue;
                }

                var xml = await ReadAsync(response, orErrors, ct);
                answered = true;
                return xml;
            }
        }
        catch (Exception e) when (e is HttpRequestException or IOException or XmlException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw new BggUnavailableException("BoardGameGeek did not answer.", e);
        }
        finally
        {
            Gate.Release();
            LogCall(path[..path.IndexOf('?', StringComparison.Ordinal)], clock.GetElapsedTime(asked, started), clock.GetElapsedTime(started), retries, answered);
        }
    }

    private void LogCall(string operation, TimeSpan gateWait, TimeSpan bgg, int retries, bool answered)
    {
        if (log.IsEnabled(LogLevel.Information))
        {
            log.LogInformation("BGG call for {Operation}: waited {GateWaitMs} ms, BGG took {BggMs} ms, {Retries} retries, answered: {Answered}.",
                operation, (long)gateWait.TotalMilliseconds, (long)bgg.TotalMilliseconds, retries, answered);
        }
    }

    private async Task WaitSinceLastCallAsync(CancellationToken ct)
    {
        var wait = _lastCall + options.Value.MinimumInterval - clock.GetUtcNow();
        if (wait > TimeSpan.Zero)
        {
            await Task.Delay(wait, clock, ct);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(string path, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(options.Value.BaseUrl), path));
        if (!string.IsNullOrWhiteSpace(options.Value.Token))
        {
            request.Headers.Authorization = new("Bearer", options.Value.Token);
        }

        try
        {
            return await http.SendAsync(request, ct);
        }
        finally
        {
            // A call that failed or timed out reached for BGG too, so it counts toward the time between calls.
            _lastCall = clock.GetUtcNow();
        }
    }

    /// <summary>
    /// The answer, when it is one: a page or message BGG sends in place of the list asked for is not. Games are kept for good,
    /// so taking one for "no such game" would lose a game's details for good too.
    /// </summary>
    private static async Task<XDocument> ReadAsync(HttpResponseMessage response, bool orErrors, CancellationToken ct)
    {
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == HttpStatusCode.Accepted)
        {
            throw new HttpRequestException("BGG kept the request queued.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var xml = await XDocument.LoadAsync(stream, LoadOptions.None, ct);
        return xml.Root?.Name.LocalName is "items" || orErrors && xml.Root?.Name.LocalName is "errors"
            ? xml
            : throw new HttpRequestException("BGG answered with something other than what was asked for.");
    }
    private static int? Int(string? s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;

    private static decimal Dec(string? s) =>
        decimal.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? Math.Round(v, 2) : 0m;

    [GeneratedRegex(@"\d+")]
    private static partial Regex FirstNumber();
}
