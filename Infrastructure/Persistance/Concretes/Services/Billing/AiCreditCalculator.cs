#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Application.DTOs.Billing;
using Domain.Entities;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>AI kredisinin hesap kuralları (veritabanına dokunmaz).</summary>
    public static class AiCreditCalculator
    {
        /// <summary>
        /// Kredi tek bakiyedir (lisansla kredi gelmez). Eski ekranlar bozulmasın diye sınırsız / aylık kredi / dönem sonu alanları
        /// hep false / 0 / boş döner.
        /// </summary>
        public static AiCreditStatus StatusOf(AiCreditWallet wallet, AiCreditSetting setting)
        {
            var remaining = Math.Max(0, wallet.LoadedUsd);
            var isExhausted = remaining <= 0;
            var lowLimit = wallet.LastLoadUsd * setting.LowCreditPercent / 100;
            return new AiCreditStatus(
                false,
                0,
                ToCredits(wallet.PeriodUsedUsd, setting),
                ToCredits(remaining, setting),
                ToCredits(remaining, setting),
                null,
                ApproxAnswers(remaining, setting),
                !isExhausted && remaining <= lowLimit,
                isExhausted);
        }

        /// <summary>Ödenen doların (KDV hariç) kâr payı düşülünce krediye dönüşen kısmı.</summary>
        public static decimal CreditUsdOf(decimal paidUsd, AiCreditSetting setting) =>
            Math.Round(paidUsd * (100 - setting.MarginPercent) / 100, 8, MidpointRounding.ToZero);

        /// <summary>Gösterilecek kredi; aşağı yuvarlanır (olmayan kredi gösterilmez).</summary>
        public static decimal ToCredits(decimal usd, AiCreditSetting setting) =>
            Math.Round(usd * setting.CreditsPerUsd, 2, MidpointRounding.ToZero);

        public static decimal ToUsd(decimal credits, AiCreditSetting setting) => Math.Round(credits / setting.CreditsPerUsd, 8);

        /// <summary>
        /// Harcamanın kredi karşılığı (krediden düşülen dolar × oran). Tek cevabın kredisi çoğunlukla 0,01'den küçüktür; bakiyedeki
        /// gibi aşağı yuvarlanmaz, dört ondalıkla döner.
        /// </summary>
        public static decimal SpentCredits(decimal usd, AiCreditSetting setting) =>
            Math.Round(usd * setting.CreditsPerUsd, 4, MidpointRounding.AwayFromZero);

        /// <summary>Yaklaşık cevap sayısı; kesinlik izlenimi vermesin diye iki anlamlı basamağa yuvarlanır (3.912 → 3.900).</summary>
        public static int ApproxAnswers(decimal usd, AiCreditSetting setting)
        {
            if (usd <= 0 || setting.AnswerCostUsd <= 0)
                return 0;
            var count = (int)Math.Min(1_000_000_000, usd / setting.AnswerCostUsd);
            var step = 1;
            while (count / step >= 100)
                step *= 10;
            return count / step * step;
        }

        public static IReadOnlyList<decimal> ParsePresets(string? value) => (value ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => decimal.TryParse(part, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) ? amount : 0)
            .Where(amount => amount > 0)
            .ToList();
    }
}
