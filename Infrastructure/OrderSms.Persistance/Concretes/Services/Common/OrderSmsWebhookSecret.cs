using System;
using System.Security.Cryptography;
using System.Text;

namespace OrderSms.Persistance.Concretes.Services.Common;

/// <summary>
/// Ticimax bildiriminin (webhook) kullanıcı adı ve şifresi. Şifre rastgele ve uzundur; veritabanında yalnız SHA-256
/// özeti tutulur (rastgele sırda yavaş özet gerekmez), karşılaştırma sabit sürelidir.
/// </summary>
internal static class OrderSmsWebhookSecret
{
    private const string UserNamePrefix = "esms-";
    private const string Alphabet = "abcdefghijkmnpqrstuvwxyz23456789";

    /// <summary>Bütün şirketlerde tekil olması beklenen kullanıcı adı; çakışırsa tekil indeks reddeder, yeniden üretilir.</summary>
    public static string NewUserName() => UserNamePrefix + RandomText(12);

    public static string NewPassword() => RandomText(32);

    public static string Hash(string password)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password)));

    public static bool Verify(string? password, string? hash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(hash))
            return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Hash(password)),
            Encoding.ASCII.GetBytes(hash.ToUpperInvariant()));
    }

    private static string RandomText(int length)
    {
        var chars = new char[length];
        for (var i = 0; i < length; i++)
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }
}
