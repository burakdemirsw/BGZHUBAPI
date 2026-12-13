#nullable enable

using System;
using System.Security.Cryptography;
using System.Text;

namespace Application.Helpers
{
    /// <summary>
    /// Veritabanında saklanan gizli değerlerin şifrelenmesi (AES-256-GCM). Şifreleme anahtarı ana anahtardan kullanım
    /// amacına göre türetilir; şifreli değer sahibine (owner) bağlıdır, başka kaydın satırına kopyalanırsa çözülmez.
    /// </summary>
    public static class SecretCipher
    {
        private const string VersionPrefix = "v1:";
        private const int NonceSize = 12;
        private const int TagSize = 16;

        public static string Encrypt(string value, string masterKey, string purpose, string owner)
        {
            var plain = Encoding.UTF8.GetBytes(value);
            var payload = new byte[NonceSize + TagSize + plain.Length];
            var nonce = payload.AsSpan(0, NonceSize);
            RandomNumberGenerator.Fill(nonce);

            using var aes = new AesGcm(DeriveKey(masterKey, purpose), TagSize);
            aes.Encrypt(nonce, plain, payload.AsSpan(NonceSize + TagSize), payload.AsSpan(NonceSize, TagSize), Encoding.UTF8.GetBytes(owner));
            return VersionPrefix + Convert.ToBase64String(payload);
        }

        /// <summary>Değeri çözer; ana anahtar değiştiyse ya da değer bozuksa null döner.</summary>
        public static string? TryDecrypt(string? encrypted, string masterKey, string purpose, string owner)
        {
            if (encrypted is null || !encrypted.StartsWith(VersionPrefix, StringComparison.Ordinal))
                return null;

            try
            {
                var payload = Convert.FromBase64String(encrypted[VersionPrefix.Length..]);
                if (payload.Length < NonceSize + TagSize)
                    return null;

                var plain = new byte[payload.Length - NonceSize - TagSize];
                using var aes = new AesGcm(DeriveKey(masterKey, purpose), TagSize);
                aes.Decrypt(payload.AsSpan(0, NonceSize), payload.AsSpan(NonceSize + TagSize), payload.AsSpan(NonceSize, TagSize), plain,
                    Encoding.UTF8.GetBytes(owner));
                return Encoding.UTF8.GetString(plain);
            }
            catch (Exception ex) when (ex is CryptographicException or FormatException)
            {
                return null;
            }
        }

        private static byte[] DeriveKey(string masterKey, string purpose)
            => HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(masterKey), 32, info: Encoding.UTF8.GetBytes(purpose));
    }
}
