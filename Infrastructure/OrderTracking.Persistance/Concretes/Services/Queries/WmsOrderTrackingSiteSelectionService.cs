using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Domain.Enums;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Queries
{
    /// <summary>
    /// Site seçimini takip ekranı ayarından (<c>dbo.WmsOrderTrackingSettings</c>) okur. Satırın olmaması ile
    /// değerin boş olması farklıdır: satır yoksa bütün siteler, değer boşsa hiçbiri kullanılır. Pasif tanım yok
    /// sayılır.
    /// </summary>
    public sealed class WmsOrderTrackingSiteSelectionService : IOrderTrackingSiteSelectionService
    {
        private const string SettingKey = WmsOrderTrackingSettingKeys.EcommerceExtensionCodes;

        private readonly WmsHubDbContext _context;

        public WmsOrderTrackingSiteSelectionService(WmsHubDbContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public async Task<OrderTrackingSiteSelection> GetAsync(
            Guid companyId,
            CancellationToken cancellationToken = default)
        {
            var setting = await _context.Set<WmsOrderTrackingSetting>().AsNoTracking()
                .Where(v => v.CompanyId == companyId
                         && v.SettingKey == SettingKey
                         && _context.Set<WmsOrderTrackingSettingDefinition>()
                             .Any(d => d.SettingKey == SettingKey && d.IsActive))
                .Select(v => new { v.SettingValue })
                .FirstOrDefaultAsync(cancellationToken);

            return setting is null
                ? OrderTrackingSiteSelection.All
                : OrderTrackingSiteSelection.FromCodes(setting.SettingValue);
        }

        /// <inheritdoc />
        public async Task EnsureInUseAsync(
            Guid companyId,
            Guid extensionId,
            CancellationToken cancellationToken = default)
        {
            var extensionCode = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == extensionId)
                .Select(e => e.Code)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.OrderTrackingExtensionNotFound;

            // Siparişi yalnız site sohbetinde okunan sitede (Shopify) takip sayfası ve iade talebi yoktur.
            if (!OrderTrackingProviderCodes.IsSupported(extensionCode))
                throw AppErrors.OrderTrackingProviderNotSupported(OrderTrackingProviderCodes.Normalize(extensionCode));

            var selection = await GetAsync(companyId, cancellationToken);
            if (!selection.Includes(extensionCode))
                throw AppErrors.OrderTrackingSiteNotInUse;
        }
    }
}
