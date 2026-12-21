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
            e.Property(p => p.DemocracyView).HasConversion<string>().HasMaxLength(16);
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

public sealed class PeopleRepository(PeopleDbContext db) : IPeopleRepository
{
    public IOutbox Outbox => db;

    public Task<Person?> GetAsync(PersonId id, CancellationToken ct) => db.People.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<Person?> FindByNormalizedNameAsync(string normalizedName, CancellationToken ct) =>
        // Merged name-only members keep their row and name, and the unique index counts them: so does this.
        db.People.FirstOrDefaultAsync(p => p.NormalizedName == normalizedName, ct);

    public async Task<Person?> FindByIdentityAsync(string provider, string subject, CancellationToken ct)
    {
        var all = await db.People.Where(p => p.Kind == PersonKind.Account).ToListAsync(ct);
        return all.FirstOrDefault(p => p.Identities.Any(i => i.Provider == provider && i.Subject == subject));
    }

    public Task<Person?> FindByEmailAsync(string email, CancellationToken ct) =>
        db.People.FirstOrDefaultAsync(p => p.Email == email.Trim(), ct);

    public async Task<IReadOnlyList<Person>> GetManyAsync(IReadOnlyCollection<PersonId> ids, CancellationToken ct) =>
        await db.People.Where(p => ids.Contains(p.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<Person>> GetNameOnlyAsync(CancellationToken ct) =>
        await db.People.Where(p => p.Kind == PersonKind.NameOnly).ToListAsync(ct);

    public async Task<IReadOnlyList<Person>> GetAccountsAsync(CancellationToken ct) =>
        await db.People.Where(p => p.Kind == PersonKind.Account).ToListAsync(ct);

    public void Add(Person person) => db.People.Add(person);

    public Task<TestAccountLink?> GetTestLinkAsync(PersonId person, CancellationToken ct) =>
        db.TestAccountLinks.FirstOrDefaultAsync(l => l.PersonId == person, ct);

    public Task<TestAccountLink?> FindWaitingTestLinkAsync(string email, CancellationToken ct) =>
        db.TestAccountLinks.FirstOrDefaultAsync(l => l.Email == email && l.Subject == null, ct);

    public void AddTestLink(TestAccountLink link) => db.TestAccountLinks.Add(link);

    public Task<bool> HasMergedIntoAsync(PersonId account, CancellationToken ct) =>
        db.People.AnyAsync(p => p.MergedInto == account, ct);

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
        services.AddScoped<IDemocracyViews, DemocracyViews>();
        return services;
    }
}
