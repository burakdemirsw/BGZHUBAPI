using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Transfers
{
    /// <summary>
    /// Sitenin bildiriminin (webhook) WMS'e alınıp alınmayacağı. Şirketin firma veritabanıyla çalışan scope'ta kullanılır.
    /// Bildirim yalnız aktarımı açık ve yöntemi Webhook olan mağazanınki alınır (WmsSyncStates, RAFTAKİP → Ayarlar): arka plan
    /// servisi ya da manuel seçili mağazanın bildirimi alınmaz, yöntemler birbirini dışlar.
    /// </summary>
    public sealed class WmsTransferWebhookGate(WmsDbContext context)
    {
        /// <summary>Alınmıyorsa nedeni, alınıyorsa <c>null</c>.</summary>
        public async Task<string?> GetClosedReasonAsync(Guid companyId, Guid companyExtensionId, WmsIntegrationEntityType entityType,
            CancellationToken cancellationToken = default)
        {
            // Satırı olmayan mağaza kapalıdır (zamanlanmış taramadaki gibi).
            var state = await context.Set<WmsSyncState>().AsNoTracking()
                .Where(s => s.CompanyId == companyId && s.CompanyExtensionId == companyExtensionId && s.EntityType == (byte)entityType)
                .Select(s => new { s.IsEnabled, s.TransferModeCode })
                .FirstOrDefaultAsync(cancellationToken);

            var name = entityType == WmsIntegrationEntityType.Product ? "ürün" : "sipariş";
            if (state is not { IsEnabled: true })
                return $"WMS'te bu mağazanın {name} aktarımı kapalı.";
            return state.TransferModeCode == (byte)WmsSyncSource.Webhook
                ? null
                : $"WMS'te bu mağazanın {name} aktarım yöntemi webhook değil.";
        }
    }
}
