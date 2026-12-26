using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Library.Domain;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GameKnights.Tests.Integration;

/// <summary>
/// FR-006a (#113): a merge of two people's BGG collections, and its undo, through the real store. Each is saved whole or not
/// at all, so one that fails part of the way can be done again.
/// </summary>
[Trait("Category", "Integration")]
public sealed class MergedCollectionsTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);
    private readonly SqliteConnection _file = new("DataSource=:memory:");
    private readonly FailingSave _saves = new();
    private readonly PersonId _name = PersonId.New(), _account = PersonId.New();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private GamesDbContext NewContext() => new(new DbContextOptionsBuilder<GamesDbContext>().UseSqlite(_file).AddInterceptors(_saves).Options);

    public MergedCollectionsTests()
    {
        _file.Open();
        using var db = NewContext();
        db.Database.EnsureCreated();
        db.MemberCollections.AddRange(Of(_name, "bella", 13), Of(_account, "daisy", 822));
        db.SaveChanges();
    }

    [Fact]
    public async Task An_undo_puts_both_collections_back()
    {
        await MergeAsync();
        Assert.DoesNotContain(await StoredAsync(), c => c.StartsWith("name", StringComparison.Ordinal));

        await UndoAsync();

        Assert.Equal(["account daisy 822", "name bella 13"], await StoredAsync());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task A_merge_that_fails_at_either_save_changes_nothing_and_can_be_done_again(int failing)
    {
        // The account has no collection here, so the name-only person's moves to it in two saves.
        await using (var db = NewContext())
        {
            db.MemberCollections.Remove(await db.MemberCollections.Include(c => c.Entries).SingleAsync(c => c.PersonId == _account, Ct));
            await db.SaveChangesAsync(Ct);
        }

        _saves.FailAt(failing);
        await Assert.ThrowsAsync<InvalidOperationException>(MergeAsync);
        Assert.Equal(["name bella 13"], await StoredAsync());

        await MergeAsync();
        Assert.Equal(["account bella 13"], await StoredAsync());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task An_undo_that_fails_at_either_save_changes_nothing_and_can_be_done_again(int failing)
    {
        await MergeAsync();
        var merged = await StoredAsync();

        _saves.FailAt(failing);
        await Assert.ThrowsAsync<InvalidOperationException>(UndoAsync);
        Assert.Equal(merged, await StoredAsync());

        await UndoAsync();
        Assert.Equal(["account daisy 822", "name bella 13"], await StoredAsync());
    }

    [Fact]
    public async Task An_undo_with_another_name_still_merged_in_leaves_the_account_that_names_collection()
    {
        var other = PersonId.New();
        await using (var db = NewContext())
        {
            db.MemberCollections.Remove(await db.MemberCollections.Include(c => c.Entries).SingleAsync(c => c.PersonId == _account, Ct));
            db.MemberCollections.Add(Of(other, "callum", 11));
            await db.SaveChangesAsync(Ct);
        }

        await MergeAsync();
        await MergeAsync(other);
        Assert.Equal(["account bella 13"], await StoredAsync());

        await UndoAsync(username: null);

        Assert.Equal(["account callum 11", "name bella 13"], await StoredAsync());
    }

    /// <summary>
    /// With several names merged into an account that has no collection of its own: it has the first one's, and when that claim is
    /// undone, the one merged in latest.
    /// </summary>
    [Fact]
    public async Task An_account_with_several_names_merged_in_has_the_firsts_collection_and_after_its_undo_the_latests()
    {
        PersonId second = PersonId.New(), latest = PersonId.New();
        await using (var db = NewContext())
        {
            db.MemberCollections.Remove(await db.MemberCollections.Include(c => c.Entries).SingleAsync(c => c.PersonId == _account, Ct));
            db.MemberCollections.AddRange(Of(second, "callum", 11), Of(latest, "erin", 5));
            await db.SaveChangesAsync(Ct);
        }

        await MergeAsync();
        await MergeAsync(second);
        await MergeAsync(latest);
        Assert.Equal(["account bella 13"], await StoredAsync());

        await UndoAsync(username: null);

        Assert.Equal(["account erin 5", "name bella 13"], await StoredAsync());
    }

    private Task MergeAsync() => MergeAsync(_name);

    private async Task MergeAsync(PersonId name)
    {
        await using var db = NewContext();
        await new MoveMergedCollections(new MemberCollectionRepository(db), new MergeRecords<MemberCollection>(db), TimeProvider.System)
            .HandleAsync(new PeopleMerged(name, _account, _account, Channel.SignedIn), Ct);
    }

    private Task UndoAsync() => UndoAsync("daisy");

    private async Task UndoAsync(string? username)
    {
        await using var db = NewContext();
        await new UndoMergedCollections(new MemberCollectionRepository(db), new MergeRecords<MemberCollection>(db), new Account(username), TimeProvider.System)
            .HandleAsync(new NameClaimUndone(_account, _name, PersonId.New()), Ct);
    }

    private async Task<List<string>> StoredAsync()
    {
        await using var db = NewContext();
        return [.. (await db.MemberCollections.Include(c => c.Entries).ToListAsync(Ct))
            .Select(c => $"{(c.PersonId == _name ? "name" : "account")} {c.BggUsername} {string.Join(",", c.Entries.Select(e => e.BggId).Order())}").Order()];
    }

    private static MemberCollection Of(PersonId person, string username, int game)
    {
        var c = MemberCollection.Start(person, username, Now);
        c.Merge([new CollectionItem(game, $"Game {game}", true, true)], Now);
        return c;
    }

    private sealed class Account(string? username) : IMyAccount
    {
        public Task<MyAccountDto?> GetAsync(PersonId person, CancellationToken ct) => Task.FromResult<MyAccountDto?>(new(person, "Daisy", null, username, null, "", ""));
        public Task<Result<MyAccountDto>> SaveAsync(PersonId person, string name, string? bggUsername, CancellationToken ct, string? bgaUsername = null) => throw new NotSupportedException();
        public Task<Result<MyAccountDto>> SetNotificationsEmailAsync(PersonId person, string? email, CancellationToken ct) => throw new NotSupportedException();
    }

    /// <summary>Fails one save, counted from when it is asked to; every other save goes through.</summary>
    private sealed class FailingSave : SaveChangesInterceptor
    {
        private int _left;

        public void FailAt(int save) => _left = save;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            _left > 0 && --_left == 0 ? throw new InvalidOperationException("The save failed.") : ValueTask.FromResult(result);
    }

    public void Dispose() => _file.Dispose();
}
