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
    public DbSet<EmailSetup> EmailSetups => Set<EmailSetup>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();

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
            e.Property(p => p.BrowserOn).HasConversion(v => ToText(v), v => FromText(v), KindsComparer).HasMaxLength(200).IsRequired();
        });
        modelBuilder.Entity<PushSubscription>(e =>
        {
            e.ToTable(TableName("PushSubscription"));
            e.HasKey(s => s.Id);
            e.Property(s => s.Id).ValueGeneratedNever();
            e.Property(s => s.Endpoint).HasMaxLength(PushSubscription.MaxEndpointLength);
            e.Property(s => s.P256dh).HasMaxLength(200);
            e.Property(s => s.Auth).HasMaxLength(100);
            e.HasIndex(s => s.PersonId);
        });
        modelBuilder.Entity<Message>(e =>
        {
            e.ToTable(TableName("Message"));
            e.HasKey(m => m.Id);
            // One email per event and person, and one browser notification per event and browser (Address is its subscription).
            e.HasIndex(m => new { m.EventId, m.PersonId, m.Channel, m.Address }).IsUnique();
            e.Property(m => m.Kind).HasConversion<string>().HasMaxLength(40);
            e.Property(m => m.Channel).HasConversion<string>().HasMaxLength(20);
            e.Property(m => m.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(m => m.Link).HasMaxLength(2000);
            e.Property(m => m.Address).HasMaxLength(320);
            e.Property(m => m.Subject).HasMaxLength(300);
            e.HasIndex(m => new { m.Status, m.QueuedAt });
        });
        modelBuilder.Entity<EmailSetup>(e =>
        {
            e.ToTable(TableName("EmailSetup"));
            e.HasKey(s => s.Key);
            e.Property(s => s.Key).ValueGeneratedNever();
            e.Property(s => s.Host).HasMaxLength(253);
            e.Property(s => s.From).HasMaxLength(320);
            e.Property(s => s.UserName).HasMaxLength(320);
            e.Property(s => s.ProtectedPassword).HasMaxLength(4000);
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
        db.Messages.AnyAsync(m => m.EventId == eventId && m.PersonId == person && m.Channel == MessageChannel.Email, ct);

    public void Add(Message message) => db.Messages.Add(message);

    // Ordered in memory: SQLite can't order by DateTimeOffset. Pending messages are few.
    public async Task<IReadOnlyList<Message>> GetPendingAsync(int max, CancellationToken ct) =>
        (await db.Messages.Where(m => m.Status == MessageStatus.Pending).ToListAsync(ct)).OrderBy(m => m.QueuedAt).Take(max).ToList();

    public GameKnights.SharedKernel.Events.IOutbox Outbox => db;

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

/// <summary>People's browser push subscriptions.</summary>
public sealed class PushSubscriptions(NotificationsDbContext db) : IPushSubscriptions
{
    public async Task<IReadOnlyList<PushSubscription>> GetForAsync(PersonId person, CancellationToken ct) =>
        await db.PushSubscriptions.Where(s => s.PersonId == person).ToListAsync(ct);

    public Task<PushSubscription?> GetAsync(Guid id, CancellationToken ct) => db.PushSubscriptions.FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken ct) =>
        db.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == endpoint, ct);

    public Task<bool> WasPushedAsync(Guid eventId, PersonId person, Guid subscription, CancellationToken ct)
    {
        var address = subscription.ToString();
        return db.Messages.AnyAsync(m => m.EventId == eventId && m.PersonId == person && m.Channel == MessageChannel.Browser && m.Address == address, ct);
    }

    public void Add(PushSubscription subscription) => db.PushSubscriptions.Add(subscription);

    public void Remove(PushSubscription subscription) => db.PushSubscriptions.Remove(subscription);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

/// <summary>The club's one mail account row.</summary>
public sealed class EmailSetupStore(NotificationsDbContext db) : IEmailSetupStore
{
    public Task<EmailSetup?> GetAsync(CancellationToken ct) => db.EmailSetups.FirstOrDefaultAsync(s => s.Key == EmailSetup.TheKey, ct);

    public void Add(EmailSetup setup) => db.EmailSetups.Add(setup);

    public IOutbox Outbox => db;

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

/// <summary>Club secrets entered in the app, encrypted with the host's ASP.NET Core Data Protection keys.</summary>
public sealed class DataProtectionSecrets(Microsoft.AspNetCore.DataProtection.IDataProtectionProvider provider) : ISecretProtector
{
    private readonly Microsoft.AspNetCore.DataProtection.IDataProtector _protector = provider.CreateProtector("GameKnights.Notifications.Smtp.v1");

    public string Protect(string secret) => Microsoft.AspNetCore.DataProtection.DataProtectionCommonExtensions.Protect(_protector, secret);

    public string Unprotect(string protectedSecret) => Microsoft.AspNetCore.DataProtection.DataProtectionCommonExtensions.Unprotect(_protector, protectedSecret);
}

public static class NotificationsModule
{
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services)
    {
        services.AddScoped<INotificationsRepository, NotificationsRepository>();
        services.AddScoped<IChannelPreferences, ChannelPreferences>();
        services.AddScoped<IPushSubscriptions, PushSubscriptions>();
        services.AddScoped<IBrowserPush, BrowserPush>();
        services.AddScoped<ISetMemberEmails, SetMemberEmails>();
        services.AddScoped<IDomainEventHandler<GameKnights.Membership.Contracts.RoleChanged>, TellPersonRoleChanged>();
        services.AddScoped<IDomainEventHandler<GameKnights.People.Contracts.NameClaimed>, TellOrganisersNameClaimed>();
        services.AddScoped<IEmailSetupStore, EmailSetupStore>();
        services.AddSingleton<ISecretProtector, DataProtectionSecrets>();
        services.AddScoped<EmailSetupUseCases>();
        services.AddScoped<IEmailSetup>(sp => sp.GetRequiredService<EmailSetupUseCases>());
        services.AddScoped<ISmtpSettings>(sp => sp.GetRequiredService<EmailSetupUseCases>());
        services.AddScoped<SendMessages>();
        services.AddScoped<DeliverMessages>();
        services.AddScoped<IDomainEventHandler<PhaseOpened>, TellMembersPhaseOpened>();
        services.AddScoped<IDomainEventHandler<PhaseClosingSoon>, TellMembersPhaseClosingSoon>();
        services.AddScoped<IDomainEventHandler<TablesPublished>, TellSeatedTablesPublished>();
        services.AddScoped<IDomainEventHandler<GameNightCancelled>, TellRegisteredNightCancelled>();
        services.AddScoped<IDomainEventHandler<GameNightMoved>, TellRegisteredNightMoved>();
        services.AddScoped<IDomainEventHandler<WaitingListChanged>, TellPlaceOnNight>();
        return services;
    }
}
