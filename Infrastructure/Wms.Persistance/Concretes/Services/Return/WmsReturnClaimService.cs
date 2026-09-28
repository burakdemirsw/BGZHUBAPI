using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Return;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Return
{
    /// <summary>
    /// Müşteriye açık iade akışının yazma servisi. Belge ve satırları tek transaction'da açar;
    /// sipariş sağlayıcıda doğrulanmadan ve aynı sipariş için açık talep varken yeni belge açılmaz.
    /// Sipariş/ürün WMS'e aktarılmamış olabileceği için kodlar boş bırakılabilir, sağlayıcı kodları saklanır.
    /// </summary>
    public sealed class WmsReturnClaimService : IWmsReturnClaimService
    {
        private const string Lang = WmsDefaults.LangCode;

        /// <summary>WmsCodeSequences satırı; belge numarası <c>1-ReturnClaim-{sıra}</c> olarak üretilir.</summary>
        private const string SequenceCode = "ReturnClaim";

        /// <summary>dbo.WmsClaimStatus: 9 İptal. İptal edilmiş talep yeni talebi engellemez.</summary>
        private const byte CancelledStatusCode = 9;

        /// <summary>Ayar tanımlı değilse paketin kargoya verilmesi için tanınan gün sayısı.</summary>
        private const int DefaultShippingDayLimit = 7;

        private readonly WmsDbContext _context;
        private readonly IOrderTrackingService _orderTrackingService;

        public WmsReturnClaimService(WmsDbContext context, IOrderTrackingService orderTrackingService)
        {
            _context = context;
            _orderTrackingService = orderTrackingService;
        }

        /// <summary>
        /// Siparişe iade talebi açar ve müşteriye gösterilecek takip kodu + kargo bilgisini döner.
        /// </summary>
        public async Task<WmsReturnClaimResultResponse> CreateAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CreateWmsReturnClaimRequest request,
            string? createdIp = null,
            CancellationToken cancellationToken = default)
        {
            if (request.Items is null || request.Items.Count == 0)
                throw WmsErrors.ReturnClaimItemsRequired;

            if (request.Items.Any(i => i.Quantity <= 0))
                throw WmsErrors.ReturnClaimInvalidQuantity;

            // Sipariş sağlayıcıda var mı ve iadeye uygun mu? Extension kodu da buradan gelir.
            var order = await _orderTrackingService.GetOrderAsync(companyId, extensionId, orderNumber, cancellationToken);
            if (!order.CanRequestReturn)
                throw WmsErrors.ReturnClaimNotAllowed;

            var extensionCode = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == extensionId)
                .Select(e => e.Code)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw WmsErrors.ReturnClaimNotAllowed;

            var normalizedOrderNumber = order.OrderNumber;

            var hasOpenClaim = await _context.Set<WmsReturnClaim>().AsNoTracking()
                .AnyAsync(c => c.CompanyId == companyId
                            && c.ExtensionCode == extensionCode
                            && c.OrderNumber == normalizedOrderNumber
                            && c.StatusCode != CancelledStatusCode, cancellationToken);

            if (hasOpenClaim)
                throw WmsErrors.ReturnClaimAlreadyExists;

            var cargo = await ResolveCargoCompanyAsync(companyId, request.DeliveryCompanyCode, cancellationToken);
            var now = DateTime.UtcNow;

            var claim = new WmsReturnClaim
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                ClaimNumber = await NextClaimNumberAsync(companyId, cancellationToken),
                OrderNumber = normalizedOrderNumber,
                ExtensionCode = extensionCode,
                SyncSource = 3,
                ClaimDate = now,
                StatusCode = 0,
                ReturnReasonCode = request.ReturnReasonCode,
                AfterReturnActionCode = request.AfterReturnActionCode,
                CustomerNote = request.CustomerNote,
                DeliveryCompanyCode = cargo?.Code,
                CargoExtensionId = cargo?.CargoExtensionId,
                CreatedIp = createdIp,
                LastSyncedDate = now,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _context.Set<WmsReturnClaim>().AddAsync(claim, cancellationToken);

            var sortOrder = 0;
            foreach (var item in request.Items)
            {
                await _context.Set<WmsReturnClaimLine>().AddAsync(new WmsReturnClaimLine
                {
                    Id = Guid.NewGuid(),
                    ClaimHeaderId = claim.Id,
                    CompanyId = companyId,
                    SortOrder = ++sortOrder,
                    OrderLineId = item.OrderLineId,
                    ExternalClaimLineId = item.ExternalClaimLineId,
                    SourceItemCode = item.SourceItemCode,
                    ItemCode = item.ItemCode,
                    ColorCode = item.ColorCode,
                    ItemDim1Code = item.ItemDim1Code,
                    UsedBarcode = item.UsedBarcode,
                    Quantity = item.Quantity,
                    ReturnReasonCode = item.ReturnReasonCode ?? request.ReturnReasonCode,
                    CustomerNote = item.CustomerNote,
                    StatusCode = 0,
                    CreatedIp = createdIp,
                    CreatedDate = now,
                    UpdatedDate = now
                }, cancellationToken);
            }

            await _context.SaveChangesAsync(cancellationToken);

            var dayLimit = await ResolveShippingDayLimitAsync(companyId, cancellationToken);

            return new WmsReturnClaimResultResponse(
                claim.ClaimNumber,
                cargo?.Name,
                cargo?.CustomerNo,
                cargo?.AccountTitle,
                now.AddDays(dayLimit));
        }

        /// <summary>Siparişe açılmış iade taleplerini ürün satırlarıyla döner.</summary>
        public async Task<List<WmsReturnClaimListResponse>> GetByOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var normalized = orderNumber?.Trim();
            if (string.IsNullOrWhiteSpace(normalized))
                return [];

            var extensionCode = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == extensionId)
                .Select(e => e.Code)
                .FirstOrDefaultAsync(cancellationToken);

            if (extensionCode is null)
                return [];

            var claims = await _context.Set<WmsReturnClaim>().AsNoTracking()
                .Where(c => c.CompanyId == companyId
                         && c.ExtensionCode == extensionCode
                         && c.OrderNumber == normalized)
                .OrderByDescending(c => c.ClaimDate)
                .ToListAsync(cancellationToken);

            if (claims.Count == 0)
                return [];

            var claimIds = claims.Select(c => c.Id).ToList();
            var lines = await _context.Set<WmsReturnClaimLine>().AsNoTracking()
                .Where(l => claimIds.Contains(l.ClaimHeaderId))
                .OrderBy(l => l.SortOrder)
                .ToListAsync(cancellationToken);

            return claims.Select(c => new WmsReturnClaimListResponse(
                c.Id,
                c.ClaimNumber,
                c.ClaimDate,
                c.StatusCode,
                c.ReturnReasonCode,
                c.AfterReturnActionCode,
                c.DeliveryCompanyCode,
                c.CargoTrackingNumber,
                lines.Where(l => l.ClaimHeaderId == c.Id)
                    .Select(l => new WmsReturnClaimLineListResponse(
                        l.SortOrder, l.SourceItemCode, l.ItemCode, l.ColorCode,
                        l.ItemDim1Code, l.UsedBarcode, l.Quantity, l.ReturnReasonCode))
                    .ToList()))
                .ToList();
        }

        /// <summary>İade paketinin gönderilebileceği kargo şirketleri; ad açıklama tablosundan okunur.</summary>
        public async Task<List<WmsCargoCompanyResponse>> GetCargoCompaniesAsync(
            Guid companyId,
            CancellationToken cancellationToken = default)
        {
            var descriptions = _context.Set<WmsDeliveryCompanyDesc>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.LangCode == Lang);

            return await _context.Set<WmsReturnCargoCompany>().AsNoTracking()
                .Where(c => c.CompanyId == companyId && c.IsActive)
                .OrderBy(c => c.SortOrder).ThenBy(c => c.DeliveryCompanyCode)
                .Select(c => new WmsCargoCompanyResponse(
                    c.DeliveryCompanyCode,
                    descriptions.Where(d => d.DeliveryCompanyCode == c.DeliveryCompanyCode)
                        .Select(d => d.DeliveryCompanyDescription).FirstOrDefault() ?? c.DeliveryCompanyCode,
                    c.LogoUrl,
                    c.CustomerNo,
                    c.AccountTitle))
                .ToListAsync(cancellationToken);
        }

        /// <summary>
        /// Belge numarası: <c>1-ReturnClaim-{sıra}</c>. Sıra satırı yoksa açılır; eşzamanlı çağrılarda
        /// satır <c>SaveChanges</c> ile aynı transaction içinde ilerletilir.
        /// </summary>
        private async Task<string> NextClaimNumberAsync(Guid companyId, CancellationToken cancellationToken)
        {
            var sequence = await _context.Set<WmsCodeSequence>()
                .FirstOrDefaultAsync(s => s.CompanyId == companyId && s.SequenceCode == SequenceCode, cancellationToken);

            if (sequence is null)
            {
                sequence = new WmsCodeSequence
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    SequenceCode = SequenceCode,
                    LastNumber = 0,
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow,
                    CreatedUserId = Guid.Empty,
                    LastUpdatedUserId = Guid.Empty
                };

                await _context.Set<WmsCodeSequence>().AddAsync(sequence, cancellationToken);
            }

            sequence.LastNumber += 1;
            sequence.UpdatedDate = DateTime.UtcNow;

            return $"1-{SequenceCode}-{sequence.LastNumber}";
        }

        /// <summary>
        /// Seçilen kargo şirketini çözer; kod verilmezse sıradaki ilk aktif şirket kullanılır.
        /// </summary>
        private async Task<CargoCompany?> ResolveCargoCompanyAsync(
            Guid companyId,
            string? deliveryCompanyCode,
            CancellationToken cancellationToken)
        {
            var query = _context.Set<WmsReturnCargoCompany>().AsNoTracking()
                .Where(c => c.CompanyId == companyId && c.IsActive);

            if (!string.IsNullOrWhiteSpace(deliveryCompanyCode))
            {
                var code = deliveryCompanyCode.Trim();
                query = query.Where(c => c.DeliveryCompanyCode == code);
            }

            var entity = await query
                .OrderBy(c => c.SortOrder).ThenBy(c => c.DeliveryCompanyCode)
                .FirstOrDefaultAsync(cancellationToken);

            if (entity is null)
                return string.IsNullOrWhiteSpace(deliveryCompanyCode) ? null : throw WmsErrors.ReturnClaimCargoCompanyNotFound;

            var name = await _context.Set<WmsDeliveryCompanyDesc>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.LangCode == Lang && d.DeliveryCompanyCode == entity.DeliveryCompanyCode)
                .Select(d => d.DeliveryCompanyDescription)
                .FirstOrDefaultAsync(cancellationToken);

            return new CargoCompany(
                entity.DeliveryCompanyCode,
                name ?? entity.DeliveryCompanyCode,
                entity.CustomerNo,
                entity.AccountTitle,
                entity.CargoExtensionId);
        }

        /// <summary>Kargoya verme süresi şirket ayarından okunur; tanım yoksa 7 gün.</summary>
        private async Task<int> ResolveShippingDayLimitAsync(Guid companyId, CancellationToken cancellationToken)
        {
            var key = WmsOrderTrackingSettingKeys.ReturnShippingDayLimit;

            var raw = await _context.Set<WmsOrderTrackingSettingDefinition>().AsNoTracking()
                .Where(d => d.SettingKey == key && d.IsActive)
                .Select(d => _context.Set<WmsOrderTrackingSetting>()
                    .Where(v => v.CompanyId == companyId && v.SettingKey == key)
                    .Select(v => v.SettingValue)
                    .FirstOrDefault() ?? d.DefaultValue)
                .FirstOrDefaultAsync(cancellationToken);

            return int.TryParse(raw, out var days) && days > 0 ? days : DefaultShippingDayLimit;
        }

        private sealed record CargoCompany(
            string Code,
            string Name,
            string? CustomerNo,
            string? AccountTitle,
            Guid? CargoExtensionId);
    }
}
