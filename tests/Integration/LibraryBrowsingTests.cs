using GameKnights.Library.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #56, FR-008: browsing the collection never calls BGG. The whole host runs with counting stand-ins for the
/// collection import and the game reference wrapped around the host's own; the Collection API the page reads through calls neither.
/// </summary>
public sealed class LibraryBrowsingTests(LibraryBrowsingTests.App app) : IClassFixture<LibraryBrowsingTests.App>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Counts every call that would reach BGG.</summary>
    public sealed class CountingBgg : IGameReference, IMemberCollectionImport
    {
        private int _calls;

        public IGameReference? Reference { get; set; }

        public IMemberCollectionImport? Import { get; set; }

        public int Calls => _calls;

        public Task<IReadOnlyList<ReferenceSearchHit>> SearchAsync(string query, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            return Reference!.SearchAsync(query, ct);
        }

        public Task<GameReferenceData?> GetAsync(int bggId, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            return Reference!.GetAsync(bggId, ct);
        }

        public Task<IReadOnlyList<GameReferenceData>> GetManyAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            return Reference!.GetManyAsync(bggIds, ct);
        }

        public Task<IReadOnlyList<CollectionItem>?> ReadAsync(string bggUsername, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            return Import!.ReadAsync(bggUsername, ct);
        }
    }

    public sealed class App : ClubApp
    {
        public CountingBgg Bgg { get; } = new();

        protected override void ConfigureServices(IServiceCollection services)
        {
            // Wrap whatever the host registered, so the sample club still seeds; every call is counted.
            Wrap<IGameReference>(services, (sp, inner) => { Bgg.Reference = inner; return Bgg; });
            Wrap<IMemberCollectionImport>(services, (sp, inner) => { Bgg.Import = inner; return Bgg; });
        }

        private static void Wrap<T>(IServiceCollection services, Func<IServiceProvider, T, T> wrap)
            where T : class
        {
            var original = services.Last(d => d.ServiceType == typeof(T));
            services.Remove(original);
            services.Add(new ServiceDescriptor(typeof(T), sp =>
            {
                var inner = original.ImplementationInstance as T
                    ?? original.ImplementationFactory?.Invoke(sp) as T
                    ?? (T)ActivatorUtilities.CreateInstance(sp, original.ImplementationType!);
                return wrap(sp, inner);
            }, original.Lifetime));
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Browsing_the_collection_never_calls_BGG()
    {
        using var member = await app.SignedInAsync("Dana Player");
        var before = app.Bgg.Calls;

        // The Collection page reads through this API (HttpClubApi.GetCollectionAsync); in-process the screens have no API address.
        var api = await member.GetAsync(new Uri("/api/collection?page=1", UriKind.Relative), Ct);
        Assert.True(api.IsSuccessStatusCode, await api.Content.ReadAsStringAsync(Ct));
        var filtered = await member.GetAsync(new Uri("/api/collection?name=a&sort=wanted&page=2", UriKind.Relative), Ct);
        Assert.True(filtered.IsSuccessStatusCode, await filtered.Content.ReadAsStringAsync(Ct));

        Assert.Equal(before, app.Bgg.Calls);
    }
}
