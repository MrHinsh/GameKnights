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

public sealed class MembershipRepository(MembershipDbContext db) : IMembershipRepository
{
    public IOutbox Outbox => db;

    public async Task<ClubSettings> GetSettingsAsync(CancellationToken ct)
    {
        var settings = db.Settings.Local.FirstOrDefault() ?? await db.Settings.FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new ClubSettings();
            db.Settings.Add(settings);
        }

        return settings;
    }

    public Task<ClubMembership?> GetMembershipAsync(PersonId person, CancellationToken ct) =>
        db.Memberships.FirstOrDefaultAsync(m => m.PersonId == person, ct);

    public async Task<IReadOnlyList<ClubMembership>> GetActiveOrganisersAsync(CancellationToken ct) =>
        await db.Memberships.Where(m => m.Role == Role.Organiser).ToListAsync(ct);

    public async Task<IReadOnlyList<ClubMembership>> GetNewcomerMarkedAsync(CancellationToken ct) =>
        await db.Memberships.Where(m => m.NewcomerMark != null).ToListAsync(ct);

    public void Add(ClubMembership membership) => db.Memberships.Add(membership);

    public void Remove(ClubMembership membership) => db.Memberships.Remove(membership);

    public void AddAudit(AuditEntry entry) => db.Audit.Add(entry);

    public Task<bool> AuditExistsAsync(Guid eventId, CancellationToken ct) => db.Audit.AnyAsync(a => a.EventId == eventId, ct);

    public async Task<IReadOnlyList<AuditEntry>> GetAuditAsync(int take, CancellationToken ct) =>
        await db.Audit.OrderByDescending(a => a.Id).Take(take).ToListAsync(ct);

    /// <summary>
    /// Night, person and kind are filtered in the database. With no date range and no search, the database also
    /// counts and pages. A date range or a search runs in memory (SQLite cannot compare DateTimeOffset, and the
    /// shown text is worked out here) over at most the newest <see cref="AuditScanLimit"/> entries the database
    /// filters leave, so no request reads the whole trail.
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
        var matching = (await q.Take(AuditScanLimit).ToListAsync(ct))
            .Where(a => InRange(a.At, filter))
            .Where(a => search is null || Shows(a, search, filter, zone))
            .ToList();
        return (matching.Skip(filter.Skip).Take(filter.Take).ToList(), matching.Count);
    }

    /// <summary>The most entries a date range or a search looks through, newest first.</summary>
    public const int AuditScanLimit = 5000;

    /// <summary>Every id an actor or a subject part names, in the same entries a search looks through.</summary>
    public async Task<IReadOnlyCollection<Guid>> FindAuditIdsAsync(AuditFilter filter, CancellationToken ct)
    {
        var window = await Filtered(filter).OrderByDescending(a => a.Id).Take(AuditScanLimit)
            .Select(a => new { a.Actor, a.Subject, a.At }).ToListAsync(ct);
        var ids = new HashSet<Guid>();
        foreach (var a in window.Where(a => InRange(a.At, filter)))
        {
            if (a.Actor is { } actor)
            {
                ids.Add(actor.Value);
            }

            foreach (var part in a.Subject.Split('/'))
            {
                if (Guid.TryParse(part, out var g))
                {
                    ids.Add(g);
                }
            }
        }

        return ids;
    }

    private static bool InRange(DateTimeOffset at, AuditFilter filter) =>
        (filter.From is not { } from || at >= from) && (filter.To is not { } to || at < to);

    /// <summary>The night, person and kind filters, which the database runs.</summary>
    private IQueryable<AuditEntry> Filtered(AuditFilter filter)
    {
        var q = db.Audit.AsNoTracking().AsQueryable();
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

        if (a.Actor is { } actor ? ids.Contains(actor.Value) : a.Channel == Channel.OpenLink ? filter.SearchClubLink : filter.SearchTheApp)
        {
            return true;
        }

        if (a.Subject.Split('/').Any(part => Guid.TryParse(part, out var g) ? ids.Contains(g) : Has(part)))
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
