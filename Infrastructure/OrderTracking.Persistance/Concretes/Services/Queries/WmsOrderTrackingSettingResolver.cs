using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Domain.Enums;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Queries
{
    /// <summary>
    /// Sipariş takip ekranının şirket ayarlarını okur. Değer çözümleme sırası: şirketin verdiği değer →
    /// tanımın varsayılanı. Marka adı ikisinde de boşsa şirketin adına düşer; böylece ekran ayar girilmeden
    /// de çalışır. Pasif tanımlar yok sayılır.
    /// </summary>
    public sealed class WmsOrderTrackingSettingResolver : IWmsOrderTrackingSettingResolver
    {
        /// <summary>Şirket ayarı tanımlı değilse iki doğrulama kodu isteği arasındaki süre (VerificationCodeService ile aynı).</summary>
        private const int DefaultResendSeconds = 60;

        private readonly WmsHubDbContext _context;
        private readonly ICompanySettingService _companySettingService;

        public WmsOrderTrackingSettingResolver(WmsHubDbContext context, ICompanySettingService companySettingService)
        {
            _context = context;
            _companySettingService = companySettingService;
        }

        /// <inheritdoc />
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

            var companySettings = await _companySettingService.GetValuesAsync(companyId);

            return new WmsOrderTrackingBrandResponse(
                companyId,
                Read(values, WmsOrderTrackingSettingKeys.BrandName) ?? companyName,
                Read(values, WmsOrderTrackingSettingKeys.LogoUrl),
                Read(values, WmsOrderTrackingSettingKeys.SmsExtensionCode),
                Read(values, WmsOrderTrackingSettingKeys.AccentColor),
                Read(values, WmsOrderTrackingSettingKeys.SearchTitle),
                Read(values, WmsOrderTrackingSettingKeys.SearchDescription),
                Read(values, WmsOrderTrackingSettingKeys.SupportPhone),
                Read(values, WmsOrderTrackingSettingKeys.SupportWhatsapp),
                Read(values, WmsOrderTrackingSettingKeys.SupportEmail),
                Read(values, WmsOrderTrackingSettingKeys.PrivacyNoticeUrl),
                companySettings.GetBool(CompanySettingKeys.ReturnClaimRequestEnabled, true),
                Math.Max(0, companySettings.GetInt(
                    CompanySettingKeys.VerificationCodeResendIntervalSeconds, DefaultResendSeconds)),
                OrderVerifyMethods.Normalize(Read(values, WmsOrderTrackingSettingKeys.OrderVerifyMethod)) ?? OrderVerifyMethods.Both,
                OrderTrackingPanelThemes.Normalize(Read(values, WmsOrderTrackingSettingKeys.PanelTheme)) ?? OrderTrackingPanelThemes.Classic);
        }

        private static string? Read(System.Collections.Generic.IDictionary<string, string?> values, string key) =>
            values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
    }
}
