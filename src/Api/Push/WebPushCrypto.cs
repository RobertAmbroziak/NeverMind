using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace NeverMind.Api.Push;

public sealed record VapidKeys(string PublicKey, string PrivateKey);

/// <summary>
/// Web Push message encryption (RFC 8291, "aes128gcm") and VAPID authorization (RFC 8292).
/// Written here because the WebPush package only supports the old "aesgcm" encoding, which iPhones reject.
/// </summary>
public static class WebPushCrypto
{
    private const int RecordSize = 4096;

    public static VapidKeys GenerateVapidKeys()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = key.ExportParameters(true);
        return new VapidKeys(Encode(PublicPoint(p)), Encode(p.D!));
    }

    public static byte[] Encrypt(ReadOnlySpan<byte> payload, string p256dh, string auth)
    {
        using var sender = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return Encrypt(payload, Decode(p256dh), Decode(auth), sender, RandomNumberGenerator.GetBytes(16));
    }

    internal static byte[] Encrypt(ReadOnlySpan<byte> payload, byte[] receiverPublic, byte[] authSecret, ECDiffieHellman sender, byte[] salt)
    {
        // The delimiter byte and the 16-byte tag have to fit in the single record as well.
        if (payload.Length > RecordSize - 17 - 86) throw new ArgumentException("Push payload is too long.", nameof(payload));

        using var receiver = ECDiffieHellman.Create(FromPoint(receiverPublic));
        var senderPublic = PublicPoint(sender.ExportParameters(false));
        var shared = sender.DeriveRawSecretAgreement(receiver.PublicKey);

        byte[] keyInfo = [.. "WebPush: info\0"u8, .. receiverPublic, .. senderPublic];
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, authSecret, keyInfo);
        var key = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, salt, "Content-Encoding: aes128gcm\0"u8.ToArray());
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, salt, "Content-Encoding: nonce\0"u8.ToArray());

        byte[] plain = [.. payload, 0x02]; // 0x02 marks the last (only) record
        var cipher = new byte[plain.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(key, 16)) aes.Encrypt(nonce, plain, cipher, tag);

        var recordSize = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(recordSize, RecordSize);
        return [.. salt, .. recordSize, (byte)senderPublic.Length, .. senderPublic, .. cipher, .. tag];
    }

    /// <summary>Value of the Authorization header for one push service.</summary>
    public static string VapidAuthorization(Uri endpoint, string subject, VapidKeys keys, DateTimeOffset now)
    {
        var header = Encode("""{"typ":"JWT","alg":"ES256"}"""u8);
        var claims = Encode(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["aud"] = endpoint.GetLeftPart(UriPartial.Authority),
            ["exp"] = now.AddHours(12).ToUnixTimeSeconds(),
            ["sub"] = subject,
        }));

        var parameters = FromPoint(Decode(keys.PublicKey));
        parameters.D = Decode(keys.PrivateKey);
        using var ecdsa = ECDsa.Create(parameters);
        var signature = ecdsa.SignData(Encoding.ASCII.GetBytes($"{header}.{claims}"), HashAlgorithmName.SHA256);
        return $"vapid t={header}.{claims}.{Encode(signature)}, k={keys.PublicKey}";
    }

    /// <summary>Checks keys received from a browser before they are stored.</summary>
    public static bool AreValidDeviceKeys(string? p256dh, string? auth)
    {
        try
        {
            if (p256dh is null || auth is null || Decode(auth).Length != 16) return false;
            using var _ = ECDiffieHellman.Create(FromPoint(Decode(p256dh)));
            return true;
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException or ArgumentException)
        {
            return false;
        }
    }

    private static string Encode(ReadOnlySpan<byte> data) => WebEncoders.Base64UrlEncode(data);

    private static byte[] Decode(string value) => WebEncoders.Base64UrlDecode(value.TrimEnd('='));

    private static byte[] PublicPoint(ECParameters p) => [0x04, .. p.Q.X!, .. p.Q.Y!];

    private static ECParameters FromPoint(byte[] point)
    {
        if (point.Length != 65 || point[0] != 0x04) throw new FormatException("Not an uncompressed P-256 point.");
        return new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = point[1..33], Y = point[33..65] } };
    }
}
