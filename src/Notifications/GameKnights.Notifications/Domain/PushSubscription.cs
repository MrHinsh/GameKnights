using GameKnights.SharedKernel;

namespace GameKnights.Notifications.Domain;

/// <summary>
/// One browser's Web Push subscription for a person (board 19): where the push service takes messages for that
/// browser, and the keys that encrypt them. A person has one per phone or computer they turned notifications on.
/// </summary>
public sealed class PushSubscription
{
    public const int MaxEndpointLength = 2000;

    private PushSubscription() { }

    public Guid Id { get; private set; }
    public PersonId PersonId { get; private set; }
    public string Endpoint { get; private set; } = "";
    /// <summary>The browser's P-256 public key, base64url.</summary>
    public string P256dh { get; private set; } = "";
    /// <summary>The browser's auth secret, base64url.</summary>
    public string Auth { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }

    public static Result<PushSubscription> Create(PersonId person, string endpoint, string p256dh, string auth, DateTimeOffset now)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || endpoint.Length > MaxEndpointLength)
        {
            return Refuse.Invalid("push-endpoint-invalid", "That browser subscription has no usable address.");
        }

        if (string.IsNullOrWhiteSpace(p256dh) || string.IsNullOrWhiteSpace(auth) || p256dh.Length > 200 || auth.Length > 100)
        {
            return Refuse.Invalid("push-keys-invalid", "That browser subscription has no usable keys.");
        }

        return Result<PushSubscription>.Ok(new PushSubscription
        {
            Id = Guid.NewGuid(), PersonId = person, Endpoint = endpoint, P256dh = p256dh.Trim(), Auth = auth.Trim(), CreatedAt = now,
        });
    }

    /// <summary>The same browser subscribed again, perhaps for someone else signed in on it now.</summary>
    public void Renew(PersonId person, string p256dh, string auth)
    {
        PersonId = person;
        P256dh = p256dh.Trim();
        Auth = auth.Trim();
    }
}
