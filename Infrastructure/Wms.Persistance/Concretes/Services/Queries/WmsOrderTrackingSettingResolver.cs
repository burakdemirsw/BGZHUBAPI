using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Return;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Domain.Enums;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Queries
{
    /// <summary>
    /// Sipariş takip ekranının şirket ayarlarını okur. Değer çözümleme sırası: şirketin verdiği değer →
    /// tanımın varsayılanı. Marka adı ikisinde de boşsa şirketin adına düşer; böylece ekran ayar girilmeden
    /// de çalışır. Pasif tanımlar yok sayılır.
    /// </summary>
    public sealed class WmsOrderTrackingSettingResolver : IWmsOrderTrackingSettingResolver
    {
        private readonly WmsDbContext _context;

        public WmsOrderTrackingSettingResolver(WmsDbContext context)
        {
            _context = context;
        }

        /// <summary>Şirketin marka adı, logosu ve SMS sağlayıcı kodunu döner.</summary>
        public async Task<WmsOrderTrackingBrandResponse?> ResolveAsync(Guid companyId, CancellationToken cancellationToken = default)
        {
            var companyName = await _context.Set<CompanyRef>().AsNoTracking()
                .Where(c => c.Id == companyId)
                .Select(c => c.Name)
                .FirstOrDefaultAsync(cancellationToken);

            if (companyName is null)
                return null;

            var values = await _context.Set<WmsOrderTrackingSettingDefinition>().AsNoTracking()
                .Where(d => d.IsActive)
                .Select(d => new
                {
                    d.SettingKey,
                    Value = _context.Set<WmsOrderTrackingSetting>()
                        .Where(v => v.CompanyId == companyId && v.SettingKey == d.SettingKey)
                        .Select(v => v.SettingValue)
                        .FirstOrDefault() ?? d.DefaultValue
                })
                .ToDictionaryAsync(x => x.SettingKey, x => x.Value, cancellationToken);

            return new WmsOrderTrackingBrandResponse(
                companyId,
                Read(values, WmsOrderTrackingSettingKeys.BrandName) ?? companyName,
                Read(values, WmsOrderTrackingSettingKeys.LogoUrl),
                Read(values, WmsOrderTrackingSettingKeys.SmsExtensionCode));
        }

        private static string? Read(System.Collections.Generic.IDictionary<string, string?> values, string key) =>
            values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
    }
}
