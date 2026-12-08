using BoardGameClub.GameNights.Application;
using BoardGameClub.GameNights.Contracts;
using BoardGameClub.GameNights.Domain;
using BoardGameClub.People.Contracts;
using BoardGameClub.SharedKernel;
using BoardGameClub.SharedKernel.Adapters;
using BoardGameClub.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BoardGameClub.GameNights.Adapters;

public sealed class GameNightsDbContext(DbContextOptions<GameNightsDbContext> options) : OutboxDbContextBase(options)
{
    public override string Schema => "gamenights";

    public DbSet<GameNight> GameNights => Set<GameNight>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) => configurationBuilder.UseIdConverters();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<GameNight>(e =>
        {
            e.ToTable(TableName("GameNight"));
            e.HasKey(n => n.Id);
            e.Property(n => n.Venue).HasMaxLength(400);
            e.Property(n => n.Status).HasConversion<string>().HasMaxLength(16);
            e.HasIndex(n => n.Date);
            e.Ignore(n => n.Active);
            e.OwnsMany(n => n.Registrations, r =>
            {
                r.ToTable(TableName("Registration"));
                r.WithOwner().HasForeignKey("GameNightId");
                r.Property<int>("Id");
                r.HasKey("Id");
                r.Property(x => x.Channel).HasConversion<string>().HasMaxLength(16);
            });
            e.Navigation(n => n.Registrations).HasField("_registrations");
        });
    }
}

public sealed class GameNightRepository(GameNightsDbContext db) : IGameNightRepository
{
    public IOutbox Outbox => db;

    public Task<GameNight?> GetAsync(GameNightId id, CancellationToken ct) => db.GameNights.FirstOrDefaultAsync(n => n.Id == id, ct);

    public Task<GameNight?> GetCurrentAsync(DateOnly today, CancellationToken ct) =>
        db.GameNights.Where(n => n.Status == GameNightStatus.Open && n.Date >= today).OrderBy(n => n.Date).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<GameNight>> GetOpenAsync(CancellationToken ct) =>
        await db.GameNights.Where(n => n.Status == GameNightStatus.Open).ToListAsync(ct);

    public async Task<IReadOnlyList<GameNight>> GetWithPersonAsync(PersonId person, CancellationToken ct) =>
        await db.GameNights.Where(n => n.Registrations.Any(r => r.PersonId == person)).ToListAsync(ct);

    public void Add(GameNight night) => db.GameNights.Add(night);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

public static class GameNightsModule
{
    public static IServiceCollection AddGameNightsModule(this IServiceCollection services)
    {
        services.AddScoped<IGameNightRepository, GameNightRepository>();
        services.AddScoped<IGameNightQueries, GameNightQueries>();
        services.AddScoped<IScheduleGameNight, ScheduleGameNightUseCase>();
        services.AddScoped<IRegister, RegisterUseCase>();
        services.AddScoped<IManageOpenLink, ManageOpenLink>();
        services.AddScoped<IDomainEventHandler<PeopleMerged>, RepointMergedRegistrations>();
        return services;
    }
}
