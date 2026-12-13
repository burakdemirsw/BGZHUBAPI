#nullable enable

using System;
using System.Linq;
using SubscriptionEntity = Domain.Entities.Subscription;

namespace Persistance.Concretes.Services.Billing
{
    internal static class SubscriptionQueries
    {
        /// <summary>Geçerli abonelikler; bitenler ek süre boyunca geçerli sayılır, iptal edilenler sayılmaz.</summary>
        internal static IQueryable<SubscriptionEntity> WhereCurrent(this IQueryable<SubscriptionEntity> subscriptions, DateTime now, int graceDays)
        {
            var graceStart = now.AddDays(-graceDays);
            return subscriptions.Where(s => s.IsActive && !s.IsCancelled && s.StartDate <= now && s.EndDate > graceStart);
        }
    }
}
