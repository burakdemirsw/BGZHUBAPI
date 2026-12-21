#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Application.DTOs.Billing;
using Domain.Exceptions;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>
    /// Hediye çekinin sepetten düşen indirimi (KDV hariç TL). Oran, çekin geçtiği satırların (lisanslar; çek izin veriyorsa AI
    /// kredisi) toplamına uygulanır; tutar çekin para biriminden TL'ye çevrilir ve o toplamı geçmez. İndirim satırlara tutarları
    /// oranında dağıtılır (PayTR sepeti), yuvarlama farkı son satıra yazılır.
    /// </summary>
    internal static class SubscriptionVoucherDiscount
    {
        private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        /// <param name="eligible">Satırın çekten indirim alıp almadığı (lines ile aynı sırada).</param>
        /// <param name="voucherRate">Çekin para biriminin TL kuru.</param>
        public static (List<CheckoutLineResponse> Lines, CheckoutDiscountResponse Discount) Apply(
            List<CheckoutLineResponse> lines, IReadOnlyList<bool> eligible, SubscriptionVoucherTerms terms, decimal voucherRate)
        {
            var cartNet = lines.Sum(l => l.NetAmount);
            if (terms.MinAmount > 0 && cartNet < Round(terms.MinAmount * voucherRate))
                throw AppErrors.VoucherMinAmount(AmountText(terms.MinAmount, terms.CurrencyCode));

            var eligibleNet = lines.Where((_, index) => eligible[index]).Sum(l => l.NetAmount);
            if (eligibleNet <= 0)
                throw AppErrors.VoucherNoLicence;

            var amount = terms.DiscountType == SubscriptionVoucherTypes.Percent
                ? Round(eligibleNet * terms.DiscountValue / 100)
                : Round(terms.DiscountValue * voucherRate);
            amount = Math.Min(amount, eligibleNet);
            // Tutarın tamamı düşerse ödenecek bir şey kalmaz; kartla 0 TL alınamaz
            if (amount >= cartNet)
                throw AppErrors.VoucherCoversCart;

            var lastEligible = eligible.Select((isEligible, index) => isEligible ? index : -1).Max();
            var remaining = amount;
            var discounted = lines.Select((line, index) =>
            {
                if (!eligible[index]) return line;
                var share = index == lastEligible ? remaining : Round(amount * line.NetAmount / eligibleNet);
                remaining -= share;
                return line with { DiscountAmount = share };
            }).ToList();

            return (discounted, new CheckoutDiscountResponse(
                terms.Code, terms.DiscountType, terms.DiscountValue, terms.CurrencyCode, terms.AppliesToCredit, amount));
        }

        private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

        /// <summary>"1.000 USD", "499,90 TL"</summary>
        private static string AmountText(decimal value, string currency)
        {
            var number = value.ToString(value == Math.Truncate(value) ? "N0" : "N2", Turkish);
            return $"{number} {(currency.Equals("TRY", StringComparison.OrdinalIgnoreCase) ? "TL" : currency.ToUpperInvariant())}";
        }
    }
}
