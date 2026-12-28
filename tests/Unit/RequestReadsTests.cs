using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.Tests.Unit;

/// <summary>#45: one API request reads the same rows once, and never answers with what was there before a save or a turn.</summary>
public sealed class RequestReadsTests : IAsyncLifetime
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-reads-{Guid.NewGuid():N}.db");
    private int _reads;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Note
    {
        public int Id { get; set; }
        public string Text { get; set; } = "";
    }

    private sealed class NotesContext(DbContextOptions<NotesContext> options) : OutboxDbContextBase(options)
    {
        public override string Schema => "notes";
        public DbSet<Note> Notes => Set<Note>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Note>().ToTable(TableName("Note"));
        }
    }

    private NotesContext Open() => new(new DbContextOptionsBuilder<NotesContext>().UseSqlite($"Data Source={_db}").Options);

    public async ValueTask InitializeAsync()
    {
        await using var db = Open();
        await db.Database.EnsureCreatedAsync(Ct);
        db.Notes.Add(new Note { Id = 1, Text = "first" });
        await db.SaveChangesAsync(Ct);
    }

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _db, _db + "-wal", _db + "-shm" })
        {
            File.Delete(f);
        }

        return ValueTask.CompletedTask;
    }

    private Task<string> TextAsync(RequestReads reads, NotesContext db) => reads.OnceAsync(this, 1, () =>
    {
        _reads++;
        return db.Notes.AsNoTracking().Where(n => n.Id == 1).Select(n => n.Text).FirstAsync(Ct);
    });

    private static async Task ChangeAsync(NotesContext db, string text)
    {
        (await db.Notes.FirstAsync(n => n.Id == 1, Ct)).Text = text;
        await db.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task A_request_reads_the_same_row_once()
    {
        await using var db = Open();
        var reads = new RequestReads();
        using var request = reads.Begin();

        Assert.Equal("first", await TextAsync(reads, db));
        Assert.Equal("first", await TextAsync(reads, db));

        Assert.Equal(1, _reads);
    }

    [Fact]
    public async Task After_a_save_the_request_reads_what_is_stored_now()
    {
        await using var db = Open();
        var reads = new RequestReads();
        using var request = reads.Begin();
        await TextAsync(reads, db);

        await ChangeAsync(db, "second");

        Assert.Equal("second", await TextAsync(reads, db));
    }

    [Fact]
    public async Task A_save_with_nothing_to_store_keeps_what_was_read()
    {
        await using var db = Open();
        var reads = new RequestReads();
        using var request = reads.Begin();
        await TextAsync(reads, db);

        await db.SaveChangesAsync(Ct);
        await TextAsync(reads, db);

        Assert.Equal(1, _reads);
    }

    [Fact]
    public async Task Rows_the_context_forgot_are_read_again()
    {
        await using var db = Open();
        var reads = new RequestReads();
        using var request = reads.Begin();
        await TextAsync(reads, db);

        db.ForgetLoaded();
        await TextAsync(reads, db);

        Assert.Equal(2, _reads);
    }

    [Fact]
    public async Task A_save_in_a_scope_of_its_own_counts_too()
    {
        await using var db = Open();
        var reads = new RequestReads();
        using var request = reads.Begin();
        await TextAsync(reads, db);

        await using (var own = Open())
        {
            await ChangeAsync(own, "second");
        }

        Assert.Equal("second", await TextAsync(reads, db));
    }

    [Fact]
    public async Task A_turn_reads_what_is_stored_when_it_starts()
    {
        await using var db = Open();
        var reads = new RequestReads();
        using var request = reads.Begin();
        await TextAsync(reads, db);
        await ChangeElsewhereAsync("second");
        Assert.Equal("first", await TextAsync(reads, db)); // Another request's save: this one keeps what it read.

        var inTurn = await db.InTurnAsync(() => TextAsync(reads, db), Ct);

        Assert.Equal("second", inTurn);
    }

    [Fact]
    public async Task After_a_turn_that_was_refused_the_request_reads_again()
    {
        await using var db = Open();
        var reads = new RequestReads();
        using var request = reads.Begin();
        await db.InTurnAsync(() => TextAsync(reads, db), Ct);

        await TextAsync(reads, db);

        Assert.Equal(2, _reads);
    }

    [Fact]
    public async Task What_was_read_while_something_was_saved_is_not_kept()
    {
        await using var db = Open();
        var reads = new RequestReads();
        using var request = reads.Begin();
        await reads.OnceAsync(this, 1, async () =>
        {
            await ChangeAsync(db, "second");
            return "first";
        }, nameof(TextAsync));

        Assert.Equal("second", await TextAsync(reads, db));
    }

    [Fact]
    public async Task Outside_an_API_request_every_read_reaches_the_database()
    {
        await using var db = Open();
        var reads = new RequestReads();
        await TextAsync(reads, db);
        await TextAsync(reads, db);
        Assert.Equal(2, _reads);

        reads.Begin().Dispose();
        await TextAsync(reads, db);
        await TextAsync(reads, db);

        Assert.Equal(4, _reads);
    }

    [Fact]
    public async Task Only_the_ids_not_read_yet_are_asked_for()
    {
        var reads = new RequestReads();
        using var request = reads.Begin();
        var asked = new List<string>();
        Task<IReadOnlyList<(int Id, string Row)>> Rows(params int[] ids) => reads.RowsAsync(this, ids, missing =>
        {
            asked.Add(string.Join(",", missing));
            return Task.FromResult(missing.Where(i => i != 9).SelectMany(i => new[] { (i, "a"), (i, "b") }).ToList());
        }, r => r.Item1, "Rows");

        Assert.Equal(2, (await Rows(1, 9)).Count);
        Assert.Equal([(9, "none")], (await Rows(9)).DefaultIfEmpty((9, "none")));
        Assert.Equal([(2, "a"), (2, "b"), (1, "a"), (1, "b")], await Rows(2, 1, 2, 9));
        Assert.Empty(await Rows());

        Assert.Equal(["1,9", "2"], asked);
    }

    [Fact]
    public async Task One_repository_never_gets_anothers_rows()
    {
        var reads = new RequestReads();
        using var request = reads.Begin();

        Assert.Equal("mine", await reads.OnceAsync(this, 1, () => Task.FromResult("mine"), "Get"));
        Assert.Equal("theirs", await reads.OnceAsync(new Note(), 1, () => Task.FromResult("theirs"), "Get"));
    }

    /// <summary>Saves as another request would: this request's reads don't hear of it.</summary>
    private async Task ChangeElsewhereAsync(string text)
    {
        Task other;
        using (ExecutionContext.SuppressFlow())
        {
            other = Task.Run(async () =>
            {
                await using var db = Open();
                (await db.Notes.FirstAsync(n => n.Id == 1)).Text = text;
                await db.SaveChangesAsync();
            }, CancellationToken.None);
        }

        await other;
    }
}
