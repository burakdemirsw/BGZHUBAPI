using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Domain.Entities;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <summary>
    /// Talep için sitede kayıt açılırken (değişim siparişi, hediye çeki) ikinci isteği durdurur: çift tıklama ya da iki
    /// personel aynı talebe iki sipariş / çek açamaz. Yarım kalan işaret <see cref="Timeout"/> sonra geçersiz sayılır.
    /// </summary>
    internal static class WmsReturnClaimSiteActionLock
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

        /// <summary>
        /// İşi kilit altında çalıştırır; iş bitince ya da hata verince kilit bırakılır. Kayıt bu arada başka istekte açılmış
        /// olabilir: <paramref name="action"/> talebi yeniden okumalıdır.
        /// </summary>
        public static async Task<TResult> RunUnderSiteActionLockAsync<TResult>(
            this WmsHubDbContext context,
            Guid claimId,
            Func<Task<TResult>> action,
            CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var expiredBefore = now - Timeout;
            var locked = await context.Set<WmsReturnClaim>()
                .Where(c => c.Id == claimId && (c.SiteActionDate == null || c.SiteActionDate < expiredBefore))
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.SiteActionDate, now), cancellationToken);
            if (locked == 0)
                throw WmsErrors.ReturnClaimSiteActionInProgress;

            try
            {
                return await action();
            }
            finally
            {
                await context.Set<WmsReturnClaim>()
                    .Where(c => c.Id == claimId)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.SiteActionDate, (DateTime?)null), CancellationToken.None);
            }
        }
    }
}
