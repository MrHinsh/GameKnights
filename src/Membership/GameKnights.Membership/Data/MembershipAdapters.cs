using GameKnights.Membership.Application;
using GameKnights.Membership.Contracts;
using GameKnights.Membership.Domain;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Membership.Data;

public sealed class MembershipDbContext(DbContextOptions<MembershipDbContext> options) : OutboxDbContextBase(options)
{
    public override string Schema => "membership";

    /// <summary>Where SQLite records applied migrations; one table per module, as all share one file.</summary>
    public const string MigrationsTable = "membership___Migrations";

    public DbSet<ClubSettings> Settings => Set<ClubSettings>();
    public DbSet<ClubMembership> Memberships => Set<ClubMembership>();
    public DbSet<AuditEntry> Audit => Set<AuditEntry>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) => configurationBuilder.UseIdConverters();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<ClubSettings>(e =>
        {
            e.ToTable(TableName("ClubSettings"));
            e.HasKey(s => s.Id);
            e.Property(s => s.Id).ValueGeneratedNever();
            e.Property(s => s.Name).HasMaxLength(120);
            e.Property(s => s.Venue).HasMaxLength(400);
            e.Property(s => s.TimeZone).HasMaxLength(64);
            e.Property(s => s.MeetingDay).HasConversion<string>().HasMaxLength(10);
            e.Property(s => s.WelcomeMarkdown).HasMaxLength(WelcomeContent.MaxMarkdown).HasDefaultValue("");
            e.Property(s => s.WelcomeLinks).HasMaxLength(10000).HasDefaultValue("");
            e.Property(s => s.Cost).HasMaxLength(WelcomeContent.MaxCost).HasDefaultValue("");
            e.Property(s => s.MapLink).HasMaxLength(WelcomeContent.MaxAddress).HasDefaultValue("");
            e.Property(s => s.Theme).HasConversion<string>().HasMaxLength(16).HasDefaultValue(ClubTheme.Neutral).HasSentinel(ClubTheme.Neutral);
            // Option names per slot; an existing club keeps today's options.
            e.Property(s => s.SelectionMode).HasMaxLength(64).HasDefaultValue("Democracy");
            e.Property(s => s.TableBuilding).HasMaxLength(64).HasDefaultValue("ByHand");
            e.Property(s => s.NewcomerNights).HasDefaultValue(3).HasSentinel(-1);
            // #113: an existing club starts on the whole night with the switch offered (the migration sets both for its row).
            e.Property(s => s.NightPresentation).HasConversion(p => NightPresentationName.Of(p), s => NightPresentationName.Parse(s) ?? NightPresentation.WholeNight).HasMaxLength(16);
            foreach (var p in new[] { nameof(ClubSettings.BordaFirst), nameof(ClubSettings.BordaSecond), nameof(ClubSettings.BordaThird), nameof(ClubSettings.BordaOk) })
            {
                e.Property(p).HasPrecision(5, 2);
            }
        });
        modelBuilder.Entity<ClubMembership>(e =>
        {
            e.ToTable(TableName("Membership"));
            e.HasKey(m => m.PersonId);
            e.Property(m => m.Role).HasConversion<string>().HasMaxLength(16);
        });
        modelBuilder.Entity<AuditEntry>(e =>
        {
            e.ToTable(TableName("AuditEntry"));
            e.HasKey(a => a.Id);
            e.HasIndex(a => a.EventId).IsUnique();
            e.Property(a => a.Channel).HasConversion<string>().HasMaxLength(16);
            e.Property(a => a.Action).HasMaxLength(64);
            e.Property(a => a.Subject).HasMaxLength(128);
            e.Property(a => a.Origin).HasConversion<string>().HasMaxLength(16);
            e.Property(a => a.Visibility).HasConversion<string>().HasMaxLength(16);
        });
        MapMergeRecords(modelBuilder);
    }
}

public sealed class MembershipRepository(MembershipDbContext db, RequestReads? reads = null) : IMembershipRepository
{
    private readonly RequestReads _reads = reads ?? new();

    public IOutbox Outbox => db;

    public async Task<ClubSettings> GetSettingsAsync(CancellationToken ct)
    {
        var settings = db.HeldRow<ClubSettings>() ?? await db.Settings.FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new ClubSettings();
            db.Settings.Add(settings);
        }

        return settings;
    }

    public async Task<ClubMembership?> GetMembershipAsync(PersonId person, CancellationToken ct) => await GetMembershipsAsync([person], ct) is [var membership] ? membership : null;

    public Task<IReadOnlyList<ClubMembership>> GetMembershipsAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct) =>
        _reads.RowsAsync(this, people, missing => db.Memberships.Where(m => missing.Contains(m.PersonId)).ToListAsync(ct), m => m.PersonId);

    public async Task<IReadOnlyList<ClubMembership>> GetActiveOrganisersAsync(CancellationToken ct) =>
        await db.Memberships.Where(m => m.Role == Role.Organiser).ToListAsync(ct);

    public Task<int> CountSystemAdminsAsync(CancellationToken ct) => db.Memberships.CountAsync(m => m.IsSystemAdmin, ct);

    public async Task<IReadOnlyList<ClubMembership>> GetNewcomerMarkedAsync(CancellationToken ct) =>
        await db.Memberships.Where(m => m.NewcomerMark != null).ToListAsync(ct);

    public void Add(ClubMembership membership) => db.Memberships.Add(membership);

    public void Remove(ClubMembership membership) => db.Memberships.Remove(membership);

    public void AddAudit(AuditEntry entry) => db.Audit.Add(entry);

    public Task<bool> AuditExistsAsync(Guid eventId, CancellationToken ct) => db.Audit.AnyAsync(a => a.EventId == eventId, ct);

    public async Task<IReadOnlyList<AuditEntry>> GetAuditAsync(int take, CancellationToken ct) =>
        await db.Audit.OrderByDescending(a => a.Id).Take(take).ToListAsync(ct);

    /// <summary>
    /// Night, person, kind and (to within a day either side) the date range are filtered in the database. With no
    /// search and no date range, the database also counts and pages. Otherwise the remaining entries are streamed
    /// one at a time, never held all at once: each is checked for the exact date range (SQLite cannot compare
    /// DateTimeOffset) and the search (the shown text is worked out here), only the ids of those that match are
    /// kept, and the page asked for is then read by id. Every matching entry counts, however old.
    /// </summary>
    public async Task<(IReadOnlyList<AuditEntry> Entries, int Total)> FindAuditAsync(AuditFilter filter, CancellationToken ct)
    {
        var q = Filtered(filter).OrderByDescending(a => a.Id);
        var search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim();
        if (search is null && filter.From is null && filter.To is null)
        {
            return (await q.Skip(filter.Skip).Take(filter.Take).ToListAsync(ct), await q.CountAsync(ct));
        }

        var zone = search is not null && filter.SearchZone is { } z ? TimeZoneInfo.FindSystemTimeZoneById(z) : null;
        var matching = new List<long>();
        await foreach (var a in q.AsAsyncEnumerable().WithCancellation(ct))
        {
            if (InRange(a.At, filter) && (search is null || Shows(a, search, filter, zone)))
            {
                matching.Add(a.Id);
            }
        }

        var page = matching.Skip(filter.Skip).Take(filter.Take).ToList();
        var entries = await db.Audit.AsNoTracking().Where(a => page.Contains(a.Id)).OrderByDescending(a => a.Id).ToListAsync(ct);
        return (entries, matching.Count);
    }

    /// <summary>Every id an actor or a subject part names, as the entry holds it, in the entries the filter matches (its search ignored).</summary>
    public async Task<IReadOnlyCollection<string>> FindAuditIdsAsync(AuditFilter filter, CancellationToken ct)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        await foreach (var a in Filtered(filter).Select(a => new { a.Actor, a.Subject, a.At }).AsAsyncEnumerable().WithCancellation(ct))
        {
            if (!InRange(a.At, filter))
            {
                continue;
            }

            if (a.Actor is { } actor)
            {
                ids.Add(actor.ToString());
            }

            foreach (var part in a.Subject.Split('/'))
            {
                if (Guid.TryParse(part, out _))
                {
                    ids.Add(part);
                }
            }
        }

        return ids;
    }

    private static bool InRange(DateTimeOffset at, AuditFilter filter) =>
        (filter.From is not { } from || at >= from) && (filter.To is not { } to || at < to);

    /// <summary>
    /// The night, person and kind filters, and the date range widened by a day either side, which the database runs.
    /// SQLite holds an instant as its local text ("yyyy-MM-dd HH:mm:ss..." then the offset), which no offset moves by
    /// more than 14 hours, so comparing that text with bounds a day wider never drops an entry in range; the exact
    /// range is then checked on each entry.
    /// </summary>
    private IQueryable<AuditEntry> Filtered(AuditFilter filter)
    {
        var q = db.Audit.AsNoTracking().AsQueryable();
        if (filter.From is not null || filter.To is not null)
        {
            var table = db.Model.FindEntityType(typeof(AuditEntry))!.GetTableName();
            var lo = (filter.From ?? DateTimeOffset.MinValue.AddDays(1)).UtcDateTime.AddDays(-1).ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
            var hi = (filter.To ?? DateTimeOffset.MaxValue.AddDays(-1)).UtcDateTime.AddDays(1).ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
            // The table name is the model's own, never input; the bounds are parameters.
            var sql = "SELECT * FROM \"" + table + "\" WHERE \"At\" >= {0} AND \"At\" <= {1}";
            q = db.Audit.FromSqlRaw(sql, lo, hi).AsNoTracking();
        }

        if (!string.IsNullOrEmpty(filter.SubjectPrefix))
        {
            q = q.Where(a => a.Subject.StartsWith(filter.SubjectPrefix));
        }

        if (filter.Person is { } person)
        {
            var id = person.ToString();
            q = q.Where(a => a.Actor == person || a.Subject.Contains(id));
        }

        if (!string.IsNullOrEmpty(filter.Action))
        {
            q = q.Where(a => a.Action == filter.Action);
        }

        return q;
    }

    private static readonly System.Globalization.CultureInfo En = System.Globalization.CultureInfo.GetCultureInfo("en-GB");

    /// <summary>Whether the entry's shown text contains the search; a raw id is matched only whole, through SearchIds.</summary>
    private static bool Shows(AuditEntry a, string search, AuditFilter filter, TimeZoneInfo? zone)
    {
        bool Has(string? text) => text is not null && text.Contains(search, StringComparison.CurrentCultureIgnoreCase);
        var ids = filter.SearchIds ?? [];
        if (Has(a.Action)
            || ((filter.SearchRestricted || a.Visibility != AuditVisibility.Restricted) && (Has(a.Before) || Has(a.After))))
        {
            return true;
        }

        if (a.Actor is { } actor ? ids.Contains(actor.ToString()) : a.Channel == Channel.OpenLink ? filter.SearchClubLink : filter.SearchTheApp)
        {
            return true;
        }

        if (a.Subject.Split('/').Any(part => Guid.TryParse(part, out _) ? ids.Contains(part) : Has(part)))
        {
            return true;
        }

        return zone is not null && Has(TimeZoneInfo.ConvertTime(a.At, zone).ToString("ddd d MMM yyyy, HH:mm", En));
    }

    public async Task<IReadOnlyList<string>> GetAuditActionsAsync(CancellationToken ct) =>
        await db.Audit.Select(a => a.Action).Distinct().OrderBy(a => a).ToListAsync(ct);

    /// <summary>
    /// Joining is done from two places that can race: straight away (the club import, the club link) and by
    /// the handler of the name-only member's event. A person is a member once; if another writer got there
    /// first, this one's new membership is dropped and the rest is saved.
    /// </summary>
    public async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            if (!await DropMembershipsAlreadyThereAsync(ct))
            {
                throw;
            }

            await db.SaveChangesAsync(ct);
        }
    }

    private async Task<bool> DropMembershipsAlreadyThereAsync(CancellationToken ct)
    {
        var dropped = false;
        foreach (var entry in db.ChangeTracker.Entries<ClubMembership>().Where(e => e.State == EntityState.Added).ToList())
        {
            var person = entry.Entity.PersonId;
            if (await db.Memberships.AsNoTracking().AnyAsync(m => m.PersonId == person, ct))
            {
                entry.State = EntityState.Detached;
                dropped = true;
            }
        }

        return dropped;
    }
}

public static class MembershipModule
{
    public static IServiceCollection AddMembershipModule(this IServiceCollection services)
    {
        services.AddScoped<IMembershipRepository, MembershipRepository>();
        services.AddScoped<ImportRun>();
        services.AddScoped<IActAsImporter>(sp => sp.GetRequiredService<ImportRun>());
        services.AddScoped<IMembershipQueries, MembershipQueries>();
        services.AddScoped<IChangeClubSettings, ChangeClubSettings>();
        services.AddScoped<ISetUpTheClub, SetUpTheClub>();
        services.AddScoped<IJoinTheClub, JoinTheClub>();
        services.AddScoped<IChangeRole, ChangeRole>();
        services.AddScoped<IMarkNewcomers, MarkNewcomers>();
        services.AddSystemAdmins();
        services.AddScoped<IClubLink, Membership.Application.Joining.ClubLink>();
        services.AddScoped<IDomainEventHandler<IAuditableEvent>, WriteAuditTrail>();
        services.AddScoped<IDomainEventHandler<NameOnlyMemberAdded>, RecordNameOnlyMember>();
        services.AddScoped<IMergeRecords<ClubMembership>>(sp => new MergeRecords<ClubMembership>(sp.GetRequiredService<MembershipDbContext>()));
        services.AddScoped<IDomainEventHandler<PeopleMerged>, EndMergedMembership>();
        services.AddScoped<IDomainEventHandler<NameClaimUndone>, UndoMergedMembership>();
        services.AddScoped<IDomainEventHandler<TestAccountLinked>, ApplyTestAccountRoles>();
        return services;
    }
}
