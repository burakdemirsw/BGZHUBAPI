using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Wms.Persistance.Concretes.Services.OrderImport
{
    /// <summary>
    /// Aktarımda kullanılan metin yardımcıları: kod üretimi, normalizasyon ve hash.
    /// Saf fonksiyonlardır; veri erişimi yapmaz.
    /// </summary>
    internal static class WmsImportText
    {
        /// <summary>Sağlayıcı koduna göre WMS sipariş / cari kodlarına konan kısa önek.</summary>
        public static string ProviderPrefix(string providerCode)
        {
            switch (providerCode.Trim().ToLowerInvariant())
            {
                case "trendyol": return "TY";
                case "hepsiburada": return "HB";
                case "ikas": return "IK";
                case "shopify": return "SH";
                case "boyner": return "BY";
                case "beymen": return "BM";
                case "ticimax": return "TX";
                case "ideasoft": return "ID";
                default:
                    var letters = new string(providerCode.Where(char.IsLetterOrDigit).Take(2).ToArray()).ToUpperInvariant();
                    return letters.Length == 0 ? "XX" : letters;
            }
        }

        /// <summary>
        /// Sağlayıcı kodunu eşleştirme biçimine indirger: Türkçe harfler katlanır, harf/rakam dışı atılır,
        /// küçük harfe inilir ("İkas" → "ikas"). ExtensionDefinitions'taki kod ile adaptör kodu bu biçimde
        /// karşılaştırılır; <c>ToLowerInvariant</c> tek başına yetmez ('İ' → 'i̇' olur, 'i' ile eşleşmez).
        /// </summary>
        public static string NormalizeProvider(string? code) => NormalizeKey(code).ToLowerInvariant();

        public static string? Trim(string? value)
            => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        public static string? Truncate(string? value, int maxLength)
        {
            var trimmed = Trim(value);
            return trimmed is null || trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
        }

        /// <summary>İlk dolu değeri döner.</summary>
        public static string? FirstNonEmpty(params string?[] values)
            => values.Select(Trim).FirstOrDefault(v => v is not null);

        /// <summary>Ad soyadı boşluktan böler: son kelime soyad, kalanı ad.</summary>
        public static (string? FirstName, string? LastName) SplitName(string? firstName, string? lastName, string? fullName)
        {
            var first = Trim(firstName);
            var last = Trim(lastName);
            if (first is not null || last is not null)
                return (first, last);

            var full = Trim(fullName);
            if (full is null)
                return (null, null);

            var parts = full.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return parts.Length == 1
                ? (parts[0], null)
                : (string.Join(' ', parts[..^1]), parts[^1]);
        }

        public static string? JoinName(string? firstName, string? lastName, string? fallback = null)
        {
            var joined = string.Join(' ', new[] { Trim(firstName), Trim(lastName) }.Where(p => p is not null));
            return joined.Length > 0 ? joined : Trim(fallback);
        }

        /// <summary>Telefonu yalnızca rakam olacak şekilde normalize eder (eşleştirme anahtarı).</summary>
        public static string? NormalizePhone(string? phone)
        {
            var digits = new string((phone ?? string.Empty).Where(char.IsDigit).ToArray());
            if (digits.Length < 7)
                return null;

            // Türkiye numaralarında 90 / 0 önekini at; 10 haneli ulusal biçime indir.
            if (digits.Length == 12 && digits.StartsWith("90", StringComparison.Ordinal))
                digits = digits[2..];
            else if (digits.Length == 11 && digits.StartsWith('0'))
                digits = digits[1..];

            return digits;
        }

        public static string? NormalizeEmail(string? email)
        {
            var trimmed = Trim(email)?.ToLowerInvariant();
            return trimmed is not null && trimmed.Contains('@') ? trimmed : null;
        }

        /// <summary>
        /// Türkçe karakterleri sadeleştirip büyük harfe çevirir, harf/rakam dışını atar.
        /// Şehir/ilçe eşleştirmesi ve renk/beden kodu üretiminde kullanılır.
        /// </summary>
        public static string NormalizeKey(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var sb = new StringBuilder(value.Length);
            foreach (var ch in value.Trim())
            {
                var mapped = ch switch
                {
                    'ı' or 'İ' or 'i' or 'I' => 'I',
                    'ş' or 'Ş' => 'S',
                    'ğ' or 'Ğ' => 'G',
                    'ü' or 'Ü' => 'U',
                    'ö' or 'Ö' => 'O',
                    'ç' or 'Ç' => 'C',
                    'â' or 'Â' => 'A',
                    'î' or 'Î' => 'I',
                    'û' or 'Û' => 'U',
                    _ => char.ToUpperInvariant(ch)
                };
                if (char.IsLetterOrDigit(mapped))
                    sb.Append(mapped);
            }

            return sb.ToString();
        }

        /// <summary>Renk/beden adından kod üretir ("Lacivert" → LACIVERT, "38 " → 38). Boşsa null.</summary>
        public static string? CodeFromName(string? name, int maxLength)
        {
            var key = NormalizeKey(name);
            return key.Length == 0 ? null : key[..Math.Min(key.Length, maxLength)];
        }

        public static string Sha256Hex(string value)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
            return Convert.ToHexString(bytes);
        }

        /// <summary>Kodlara sığması için 12 karakterlik kısa hash.</summary>
        public static string ShortHash(string value)
            => Sha256Hex(value)[..12];

        /// <summary>Uzunluk sınırını aşan kimlikleri hash'e indirir (kodlar NVARCHAR(30)).</summary>
        public static string FitCode(string prefix, string value, int maxLength)
        {
            var cleaned = NormalizeKey(value);
            if (cleaned.Length == 0)
                cleaned = ShortHash(value);

            var candidate = prefix + cleaned;
            return candidate.Length <= maxLength ? candidate : prefix + ShortHash(value);
        }

        /// <summary>13/8/12 haneli sayısal barkodlar için standart tip, diğerleri pazaryeri barkodu.</summary>
        public static string BarcodeType(string barcode)
        {
            if (!barcode.All(char.IsDigit))
                return "MARKET";

            return barcode.Length switch
            {
                13 => "EAN13",
                8 => "EAN8",
                12 => "UPC",
                _ => "MARKET"
            };
        }

        public static decimal Round4(decimal value)
            => Math.Round(value, 4, MidpointRounding.AwayFromZero);

        public static string InvariantString(long? value)
            => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

        public static DateTime? FromUnixMilliseconds(long? milliseconds)
            => milliseconds is null or 0 ? null : DateTimeOffset.FromUnixTimeMilliseconds(milliseconds.Value).UtcDateTime;

        public static DateTime? ParseDate(string? value)
            => DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var result)
                ? result
                : null;

        public static decimal ParseDecimal(string? value)
            => decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var result) ? result : 0m;
    }
}
