#nullable enable
using System;
using System.Buffers.Binary;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Application.Helpers;

/// <summary>
/// Web Push'un şifrelemesi: bildirim metni cihazın anahtarıyla şifrelenir (RFC 8291, aes128gcm), istek sunucunun
/// anahtarıyla imzalanır (VAPID, RFC 8292). Bildirim servisi (Google, Apple …) metni okuyamaz.
/// </summary>
public static class WebPushCrypto
{
    private const int PublicKeyLength = 65;
    private const int AuthLength = 16;
    private const int SaltLength = 16;
    private const int TagLength = 16;
    private const int RecordSize = 4096;

    /// <summary>Şifrelenebilecek en uzun metin (bayt): başlık, ayraç ve etiketle birlikte 4096 bayta sığar.</summary>
    public const int MaxPayloadLength = RecordSize - (SaltLength + 4 + 1 + PublicKeyLength) - 1 - TagLength;

    /// <summary>Yeni anahtar çifti (base64url).</summary>
    public static (string PublicKey, string PrivateKey) CreateKeys()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var parameters = key.ExportParameters(includePrivateParameters: true);
        return (Encode(ExportPublicKey(parameters)), Encode(parameters.D!));
    }

    /// <summary>Cihazın gönderdiği anahtarlar kullanılabilir mi (biçim ve eğri noktası).</summary>
    public static bool AreValidDeviceKeys(string? p256dh, string? auth)
    {
        try
        {
            if (string.IsNullOrEmpty(p256dh) || string.IsNullOrEmpty(auth) || Decode(auth).Length != AuthLength)
                return false;

            using var device = ECDiffieHellman.Create(PublicParameters(Decode(p256dh)));
            return true;
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Metni cihazın anahtarlarıyla şifreler; sonuç isteğin gövdesidir (Content-Encoding: aes128gcm).</summary>
    public static byte[] Encrypt(byte[] payload, string p256dh, string auth)
    {
        using var server = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return Encrypt(payload, Decode(p256dh), Decode(auth), server, RandomNumberGenerator.GetBytes(SaltLength));
    }

    /// <summary>Tuz ve geçici anahtar dışarıdan verilir (yalnız RFC 8291'deki örnekle doğrulamak için açık).</summary>
    public static byte[] Encrypt(byte[] payload, byte[] devicePublicKey, byte[] auth, ECDiffieHellman server, byte[] salt)
    {
        if (payload.Length > MaxPayloadLength)
            throw new ArgumentException("Bildirim metni çok uzun.", nameof(payload));

        using var device = ECDiffieHellman.Create(PublicParameters(devicePublicKey));
        var serverPublicKey = ExportPublicKey(server.ExportParameters(includePrivateParameters: false));
        var sharedSecret = server.DeriveRawSecretAgreement(device.PublicKey);

        var keyInfo = Concat(Encoding.ASCII.GetBytes("WebPush: info\0"), devicePublicKey, serverPublicKey);
        var inputKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, sharedSecret, 32, auth, keyInfo);
        var contentKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, inputKey, 16, salt,
            Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, inputKey, 12, salt,
            Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));

        // Tek kayıt: metnin sonundaki 2, son kayıt olduğunu belirtir
        var plain = Concat(payload, [2]);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagLength];
        using (var aes = new AesGcm(contentKey, TagLength))
            aes.Encrypt(nonce, plain, cipher, tag);

        var recordSize = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(recordSize, RecordSize);
        return Concat(salt, recordSize, [(byte)serverPublicKey.Length], serverPublicKey, cipher, tag);
    }

    /// <summary>İsteğin <c>Authorization</c> başlığı: bildirim servisine gönderenin bu sunucu olduğunu kanıtlar.</summary>
    /// <param name="endpoint">Cihazın bildirim adresi.</param>
    /// <param name="subject">Servisin sorun olursa ulaşacağı adres (https:// ya da mailto:).</param>
    /// <param name="publicKey">Sunucunun açık anahtarı.</param>
    /// <param name="privateKey">Sunucunun gizli anahtarı.</param>
    /// <param name="expires">İmzanın bitişi (en çok 24 saat).</param>
    public static string CreateAuthorization(string endpoint, string subject, string publicKey, string privateKey, DateTimeOffset expires)
    {
        var header = Encode(Encoding.ASCII.GetBytes("""{"typ":"JWT","alg":"ES256"}"""));
        var claims = Encode(JsonSerializer.SerializeToUtf8Bytes(new
        {
            aud = new Uri(endpoint).GetLeftPart(UriPartial.Authority),
            exp = expires.ToUnixTimeSeconds(),
            sub = subject
        }));

        var parameters = PublicParameters(Decode(publicKey));
        parameters.D = Decode(privateKey);
        using var key = ECDsa.Create(parameters);
        var signature = key.SignData(Encoding.ASCII.GetBytes($"{header}.{claims}"), HashAlgorithmName.SHA256);
        return $"vapid t={header}.{claims}.{Encode(signature)}, k={publicKey}";
    }

    public static string Encode(byte[] value) => Base64Url.EncodeToString(value);

    public static byte[] Decode(string value) => Base64Url.DecodeFromChars(value);

    private static byte[] ExportPublicKey(ECParameters parameters) => Concat([4], parameters.Q.X!, parameters.Q.Y!);

    private static ECParameters PublicParameters(byte[] publicKey)
    {
        if (publicKey.Length != PublicKeyLength || publicKey[0] != 4)
            throw new FormatException("Anahtar biçimi geçersiz.");

        return new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = publicKey[1..33], Y = publicKey[33..] }
        };
    }

    private static byte[] Concat(params byte[][] parts)
    {
        var length = 0;
        foreach (var part in parts)
            length += part.Length;

        var result = new byte[length];
        var offset = 0;
        foreach (var part in parts)
        {
            part.CopyTo(result, offset);
            offset += part.Length;
        }
        return result;
    }
}
