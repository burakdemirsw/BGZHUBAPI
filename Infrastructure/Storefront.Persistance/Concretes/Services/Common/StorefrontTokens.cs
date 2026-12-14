using System;
using System.Security.Cryptography;
using System.Text;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>Widget genel anahtarı ve ziyaretçi oturum token'ı üretimi.</summary>
internal static class StorefrontTokens
{
    private const string PublicKeyPrefix = "sfw_";

    /// <summary>Script'e yazılan genel anahtar (gizli değildir, tahmin edilemez olması yeterlidir).</summary>
    public static string NewPublicKey() => PublicKeyPrefix + RandomUrlSafe(24);

    /// <summary>Ziyaretçi tarayıcısında saklanan oturum token'ı; sunucuda yalnız <see cref="Hash"/> tutulur.</summary>
    public static string NewSessionToken() => RandomUrlSafe(32);

    /// <summary>SMS'teki sepet bağlantısının kodu: SMS'i uzatmayacak kadar kısa, denenerek bulunamayacak kadar uzundur.</summary>
    public static string NewReminderCode() => RandomUrlSafe(9);

    /// <summary>Token'ın SHA-256 özeti (64 karakter, küçük harf hex).</summary>
    public static string Hash(string token)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string RandomUrlSafe(int byteCount)
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(byteCount))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
