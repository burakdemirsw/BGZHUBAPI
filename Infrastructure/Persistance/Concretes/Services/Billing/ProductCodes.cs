#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Domain.Exceptions;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>
    /// Satılan ürünlerin kodu: lisanslar (dbo.Plans.Code) ve AI kredisi (dbo.AiCreditSettings.ProductCode). İki ürün aynı kodu
    /// taşıyamaz; kod sepette, ödeme kaydında ve PayTR'ye giden sepette yazar.
    /// </summary>
    internal static partial class ProductCodes
    {
        private const string LicencePrefix = "LIS-";

        /// <summary>Boşlukları atar, büyük harfe çevirir; biçimi uymayan kodda hata fırlatır.</summary>
        public static string Normalize(string? code)
        {
            var value = (code ?? string.Empty).Trim().ToUpperInvariant();
            return CodePattern().IsMatch(value) ? value : throw AppErrors.ProductCodeInvalid;
        }

        /// <summary>Kodu yazılmadan açılan lisansa verilen sıradaki boş kod (LIS-001, LIS-002…).</summary>
        public static string NextLicenceCode(IEnumerable<string> usedCodes)
        {
            var used = usedCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
            return Enumerable.Range(1, used.Count + 1).Select(number => $"{LicencePrefix}{number:000}").First(code => !used.Contains(code));
        }

        [GeneratedRegex("^[A-Z0-9][A-Z0-9-]{1,39}$")]
        private static partial Regex CodePattern();
    }
}
