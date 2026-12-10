using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GameKnights.Notifications.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GameKnights.Notifications.Channels.WebPush;

/// <summary>
/// The club's VAPID keys (Key Vault: WebPush--PublicKey, WebPush--PrivateKey; base64url, P-256) and the contact the
/// push services see (the site's address). Without keys the sender makes a pair for this run only and says so.
/// </summary>
public sealed class WebPushOptions
{
    public string? PublicKey { get; set; }
    public string? PrivateKey { get; set; }
    public string Subject { get; set; } = "mailto:admin@localhost";
}

/// <summary>
/// Web Push (RFC 8030) with VAPID (RFC 8292) and aes128gcm payload encryption (RFC 8291), on .NET's own crypto.
/// </summary>
public sealed class WebPushSender : IBrowserPushSender
{
    private readonly HttpClient _http;
    private readonly ECDsa _vapid;
    private readonly string _subject;

    public WebPushSender(HttpClient http, IOptions<WebPushOptions> options, ILogger<WebPushSender> log)
    {
        _http = http;
        var o = options.Value;
        _subject = o.Subject;
        _vapid = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        if (!string.IsNullOrWhiteSpace(o.PublicKey) && !string.IsNullOrWhiteSpace(o.PrivateKey))
        {
            var pub = PushBase64.Decode(o.PublicKey);
            _vapid.ImportParameters(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                D = PushBase64.Decode(o.PrivateKey),
                Q = new ECPoint { X = pub[1..33], Y = pub[33..65] },
            });
        }
        else
        {
            log.LogWarning("WebPush keys are not set: browser notifications use a key pair for this run only.");
        }

        PublicKey = PushBase64.Encode(RawPublicKey(_vapid));
    }

    public string? PublicKey { get; }

    public async Task<PushOutcome> SendAsync(PushMessage message, CancellationToken ct)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(new { title = message.Title, body = message.Body, link = message.Link });
        var body = Encrypt(payload, PushBase64.Decode(message.P256dh), PushBase64.Decode(message.Auth));
        var endpoint = new Uri(message.Endpoint);

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new("application/octet-stream");
        request.Content.Headers.ContentEncoding.Add("aes128gcm");
        request.Headers.TryAddWithoutValidation("TTL", "86400");
        request.Headers.TryAddWithoutValidation("Urgency", "normal");
        request.Headers.TryAddWithoutValidation("Authorization", $"vapid t={Token(endpoint)}, k={PublicKey}");

        using var response = await _http.SendAsync(request, ct);
        if (response.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
        {
            return PushOutcome.Gone;
        }

        response.EnsureSuccessStatusCode();
        return PushOutcome.Sent;
    }

    /// <summary>The VAPID JWT (ES256) for the push service's origin, valid 12 hours.</summary>
    private string Token(Uri endpoint)
    {
        var header = PushBase64.Encode("""{"typ":"JWT","alg":"ES256"}"""u8.ToArray());
        var exp = DateTimeOffset.UtcNow.AddHours(12).ToUnixTimeSeconds();
        var claims = PushBase64.Encode(JsonSerializer.SerializeToUtf8Bytes(new { aud = endpoint.GetLeftPart(UriPartial.Authority), exp, sub = _subject }));
        var signature = _vapid.SignData(Encoding.ASCII.GetBytes($"{header}.{claims}"), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"{header}.{claims}.{PushBase64.Encode(signature)}";
    }

    /// <summary>RFC 8291 aes128gcm: one record, with a fresh sender key and salt.</summary>
    public static byte[] Encrypt(byte[] plaintext, byte[] receiverKey, byte[] authSecret)
    {
        using var sender = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        using var receiver = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = receiverKey[1..33], Y = receiverKey[33..65] },
        });
        var shared = sender.DeriveRawSecretAgreement(receiver.PublicKey);
        var senderKey = RawPublicKey(sender);
        var salt = RandomNumberGenerator.GetBytes(16);
        return Seal(plaintext, shared, receiverKey, senderKey, authSecret, salt);
    }

    internal static byte[] Seal(byte[] plaintext, byte[] shared, byte[] receiverKey, byte[] senderKey, byte[] authSecret, byte[] salt)
    {
        var info = Concat(Encoding.ASCII.GetBytes("WebPush: info\0"), receiverKey, senderKey);
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, authSecret, info);
        var cek = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, salt, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, salt, Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));

        var padded = Concat(plaintext, [2]); // the last record's delimiter, no padding
        var cipher = new byte[padded.Length];
        var tag = new byte[16];
        using (var gcm = new AesGcm(cek, 16))
        {
            gcm.Encrypt(nonce, padded, cipher, tag);
        }

        const int recordSize = 4096;
        var header = Concat(salt, [0, 0, recordSize >> 8 & 0xff, recordSize & 0xff], [(byte)senderKey.Length], senderKey);
        return Concat(header, cipher, tag);
    }

    internal static byte[] RawPublicKey(ECAlgorithm key)
    {
        var p = key.ExportParameters(false);
        return Concat([4], p.Q.X!, p.Q.Y!);
    }

    private static byte[] Concat(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
}

/// <summary>base64url without padding, as Web Push uses it.</summary>
public static class PushBase64
{
    public static string Encode(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static byte[] Decode(string text)
    {
        var s = text.Trim().Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }
}
