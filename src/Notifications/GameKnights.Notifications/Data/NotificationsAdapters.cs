using GameKnights.GameNights.Contracts;
using GameKnights.Notifications.Application;
using GameKnights.Notifications.Contracts;
using GameKnights.Notifications.Domain;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Notifications.Data;

public sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : OutboxDbContextBase(options)
{
    public override string Schema => "notifications";

    public DbSet<ChannelPreference> Preferences => Set<ChannelPreference>();
    public DbSet<Message> Messages => Set<Message>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) => configurationBuilder.UseIdConverters();

    private static string ToText(List<MessageKind> kinds) => string.Join(',', kinds.Order());

    private static List<MessageKind> FromText(string text) =>
        text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<MessageKind>).ToList();

    private static readonly ValueComparer<List<MessageKind>> KindsComparer = new(
        (a, b) => ToText(a!) == ToText(b!),
        v => ToText(v).GetHashCode(StringComparison.Ordinal),
        v => v.ToList());

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<ChannelPreference>(e =>
        {
            e.ToTable(TableName("ChannelPreference"));
            e.HasKey(p => p.PersonId);
            e.Property(p => p.Off).HasConversion(v => ToText(v), v => FromText(v), KindsComparer).HasMaxLength(200).IsRequired();
        });
        modelBuilder.Entity<Message>(e =>
        {
            e.ToTable(TableName("Message"));
            e.HasKey(m => m.Id);
            e.HasIndex(m => new { m.EventId, m.PersonId }).IsUnique();
            e.Property(m => m.Kind).HasConversion<string>().HasMaxLength(40);
            e.Property(m => m.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(m => m.Link).HasMaxLength(2000);
            e.Property(m => m.Address).HasMaxLength(320);
            e.Property(m => m.Subject).HasMaxLength(300);
            e.HasIndex(m => new { m.Status, m.QueuedAt });
        });
    }
}

public sealed class NotificationsRepository(NotificationsDbContext db) : INotificationsRepository
{
    public Task<ChannelPreference?> GetPreferenceAsync(PersonId person, CancellationToken ct) =>
        db.Preferences.FirstOrDefaultAsync(p => p.PersonId == person, ct);

    public async Task<IReadOnlyList<ChannelPreference>> GetPreferencesAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct) =>
        await db.Preferences.Where(p => people.Contains(p.PersonId)).ToListAsync(ct);

    public void Add(ChannelPreference preference) => db.Preferences.Add(preference);

    public Task<bool> WasSentAsync(Guid eventId, PersonId person, CancellationToken ct) =>
        db.Messages.AnyAsync(m => m.EventId == eventId && m.PersonId == person, ct);

    public void Add(Message message) => db.Messages.Add(message);

    // Ordered in memory: SQLite can't order by DateTimeOffset. Pending messages are few.
    public async Task<IReadOnlyList<Message>> GetPendingAsync(int max, CancellationToken ct) =>
        (await db.Messages.Where(m => m.Status == MessageStatus.Pending).ToListAsync(ct)).OrderBy(m => m.QueuedAt).Take(max).ToList();

    public GameKnights.SharedKernel.Events.IOutbox Outbox => db;

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

public static class NotificationsModule
{
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services)
    {
        services.AddScoped<INotificationsRepository, NotificationsRepository>();
        services.AddScoped<IChannelPreferences, ChannelPreferences>();
        services.AddScoped<ISetMemberEmails, SetMemberEmails>();
        services.AddScoped<SendMessages>();
        services.AddScoped<DeliverMessages>();
        services.AddScoped<IDomainEventHandler<PhaseOpened>, TellMembersPhaseOpened>();
        services.AddScoped<IDomainEventHandler<PhaseClosingSoon>, TellMembersPhaseClosingSoon>();
        services.AddScoped<IDomainEventHandler<TablesPublished>, TellSeatedTablesPublished>();
        services.AddScoped<IDomainEventHandler<GameNightCancelled>, TellRegisteredNightCancelled>();
        services.AddScoped<IDomainEventHandler<GameNightMoved>, TellRegisteredNightMoved>();
        return services;
    }
}
