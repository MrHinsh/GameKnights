using GameKnights.People.Application;
using GameKnights.People.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.People.Data;

public sealed class PeopleDbContext(DbContextOptions<PeopleDbContext> options) : OutboxDbContextBase(options)
{
    public override string Schema => "people";

    public DbSet<Person> People => Set<Person>();

    public DbSet<TestAccountLink> TestAccountLinks => Set<TestAccountLink>();

    public DbSet<AppFeedback> AppFeedback => Set<AppFeedback>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) => configurationBuilder.UseIdConverters();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Person>(e =>
        {
            e.ToTable(TableName("Person"));
            e.HasKey(p => p.Id);
            e.Property(p => p.DisplayName).HasMaxLength(Person.MaxNameLength + 40);
            e.Property(p => p.NormalizedName).HasMaxLength(Person.MaxNameLength + 40);
            e.HasIndex(p => p.NormalizedName).IsUnique();
            e.Property(p => p.Email).HasMaxLength(320);
            e.HasIndex(p => p.Email);
            e.Property(p => p.Kind).HasConversion<string>().HasMaxLength(16);
            e.Property(p => p.BggUsername).HasMaxLength(Person.MaxBggUsernameLength);
            e.Property(p => p.BgaUsername).HasMaxLength(Person.MaxBgaUsernameLength);
            e.Property(p => p.NotificationsEmail).HasMaxLength(NotificationsEmails.MaxLength);
            e.Property(p => p.NightPresentation).HasConversion(p => NightPresentationName.Of(p!.Value), s => NightPresentationName.Parse(s)).HasMaxLength(16);
            e.OwnsMany(p => p.Identities, i =>
            {
                i.ToTable(TableName("SignInIdentity"));
                i.WithOwner().HasForeignKey("PersonId");
                i.Property<int>("Id");
                i.HasKey("Id");
                i.Property(x => x.Provider).HasMaxLength(64);
                i.Property(x => x.Subject).HasMaxLength(256);
                i.HasIndex(x => new { x.Provider, x.Subject }).IsUnique();
            });
            e.Navigation(p => p.Identities).HasField("_identities");
        });
        // #113: feedback in the general form; deleted with its person (cascade), purged 365 days after GivenAt.
        modelBuilder.Entity<AppFeedback>(e =>
        {
            e.ToTable(TableName("AppFeedback"));
            e.HasKey(f => f.Id);
            e.Property(f => f.Question).HasMaxLength(Domain.AppFeedback.MaxQuestionLength);
            e.Property(f => f.Moment).HasMaxLength(Domain.AppFeedback.MaxQuestionLength);
            e.Property(f => f.Answer).HasMaxLength(Domain.AppFeedback.MaxAnswerLength);
            // Kept as UTC ticks, so the database compares it: listing by date and the yearly purge run in SQL
            // (SQLite can't compare DateTimeOffset text).
            e.Property(f => f.GivenAt).HasConversion(v => v.UtcTicks, v => new DateTimeOffset(v, TimeSpan.Zero));
            e.HasIndex(f => f.GivenAt);
            e.HasIndex(f => f.PersonId);
            e.HasOne<Person>().WithMany().HasForeignKey(f => f.PersonId).OnDelete(DeleteBehavior.Cascade);
        });

        // #113: what a merge changed in People (the night presentation the account took, the feedback moved), so an undo puts it back.
        MapMergeRecords(modelBuilder);
        modelBuilder.Entity<TestAccountLink>(e =>
        {
            e.ToTable(TableName("TestAccountLink"));
            e.HasKey(l => l.Id);
            e.HasIndex(l => l.PersonId).IsUnique();
            e.Property(l => l.Email).HasMaxLength(320);
            e.HasIndex(l => l.Email);
            e.Property(l => l.Roles).HasMaxLength(200);
            e.Property(l => l.Provider).HasMaxLength(64);
            e.Property(l => l.Subject).HasMaxLength(256);
            e.Ignore(l => l.Linked);
            e.Ignore(l => l.RoleList);
        });
    }
}

public sealed class PeopleRepository(PeopleDbContext db, RequestReads? reads = null) : IPeopleRepository
{
    private readonly RequestReads _reads = reads ?? new();

    public IOutbox Outbox => db;

    public async Task<Person?> GetAsync(PersonId id, CancellationToken ct) => await GetManyAsync([id], ct) is [var person] ? person : null;

    public Task<Person?> FindByNormalizedNameAsync(string normalizedName, CancellationToken ct) =>
        // Merged name-only members keep their row and name, and the unique index counts them: so does this.
        db.People.FirstOrDefaultAsync(p => p.NormalizedName == normalizedName, ct);

    /// <summary>Starts from the unique index on the sign-in, so only the person it belongs to is read.</summary>
    public Task<Person?> FindByIdentityAsync(string provider, string subject, CancellationToken ct) =>
        db.People.SelectMany(p => p.Identities.Where(i => i.Provider == provider && i.Subject == subject), (p, _) => p)
            .FirstOrDefaultAsync(p => p.Kind == PersonKind.Account, ct);

    public Task<Person?> FindByEmailAsync(string email, CancellationToken ct) =>
        db.People.FirstOrDefaultAsync(p => p.Email == email.Trim(), ct);

    public Task<IReadOnlyList<Person>> GetManyAsync(IReadOnlyCollection<PersonId> ids, CancellationToken ct) =>
        _reads.RowsAsync(this, ids, missing => db.People.Where(p => missing.Contains(p.Id)).ToListAsync(ct), p => p.Id);

    public async Task<IReadOnlyList<Person>> GetNameOnlyAsync(CancellationToken ct) =>
        await db.People.Where(p => p.Kind == PersonKind.NameOnly).ToListAsync(ct);

    public Task<IReadOnlyList<Person>> GetAccountsAsync(CancellationToken ct) =>
        _reads.OnceAsync<IReadOnlyList<Person>>(this, null, async () => await db.People.Where(p => p.Kind == PersonKind.Account).ToListAsync(ct));

    public Task<int> CountPeopleAsync(CancellationToken ct) =>
        db.People.CountAsync(p => p.Kind == PersonKind.Account || p.MergedInto == null, ct);

    public void Add(Person person) => db.People.Add(person);

    public Task<TestAccountLink?> GetTestLinkAsync(PersonId person, CancellationToken ct) =>
        db.TestAccountLinks.FirstOrDefaultAsync(l => l.PersonId == person, ct);

    public Task<TestAccountLink?> FindWaitingTestLinkAsync(string email, CancellationToken ct) =>
        db.TestAccountLinks.FirstOrDefaultAsync(l => l.Email == email && l.Subject == null, ct);

    public void AddTestLink(TestAccountLink link) => db.TestAccountLinks.Add(link);

    public Task<bool> HasMergedIntoAsync(PersonId account, CancellationToken ct) =>
        db.People.AnyAsync(p => p.MergedInto == account, ct);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task<bool> SaveNameAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            // Two people gave the same new name at once, and each saw it free. The database keeps names unique.
            var saving = db.ChangeTracker.Entries<Person>().Where(e => e.State is EntityState.Added or EntityState.Modified).Select(e => e.Entity).ToList();
            foreach (var person in saving)
            {
                if (await db.People.AsNoTracking().AnyAsync(p => p.NormalizedName == person.NormalizedName && p.Id != person.Id, ct))
                {
                    db.ForgetLoaded();
                    return false;
                }
            }

            throw;
        }
    }
}

public sealed class AppFeedbackRepository(PeopleDbContext db) : IAppFeedbackRepository
{
    public void Add(AppFeedback feedback) => db.AppFeedback.Add(feedback);

    public async Task<IReadOnlyList<AppFeedback>> ListAsync(DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        // GivenAt is stored as UTC ticks, so the filter and the order run in SQL.
        var query = db.AppFeedback.AsNoTracking();
        if (from is { } f0)
        {
            query = query.Where(f => f.GivenAt >= f0);
        }

        if (to is { } t0)
        {
            query = query.Where(f => f.GivenAt < t0);
        }

        return await query.OrderByDescending(f => f.GivenAt).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AppFeedback>> ForPersonAsync(PersonId person, CancellationToken ct) =>
        await db.AppFeedback.Where(f => f.PersonId == person).ToListAsync(ct);

    /// <summary>Deletes in the database, one statement: nothing is loaded.</summary>
    public Task<int> DeleteGivenBeforeAsync(DateTimeOffset cutoff, CancellationToken ct) =>
        db.AppFeedback.Where(f => f.GivenAt < cutoff).ExecuteDeleteAsync(ct);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

public static class PeopleModule
{
    public static IServiceCollection AddPeopleModule(this IServiceCollection services)
    {
        services.AddScoped<IPeopleRepository, PeopleRepository>();
        services.AddScoped<IPeopleQueries, PeopleQueries>();
        services.AddScoped<IAddNameOnlyMember, AddNameOnlyMember>();
        services.AddScoped<ISignIn, SignIn>();
        services.AddScoped<ITestAccountLinks, TestAccountLinks>();
        services.AddScoped<IApplyTestSiteData, ApplyTestSiteData>();
        services.AddScoped<IImportBggUsernames, ImportBggUsernames>();
        services.AddScoped<IMergePeople, MergePeople>();
        services.AddScoped<IRenameMember, RenameMember>();
        services.AddScoped<ClaimName>();
        services.AddScoped<IClaimName>(sp => sp.GetRequiredService<ClaimName>());
        services.AddScoped<IUndoMerge>(sp => sp.GetRequiredService<ClaimName>());
        services.AddScoped<IClaimNotices>(sp => sp.GetRequiredService<ClaimName>());
        services.AddScoped<IMyAccount, MyAccount>();
        services.AddScoped<INightPresentations, NightPresentations>();
        services.AddScoped<IAppFeedbackRepository, AppFeedbackRepository>();
        services.AddScoped<IGiveAppFeedback, GiveAppFeedback>();
        services.AddScoped<IAppFeedbackQueries, AppFeedbackQueries>();
        services.AddScoped<IPurgeAppFeedback, PurgeAppFeedback>();
        services.AddScoped<IMergeRecords<Person>>(sp => new MergeRecords<Person>(sp.GetRequiredService<PeopleDbContext>()));
        services.AddScoped<IMergeRecords<AppFeedback>>(sp => new MergeRecords<AppFeedback>(sp.GetRequiredService<PeopleDbContext>()));
        services.AddScoped<IDomainEventHandler<PeopleMerged>, RepointMergedAppFeedback>();
        services.AddScoped<IDomainEventHandler<NameClaimUndone>, UndoMergedAppFeedback>();
        return services;
    }
}
