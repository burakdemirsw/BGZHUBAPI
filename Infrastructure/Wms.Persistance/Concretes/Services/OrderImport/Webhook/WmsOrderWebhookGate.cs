using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.OrderImport.Webhook
{
    /// <summary>
    /// Sitenin sipariş bildiriminin WMS'e alınıp alınmayacağı. Şirketin firma veritabanıyla çalışan scope'ta kullanılır.
    /// Webhook ile sipariş alma şirket ayarıyla açılır (<see cref="WmsSettingKeys.OrderWebhookEnabled"/>, varsayılanı kapalı);
    /// mağazanın sipariş aktarımı kapatıldıysa (WmsSyncStates) o mağazanınki alınmaz.
    /// </summary>
    public sealed class WmsOrderWebhookGate(WmsDbContext context, IWmsSettingService settings)
    {
        /// <summary>Alınmıyorsa nedeni, alınıyorsa <c>null</c>.</summary>
        public async Task<string?> GetClosedReasonAsync(Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken = default)
        {
            var value = await settings.GetValueAsync(companyId, WmsSettingKeys.OrderWebhookEnabled, cancellationToken);
            if (!bool.TryParse(value, out var isEnabled) || !isEnabled)
                return "WMS'te webhook ile sipariş alma kapalı.";

            // Satırı olmayan mağaza açık sayılır (zamanlanmış taramadaki gibi).
            var isStoreClosed = await context.Set<WmsSyncState>().AsNoTracking()
                .AnyAsync(s => s.CompanyId == companyId && s.CompanyExtensionId == companyExtensionId
                               && s.EntityType == (byte)WmsIntegrationEntityType.Order && !s.IsEnabled, cancellationToken);
            return isStoreClosed ? "WMS'te bu mağazanın sipariş aktarımı kapalı." : null;
        }
    }
}
