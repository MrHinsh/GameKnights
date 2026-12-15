using System.Reflection;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api;

/// <summary>
/// The ratchet: every endpoint the host maps under /api has at least one API
/// test, named with [Covers]. The endpoints still without one are listed in KnownGaps.txt, which may only shrink:
/// a new endpoint without a test fails, and so does a gap that now has a test but is still listed.
/// </summary>
public sealed class EndpointCoverageTests(ApiApp app) : IClassFixture<ApiApp>
{
    public static IReadOnlyList<string> Mapped(IServiceProvider services) =>
        services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText is { } raw && IsApi(raw))
            .SelectMany(e => (e.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods ?? ["ANY"])
                .Select(m => $"{m} {Normalise(e.RoutePattern.RawText!)}"))
            .Distinct().Order(StringComparer.Ordinal).ToList();

    private static bool IsApi(string raw)
    {
        var r = "/" + raw.TrimStart('/');
        return r.StartsWith("/api/", StringComparison.Ordinal) && r != "/api/{**rest}";
    }

    public static string Normalise(string route) => "/" + route.TrimStart('/');

    public static IReadOnlySet<string> Covered() =>
        typeof(EndpointCoverageTests).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .SelectMany(m => m.GetCustomAttributes<CoversAttribute>())
            .Select(c => $"{c.Method} {Normalise(c.Route)}")
            .ToHashSet(StringComparer.Ordinal);

    public static IReadOnlySet<string> KnownGaps() =>
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "KnownGaps.txt"))
            .Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#'))
            .ToHashSet(StringComparer.Ordinal);

    [Fact]
    public void Every_mapped_endpoint_has_an_api_test_or_is_a_known_gap()
    {
        var mapped = Mapped(app.Services);
        var covered = Covered();
        var gaps = KnownGaps();
        var uncovered = mapped.Where(e => !covered.Contains(e)).ToList();

        var newGaps = uncovered.Where(e => !gaps.Contains(e)).ToList();
        Assert.True(newGaps.Count == 0, "Endpoints with no API test (add a test with [Covers], never a gap):\n" + string.Join('\n', newGaps));

        var closed = gaps.Where(g => !uncovered.Contains(g)).ToList();
        Assert.True(closed.Count == 0, "Remove these from tests/Api/KnownGaps.txt (covered now, or no longer mapped):\n" + string.Join('\n', closed));
    }

    [Fact]
    public void Every_covers_attribute_names_a_mapped_endpoint()
    {
        var mapped = Mapped(app.Services).ToHashSet(StringComparer.Ordinal);
        var stale = Covered().Where(c => !mapped.Contains(c)).Order(StringComparer.Ordinal).ToList();
        Assert.True(stale.Count == 0, "[Covers] names no mapped endpoint:\n" + string.Join('\n', stale));
    }
}
