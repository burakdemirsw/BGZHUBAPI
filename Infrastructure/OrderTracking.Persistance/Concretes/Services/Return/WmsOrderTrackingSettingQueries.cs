using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <summary>İade servislerinin ortak okumaları: takip ekranı ayarı, marka adı ve sipariş sitesinin kimliği.</summary>
    internal static class WmsOrderTrackingSettingQueries
    {
        /// <summary>Takip ekranı ayarı: şirket değeri → tanımın varsayılanı (pasif tanım yok sayılır).</summary>
        public static Task<string?> ResolveOrderTrackingSettingAsync(
            this WmsHubDbContext context,
            Guid companyId,
            string settingKey,
            CancellationToken cancellationToken) =>
            context.Set<WmsOrderTrackingSettingDefinition>().AsNoTracking()
                .Where(d => d.SettingKey == settingKey && d.IsActive)
                .Select(d => context.Set<WmsOrderTrackingSetting>()
                    .Where(v => v.CompanyId == companyId && v.SettingKey == settingKey)
                    .Select(v => v.SettingValue)
                    .FirstOrDefault() ?? d.DefaultValue)
                .FirstOrDefaultAsync(cancellationToken);

        /// <summary>Şirket bu iade SMS'ini kapatmadı mı? Ayar hiç kaydedilmediyse SMS açıktır.</summary>
        public static async Task<bool> IsReturnClaimSmsEnabledAsync(
            this WmsHubDbContext context,
            Guid companyId,
            WmsReturnClaimSmsType smsType,
            CancellationToken cancellationToken)
        {
            var value = await context.ResolveOrderTrackingSettingAsync(companyId, smsType.EnabledKey, cancellationToken);
            return IsEnabled(value);
        }

        /// <summary>Varsayılanı açık olan anahtarın değeri; yalnız açıkça "false" yazıldıysa kapalıdır.</summary>
        public static bool IsEnabled(string? value) =>
            !string.Equals(value?.Trim(), "false", StringComparison.OrdinalIgnoreCase);

        /// <summary>Müşteriye giden mesajlardaki marka adı; ayarlanmamışsa şirketin adı.</summary>
        public static async Task<string> ResolveBrandNameAsync(
            this WmsHubDbContext context,
            Guid companyId,
            CancellationToken cancellationToken)
        {
            var brandName = await context.ResolveOrderTrackingSettingAsync(
                companyId, WmsOrderTrackingSettingKeys.BrandName, cancellationToken);
            if (!string.IsNullOrWhiteSpace(brandName))
                return brandName;

            return await context.Set<CompanyRef>().AsNoTracking()
                .Where(c => c.Id == companyId)
                .Select(c => c.Name)
                .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;
        }

        /// <summary>Belgede kodla tutulan siparişin sağlayıcısını extension Id'sine çevirir.</summary>
        public static async Task<Guid> ResolveExtensionIdAsync(
            this WmsHubDbContext context,
            string extensionCode,
            CancellationToken cancellationToken)
        {
            var extensionId = await context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Code == extensionCode)
                .Select(e => e.Id)
                .FirstOrDefaultAsync(cancellationToken);

            return extensionId == Guid.Empty ? throw WmsErrors.ReturnClaimNotFound : extensionId;
        }

        /// <summary>Talebi şirket ve belge numarasıyla bulur; kayıt güncelleneceği için izlemeli okunur.</summary>
        public static async Task<WmsReturnClaim> FindReturnClaimAsync(
            this WmsHubDbContext context,
            Guid companyId,
            string? claimNumber,
            CancellationToken cancellationToken)
        {
            var normalizedClaimNumber = claimNumber?.Trim();
            if (string.IsNullOrWhiteSpace(normalizedClaimNumber))
                throw WmsErrors.ReturnClaimNotFound;

            return await context.Set<WmsReturnClaim>()
                .FirstOrDefaultAsync(c => c.CompanyId == companyId && c.ClaimNumber == normalizedClaimNumber, cancellationToken)
                ?? throw WmsErrors.ReturnClaimNotFound;
        }
    }
}
