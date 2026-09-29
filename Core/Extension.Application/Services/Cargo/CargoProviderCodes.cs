using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Extension.Application.Services.Cargo
{
    /// <summary>
    /// Kargo firmasının <c>ExtensionDefinitions.Code</c> değerini kod tarafındaki kanonik sağlayıcı
    /// koduna çevirir. Veritabanındaki kodlar serbest yazılır ("dhl kargo", "Sürat Kargo", "hepsijet");
    /// burada boşluk, aksan ve büyük/küçük harf farkları temizlenip bilinen yazımlar tek koda bağlanır.
    /// </summary>
    public static class CargoProviderCodes
    {
        /// <summary>DHL Kargo (eski MNG hesabı; entegrasyon aynı gateway üzerinden çalışır).</summary>
        public const string Dhl = "dhlcargo";

        /// <summary>Aras Kargo.</summary>
        public const string Aras = "arascargo";

        /// <summary>Yurtiçi Kargo.</summary>
        public const string Yurtici = "yurticicargo";

        /// <summary>Sürat Kargo.</summary>
        public const string Surat = "suratcargo";

        /// <summary>Hepsijet.</summary>
        public const string Hepsijet = "hepsijetcargo";

        // Anahtarlar Normalize çıktısıdır: yalnızca harf/rakam, küçük harf, aksansız.
        private static readonly Dictionary<string, string> Aliases = new()
        {
            ["dhl"] = Dhl,
            ["dhlkargo"] = Dhl,
            ["dhlcargo"] = Dhl,
            ["aras"] = Aras,
            ["araskargo"] = Aras,
            ["arascargo"] = Aras,
            ["yurtici"] = Yurtici,
            ["yurticikargo"] = Yurtici,
            ["yurticicargo"] = Yurtici,
            ["surat"] = Surat,
            ["suratkargo"] = Surat,
            ["suratcargo"] = Surat,
            ["hepsijet"] = Hepsijet,
            ["hepsijetkargo"] = Hepsijet,
            ["hepsijetcargo"] = Hepsijet
        };

        /// <summary>
        /// Serbest yazılmış firma kodunu kanonik sağlayıcı koduna çevirir; tanınmayan kodda null döner.
        /// </summary>
        public static string? Resolve(string? providerCode)
        {
            var normalized = Normalize(providerCode);

            return normalized.Length > 0 && Aliases.TryGetValue(normalized, out var canonicalCode)
                ? canonicalCode
                : null;
        }

        /// <summary>Kodu karşılaştırmaya hazırlar: aksanları ve harf/rakam dışındaki karakterleri atar.</summary>
        private static string Normalize(string? providerCode)
        {
            if (string.IsNullOrWhiteSpace(providerCode))
                return string.Empty;

            var decomposed = providerCode.Trim().TrimStart('@').Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder(decomposed.Length);

            foreach (var character in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                    continue;

                if (char.IsLetterOrDigit(character))
                    builder.Append(char.ToLowerInvariant(character));
            }

            return builder.ToString();
        }
    }
}
