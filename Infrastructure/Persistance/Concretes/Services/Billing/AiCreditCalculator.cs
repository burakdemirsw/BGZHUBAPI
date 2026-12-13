#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Application.DTOs.Billing;
using Domain.Entities;
using SubscriptionEntity = Domain.Entities.Subscription;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>AI kredisinin hesap kuralları (veritabanına dokunmaz).</summary>
    public static class AiCreditCalculator
    {
        /// <summary>
        /// Aylık kredinin dönemi: abonelik gününde yenilenir (takvim ayında değil), yıllık pakette de ay ay verilir. Sınırlar
        /// başlangıçtan hesaplanır: 31'inde başlayan abonelik şubattan sonra 28'ine kaymaz. Süresi biten abonelikte son
        /// dönemde kalınır, yeni kredi verilmez.
        /// </summary>
        public static (DateTime Start, DateTime End) PeriodOf(SubscriptionEntity subscription, DateTime now)
        {
            var anchor = subscription.StartDate;
            var moment = now < subscription.EndDate ? now : subscription.EndDate.AddTicks(-1);
            var month = Math.Max(0, (moment.Year - anchor.Year) * 12 + moment.Month - anchor.Month);
            if (month > 0 && anchor.AddMonths(month) > moment)
                month--;
            return (anchor.AddMonths(month), anchor.AddMonths(month + 1));
        }

        /// <summary>Paketin dönemlik kredisi. Pakette 0 sınırsız demektir, cüzdanda null tutulur; paket yoksa kredi de yoktur.</summary>
        public static decimal? AllowanceOf(Plan? plan)
        {
            if (plan is null)
                return 0;
            return plan.MonthlyAiCreditUsd > 0 ? plan.MonthlyAiCreditUsd : null;
        }

        public static AiCreditStatus StatusOf(AiCreditWallet wallet, AiCreditSetting setting)
        {
            var isUnlimited = wallet.PeriodAllowanceUsd is null;
            var allowance = wallet.PeriodAllowanceUsd ?? 0;
            var remaining = Math.Max(0, allowance - wallet.PeriodUsedUsd) + wallet.LoadedUsd;
            var isExhausted = !isUnlimited && remaining <= 0;
            var lowLimit = Math.Max(allowance, wallet.LastLoadUsd) * setting.LowCreditPercent / 100;
            return new AiCreditStatus(
                isUnlimited,
                ToCredits(allowance, setting),
                ToCredits(wallet.PeriodUsedUsd, setting),
                ToCredits(Math.Max(0, wallet.LoadedUsd), setting),
                ToCredits(Math.Max(0, remaining), setting),
                wallet.PeriodEnd,
                isUnlimited ? 0 : ApproxAnswers(remaining, setting),
                !isUnlimited && !isExhausted && remaining <= lowLimit,
                isExhausted);
        }

        /// <summary>Gösterilecek kredi; aşağı yuvarlanır (olmayan kredi gösterilmez).</summary>
        public static decimal ToCredits(decimal usd, AiCreditSetting setting) =>
            Math.Round(usd * setting.CreditsPerUsd, 2, MidpointRounding.ToZero);

        public static decimal ToUsd(decimal credits, AiCreditSetting setting) => Math.Round(credits / setting.CreditsPerUsd, 8);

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
