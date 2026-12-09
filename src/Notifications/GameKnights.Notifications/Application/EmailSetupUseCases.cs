using GameKnights.Notifications.Contracts;
using GameKnights.Notifications.Domain;
using GameKnights.SharedKernel;

namespace GameKnights.Notifications.Application;

/// <summary>Driven port: where the club's mail account is kept. Save commits the module's outbox too.</summary>
public interface IEmailSetupStore
{
    Task<EmailSetup?> GetAsync(CancellationToken ct);
    void Add(EmailSetup setup);
    GameKnights.SharedKernel.Events.IOutbox Outbox { get; }
    Task SaveAsync(CancellationToken ct);
}

/// <summary>Driven port: encrypts a secret the organiser enters in the app (ASP.NET Core Data Protection in the host).</summary>
public interface ISecretProtector
{
    string Protect(string secret);
    string Unprotect(string protectedSecret);
}

/// <summary>The organiser sets up the club's mail account; the password is stored only encrypted, and the change is audited without it.</summary>
public sealed class EmailSetupUseCases(IEmailSetupStore store, ISecretProtector protector, TimeProvider clock) : IEmailSetup, ISmtpSettings
{
    public async Task<EmailSetupView> GetAsync(CancellationToken ct) => View(await store.GetAsync(ct) ?? EmailSetup.Off());

    public async Task<Result<EmailSetupView>> SaveAsync(EmailSetupChange change, PersonId organiser, CancellationToken ct)
    {
        var setup = await store.GetAsync(ct);
        var isNew = setup is null;
        setup ??= EmailSetup.Off();

        var password = change.Password switch
        {
            null => null,
            "" => "",
            var p => protector.Protect(p),
        };
        var refused = setup.Change(change.On, change.Host, change.Port, change.From, change.UserName, password, change.UseSsl, clock.GetUtcNow());
        if (refused is not null)
        {
            return refused;
        }

        if (isNew)
        {
            store.Add(setup);
        }

        var summary = $"{(setup.On ? "on" : "off")}, {setup.Host}:{setup.Port}, from {setup.From}"
            + (change.Password is null ? "" : change.Password.Length == 0 ? ", password removed" : ", password changed");
        store.Outbox.Add(new EmailSetupChanged(organiser, summary) { OccurredAt = clock.GetUtcNow() });
        await store.SaveAsync(ct);
        return Result<EmailSetupView>.Ok(View(setup));
    }

    async Task<SmtpSettings?> ISmtpSettings.GetAsync(CancellationToken ct)
    {
        var setup = await store.GetAsync(ct);
        if (setup is not { On: true })
        {
            return null;
        }

        var password = setup.ProtectedPassword is null ? null : protector.Unprotect(setup.ProtectedPassword);
        return new SmtpSettings(setup.Host, setup.Port, setup.From, setup.UserName, password, setup.UseSsl);
    }

    private static EmailSetupView View(EmailSetup s) => new(s.On, s.Host, s.Port, s.From, s.UserName, s.ProtectedPassword is not null, s.UseSsl);
}
