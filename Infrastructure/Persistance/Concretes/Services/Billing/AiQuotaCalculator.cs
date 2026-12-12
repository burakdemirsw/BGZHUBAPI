#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Application.DTOs.Billing;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>
    /// Aylık hak abonelik gününde yenilenir (takvim ayında değil); yıllık pakette de ay ay verilir. Her ayın aşan kısmı ek
    /// haktan düşer, artan aylık hak devretmez.
    /// </summary>
    public static class AiQuotaCalculator
    {
        public static AiAnswerQuota Calculate(
            DateTime startDate, DateTime now, int monthlyLimit, int extraAnswerCount, IReadOnlyCollection<AiAnswerDayCount> days)
        {
            var anchor = startDate.Date;
            var overage = 0;
            for (var month = 0; ; month++)
            {
                // Her sınır başlangıçtan hesaplanır: 31'inde başlayan abonelik şubattan sonra 28'ine kaymaz.
                var periodStart = anchor.AddMonths(month);
                var periodEnd = anchor.AddMonths(month + 1);
                var used = days.Where(d => d.Day >= periodStart && d.Day < periodEnd).Sum(d => d.Count);
                if (monthlyLimit > 0)
                    overage += Math.Max(0, used - monthlyLimit);

                if (now < periodEnd)
                    return new AiAnswerQuota(monthlyLimit, used, Math.Max(0, extraAnswerCount - overage), periodStart, periodEnd);
            }
        }
    }
}
