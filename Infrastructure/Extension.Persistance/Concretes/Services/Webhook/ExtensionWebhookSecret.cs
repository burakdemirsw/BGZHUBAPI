using System;
using System.Security.Cryptography;
using System.Text;

namespace Extension.Persistance.Concretes.Services.Webhook
{
    /// <summary>
    /// Bildirim adresinin anahtarı, kullanıcı adı ve şifresi. Hepsi rastgele ve uzundur; şifrenin veritabanında yalnız
    /// SHA-256 özeti tutulur (rastgele sırda yavaş özet gerekmez), karşılaştırma sabit sürelidir.
    /// </summary>
    internal static class ExtensionWebhookSecret
    {
        public const int TokenLength = 40;

        public const int PasswordLength = 32;

        private const string UserNamePrefix = "bgzhub-";
        private const string LowerAlphabet = "abcdefghijkmnpqrstuvwxyz23456789";
        private const string TokenAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";

        /// <summary>Adreste kullanılır: yalnız harf ve rakam (adres kodlaması gerekmez).</summary>
        public static string NewToken() => RandomText(TokenAlphabet, TokenLength);

        public static string NewUserName() => UserNamePrefix + RandomText(LowerAlphabet, 10);

        public static string NewPassword() => RandomText(LowerAlphabet, PasswordLength);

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

        private static string RandomText(string alphabet, int length)
        {
            var chars = new char[length];
            for (var i = 0; i < length; i++)
                chars[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
            return new string(chars);
        }
    }
}
