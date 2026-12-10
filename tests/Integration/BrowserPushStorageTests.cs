using System.Security.Cryptography;
using System.Text;
using GameKnights.Notifications.Channels.WebPush;
using GameKnights.Notifications.Data;
using GameKnights.Notifications.Domain;
using GameKnights.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.Tests.Integration;

/// <summary>
/// Board 19's browser notifications: a subscription is stored and read back through the migrated SQLite database,
/// and a push payload is encrypted so the browser (holding its own private key and auth secret) can read it.
/// </summary>
public sealed class BrowserPushStorageTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"notifications-{Guid.NewGuid():N}.db");

    private NotificationsDbContext NewContext() => new(new DbContextOptionsBuilder<NotificationsDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable("notifications___Migrations"))
        .Options);

    [Fact]
    public async Task A_subscription_is_stored_and_found_by_person_and_by_endpoint()
    {
        var ct = TestContext.Current.CancellationToken;
        var ann = PersonId.New();
        await using (var db = NewContext())
        {
            await db.Database.MigrateAsync(ct);
            var store = new PushSubscriptions(db);
            store.Add(PushSubscription.Create(ann, "https://push.example.test/ann", "p256", "auth", DateTimeOffset.UtcNow).Value!);
            await store.SaveAsync(ct);
        }

        await using var again = NewContext();
        var read = new PushSubscriptions(again);
        var mine = Assert.Single(await read.GetForAsync(ann, ct));
        Assert.Equal("p256", mine.P256dh);
        Assert.Equal(mine.Id, (await read.GetByEndpointAsync("https://push.example.test/ann", ct))!.Id);
        Assert.False(await read.WasPushedAsync(Guid.NewGuid(), ann, mine.Id, ct));
    }

    [Fact]
    public void A_push_payload_is_encrypted_for_the_browser_alone()
    {
        using var browser = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var p = browser.ExportParameters(false);
        var browserKey = new byte[] { 4 }.Concat(p.Q.X!).Concat(p.Q.Y!).ToArray();
        var auth = RandomNumberGenerator.GetBytes(16);

        var body = WebPushSender.Encrypt(Encoding.UTF8.GetBytes("Voting closes soon"), browserKey, auth);

        // RFC 8291 from the browser's side: salt, record size, the sender's key, then one sealed record.
        var salt = body[..16];
        var senderKey = body[21..86];
        using var sender = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = senderKey[1..33], Y = senderKey[33..65] },
        });
        var shared = browser.DeriveRawSecretAgreement(sender.PublicKey);
        var info = Encoding.ASCII.GetBytes("WebPush: info\0").Concat(browserKey).Concat(senderKey).ToArray();
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, auth, info);
        var cek = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, salt, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, salt, Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));
        var sealedRecord = body[86..];
        var plain = new byte[sealedRecord.Length - 16];
        using (var gcm = new AesGcm(cek, 16))
        {
            gcm.Decrypt(nonce, sealedRecord[..^16], sealedRecord[^16..], plain);
        }

        Assert.Equal(65, body[20]);
        Assert.Equal(2, plain[^1]);
        Assert.Equal("Voting closes soon", Encoding.UTF8.GetString(plain[..^1]));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_file);
    }
}
